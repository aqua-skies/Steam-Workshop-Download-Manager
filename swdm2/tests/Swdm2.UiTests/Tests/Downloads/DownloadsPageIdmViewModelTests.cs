using Swdm2.App.Ui.Controls;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Queue;
using Xunit;

namespace Swdm2.UiTests.Tests.Downloads;

/// <summary>
/// D5.7(t46) 下载页 IDM 体感完整版 VM 逻辑测试（离线、确定性）:
/// - 类别树=游戏→目录（分组/显示名匹配 GameAliasTable 兜底 AppId);
/// - 类别选中→FilteredRows 过滤（游戏层/目录层/清除）;
/// - Q 列=排队序（Queued/Pending →Q1/Q2…;活跃/终态→"—");
/// - 三档通知（HintKind):Failed→Error,429/限流关键字→Warning,Completed→Success,其余 Info;
///   通知消息文本全部来自总线 ProgressSnapshot.Message/状态映射（不编造）;
/// - 选中行驱动工具栏命令 CanExecute=行状态机联动;
/// - steamcmd 场景 Segments=null→"N/A"（诚实，行 VM Apply 契约回归）。
/// 依赖注入：假 provider/scheduler（复用 t38 旅程桩模式）。
/// </summary>
public sealed class DownloadsPageIdmViewModelTests
{
    [WpfFact]
    public void Unknown_Byte_Count_Is_Not_Zero_And_Completion_Restores_Actual_Size()
    {
        var row = MakeRow(GameGmod, "test", "Byte count");
        var sample = new ProgressSnapshot(row.Id, DownloadState.Downloading, 0, null, 0, null,
            (IReadOnlyList<int>?)null, null);
        row.Apply(sample);
        Assert.Equal("0 B", row.SizeText);
        row.Apply(sample with { BytesReceivedKnown = false });
        Assert.Equal("不可确认", row.SizeText);
        row.Apply(sample with { BytesReceivedKnown = false, TotalBytes = 100, Eta = TimeSpan.FromSeconds(3) });
        Assert.Equal("N/A", row.EtaText);
        Assert.Null(row.ProgressFraction);
        row.Apply(sample with { BytesReceived = 100 });
        Assert.Equal("100 B", row.SizeText);
        row.Apply(sample with { State = DownloadState.Completed, BytesReceived = 100, TotalBytes = 100 });
        Assert.Equal("100 B / 100 B", row.SizeText);
    }
    private static readonly AppId GameDontStarve = new(219740);
    private static readonly AppId GameGmod = new(4000);

    private sealed class FakeProvider : Swdm2.Downloads.Providers.IDownloadProvider
    {
        public Task PauseAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task CancelAsync(DownloadTaskId id) => Task.CompletedTask;
        public Task<bool> ExecuteAsync(DownloadTaskEntry entry, CancellationToken ct)
            => Task.FromResult(true);
    }

    private static DownloadTaskRowViewModel MakeRow(AppId app, string dir, string title)
    {
        var item = new WorkshopItem(new PublishedFileId(1), app, title);
        var task = new Core.Domain.DownloadTask(
            new DownloadTaskId(Guid.NewGuid()), item, app, dir);
        return new DownloadTaskRowViewModel(task, new FakeProvider(), MakeScheduler());
    }

    private static DownloadsPageViewModel MakeVm(params DownloadTaskRowViewModel[] rows)
    {
        var vm = new DownloadsPageViewModel(new DownloadEventBus(1));
        foreach (var row in rows) vm.RegisterRow(row);
        return vm;
    }


    private static DownloadScheduler MakeScheduler()
        => new DownloadScheduler(new DownloadQueue(), (_, _) => Task.FromResult(true), 1);

    [WpfFact]
    public void Transfer_Percentage_Is_Factual_And_Does_Not_Imply_Task_Completion()
    {
        var row = MakeRow(GameGmod, @"C:\evidence", "real task");
        row.Apply(new ProgressSnapshot(row.Id, DownloadState.Downloading, 30, 100, 0, null, (int?)null, null));
        Assert.Equal(0.3, row.ProgressFraction);
        Assert.Equal("30%", row.ProgressText);
        row.Apply(new ProgressSnapshot(row.Id, DownloadState.Downloading, 100, 100, 0, null, (int?)null, null));
        Assert.False(row.IsCompleted);
        Assert.Contains("等待校验与发布", row.ProgressText);
        row.Apply(new ProgressSnapshot(row.Id, DownloadState.Downloading, 100, null, 0, null, (int?)null, null));
        Assert.Null(row.ProgressFraction);
        Assert.Equal("总量未知", row.ProgressText);
        row.Apply(new ProgressSnapshot(row.Id, DownloadState.Completed, 100, null, 0, null, (int?)null, null));
        Assert.True(row.IsCompleted);
        Assert.Equal("已完成", row.ProgressText);
    }

    [WpfFact]
    public void Category_Tree_Groups_By_Game_Then_Directory()
    {
        var vm = MakeVm(
            MakeRow(GameDontStarve, @"C:\games\dst\mods", "饥荒 mod A"),
            MakeRow(GameDontStarve, @"C:\games\dst\mods", "饥荒 mod B"),
            MakeRow(GameDontStarve, @"C:\games\dst\other", "饥荒 mod C"),
            MakeRow(GameGmod, @"C:\games\gmod\addons", "gmod addon"));

        Assert.Equal(2, vm.Categories.Count);
        // 按 AppId.Value 排序：GMod(4000) < Don't Starve(219740)
        var first = vm.Categories[0];
        Assert.Equal("Garry's Mod", first.Display);
        Assert.Single(first.Children);
        Assert.Equal("addons", first.Children[0].Display);
        var second = vm.Categories[1];
        Assert.Equal("Don't Starve", second.Display);
        Assert.Equal(2, second.Children.Count);
        Assert.Equal("mods", second.Children[0].Display);
        Assert.Equal("other", second.Children[1].Display);
    }

    [WpfFact]
    public void Category_Unknown_Game_Falls_Back_To_AppId()
    {
        var unknownApp = new AppId(999999);
        var vm = MakeVm(MakeRow(unknownApp, @"C:\x\y", "unknown"));

        Assert.Single(vm.Categories);
        Assert.Equal("AppId 999999", vm.Categories[0].Display);
    }

    [WpfFact]
    public void Category_Select_Game_Filters_Rows()
    {
        var rowA = MakeRow(GameDontStarve, @"C:\a", "A");
        var rowB = MakeRow(GameGmod, @"C:\b", "B");
        var vm = MakeVm(rowA, rowB);

        vm.SelectCategory(vm.Categories.Single(c => c.AppId == GameGmod));

        Assert.Single(vm.FilteredRows);
        Assert.Same(rowB, vm.FilteredRows[0]);
    }

    [WpfFact]
    public void Category_Select_Directory_Filters_To_Game_Plus_Dir()
    {
        var mods = MakeRow(GameDontStarve, @"C:\a\mods", "A");
        var other = MakeRow(GameDontStarve, @"C:\a\other", "B");
        var vm = MakeVm(mods, other);

        var gameNode = vm.Categories[0];
        var modsNode = gameNode.Children.Single(c => c.Display == "mods");
        vm.SelectCategory(modsNode);

        Assert.Single(vm.FilteredRows);
        Assert.Same(mods, vm.FilteredRows[0]);
    }

    [WpfFact]
    public async Task Notification_Text_Comes_From_Event_Bus_Message()
    {
        var bus = new DownloadEventBus(1);
        var vm = new DownloadsPageViewModel(bus);
        var row = MakeRow(GameDontStarve, @"C:\a", "A");
        vm.RegisterRow(row);

        await bus.ReportProgressAsync(row.Id, 100, 1000, DownloadState.Downloading,
            message: "正在下载", segments: new[] { 1, 2, 3, 4 });

        Assert.Equal("正在下载", vm.NotificationMessage);
        Assert.Equal(HintKind.Info, vm.NotificationKind);
    }

    [WpfFact]
    public async Task Notification_Three_Tiers_Map_By_State_And_Message()
    {
        var bus = new DownloadEventBus(1);
        var vm = new DownloadsPageViewModel(bus);
        var row = MakeRow(GameDontStarve, @"C:\a", "A");
        vm.RegisterRow(row);

        await bus.ReportProgressAsync(row.Id, 0, null, DownloadState.Failed, segments: null, message: "下载失败");
        await WaitForFlush(bus);
        Assert.Equal(HintKind.Error, vm.NotificationKind);

        await bus.ReportProgressAsync(row.Id, 10, 100, DownloadState.Downloading, segments: null, message: "HTTP 429 限流");
        await WaitForFlush(bus);
        Assert.Equal(HintKind.Warning, vm.NotificationKind);

        await bus.ReportProgressAsync(row.Id, 100, 100, DownloadState.Completed, segments: null, message: "下载完成");
        await WaitForFlush(bus);
        Assert.Equal(HintKind.Success, vm.NotificationKind);
    }

    /// <summary>等节流窗（1ms)+timer 刷新到尾帧（≥30ms 让 FlushPending 拿到最新 pending)。</summary>
    private static async Task WaitForFlush(DownloadEventBus bus)
    {
        await Task.Delay(35);
    }

    [WpfFact]
    public async Task Queue_Text_Ranks_Queued_Rows_Ordinal()
    {
        var bus = new DownloadEventBus(1);
        var vm = new DownloadsPageViewModel(bus);
        var rowA = MakeRow(GameDontStarve, @"C:\a", "A");
        var rowB = MakeRow(GameDontStarve, @"C:\a", "B");
        vm.RegisterRow(rowA);
        vm.RegisterRow(rowB);

        await bus.ReportProgressAsync(rowA.Id, 0, null, DownloadState.Queued);
        await bus.ReportProgressAsync(rowB.Id, 0, null, DownloadState.Queued);

        Assert.Equal("Q1", rowA.QueueText);
        Assert.Equal("Q2", rowB.QueueText);
    }

    [WpfFact]
    public async Task Queue_Text_Active_Or_Terminal_Is_Dash()
    {
        var bus = new DownloadEventBus(1);
        var vm = new DownloadsPageViewModel(bus);
        var row = MakeRow(GameDontStarve, @"C:\a", "A");
        vm.RegisterRow(row);

        await bus.ReportProgressAsync(row.Id, 10, 100, DownloadState.Downloading, segments: null, message: null);

        Assert.Equal("—", row.QueueText);
    }

    /// <summary>steamcmd 场景（provider 单段）分段数字段=诚实 N/A。</summary>
    [WpfFact]
    public async Task Steamcmd_Single_Segment_Fields_Honest_NA()
    {
        var bus = new DownloadEventBus(1);
        var vm = new DownloadsPageViewModel(bus);
        var row = MakeRow(GameDontStarve, @"C:\a", "A");
        vm.RegisterRow(row);

        // steamcmd 场景=single segments=null（无分段元数据）
        await bus.ReportProgressAsync(row.Id, 10, 100, DownloadState.Downloading, segments: null, message: null);

        Assert.Equal("N/A", row.SegmentsText);
    }

    [WpfFact]
    public async Task Toolbar_Commands_CanExecute_From_Selected_Row_State_Machine()
    {
        var bus = new DownloadEventBus(1);
        var vm = new DownloadsPageViewModel(bus);
        var row = MakeRow(GameDontStarve, @"C:\a", "A");
        vm.RegisterRow(row);

        // 未选中=全部禁用
        Assert.False(vm.PauseSelectedCommand.CanExecute(null));

        vm.SelectedRow = row;

        await ReportAndWait(bus, row.Id, 10, 100, DownloadState.Downloading);
        Assert.True(vm.PauseSelectedCommand.CanExecute(null));
        Assert.True(vm.CancelSelectedCommand.CanExecute(null));
        Assert.False(vm.ResumeSelectedCommand.CanExecute(null));
        Assert.False(vm.RetrySelectedCommand.CanExecute(null));

        await ReportAndWait(bus, row.Id, 10, 100, DownloadState.Paused);
        Assert.False(vm.PauseSelectedCommand.CanExecute(null));
        Assert.True(vm.ResumeSelectedCommand.CanExecute(null));

        await ReportAndWait(bus, row.Id, 10, 100, DownloadState.Failed);
        Assert.True(vm.RetrySelectedCommand.CanExecute(null));

        await ReportAndWait(bus, row.Id, 100, 100, DownloadState.Completed);
        Assert.False(vm.CancelSelectedCommand.CanExecute(null));
    }

    [WpfFact]
    public async Task Completion_Updates_Inline_Without_Opening_Details_Until_Explicit_Click()
    {
        await using var bus = new DownloadEventBus(1);
        var completed = new List<DownloadTaskRowViewModel>();
        using var vm = new DownloadsPageViewModel(bus, completed.Add);
        var row = MakeRow(GameGmod, @"C:\mods", "Completed addon");
        vm.RegisterRow(row);
        await ReportAndWait(bus, row.Id, 100, 100, DownloadState.Completed);
        await ReportAndWait(bus, row.Id, 100, 100, DownloadState.Completed);
        Assert.Empty(completed);
        Assert.True(row.NotifiedComplete);
        Assert.StartsWith("完成", row.StateText);
        Assert.Equal(HintKind.Success, vm.NotificationKind);
        Assert.True(vm.OpenCompletionCommand.CanExecute(row));
        vm.OpenCompletionCommand.Execute(row);
        Assert.Same(row, Assert.Single(completed));
    }

    [WpfFact]
    public async Task Fast_Completion_Before_Registration_Remains_Visible_Without_Opening_Details()
    {
        await using var bus = new DownloadEventBus(1);
        var completed = new List<DownloadTaskRowViewModel>();
        using var vm = new DownloadsPageViewModel(bus, completed.Add);
        var row = MakeRow(GameGmod, @"C:\mods", "Fast addon");
        await bus.ReportProgressAsync(row.Id, 100, 100, DownloadState.Completed);
        vm.RegisterRow(row);
        vm.RegisterRow(row);
        Assert.Empty(completed);
        Assert.Single(vm.Rows);
        Assert.True(row.NotifiedComplete);
        Assert.True(vm.OpenCompletionCommand.CanExecute(row));
        vm.OpenCompletionCommand.Execute(row);
        Assert.Same(row, Assert.Single(completed));
    }

    [WpfFact]
    public async Task Completion_Details_Require_A_Completed_Row_Owned_By_This_Page()
    {
        await using var bus = new DownloadEventBus(1);
        var opened = new List<DownloadTaskRowViewModel>();
        using var vm = new DownloadsPageViewModel(bus, opened.Add);
        var row = MakeRow(GameGmod, @"C:\mods", "Addon");
        vm.RegisterRow(row);
        Assert.False(vm.OpenCompletionCommand.CanExecute(row));
        vm.OpenCompletionCommand.Execute(row);
        await ReportAndWait(bus, row.Id, 10, 100, DownloadState.Failed);
        Assert.False(vm.OpenCompletionCommand.CanExecute(row));
        vm.OpenCompletionCommand.Execute(row);
        using var otherPage = new DownloadsPageViewModel(bus);
        var foreign = MakeRow(GameGmod, @"C:\other", "Other addon");
        otherPage.RegisterRow(foreign);
        await ReportAndWait(bus, foreign.Id, 100, 100, DownloadState.Completed);
        Assert.True(foreign.IsCompleted);
        Assert.False(vm.OpenCompletionCommand.CanExecute(foreign));
        vm.OpenCompletionCommand.Execute(foreign);
        vm.OpenCompletionCommand.Execute(null);
        Assert.Empty(opened);
    }

    [WpfFact]
    public async Task Background_Progress_Does_Not_Synchronously_Wait_For_The_Ui_Thread()
    {
        _ = System.Windows.Application.Current ?? new System.Windows.Application();
        await using var bus = new DownloadEventBus(1);
        using var vm = new DownloadsPageViewModel(bus);
        var row = MakeRow(GameGmod, @"C:\mods", "Background progress");
        vm.RegisterRow(row);
        using var returned = new ManualResetEventSlim();
        Task? delivery = null;
        Exception? error = null;
        var worker = new Thread(() =>
        {
            try { delivery = bus.ReportProgressAsync(row.Id, 10, 100, DownloadState.Downloading); }
            catch (Exception ex) { error = ex; }
            finally { returned.Set(); }
        }) { IsBackground = true };
        worker.Start();
        // A publisher may still hold a provider state lock. It must return its Task
        // before this UI thread processes the queued update, avoiding lock inversion.
        var returnedWithoutUiPump = returned.Wait(TimeSpan.FromMilliseconds(500));
        await System.Windows.Threading.Dispatcher.Yield();
        Assert.True(worker.Join(TimeSpan.FromSeconds(2)), "Progress publisher did not return after UI dispatch.");
        Assert.Null(error);
        Assert.NotNull(delivery);
        await delivery!.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(returnedWithoutUiPump, "Background progress synchronously blocked on the UI dispatcher.");
        Assert.StartsWith("下载中", row.StateText);
    }

    /// <summary>上报+等节流窗刷新（避免快照被 1ms 节流吃掉中间帧）。</summary>
    private static async Task ReportAndWait(DownloadEventBus bus, DownloadTaskId id, ulong bytes, ulong? total, DownloadState state)
    {
        await bus.ReportProgressAsync(id, bytes, total, state, segments: null, message: null);
        await Task.Delay(35);
    }
}
