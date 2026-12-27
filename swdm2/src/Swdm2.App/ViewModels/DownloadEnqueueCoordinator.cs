using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;

namespace Swdm2.App.ViewModels;

/// <summary>Registers visible rows before the scheduler can publish progress.</summary>
public sealed class DownloadEnqueueCoordinator(
    DownloadsPageViewModel downloads, IDownloadQueue queue, IDownloadProvider provider,
    DownloadScheduler scheduler, IDownloadEventBus bus)
{
    public async Task EnqueueAsync(DownloadTask task)
    {
        downloads.RegisterRow(new DownloadTaskRowViewModel(task, provider, scheduler));
        try
        {
            await queue.EnqueueAsync(task);
        }
        catch (Exception)
        {
            // Keep the failed row visible; the library retains this candidate for a retry.
            await bus.ReportProgressAsync(task.Id, 0, null, DownloadState.Failed,
                message: "无法加入下载队列，请重试。");
            throw;
        }
    }
}
