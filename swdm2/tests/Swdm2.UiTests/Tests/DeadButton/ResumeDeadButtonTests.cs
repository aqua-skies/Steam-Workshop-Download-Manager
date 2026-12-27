using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Xunit;

namespace Swdm2.UiTests.Tests.DeadButton;

/// <summary>
/// A3 死钮修复·族 1：Resume 活死钮（逻辑层，反假绿）。
/// 修 1=DownloadTaskRowViewModel.OnResume 接下游 scheduler.ResumeAsync
/// （下游在 DownloadScheduler.cs:78 `public async ValueTask<bool> ResumeAsync(DownloadTaskId id, CancellationToken ct = default)`）。
/// 任务书验收判据 2：断言下游真实调用与状态变迁，**禁断 StateText 变化**
/// （RowVM.cs:41 StateText setter 真 raise PropertyChangedEventArgs=假绿陷阱）。
/// 任务书"RecordingScheduler 假"不可行：DownloadScheduler=public sealed
/// （Queue/DownloadScheduler.cs:15，ctor:52 起Task.Run消费循环），不可子类化；
/// 故用真 scheduler+内存 DownloadQueue+可控 executor（同
/// DownloadStateMachineTests.cs:287-313 正典 Resume_Paused_Task_Reruns_To_Completed），
/// 逻辑层断言更强：Resume 命令触发后 executor 二次执行并抵达 Completed。
/// 行 VM 状态来自 Apply(ProgressSnapshot)（真实 UI 交互路径：总线 Paused 快照→
/// 行 _state=Paused→CanResume=true→点击 Resume→下游 ResumeAsync）。
/// 失败模式说明：OnResume 走 FireAndForget（RowVM.cs:178-189 async void，异常被
/// catch 吞、经总线状态回显）→ 下游异常在本测试表现为 SpinWaitFor 超时失败，非抛出。
/// </summary>
public sealed class ResumeDeadButtonTests
{
    private sealed class FakeProvider : IDownloadProvider
    {
        public Task PauseAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
            => Task.FromResult(true);
    }

    private static DownloadTask NewTask(long id)
    {
        var item = new WorkshopItem(
            id: new PublishedFileId((ulong)id),
            appId: new AppId(4000),
            title: "测试物品 " + id);
        return new DownloadTask(new DownloadTaskId(Guid.NewGuid()), item, new AppId(4000),
            TestScratch.NewDir("swdm_a3_resume_"));
    }

    [WpfFact]
    public async Task Resume_Command_Triggers_Scheduler_Resume_And_Reruns_To_Completed()
    {
        await using var queue = new DownloadQueue();
        var calls = 0;
        async Task<bool> Executor(DownloadTaskEntry e, CancellationToken ct)
        {
            var n = Interlocked.Increment(ref calls);
            if (n == 1)
            {
                e.TransitionTo(DownloadState.Paused); // provider 暂停语义（执行内外部暂停）
                return false; // 暂停≠失败：scheduler 因 state==Paused 保留（不覆盖 Failed）
            }
            await Task.CompletedTask; // CS1998: 保持 async 签名给 scheduler 执行器契约
            return true; // 恢复后完成
        }

        await using var scheduler = new DownloadScheduler(queue, Executor, maxConcurrent: 1);
        var entry = await queue.EnqueueAsync(NewTask(7));

        Assert.True(SpinWaitFor(() => calls >= 1, TimeSpan.FromSeconds(5)));
        Assert.True(SpinWaitFor(() => entry.State == DownloadState.Paused, TimeSpan.FromSeconds(2)));

        var row = new DownloadTaskRowViewModel(entry.Task, new FakeProvider(), scheduler);
        // 行 VM 状态=总线快照驱动（真实 UI 路径）：Paused 快照→_state=Paused→CanResume=true
        // 第七参数显式 int?（单值 ctor 重载，避开与 IReadOnlyList<int>? 重载的 CS0121 二义）
        row.Apply(new ProgressSnapshot(row.Id, DownloadState.Paused, 0UL, null, 0.0, null, (int?)null, null));
        Assert.True(row.CanResume); // 前提：按钮确实点亮（谓词=@DownloadTaskRowViewModel.cs:85）
        Assert.True(row.ResumeCommand.CanExecute(null));

        row.ResumeCommand.Execute(null); // 修 1 路径：OnResume→FireAndForget(scheduler.ResumeAsync)

        // 判据 2 主断言：下游真实再执行 + 状态真实变迁（非 StateText）
        Assert.True(SpinWaitFor(() => calls >= 2, TimeSpan.FromSeconds(5)));
        Assert.True(SpinWaitFor(() => entry.State == DownloadState.Completed, TimeSpan.FromSeconds(5)));
        Assert.Equal(2, calls); // 恢复=重新执行一次（同正典 :312）

        // 反假绿守门：旧行为（同步写"恢复功能待下游接入"占位文本）不得存在
        Assert.DoesNotContain("恢复功能待下游接入", row.StateText);
        // 禁断 StateText 变化作通过条件（RowVM.cs:41 setter 真 raise=假绿）：
        // 行 VM 不订阅总线（订阅在 DownloadsPageViewModel，gui 域）→逻辑层无 StateText 回流预期。
    }

    private static bool SpinWaitFor(Func<bool> predicate, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (predicate()) return true;
            Thread.Sleep(15);
        }
        return predicate();
    }
}
