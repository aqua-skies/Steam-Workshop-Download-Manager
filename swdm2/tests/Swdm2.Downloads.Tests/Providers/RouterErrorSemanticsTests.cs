using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Downloads.Segments;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

/// <summary>
/// DL-7 错误语义精化测试（dl-kernel §5.2 L4 + §8 DL-7 行）:
/// - ACL/IO 本地异常经 HttpDirectProvider 归类为 InvalidConfiguration（不再误标 Network)
/// - 失败消息含异常类型+message(inner 保留）
/// - ACL 类错误不触发 Router 回退链（InvalidConfiguration ∉ RouteToFallback)
/// 覆盖对象=真实 HttpDirectProvider+HttpSegmentDownloader(SendFunc 注入确定性异常路径），
/// 不改 DownloadProviderRouterTests.cs(DL-9 地盘）；桩均本文件嵌套私有类（零冲突）。
/// </summary>
[Trait("Category", "Downloads")]
public sealed class RouterErrorSemanticsTests
{
    private const string ProbeUrl = "http://127.0.0.1:1/dl7-errsem.bin"; // 不实际发包（SendFunc 截获）
    private const long TotalBytes = 512;

    [Fact]
    public async Task Preview_Image_Is_Not_Implicitly_A_Direct_File_Source()
    {
        var entry = Entry(Path.GetTempPath());
        var previewOnly = new DownloadTaskEntry(entry.Task with
        { SourceUrl = null, Item = entry.Task.Item with { PreviewUrl = ProbeUrl } });
        var provider = BuildProvider(new InvalidOperationException("network must not be called"));
        Assert.False(await provider.ExecuteAsync(previewOnly, CancellationToken.None));
        Assert.Contains("无直链", provider.LastError!.Message);
    }

    private static DownloadTaskEntry Entry(string destDir)
        => new(new DownloadTask(
            new DownloadTaskId(Guid.NewGuid()),
            new WorkshopItem(new PublishedFileId(3808352517), new AppId(4000), "dl7-errsem"),
            new AppId(4000),
            destDir)
        { Provider = DownloadProvider.HttpDirect, SourceUrl = ProbeUrl });

    /// <summary>构造真实 HttpDirectProvider:探针返 206(512B,支持 Range),段请求抛目标异常（异常逃逸→catch 归类的确定性路径）。</summary>
    private static HttpDirectProvider BuildProvider(Exception segmentException, BusStub? bus = null)
    {
        var downloader = new HttpSegmentDownloader(new HttpClient(), new JsonResumeStore(), maxParallel: 1)
        {
            MinSegmentBytes = TotalBytes, // 单段=TotalBytes，段请求仅一次
        };
        downloader.SendFunc = (d, req, ct) =>
        {
            // RangeItemHeaderValue 是 class（From/To=long?），非元组，不可解构
            var range = req.Headers.Range!.Ranges.First();
            var to = range?.To;
            if (to == 0) // bytes=0-0=探针
            {
                var resp = new HttpResponseMessage(HttpStatusCode.PartialContent);
                resp.Headers.AcceptRanges.Add("bytes");
                resp.Content = new ByteArrayContent(Array.Empty<byte>());
                resp.Content.Headers.ContentRange = new ContentRangeHeaderValue(0, 0, TotalBytes);
                return Task.FromResult(resp);
            }
            throw segmentException; // 段请求=注入的目标异常（逃逸 workers→DownloadAsync→provider catch)
        };
        return new HttpDirectProvider(() => downloader, bus ?? new BusStub());
    }

    private static string NewDestDir()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "dl7-errsem", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>DL-7 判据①②:ACL 异常归类 InvalidConfiguration（≠Network)+消息含类型+message+inner 保留。</summary>
    [Fact]
    public async Task Acl_Exception_Classified_As_Local_Not_Network()
    {
        var destDir = NewDestDir();
        try
        {
            var ex = new UnauthorizedAccessException("模拟 ACL 拒绝");
            var provider = BuildProvider(ex);
            var entry = Entry(destDir);

            var ok = await provider.ExecuteAsync(entry, CancellationToken.None);

            Assert.False(ok);
            var last = Assert.IsType<DownloadProviderException>(provider.LastError);
            Assert.Equal(SteamError.InvalidConfiguration, last.Error);
            Assert.NotEqual(SteamError.Network, last.Error);
            Assert.True(last.Message.Contains("UnauthorizedAccessException", StringComparison.Ordinal),
                $"消息须含异常类型：{last.Message}");
            Assert.True(last.Message.Contains("模拟 ACL 拒绝", StringComparison.Ordinal),
                $"消息须含异常 message：{last.Message}");
            Assert.Same(ex, last.InnerException);
        }
        finally
        {
            try { Directory.Delete(destDir, true); } catch { }
        }
    }

    [Fact]
    public async Task File_Io_Exception_Retains_Local_Classification_And_Cause()
    {
        var destDir = NewDestDir();
        try
        {
            var cause = new IOException("模拟本地磁盘故障");
            var provider = BuildProvider(cause);
            Assert.False(await provider.ExecuteAsync(Entry(destDir), CancellationToken.None));
            var last = Assert.IsType<DownloadProviderException>(provider.LastError);
            Assert.Equal(SteamError.InvalidConfiguration, last.Error);
            Assert.Same(cause, last.InnerException);
            Assert.Contains(nameof(IOException), last.Message);
        }
        finally
        {
            try { Directory.Delete(destDir, true); } catch { }
        }
    }

    /// <summary>边界守卫：非 IO/ACL 异常仍为 Network（分类面不误扩=真网络故障回退链不受影响）。</summary>
    [Fact]
    public async Task Non_Local_Exception_Remains_Network()
    {
        var destDir = NewDestDir();
        try
        {
            var provider = BuildProvider(new InvalidOperationException("模拟非本地故障"));
            var entry = Entry(destDir);

            var ok = await provider.ExecuteAsync(entry, CancellationToken.None);

            Assert.False(ok);
            var last = Assert.IsType<DownloadProviderException>(provider.LastError);
            Assert.Equal(SteamError.Network, last.Error);
            Assert.True(last.Message.Contains("InvalidOperationException", StringComparison.Ordinal),
                $"消息须含异常类型：{last.Message}");
        }
        finally
        {
            try { Directory.Delete(destDir, true); } catch { }
        }
    }

    /// <summary>DL-7 判据③（Router 语义断言扩充）:ACL 类（InvalidConfiguration）错误不触发 Router 回退链。
    /// 主 provider=真实 HttpDirectProvider(SendFunc 注入 ACL 拒绝）→LastError=InvalidConfiguration;
    /// 判据=回退零调用+总线无「provider 已切换」（InvalidConfiguration ∉ RouteToFallback=快速失败）。</summary>
    [Fact]
    public async Task Local_Classified_Error_Does_Not_Trigger_Fallback()
    {
        var destDir = NewDestDir();
        try
        {
            var primary = BuildProvider(new UnauthorizedAccessException("模拟 ACL 拒绝"));
            var fallback = new CountingProvider();
            var bus = new BusStub();
            var router = new DownloadProviderRouter(primary, fallback, bus, DownloadRetryPolicy.NoRetry);
            var entry = Entry(destDir);

            var ok = await router.ExecuteAsync(entry, CancellationToken.None);

            Assert.False(ok);
            Assert.Equal(0, fallback.Invocations); // 不路由=回退零调用（不会对同一 ACL 路径再试 steamcmd)
            Assert.DoesNotContain(bus.Messages, m => m.Contains("provider 已切换", StringComparison.Ordinal));
            // 失败原因行文本可见（LastError 携真实归类+原因）
            var last = Assert.IsType<DownloadProviderException>(primary.LastError);
            Assert.Equal(SteamError.InvalidConfiguration, last.Error);
        }
        finally
        {
            try { Directory.Delete(destDir, true); } catch { }
        }
    }

    // ---------- 桩（嵌套私有=与 RouterTests 零冲突） ----------

    /// <summary>消息记录总线（GetLatest 不参与本组断言；与 RouterTests.RecordingBus 同型）。</summary>
    internal sealed class BusStub : IDownloadEventBus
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

    /// <summary>计数回退桩（恒成功；Invocations=回退调用次数判据）。</summary>
    internal sealed class CountingProvider : IDownloadProvider, IReportLastError
    {
        public Exception? LastError { get; private set; }
        public int Invocations { get; private set; }

        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
        {
            Invocations++;
            LastError = null;
            return Task.FromResult(true);
        }

        public Task PauseAsync(DownloadTaskId taskId) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId taskId) => Task.CompletedTask;
    }
}
