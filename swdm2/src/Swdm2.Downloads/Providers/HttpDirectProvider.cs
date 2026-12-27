using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;
using Swdm2.Downloads.Segments;

namespace Swdm2.Downloads.Providers;

/// <summary>
/// HTTP 直链 provider(D4.5;spec DownloadProviderKind.HttpDirect):
/// - 直链资源（预览图/直链 CDN/发布物 file_url 分支）
/// - 分段下载器+续存+单流回退全在 Segments 域；本层=IDownloadProvider 适配+进度上报
/// - 失败=DownloadProviderException(SteamError)→链路由（D4.4)
/// 用法：路由层在 file_url 直链场景路由到本 provider（D5/D6 集成）。
/// </summary>
public sealed partial class HttpDirectProvider : IDownloadProvider, IReportLastError
{
    private readonly Func<HttpSegmentDownloader> _downloaderFactory;
    private readonly IDownloadEventBus _bus;

    public Exception? LastError { get; private set; }

    public HttpDirectProvider(Func<HttpSegmentDownloader> downloaderFactory, IDownloadEventBus bus)
    {
        _downloaderFactory = downloaderFactory ?? throw new ArgumentNullException(nameof(downloaderFactory));
        _bus = bus ?? throw new ArgumentNullException(nameof(bus));
    }

    public async Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entry);
        LastError = null;
        var task = entry.Task;
        var taskId = task.Id;

        // Legacy mod/file adapter. PreviewUrl is an image, never an implicit file source.
        var url = GetDirectUrl(task);
        if (!Uri.TryCreate(url, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(source.UserInfo))
        {
            LastError = new DownloadProviderException(SteamError.InvalidConfiguration, "无直链 URL");
            return false;
        }

        var name = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(source.AbsoluteUri))) + ".bin";
        var destPath = Path.Combine(string.IsNullOrEmpty(task.DestinationDirectory) ? Path.GetTempPath() : task.DestinationDirectory, name);

        var downloader = _downloaderFactory();
        var progress = new Progress<long>(bytes =>
        {
            _ = _bus.ReportProgressAsync(taskId, (ulong)bytes, task.TotalBytes, segments: new List<int> { 1 }, ct: ct);
        });
        try
        {
            var result = await downloader.DownloadAsync(
                new HttpDownloadRequest(url!, destPath), progress, ct).ConfigureAwait(false);
            if (!result.IsOk)
            {
                LastError = new DownloadProviderException(result.Error ?? SteamError.Network,
                    $"HTTP 直链失败={result.Error}");
                return false;
            }
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            // DL-7:ACL/IO 类本地异常按真实性质映射 InvalidConfiguration（本地配置/环境类，非 RouteToFallback 成员），
            // 避免误标 Network 触发 Router 对同一 ACL 路径回退 steamcmd 二次必然失败；其余异常保持 Network。
            var error = ex is IOException or UnauthorizedAccessException
                ? SteamError.InvalidConfiguration
                : SteamError.Network;
            LastError = new DownloadProviderException(error, $"HTTP 直链异常（{ex.GetType().Name}）：{ex.Message}", ex);
            return false;
        }
    }

    /// <summary>直链 URL 解析：任务携带的直链来源（D5 集成时由来源页注入）。</summary>
    private static string? GetDirectUrl(DownloadTask task)
        => task.SourceUrl;

    public Task PauseAsync(DownloadTaskId taskId) => Task.CompletedTask;
    public Task CancelAsync(DownloadTaskId taskId) => Task.CompletedTask;
}
