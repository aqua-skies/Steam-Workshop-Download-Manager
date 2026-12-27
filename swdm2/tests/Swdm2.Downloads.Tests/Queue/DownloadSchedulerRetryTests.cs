using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Queue;
using Xunit;

namespace Swdm2.Downloads.Tests.Queue;

/// <summary>
/// DL-2 §6.2:DownloadScheduler.RetryAsync 重试编排测试（Failed→Queued 唯一合法重试边）。
/// 覆盖：未知 id、失败重跑至完成、终态保护、执行中保护、完成态保护。
/// </summary>
public class DownloadSchedulerRetryTests
{
    private static DownloadTask CreateTask() =>
        new DownloadTask(
            new DownloadTaskId(Guid.NewGuid()),
            new WorkshopItem(new PublishedFileId(3808352517), new AppId(4000), "kfc"),
            new AppId(4000),
            Path.Combine(TempRoot.Root, "swdm-d21-" + Guid.NewGuid().ToString("N"))) // DL-9: 可写基目录注入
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

    [Fact]
    public async Task Retry_Unknown_Task_Id_Returns_False()
    {
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) => Task.FromResult(true));

        var unknownId = new DownloadTaskId(Guid.NewGuid());
        Assert.False(await scheduler.RetryAsync(unknownId));
    }

    [Fact]
    public async Task Retry_Failed_Task_Requeues_And_Reruns_To_Completion()
    {
        var executions = 0;
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) =>
        {
            var n = Interlocked.Increment(ref executions);
            return Task.FromResult(n != 1); // 首次执行 false→Failed；重试 true→Completed
        });

        var entry = await queue.EnqueueAsync(CreateTask());
        await WaitForStateAsync(entry, DownloadState.Failed);
        Assert.Equal(1, executions);

        // Failed→Queued 为状态机唯一合法重试边；RetryAsync 立即返回 true（无退避）
        Assert.True(await scheduler.RetryAsync(entry.Task.Id));

        // 不断言中间态（消费循环可能已迁离 Queued，竞态 flake）；直奔终态
        await WaitForStateAsync(entry, DownloadState.Completed);
        Assert.Equal(2, executions);
    }

    [Fact]
    public async Task Retry_Ineligible_Terminal_State_Returns_False()
    {
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) => throw new OperationCanceledException());

        var entry = await queue.EnqueueAsync(CreateTask());
        await WaitForStateAsync(entry, DownloadState.Cancelled); // 执行器 OCE→Cancelled（终态）

        Assert.False(await scheduler.RetryAsync(entry.Task.Id));
        Assert.Equal(DownloadState.Cancelled, entry.State);
    }

    [Fact]
    public async Task Retry_Downloading_State_Returns_False()
    {
        var tcs = new TaskCompletionSource<bool>();
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) => tcs.Task); // 永不完成→停留在 Downloading

        var entry = await queue.EnqueueAsync(CreateTask());
        await WaitForStateAsync(entry, DownloadState.Downloading);

        Assert.False(await scheduler.RetryAsync(entry.Task.Id)); // Downloading→Queued 非法
        Assert.Equal(DownloadState.Downloading, entry.State);

        tcs.SetResult(true); // 放行执行器→正常完成
        await WaitForStateAsync(entry, DownloadState.Completed);
    }

    [Fact]
    public async Task Retry_Does_Not_Requeue_Completed_Task()
    {
        var executions = 0;
        await using var queue = new DownloadQueue();
        await using var scheduler = new DownloadScheduler(queue, (_, _) =>
        {
            Interlocked.Increment(ref executions);
            return Task.FromResult(true);
        });

        var entry = await queue.EnqueueAsync(CreateTask());
        await WaitForStateAsync(entry, DownloadState.Completed);
        Assert.Equal(1, executions);

        Assert.False(await scheduler.RetryAsync(entry.Task.Id)); // Completed=终态，无出边
        Assert.Equal(DownloadState.Completed, entry.State);
        Assert.Equal(1, executions);
    }
}
