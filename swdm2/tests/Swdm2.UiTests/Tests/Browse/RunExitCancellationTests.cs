using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Swdm2.App.Navigation;
using Swdm2.App.Ui.Pages;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Workshop;
using Xunit;

namespace Swdm2.UiTests.Tests.Browse;

public sealed class RunExitCancellationTests
{
    private static readonly AppId Game = new(4000);

    [WpfFact]
    public async Task RunExit_Cancels_And_Rejects_NonCooperative_Late_Result()
    {
        var vm = CreateViewModel();
        var source = new DeferredSource();
        var load = vm.LoadFromSourceAsync(source, Game);
        var page = new TestPage { DataContext = vm };
        page.RunExit();
        Assert.True(source.Token.IsCancellationRequested);
        Assert.False(vm.IsLoading);
        source.Complete();
        await load;
        Assert.Empty(vm.PageItems);
        Assert.Null(vm.ErrorMessage);
        Assert.True(vm.EnsureSectionGame(Game));
    }

    [WpfFact]
    public async Task Direct_Navigation_And_Back_Cancel_The_Departing_Page()
    {
        var nav = new PageNavigationService();
        nav.Attach(new ContentControl());
        var vm = CreateViewModel();
        var source = new DeferredSource();
        var page = new TestPage { DataContext = vm };
        nav.SwapDirect(page);
        var load = vm.LoadFromSourceAsync(source, Game);
        nav.SwapDirect(new TestPage());
        Assert.True(source.Token.IsCancellationRequested);
        Assert.True(nav.GoBack());
        Assert.Same(page, nav.Current);

        // A restarted request on the restored page must also be canceled by GoBack.
        var second = new DeferredSource();
        var nextLoad = vm.LoadFromSourceAsync(second, Game);
        nav.SwapDirect(new TestPage());
        nav.SwapDirect(page);
        var third = new DeferredSource();
        var thirdLoad = vm.LoadFromSourceAsync(third, Game);
        Assert.True(nav.GoBack());
        Assert.True(third.Token.IsCancellationRequested);
        source.Complete();
        second.Complete();
        third.Complete();
        await Task.WhenAll(load, nextLoad, thirdLoad);
        Assert.Empty(vm.PageItems);
        Assert.False(vm.IsLoading);
    }

    [WpfFact]
    public async Task GameHub_Section_Switch_Cancels_Child_Request()
    {
        var vm = CreateViewModel();
        var source = new DeferredSource();
        var load = vm.LoadFromSourceAsync(source, Game);
        var hub = new GameHubPage { GameId = Game };
        var host = (ContentControl)hub.FindName("SectionHost");
        host.Content = new TestPage { DataContext = vm };
        ((RadioButton)hub.FindName("NewsTab")).IsChecked = true;
        Assert.True(source.Token.IsCancellationRequested);
        Assert.IsType<NewsSectionPage>(host.Content);
        source.Complete();
        await load;
        Assert.Empty(vm.PageItems);
        Assert.False(vm.IsLoading);
    }

    [WpfFact]
    public async Task Leaving_GameHub_Cancels_Active_Nested_Section()
    {
        var vm = CreateViewModel();
        var source = new DeferredSource();
        var load = vm.LoadFromSourceAsync(source, Game);
        var hub = new GameHubPage { GameId = Game };
        ((ContentControl)hub.FindName("SectionHost")).Content = new TestPage { DataContext = vm };
        var nav = new PageNavigationService();
        nav.Attach(new ContentControl());
        nav.SwapDirect(hub);
        nav.SwapDirect(new TestPage());
        Assert.True(source.Token.IsCancellationRequested);
        source.Fail(); // Even an ignored cancellation followed by failure must not change old UI.
        await load;
        Assert.Null(vm.ErrorMessage);
        Assert.False(vm.IsLoading);
    }

    [WpfFact]
    public async Task Completed_Load_Can_Be_Refreshed_And_Exit_Preserves_Completed_Content()
    {
        var vm = CreateViewModel();
        var source = new DeferredSource();
        source.Complete();
        await vm.LoadFromSourceAsync(source, Game);
        vm.CancelInFlight();
        Assert.Single(vm.PageItems);
        Assert.False(vm.EnsureSectionGame(Game));
        var refresh = new DeferredSource();
        refresh.Complete("refreshed");
        await vm.LoadFromSourceAsync(refresh, Game);
        Assert.Equal(1, refresh.Calls);
        Assert.Equal("refreshed", Assert.Single(vm.PageItems).Title);
    }

    [WpfFact]
    public async Task Caller_Cancellation_Rejects_A_Source_That_Ignores_The_Token()
    {
        var vm = CreateViewModel();
        var source = new DeferredSource();
        using var cancellation = new CancellationTokenSource();
        var load = vm.LoadFromSourceAsync(source, Game, cancellation.Token);
        cancellation.Cancel();
        source.Complete();
        await load;
        Assert.Empty(vm.PageItems);
        Assert.False(vm.IsLoading);
        Assert.True(vm.EnsureSectionGame(Game));
    }

    [WpfFact]
    public void Background_Source_Completion_Updates_Collections_On_The_Ui_Context()
    {
        var dispatcher = Dispatcher.CurrentDispatcher;
        var original = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
        var frame = new DispatcherFrame();
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timeout.Tick += (_, _) => frame.Continue = false;
        Task? load = null;
        var wrongThread = false;
        try
        {
            var vm = CreateViewModel();
            vm.PageItems.CollectionChanged += (_, _) => wrongThread |= !dispatcher.CheckAccess();
            vm.TagOptions.CollectionChanged += (_, _) => wrongThread |= !dispatcher.CheckAccess();
            var source = new DeferredSource();
            load = vm.LoadFromSourceAsync(source, Game);
            _ = Task.Run(() => source.Complete());
            _ = load.ContinueWith(_ => dispatcher.BeginInvoke(new Action(() => frame.Continue = false)),
                TaskScheduler.Default);
            timeout.Start();
            Dispatcher.PushFrame(frame);
            Assert.True(load.IsCompleted, "UI request did not complete within five seconds.");
            load.GetAwaiter().GetResult();
            Assert.False(wrongThread);
            Assert.Single(vm.PageItems);
        }
        finally
        {
            timeout.Stop();
            SynchronizationContext.SetSynchronizationContext(original);
        }
    }

    [WpfFact]
    public async Task Retry_Reuses_The_Last_Explicit_Game_And_Source()
    {
        var vm = CreateViewModel();
        var source = new RetrySource();
        await vm.LoadFromSourceAsync(source, Game);
        Assert.True(vm.HasError);
        Assert.True(vm.RetryCommand.CanExecute(null));
        await vm.RetryAsync();
        Assert.Equal(2, source.Calls);
        Assert.Equal("4000", source.LastQuery!.SearchText);
        Assert.Equal(Game, Assert.Single(vm.PageItems).AppId);
        Assert.False(vm.HasError);
        Assert.False(vm.EnsureSectionGame(Game));
    }

    [WpfFact]
    public async Task Failed_Load_Invalidates_Same_Game_Reentry_Without_Erasing_Old_Content()
    {
        var vm = CreateViewModel();
        var first = new DeferredSource();
        first.Complete("cached");
        await vm.LoadFromSourceAsync(first, Game);
        var failed = new DeferredSource();
        failed.Fail();
        await vm.LoadFromSourceAsync(failed, Game);
        Assert.True(vm.HasError);
        Assert.True(vm.EnsureSectionGame(Game));
        Assert.Equal("cached", Assert.Single(vm.PageItems).Title);
        var recovered = new DeferredSource();
        recovered.Complete("recovered");
        await vm.LoadFromSourceAsync(recovered, Game);
        Assert.Equal("recovered", Assert.Single(vm.PageItems).Title);
        Assert.False(vm.HasError);
    }

    [WpfFact]
    public async Task Canceled_Same_Game_Request_Cannot_Clear_The_New_Loading_State()
    {
        var vm = CreateViewModel();
        var oldSource = new DeferredSource();
        var oldLoad = vm.LoadFromSourceAsync(oldSource, Game);
        vm.CancelInFlight();
        Assert.True(vm.EnsureSectionGame(Game));
        var newSource = new DeferredSource();
        var newLoad = vm.LoadFromSourceAsync(newSource, Game);
        oldSource.Complete("obsolete");
        await oldLoad;
        Assert.True(vm.IsLoading);
        Assert.Empty(vm.PageItems);
        newSource.Complete("current");
        await newLoad;
        Assert.False(vm.IsLoading);
        Assert.Equal("current", Assert.Single(vm.PageItems).Title);
    }

    [WpfFact]
    public void Page_Sort_Options_Bind_Both_Ways_And_Game_Label_Uses_Section_Parameters()
    {
        var vm = CreateViewModel();
        vm.EnsureSectionGame(Game, "Garry's Mod");
        Assert.Equal("当前游戏：Garry's Mod", vm.CurrentGameText);
        var page = new Swdm2.App.Ui.Pages.WorkshopBrowsePage { DataContext = vm };
        var sort = (ComboBox)page.FindName("SortCombo");
        // The standalone STA driver has no ambient dispatcher pump. Let WPF propagate
        // the replacement DataContext and activate inherited bindings as a real window does.
        FlushBindings();
        Assert.Same(vm, sort.DataContext);
        Assert.Equal(1, vm.SortKeyAsIndex);
        Assert.Equal(3, sort.Items.Count);
        Assert.Equal("名称", ((ComboBoxItem)sort.Items[0]).Content);
        Assert.Equal("订阅热度", ((ComboBoxItem)sort.Items[1]).Content);
        Assert.Equal("更新时间", ((ComboBoxItem)sort.Items[2]).Content);
        sort.GetBindingExpression(ComboBox.SelectedIndexProperty)!.UpdateTarget();
        Assert.Equal(1, sort.SelectedIndex);
        sort.SelectedIndex = 2;
        sort.GetBindingExpression(ComboBox.SelectedIndexProperty)!.UpdateSource();
        Assert.Equal(BrowseSortKey.UpdatedAt, vm.SortKey);
        vm.SortKey = BrowseSortKey.Title;
        sort.GetBindingExpression(ComboBox.SelectedIndexProperty)!.UpdateTarget();
        Assert.Equal(0, sort.SelectedIndex);
        vm.EnsureSectionGame(new AppId(123456789));
        Assert.Equal("当前游戏：AppId 123456789", vm.CurrentGameText);
        Assert.False(vm.RetryCommand.CanExecute(null));
    }

    private static void FlushBindings()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,
            new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class RetrySource : IWorkshopBrowseSource
    {
        public int Calls { get; private set; }
        public WorkshopBrowseQuery? LastQuery { get; private set; }
        public Task<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> FetchAsync(
            WorkshopBrowseQuery query, CancellationToken ct = default)
        {
            LastQuery = query;
            Calls++;
            return Task.FromResult(Calls == 1
                ? Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Fail(SteamError.Network)
                : Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Ok(
                    new[] { new WorkshopBrowseEntry("100001", "retried", Array.Empty<string>()) }));
        }
    }

    private static WorkshopBrowsePageViewModel CreateViewModel()
    {
        var vm = new WorkshopBrowsePageViewModel(Array.Empty<WorkshopBrowseItem>());
        vm.EnsureSectionGame(Game);
        return vm;
    }

    public sealed class TestPage : PageBase
    {
        public TestPage()
        {
            Resources["swdm-MotionStaggerOut"] = new Duration(TimeSpan.FromMilliseconds(1));
            Resources["swdm-MotionPageExitElement"] = new Duration(TimeSpan.FromMilliseconds(1));
            Resources["swdm-EaseOutFluentWeak"] = new QuadraticEase();
        }
    }

    private sealed class DeferredSource : IWorkshopBrowseSource
    {
        private readonly TaskCompletionSource<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> _completion = new();
        public CancellationToken Token { get; private set; }
        public int Calls { get; private set; }
        public Task<Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>> FetchAsync(
            WorkshopBrowseQuery query, CancellationToken ct = default)
        {
            Calls++;
            Token = ct;
            return _completion.Task;
        }
        public void Complete(string title = "late") => _completion.TrySetResult(
            Result<IReadOnlyList<WorkshopBrowseEntry>, SteamError>.Ok(
                new[] { new WorkshopBrowseEntry("100001", title, Array.Empty<string>()) }));
        public void Fail() => _completion.TrySetException(new InvalidOperationException("late failure"));
    }
}
