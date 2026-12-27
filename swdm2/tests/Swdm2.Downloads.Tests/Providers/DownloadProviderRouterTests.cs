using System.Collections.Concurrent;
using Swdm2.Core.Domain;
using Swdm2.Core.Options;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

/// <summary>
/// D4.4 provider 链路由验收（spec D2 基线决策）:
/// - 注入故障 provider(Network/Timeout/AuthRequired/Blocked/InvalidChecksum)→自动回退 steamcmd 成功
/// - 主成功不回退；不路由类（Cancelled/InvalidConfiguration/NotFound）→快速失败
/// - 切换提示：总线 message "provider 已切换"+CurrentProviderFor 查询（UI 契约）
/// - 真 SteamKitCdnProvider 沙箱链回退（CM 阻断→Network→回退）
/// - DL-2 重试层（第①层）：Network 类自动重试（FastNoBackoff 零退避）+耗尽回退+状态/剩余次数经总线可见
///   现有 13 例全部注入 NoRetry 策略（MaxAttempts=1）→与 DL-1 基线行为逐字节一致（零回归证据）
/// </summary>
[Trait("Category", "Downloads")]
public sealed class DownloadProviderRouterTests
{
    private static DownloadTaskEntry Entry()
        => new(new DownloadTask(
            new DownloadTaskId(Guid.NewGuid()),
            new WorkshopItem(new PublishedFileId(3808352517), new AppId(4000), "kfc"),
            new AppId(4000),
            Path.Combine(TempRoot.Root, "swdm-d44-" + Guid.NewGuid().ToString("N"))) // DL-9: 可写基目录注入
        { Provider = DownloadProvider.SteamKitCdn });

    private sealed class StubProvider : IDownloadProvider, IReportLastError
    {
        private readonly SteamError? _failWith;
        public Exception? LastError { get; private set; }
        public int Invocations { get; private set; }

        public StubProvider(SteamError? failWith = null) => _failWith = failWith;

        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
        {
            Invocations++;
            if (_failWith is { } err)
            {
                LastError = new DownloadProviderException(err, $"stub fail={err}");
                return Task.FromResult(false);
            }
            LastError = null;
            return Task.FromResult(true);
        }

        public Task PauseAsync(DownloadTaskId taskId) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId taskId) => Task.CompletedTask;
    }

    private sealed class RecordingBus : IDownloadEventBus
    {
        public ConcurrentQueue<string> Messages { get; } = new();

        public Task ReportProgressAsync(DownloadTaskId taskId, ulong bytesReceived, ulong? totalBytes,
            DownloadState? state = null, IReadOnlyList<int>? segments = null, string? message = null,
            CancellationToken ct = default, bool bytesReceivedKnown = true)
        {
            if (!string.IsNullOrEmpty(message)) Messages.Enqueue(message);
            return Task.CompletedTask;
        }

        public IDisposable Subscribe(Func<ProgressSnapshot, Task> handler) => new NoopDisposable();
        public ProgressSnapshot? GetLatest(DownloadTaskId taskId) => null;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class NoopDisposable : IDisposable
        {
            public void Dispose() { }
        }
    }

    /// <summary>注入故障 provider(Network)→自动回退 steamcmd 成功+切换提示。</summary>
    [Theory]
    [InlineData(SteamError.Network)]
    [InlineData(SteamError.Timeout)]
    [InlineData(SteamError.AuthRequired)]
    [InlineData(SteamError.Blocked)]
    [InlineData(SteamError.InvalidChecksum)]
    [InlineData(SteamError.RateLimited)]
    public async Task Failing_Primary_Routes_To_SteamCmd_Fallback(SteamError error)
    {
        var primary = new StubProvider(error);
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.NoRetry);
        var entry = Entry();

        var ok = await router.ExecuteAsync(entry, CancellationToken.None);

        Assert.True(ok);
        Assert.Equal(1, fallback.Invocations);
        Assert.Equal(nameof(StubProvider), router.CurrentProviderFor(entry.Task.Id));
        var msg = Assert.Single(bus.Messages);
        Assert.Contains("provider 已切换", msg);
        Assert.Contains(error.ToString(), msg);
    }

    /// <summary>主 provider 成功→不回退（fallback 零调用）。</summary>
    [Fact]
    public async Task Successful_Primary_Does_Not_Fall_Back()
    {
        var primary = new StubProvider();
        var fallback = new StubProvider();
        var router = new DownloadProviderRouter(primary, fallback, new RecordingBus(), DownloadRetryPolicy.NoRetry);

        var ok = await router.ExecuteAsync(Entry(), CancellationToken.None);

        Assert.True(ok);
        Assert.Equal(0, fallback.Invocations);
    }

    /// <summary>不路由类（Cancelled/InvalidConfiguration/NotFound)→快速失败，不回退（RateLimited 已归 RouteToFallback 回退类）。</summary>
    [Theory]
    [InlineData(SteamError.Cancelled)]
    [InlineData(SteamError.InvalidConfiguration)]
    [InlineData(SteamError.NotFound)]
    public async Task NonRouteable_Errors_Fail_Fast_Without_Fallback(SteamError error)
    {
        var primary = new StubProvider(error);
        var fallback = new StubProvider();
        var router = new DownloadProviderRouter(primary, fallback, new RecordingBus(), DownloadRetryPolicy.NoRetry);

        var ok = await router.ExecuteAsync(Entry(), CancellationToken.None);

        Assert.False(ok);
        Assert.Equal(0, fallback.Invocations);
    }

    /// <summary>真链：SteamKitCdnProvider 沙箱 CM 阻断→Network 类→回退 steamcmd 桩成功（端到端链回退）。</summary>
    [Fact]
    [Trait("Category", "Integration")]
    public async Task Real_SteamKit_Primary_Sandbox_Failure_Routes_To_Fallback()
    {
        var session = new SteamKitSessionManager(timeoutSeconds: 3); // 沙箱短超时（环境容忍门）
        var cdn = new SteamKitCdnClient(session, timeoutSeconds: 3);
        var primary = new SteamKitCdnProvider(session, cdn, new RecordingBus());
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.NoRetry);
        var entry = Entry();

        var ok = await router.ExecuteAsync(entry, CancellationToken.None);

        // 沙箱：CM 阻断→primary Network 失败→回退成功；桌面网络通时 primary 成功（ok 由 primary）
        Assert.True(ok, "回退/主链必须其一成功");
        Assert.True(fallback.Invocations <= 1);
        if (fallback.Invocations == 1)
        {
            Assert.Contains("provider 已切换", Assert.Single(bus.Messages));
        }
    }

    /// <summary>D10.1/t70 断点①：回退 provider 抛逃逸异常=显式 Failed 消息，
    /// 禁止静默卡死（qa e2e provider 切换后 10min 冻结根因）。</summary>
    private sealed class ThrowingProvider : IDownloadProvider
    {
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
            => throw new UnauthorizedAccessException("模拟 ACL 拒绝（e2e 沙箱实测同族）");
        public Task PauseAsync(DownloadTaskId taskId) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId taskId) => Task.CompletedTask;
    }

    [Fact]
    public async Task Fallback_Escaping_Exception_Reports_Failure_Not_Silent_Stall()
    {
        var primary = new StubProvider(SteamError.AuthRequired);
        var fallback = new ThrowingProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.NoRetry);
        var entry = Entry();

        var ok = await router.ExecuteAsync(entry, CancellationToken.None);

        Assert.False(ok);
        Assert.Contains(bus.Messages, m => m.Contains("provider 已切换", StringComparison.Ordinal));
        Assert.Contains(bus.Messages, m => m.Contains("provider 回退执行异常", StringComparison.Ordinal));
        Assert.Contains(bus.Messages, m => m.Contains("UnauthorizedAccessException", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Primary_Escaping_Exception_Reports_Failure_Not_Silent_Stall()
    {
        var primary = new ThrowingProvider();
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.NoRetry);

        var ok = await router.ExecuteAsync(Entry(), CancellationToken.None);

        Assert.False(ok);
        Assert.Contains(bus.Messages, m => m.Contains("provider 执行异常", StringComparison.Ordinal));
        Assert.Equal(0, fallback.Invocations);
    }

    // ---------- DL-2 重试区块（§6.1：自动重试判据） ----------

    /// <summary>脚本化主 provider：按结果序列依次返回（DL-2 重试序列测试；false 时报指定 SteamError）。</summary>
    private sealed class ScriptedProvider : IDownloadProvider, IReportLastError
    {
        private readonly SteamError? _failWith;
        private readonly bool[] _results;
        public Exception? LastError { get; private set; }
        public int Invocations { get; private set; }

        public ScriptedProvider(SteamError failWith, params bool[] results)
        {
            _failWith = failWith;
            _results = results;
        }

        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
        {
            var idx = Invocations++;
            var ok = idx < _results.Length && _results[idx];
            LastError = !ok && _failWith is { } err
                ? new DownloadProviderException(err, $"stub seq#{idx} fail={err}")
                : null;
            return Task.FromResult(ok);
        }

        public Task PauseAsync(DownloadTaskId taskId) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId taskId) => Task.CompletedTask;
    }

    /// <summary>§6.1#1 Network 类错误自动重试到成功（FastNoBackoff=3/0/0 零退避）：主 2 次失败→第 3 次成功，不回退。</summary>
    [Fact]
    public async Task Network_Error_Auto_Retried_To_Success()
    {
        var primary = new ScriptedProvider(SteamError.Network, false, false, true);
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.FastNoBackoff);
        var entry = Entry();

        var ok = await router.ExecuteAsync(entry, CancellationToken.None);

        Assert.True(ok);
        Assert.Equal(3, primary.Invocations); // 首次 + 2 次自动重试
        Assert.Equal(0, fallback.Invocations); // 重试成功=不回退
        Assert.Equal(2, bus.Messages.Count(m => m.Contains("自动重试", StringComparison.Ordinal)));
        Assert.All(bus.Messages, m => Assert.Contains("剩余", m)); // 每条重试消息均含剩余次数
    }

    /// <summary>§6.1#2 重试耗尽后走既有回退链且回退成功：主 3 次耗尽→切回退 provider 成功；重试消息先于切换消息。</summary>
    [Fact]
    public async Task Retry_Exhausted_Then_Fallback_Succeeds()
    {
        var primary = new StubProvider(SteamError.Network);
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.FastNoBackoff);

        var ok = await router.ExecuteAsync(Entry(), CancellationToken.None);

        Assert.True(ok);
        Assert.Equal(3, primary.Invocations); // 首次 + 2 次自动重试耗尽
        Assert.Equal(1, fallback.Invocations); // 耗尽后回退一次成功
        var messages = bus.Messages.ToArray();
        var exhausted = Array.FindIndex(messages, m => m.Contains("剩余 0 次", StringComparison.Ordinal));
        var switched = Array.FindIndex(messages, m => m.Contains("provider 已切换", StringComparison.Ordinal));
        Assert.True(exhausted >= 0, "重试耗尽消息（剩余 0 次）必须出现");
        Assert.True(switched > exhausted, "provider 已切换消息必须晚于重试耗尽消息");
    }

    /// <summary>§6.1#3 重试耗尽→回退 provider 亦失败→return false（调度器第④层前提：重试耗尽才 Failed）。</summary>
    [Fact]
    public async Task Retry_Exhausted_Then_Fallback_Fails_Returns_False()
    {
        var primary = new StubProvider(SteamError.Network);
        var fallback = new StubProvider(SteamError.InvalidChecksum);
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.FastNoBackoff);

        var ok = await router.ExecuteAsync(Entry(), CancellationToken.None);

        Assert.False(ok); // 回退也失败=true 失败信号
        Assert.Equal(3, primary.Invocations); // 重试全程耗尽
        Assert.Equal(1, fallback.Invocations); // 回退一次也失败
        Assert.Contains(bus.Messages, m => m.Contains("provider 已切换", StringComparison.Ordinal));
    }

    /// <summary>§6.1#4 非可重试错误（Blocked）零重试：首败直接走回退链（重试只针对 Network 类瞬时错误）。</summary>
    [Fact]
    public async Task Non_Retryable_Error_Skips_Auto_Retry()
    {
        var primary = new StubProvider(SteamError.Blocked);
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.FastNoBackoff);

        var ok = await router.ExecuteAsync(Entry(), CancellationToken.None);

        Assert.True(ok); // 回退成功
        Assert.Equal(1, primary.Invocations); // 零自动重试
        Assert.Equal(1, fallback.Invocations); // 直接切回退
        Assert.DoesNotContain(bus.Messages, m => m.Contains("自动重试", StringComparison.Ordinal));
        Assert.Contains(bus.Messages, m => m.Contains("provider 已切换", StringComparison.Ordinal));
    }

    /// <summary>§6.1#5 IsRetryable 分类契约：Network/Timeout/RateLimited=可重试（瞬时错误），其余不可重试。</summary>
    [Theory]
    [InlineData(SteamError.Network)]
    [InlineData(SteamError.Timeout)]
    [InlineData(SteamError.RateLimited)]
    public void Policy_IsRetryable_Classifies_Transient_Errors(SteamError error)
    {
        Assert.True(DownloadRetryPolicy.Default.IsRetryable(error));
        Assert.False(DownloadRetryPolicy.Default.IsRetryable(SteamError.Blocked));
        Assert.False(DownloadRetryPolicy.Default.IsRetryable(SteamError.InvalidChecksum));
    }

    /// <summary>§6.1#6 指数退避公式与封顶：initial·2^(attempt-2)，attempt=2 起；超 max 后封顶（设计 §2.1 公式）。</summary>
    [Theory]
    [InlineData(2, 1000)]
    [InlineData(3, 2000)]
    [InlineData(4, 4000)]
    [InlineData(5, 8000)]
    [InlineData(6, 8000)] // 16000>8000 封顶
    public void Policy_GetBackoff_Is_Exponential_And_Capped(int attempt, int expectedMs)
    {
        var policy = new DownloadRetryPolicy { MaxAttempts = 6, BackoffInitialMs = 1000, BackoffMaxMs = 8000 };

        Assert.Equal(TimeSpan.FromMilliseconds(expectedMs), policy.GetBackoff(attempt));
    }

    /// <summary>§6.1#7 重试状态与剩余次数经总线可见：消息含剩余次数 + RetryStatusFor 结构化查询与消息一致（判据：状态+剩余次数经事件总线可见）。</summary>
    [Fact]
    public async Task Retry_Status_And_Remaining_Visible_Via_Bus()
    {
        var primary = new ScriptedProvider(SteamError.Network, false, false, true);
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.FastNoBackoff);
        var entry = Entry();

        var ok = await router.ExecuteAsync(entry, CancellationToken.None);

        Assert.True(ok);
        Assert.Equal(3, primary.Invocations);
        var retryMessages = bus.Messages.Where(m => m.Contains("自动重试", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, retryMessages.Length);
        Assert.Contains(retryMessages, m => m.Contains("剩余 1 次", StringComparison.Ordinal)); // attempt=2 后剩余 1 次
        Assert.Contains(retryMessages, m => m.Contains("剩余 0 次", StringComparison.Ordinal)); // attempt=3 后剩余 0 次
        // 结构化查询通道（RetryStatusFor）与最后一条总线消息一致：机器可读=行文本
        var status = router.RetryStatusFor(entry.Task.Id);
        Assert.NotNull(status);
        Assert.Equal(3, status!.Attempt);
        Assert.Equal(0, status.Remaining);
        Assert.Contains("自动重试 2/2", retryMessages[1], StringComparison.Ordinal);
        Assert.Contains($"剩余 {status.Remaining} 次", retryMessages[1], StringComparison.Ordinal);
    }

    /// <summary>§6.1#8 退避等待期取消=OCE 传播（取消优先于重试，不吞 OCE 铁律）：20s 退避中 50ms 取消，未发生第 2 次执行。</summary>
    [Fact]
    public async Task Retry_Backoff_Await_Respects_Cancellation()
    {
        var primary = new StubProvider(SteamError.Network);
        var fallback = new StubProvider();
        var bus = new RecordingBus();
        var router = new DownloadProviderRouter(primary, fallback, bus,
            new DownloadRetryPolicy { MaxAttempts = 3, BackoffInitialMs = 20000, BackoffMaxMs = 20000 });
        var entry = Entry();
        using var cts = new CancellationTokenSource();

        var task = router.ExecuteAsync(entry, cts.Token);
        await Task.Delay(50, CancellationToken.None); // 进入 20s 退避等待
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Equal(1, primary.Invocations); // 退避期间被取消=重试未执行
        Assert.Equal(0, fallback.Invocations);
        Assert.Contains(bus.Messages, m => m.Contains("20000ms", StringComparison.Ordinal)); // 退避时长经消息可见
    }

    /// <summary>§6.1#9 默认策略对齐 SteamOptions Backoff 真值（5000/90000/3）+ Validate 通过=消费 Core API 的测试证据。</summary>
    [Fact]
    public void Default_Policy_Matches_SteamOptions_Backoff()
    {
        var fromOptions = DownloadRetryPolicy.FromSteamOptions(new SteamOptions());

        Assert.Equal(DownloadRetryPolicy.Default, fromOptions);
        Assert.Equal(3, fromOptions.MaxAttempts);
        Assert.Equal(5000, fromOptions.BackoffInitialMs);
        Assert.Equal(90000, fromOptions.BackoffMaxMs);
        fromOptions.Validate();
        DownloadRetryPolicy.Default.Validate();
    }
}
