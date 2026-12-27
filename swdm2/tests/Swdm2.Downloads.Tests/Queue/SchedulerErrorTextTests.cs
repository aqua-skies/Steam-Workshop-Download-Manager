using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;
using Xunit;

namespace Swdm2.Downloads.Tests.Queue;

/// <summary>
/// DL-7 错误语义精化测试（dl-kernel §5.2 L2 + §8 DL-7 行）:
/// - 执行器异常文本保留：Failed 诊断消息含异常类型+message（ProgressSnapshot.Message 通道）
/// - OCE 路径无诊断消息（取消=用户意图，非故障；设计有意）
/// - 可选 bus 参数构造兼容：不注入 bus 时旧行为（Failed）不破
/// 复刻 DownloadSchedulerRetryTests 编排模式（该文件=DL-9 地盘不改）；bus 桩=本文件嵌套私有类。
/// </summary>
[Trait("Category", "Downloads")]
public sealed class SchedulerErrorTextTests
{
    private static DownloadTask CreateTask() =>
        new DownloadTask(
            new DownloadTaskId(Guid.NewGuid()),
            new WorkshopItem(new PublishedFileId(3808352517), new AppId(4000), "kfc"),
            new AppId(4000),
            Path.Combine(Path.GetTempPath(), "swdm-d7-" + Guid.NewGuid().ToString("N")))
        { Provider = DownloadProvider.SteamKitCdn };

    /// <summary>轮询等待条目到达期望状态（防卡死：超时抛 TimeoutException 而非 hang)。</summary>
    private static async Task WaitForStateAsync(DownloadTaskEntry entry, DownloadState expected, int timeoutMs = 8000)
    {
        var deadline = Environment.TickCount + timeoutMs;
        while (Environment.TickCount < deadline)
        {
            if (entry.State == expected) return;
            await Task.Delay(10).ConfigureAwait(false);
        }
        throw new TimeoutException($"等待状态 {expected} 超时（当前 {entry.State}）");
    }

    /// <summary>轮询等待总线最新快照（Failed 上报与状态转移非原子：先转移后上报，需轮询）。</summary>
    private static async Task<ProgressSnapshot> WaitForLatestAsync(RecordingBus bus, DownloadTaskId id, int timeoutMs = 8000)
    {
        var deadline = Environment.TickCount + timeoutMs;
        while (Environment.TickCount < deadline)
        {
            if (bus.GetLatest(id) is { } snap) return snap;
            await Task.Delay(10).ConfigureAwait(false);
        }
        throw new TimeoutException($"等待总线最新快照超时 task={id}");
    }

    /// <summary>DL-7 判据①:scheduler 失败诊断=bus message 含异常类型+message,快照状态=Failed。</summary>
    [Fact]
    public async Task Throwing_Executor_Preserves_Exception_Text_On_Bus()
    {
        var bus = new RecordingBus();
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(
            queue, (_, _) => throw new InvalidOperationException("模拟下载内核故障"), 2, bus);

        var entry = await queue.EnqueueAsync(CreateTask());
        await WaitForStateAsync(entry, DownloadState.Failed);

        var latest = await WaitForLatestAsync(bus, entry.Task.Id);
        Assert.Equal(DownloadState.Failed, latest.State);
        Assert.True(latest.Message?.Contains("InvalidOperationException", StringComparison.Ordinal),
            $"消息须含异常类型：{latest.Message}");
        Assert.True(latest.Message?.Contains("模拟下载内核故障", StringComparison.Ordinal),
            $"消息须含异常 message：{latest.Message}");
    }

    /// <summary>OCE 路径无诊断消息（取消≠故障：Cancelled 且 bus 无 Failed 快照）。</summary>
    [Fact]
    public async Task Cancelled_Task_Emits_No_Failure_Message()
    {
        var bus = new RecordingBus();
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(
            queue, (_, _) => throw new OperationCanceledException(), 2, bus);

        var entry = await queue.EnqueueAsync(CreateTask());
        await WaitForStateAsync(entry, DownloadState.Cancelled);
        await Task.Delay(300); // 状态落定后的静默窗口（仍无消息才通过）
        Assert.Equal(DownloadState.Cancelled, entry.State);
        Assert.True(bus.GetLatest(entry.Task.Id)?.Message is null or "",
            "取消路径不应产生失败诊断消息");
    }

    /// <summary>构造兼容回归门：不注入 bus(2 参/3 参 ctor）时 Failed 转移不破（默认 null=旧行为）。</summary>
    [Fact]
    public async Task Without_Bus_Still_Transitions_To_Failed()
    {
        var executions = 0;
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) =>
        {
            Interlocked.Increment(ref executions);
            throw new InvalidOperationException("模拟下载内核故障");
        });

        var entry = await queue.EnqueueAsync(CreateTask());
        await WaitForStateAsync(entry, DownloadState.Failed);
        Assert.Equal(1, executions);
    }

    // ---------- 桩（嵌套私有=与 DL-9 地盘零冲突） ----------

    /// <summary>快照记录总线（Latest 字典；ReportProgressAsync 本身不抛=纯内存操作）。</summary>
    private sealed class RecordingBus : IDownloadEventBus
    {
        private readonly ConcurrentDictionary<DownloadTaskId, ProgressSnapshot> _latest = new();

        public Task ReportProgressAsync(DownloadTaskId taskId, ulong bytesReceived, ulong? totalBytes,
            DownloadState? state = null, IReadOnlyList<int>? segments = null, string? message = null,
            CancellationToken ct = default, bool bytesReceivedKnown = true)
        {
            _latest[taskId] = new ProgressSnapshot(taskId, state, bytesReceived, totalBytes,
                0, null, segments, message) { BytesReceivedKnown = bytesReceivedKnown };
            return Task.CompletedTask;
        }

        public IDisposable Subscribe(Func<ProgressSnapshot, Task> handler) => new NoopDisposable();
        public ProgressSnapshot? GetLatest(DownloadTaskId taskId)
            => _latest.TryGetValue(taskId, out var snap) ? snap : null;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class NoopDisposable : IDisposable
        {
            public void Dispose() { }
        }
    }
}
