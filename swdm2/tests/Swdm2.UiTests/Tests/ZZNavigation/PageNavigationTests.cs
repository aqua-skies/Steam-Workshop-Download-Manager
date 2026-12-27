using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Swdm2.App.Navigation;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Pages;
using Swdm2.App.Ui.Converters;
using Swdm2.App.Views;
using Swdm2.Core.Domain;
using Xunit;

namespace Swdm2.UiTests.Tests.ZZNavigation;

/// <summary>Immediate route/history contracts and rendered outer-layer navigation checks.</summary>
public sealed class PageNavigationTests
{
    public PageNavigationTests()
    {
        if (Application.Current is null)
            new Application();
        var merged = Application.Current!.Resources.MergedDictionaries;
        if (!merged.Any(d => d.Source is { } src
                              && src.OriginalString.Contains("Ui/Themes/Common.xaml")))
        {
            foreach (var path in new[] { "Common", "Accent", "Dark" })
            {
                merged.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Swdm2.App;component/Ui/Themes/{path}.xaml", UriKind.Absolute)
                });
            }
        }
        // G-IA M-IA1 实测发现（pre-existing——非本里程碑引入；原始代码同五测 FAIL
        // 证据=ui_ia1_zz_stash_out.txt):swdm-BoolToVisibility 仅注册于
        // App.xaml:18（Application.Resources，非主题字典）——测试未走 App 启动路径，
        // ModDetailPage.xaml:53 的 StaticResource 在沙箱解析失败→XamlParseException。
        // 补注册解锁（键缺失时）。
        if (!Application.Current!.Resources.Contains("swdm-BoolToVisibility"))
            Application.Current!.Resources["swdm-BoolToVisibility"] = new BoolToVisibilityConverter();
    }

    [WpfFact]
    public void Initialize_Places_First_Page_Without_Stack()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        nav.Attach(host);

        nav.Initialize<ModDetailPage>();
        Assert.Equal(0, nav.BackStackDepth);
        Assert.IsType<ModDetailPage>(nav.Current);
        Assert.Same(host.Content, nav.Current);
        Assert.Equal(1, nav.Current!.Opacity);  // 首页无时序：直接抬升
    }

    [WpfFact]
    public void Navigate_Commits_Page_And_History_Before_Return()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        nav.Attach(host);
        nav.Initialize<ModDetailPage>();

        // Route, content and history commit together, before any animation frame.
        nav.Navigate<DownloadsPage>();
        Assert.Equal(1, nav.BackStackDepth);
        Assert.IsType<DownloadsPage>(host.Content);
        Assert.Same(host.Content, nav.Current);
    }

    [WpfFact]
    public async Task Rapid_Return_Follows_Immediately_Committed_Routes()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        nav.Attach(host);
        var original = new DummySpherePage();
        nav.Initialize(() => original);
        var library = new DummyLibraryPage();
        nav.Navigate(() => library);
        nav.Navigate<DummySettingsPage>(); // Both destinations commit before Back.
        Assert.True(nav.GoBack());
        Assert.Same(library, nav.Current);
        Assert.Equal(1, nav.BackStackDepth);
        Assert.True(nav.GoBack());
        await Task.Delay(250);
        Assert.Same(original, nav.Current);
        Assert.Same(original, host.Content);
        Assert.Equal(0, nav.BackStackDepth);
    }

    [WpfFact]
    public async Task Direct_Navigation_Cannot_Be_Overwritten_By_An_Older_Timer()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        nav.Attach(host);
        nav.Initialize<DummySpherePage>();
        nav.Navigate<DummyLibraryPage>();
        nav.Navigate<DummySettingsPage>(); // A direct route supersedes the current visual transition.
        var latest = new DummyGameHubPage();
        nav.SwapDirect(latest);
        await Task.Delay(250);
        Assert.Same(latest, nav.Current);
        Assert.Same(latest, host.Content);
        Assert.Equal(1, latest.Opacity);
    }

    [WpfFact]
    public async Task Rapid_Navigation_Commits_Last_Target_And_All_Real_History()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();
        var discardedCalls = 0;
        var destination = new DummySettingsPage();
        nav.Navigate<DummyLibraryPage>();
        nav.Navigate(() => { discardedCalls++; return new DummyGameHubPage(); });
        nav.Navigate(() => destination);
        Assert.Same(destination, nav.Current); // No queued playback may delay the latest target.
        await Task.Delay(350);
        Assert.Same(destination, nav.Current);
        Assert.Equal(1, discardedCalls); // Every accepted route is constructed immediately.
        Assert.Equal(3, nav.BackStackDepth);
        Assert.True(nav.GoBack());
        Assert.IsType<DummyGameHubPage>(nav.Current);
        Assert.True(nav.GoBack());
        Assert.IsType<DummyLibraryPage>(nav.Current);
        Assert.True(nav.GoBack());
        Assert.IsType<DummySpherePage>(nav.Current);
    }

    [WpfFact]
    public async Task Consecutive_Duplicate_Routes_Do_Not_Push_Duplicate_History()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();
        var calls = 0;
        DummyLibraryPage Library() { calls++; return new DummyLibraryPage(); }
        nav.Navigate<DummyLibraryPage>(Library);
        nav.Navigate<DummyLibraryPage>(Library);
        nav.Navigate<DummyLibraryPage>(Library);
        nav.Navigate<DummySettingsPage>();
        nav.Navigate<DummySettingsPage>();
        await Task.Delay(350);
        Assert.IsType<DummySettingsPage>(nav.Current);
        Assert.Equal(1, calls);
        Assert.Equal(2, nav.BackStackDepth);
    }

    [WpfFact]
    public async Task Busy_Same_Page_For_Different_Games_Is_A_Different_Route()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();
        var first = new DummyGameHubPage();
        var last = new DummyGameHubPage();
        nav.Navigate(new AppId(440), () => first);
        nav.Navigate(new AppId(4000), () => last);
        await Task.Delay(350);
        Assert.Same(last, nav.Current);
        Assert.Equal(1, nav.GlobalStackDepth);
        Assert.Equal(1, nav.GameStackDepth);
        Assert.True(nav.GoBack());
        Assert.Same(first, nav.Current);
    }

    [WpfFact]
    public async Task Returning_To_An_Earlier_Route_Is_A_New_Commit()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();
        nav.Navigate<DummyLibraryPage>();
        nav.Navigate<DummySettingsPage>();
        nav.Navigate<DummyLibraryPage>();
        await Task.Delay(350);
        Assert.IsType<DummyLibraryPage>(nav.Current);
        Assert.Equal(3, nav.BackStackDepth);
        Assert.True(nav.GoBack());
        Assert.IsType<DummySettingsPage>(nav.Current);
    }

    [WpfFact]
    public void GoBack_Semantics_Empty_Stack_Returns_False()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        Assert.False(nav.GoBack()); // 未 Attach+空栈

        nav.Attach(host);
        nav.Initialize<ModDetailPage>();
        Assert.False(nav.GoBack()); // 栈空
    }

    [WpfFact]
    public void PageBase_State_Machine_Defaults()
    {
        var page = new ModDetailPage();
        Assert.Equal(PageState.Empty, page.State);
        // 状态机迁移：RunExit→Exiting;RunEnter→Content
        page.RunExit();
        Assert.Equal(PageState.Exiting, page.State);
        page.RunEnter();
        Assert.Equal(PageState.Content, page.State);
    }

    [WpfFact]
    public void Navigate_Before_Attach_Throws()
    {
        var nav = new PageNavigationService();
        Assert.Throws<InvalidOperationException>(() => nav.Navigate<DownloadsPage>());
    }

    [WpfFact]
    public void Page_Types_Are_PageBase()
    {
        Assert.IsAssignableFrom<PageBase>(new ModDetailPage());
        Assert.IsAssignableFrom<PageBase>(new DownloadsPage());
    }

    // Global/game histories are synchronous; rendering never owns route commits.

    /// <summary>
    /// 断言组 1（双栈弹序）：契约 C 服务级缩影——
    /// 球体（全局 L0) → GameHub（游戏区入口） → 工坊分区（游戏区内）;
    /// GoBack 弹序=分区→GameHub（游戏栈优先），GameHub→全局页（游戏栈空弹全局栈），
    /// →root,双栈空返回 false。
    /// </summary>
    [WpfFact]
    public void GoBack_Pops_Game_Stack_Before_Global_Stack()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();                          // L0 球体（全局区）
        nav.SwapDirect(new DummyLibraryPage());                     // 全局区漫步：push sphere → global
        nav.SwapDirect(new DummyGameHubPage(), new AppId(440));     // 游戏区入口：push library → global, 区域→Game
        nav.Navigate<DummyWorkshopPartitionPage>(new AppId(440), () => new DummyWorkshopPartitionPage()); // 游戏区内深入：push hub → game

        Assert.Equal(2, nav.GlobalStackDepth);   // [sphere, library]
        Assert.Equal(1, nav.GameStackDepth);     // [hub]
        Assert.Equal(3, nav.BackStackDepth);     // 合计=t62 死钮 CanExecute 契约口径

        Assert.True(nav.GoBack());               // ① 游戏栈优先 → GameHub
        Assert.IsType<DummyGameHubPage>(nav.Current);
        Assert.True(nav.GoBack());               // ② 游戏栈空 → 弹全局栈 → library
        Assert.IsType<DummyLibraryPage>(nav.Current);
        Assert.True(nav.GoBack());               // ③ → sphere
        Assert.IsType<DummySpherePage>(nav.Current);
        Assert.False(nav.GoBack());              // 双栈空 → false
    }

    /// <summary>
    /// 断言组 2(SwitchGame 清游戏栈）：游戏区整体作废——清空 _gameStack,
    /// 全局栈逐字保留；作废后 GoBack 弹全局栈（不回到已作废的游戏区页）。
    /// </summary>
    [WpfFact]
    public void SwitchGame_Clears_Game_Stack_Keeps_Global()
    {
        foreach (var (fromGame, toGame) in new (AppId, AppId)[]
        {
            (new AppId(440), new AppId(730)),
            (new AppId(730), new AppId(4000)),
            (new AppId(4000), new AppId(440)),
        })
        {
            var nav = CreateNav();
            nav.Initialize<DummySpherePage>();
            nav.SwapDirect(new DummyLibraryPage());                  // global=[sphere]
            nav.SwapDirect(new DummyGameHubPage(), fromGame);        // global=[sphere,library], 区域→Game
            nav.Navigate<DummyWorkshopPartitionPage>(fromGame, () => new DummyWorkshopPartitionPage()); // game=[hub]

            Assert.Equal(1, nav.GameStackDepth);
            Assert.Equal(2, nav.GlobalStackDepth);

            nav.SwitchGame(toGame);                                  // 游戏区整体作废

            Assert.Equal(0, nav.GameStackDepth);                     // 游戏栈清空
            Assert.Equal(2, nav.GlobalStackDepth);                   // 全局栈保留
            Assert.Equal(2, nav.BackStackDepth);                     // 死钮口径同步
            Assert.True(nav.GoBack());                               // 弹全局栈 → library
            Assert.IsType<DummyLibraryPage>(nav.Current);
        }
    }

    /// <summary>
    /// 断言组 3（全局栈跨游戏切换保留）：进游戏→深入→切换游戏（作废游戏区）→
    /// 返回到全局页→再进下一游戏；循环三游戏，全局栈内容与深度跨切换逐级保留，
    /// 最终返回链健全（library→sphere→false)。
    /// </summary>
    [WpfFact]
    public void Global_Stack_Survives_Game_Switches()
    {
        var games = new[] { new AppId(440), new AppId(730), new AppId(4000) };
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();                     // L0 球体（全局）
        nav.SwapDirect(new DummyLibraryPage());               // global=[sphere]
        Assert.Equal(1, nav.GlobalStackDepth);

        foreach (var game in games)
        {
            // 进游戏（当前=全局页 → 推 global 栈；区域→Game)
            nav.SwapDirect(new DummyGameHubPage(), game);
            // 游戏区内深入（hub → game 栈）。
            nav.SwapDirect(new DummyWorkshopPartitionPage(), game);
            Assert.Equal(1, nav.GameStackDepth);

            // 切换游戏=游戏区作废（即便从游戏页发起：清游戏栈，不伤全局栈）
            var next = games[(Array.IndexOf(games, game) + 1) % games.Length];
            nav.SwitchGame(next);

            Assert.Equal(0, nav.GameStackDepth);               // 游戏栈清空
            Assert.Equal(2, nav.GlobalStackDepth);             // 全局栈 [sphere,library] 跨切换保留

            // 游戏栈空 → GoBack 弹全局栈回到 library（区域随之回全局区）
            Assert.True(nav.GoBack());
            Assert.IsType<DummyLibraryPage>(nav.Current);
            Assert.Equal(1, nav.GlobalStackDepth);
        }

        // 最终返回链健全：library → sphere → 双栈空
        Assert.True(nav.GoBack());
        Assert.IsType<DummySpherePage>(nav.Current);
        Assert.False(nav.GoBack());
    }

    /// <summary>
    /// 回归红线钉（g_ia_plan §6.1):无 GameId 的 Navigate=全局区导航，
    /// 推栈只落全局栈、游戏栈恒空=现有 9 页导航调用点零改动。
    /// </summary>
    [WpfFact]
    public void Navigate_Without_GameId_Pushes_Global_Stack_Only()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();
        nav.SwapDirect(new DummyLibraryPage());        // global=[sphere]
        nav.Navigate<DummySettingsPage>();             // 无 GameId → 推全局栈

        Assert.Equal(2, nav.GlobalStackDepth);
        Assert.Equal(0, nav.GameStackDepth);
        Assert.Equal(2, nav.BackStackDepth);
        Assert.True(nav.GoBack());                     // 弹全局栈 → library
        Assert.IsType<DummyLibraryPage>(nav.Current);
    }

    /// <summary>
    /// G-IA M-IA4（g_ia_plan §2.1/§2.4）：三个 GameId 重载的 null 守卫
    /// （GameId 仅作参数+强类型 AppId 基座=非法/缺失 GameId 不入导航语义）。
    /// §2.4 防线：本服务对 GameId 只参数化传递、从不持有（注释见服务头）。
    /// </summary>
    [WpfFact]
    public void GameId_Overloads_Reject_Null_AppId()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();
        // Initialize 不推栈（M-IA1 既定契约=BackStackDepth 0）⇒ 相对量断言
        var depthBefore = nav.GlobalStackDepth;

        Assert.Throws<ArgumentNullException>(() => nav.Navigate<DummyLibraryPage>((AppId)null!));
        Assert.Throws<ArgumentNullException>(() => nav.SwitchGame(null!));
        Assert.Throws<ArgumentNullException>(() => nav.SwapDirect(new DummyLibraryPage(), null!));

        // 守卫触发后状态不变（全局栈深度不变、仍可正常导航）
        Assert.Equal(depthBefore, nav.GlobalStackDepth);
        nav.SwapDirect(new DummyGameHubPage(), new AppId(440));
        Assert.Equal(depthBefore + 1, nav.GlobalStackDepth);
    }

    [WpfFact]
    public void Returning_From_Library_Removes_Held_Exit_Clocks_From_Cached_GameHub_Root()
    {
        var nav = CreateNav();
        var hub = new DummyGameHubPage();
        nav.Initialize(() => hub);
        PrepareVisualRoot(hub);
        var root = Assert.IsAssignableFrom<FrameworkElement>(System.Windows.Media.VisualTreeHelper.GetChild(hub, 0));
        hub.RunEnter();
        Assert.Equal(1d, (double)root.GetAnimationBaseValue(UIElement.OpacityProperty));
        hub.StopAnimations();
        hub.RunExit();
        Assert.False(root.HasAnimatedProperties);
        nav.SwapDirect(new DummyLibraryPage());
        Assert.True(nav.GoBack());
        Assert.Same(hub, nav.Current);
        Assert.Equal(PageState.Content, hub.State);
        Assert.Equal(1d, hub.Opacity);
        Assert.Equal(1d, root.Opacity);
        Assert.False(root.HasAnimatedProperties);
        Assert.Same(System.Windows.Media.Transform.Identity, root.RenderTransform);
    }

    [WpfFact]
    public void Interrupted_Enter_And_Repeated_Exit_Return_Leave_Visible_Base_Values()
    {
        var page = new DummyGameHubPage();
        PrepareVisualRoot(page);
        var root = Assert.IsAssignableFrom<FrameworkElement>(System.Windows.Media.VisualTreeHelper.GetChild(page, 0));
        var localTransform = new System.Windows.Media.RotateTransform(7);
        root.RenderTransform = localTransform;
        for (var i = 0; i < 3; i++)
        {
            page.RunEnter();
            Assert.Equal(1d, (double)root.GetAnimationBaseValue(UIElement.OpacityProperty));
            page.StopAnimations();
            Assert.Equal(1d, root.Opacity);
            Assert.False(root.HasAnimatedProperties);
            Assert.Same(localTransform, root.RenderTransform);
            page.RunExit();
            page.StopAnimations();
            Assert.Equal(1d, root.Opacity);
            Assert.False(root.HasAnimatedProperties);
            Assert.Same(localTransform, root.RenderTransform);
        }
    }

    private static void PrepareVisualRoot(PageBase page)
    {
        page.ApplyTemplate();
        page.Measure(new Size(900, 600));
        page.Arrange(new Rect(0, 0, 900, 600));
        page.UpdateLayout();
    }

    [WpfFact]
    public async Task Navigation_Keeps_Rendered_Content_Visible_Across_The_Swap()
    {
        var reduced = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = false;
        var host = new TransitionPresenter();
        var window = new Window { Content = host, Width = 400, Height = 240, ShowInTaskbar = false };
        var nav = new PageNavigationService(); nav.Attach(host);
        var first = new VisibilityPage(); var next = new DestinationVisibilityPage();
        var samples = new List<double>();
        var sawClock = false; var sawDisplacement = false;
        EventHandler sample = (_, _) =>
        {
            var layers = host.VisualLayers.ToArray();
            // Alpha composition of both layers, rather than just the incoming page.
            samples.Add(1 - layers.Aggregate(1d, (alpha, layer) => alpha * (1 - layer.Opacity)));
            if (!ReferenceEquals(host.Content, next) || host.CurrentVisualLayer is not { } current) return;
            sawClock |= current.HasAnimatedProperties;
            var group = (System.Windows.Media.TransformGroup)current.RenderTransform;
            var shift = (System.Windows.Media.TranslateTransform)group.Children[1];
            sawDisplacement |= Math.Abs(shift.X) > .05;
            Assert.InRange(host.VisualLayerCount, 1, 2);
        };
        try
        {
            nav.Initialize(() => first); window.Show(); window.UpdateLayout();
            await Task.Delay(360); // Observe an established source, not initial scene establishment.
            System.Windows.Media.CompositionTarget.Rendering += sample;
            nav.Navigate(() => next);
            Assert.Same(next, nav.Current); Assert.Same(next, host.Content);
            await Task.Delay(400);
            Assert.True(samples.Count >= 2, "Real rendering frames are required.");
            Assert.True(sawClock); Assert.True(sawDisplacement);
            Assert.All(samples, opacity => Assert.True(opacity >= .45, $"Blank blend frame: {opacity}"));
            Assert.Equal(1, host.VisualLayerCount);
            Assert.Equal(1, host.CurrentVisualLayer!.Opacity);
            Assert.False(host.CurrentVisualLayer.HasAnimatedProperties);
            Assert.Equal(PageState.Content, next.State);
            Assert.Same(System.Windows.Media.Transform.Identity, next.RenderTransform);
        }
        finally
        {
            System.Windows.Media.CompositionTarget.Rendering -= sample;
            window.Close(); MotionPreferences.UserReducedMotion = reduced;
        }
    }

    [WpfFact]
    public void Reduced_Motion_Navigation_Swaps_Immediately_Without_Opacity_Clocks()
    {
        var reduced = Swdm2.App.Ui.Controls.MotionPreferences.UserReducedMotion;
        Swdm2.App.Ui.Controls.MotionPreferences.UserReducedMotion = true;
        try
        {
            var host = new ContentControl();
            var nav = new PageNavigationService();
            nav.Attach(host);
            var first = new VisibilityPage();
            var next = new DestinationVisibilityPage();
            nav.Initialize(() => first);
            PrepareVisualRoot(first);
            nav.Navigate(() => next);
            PrepareVisualRoot(next);
            Assert.Same(next, host.Content);
            Assert.Equal(PageState.Content, next.State);
            Assert.Equal(1d, next.Opacity);
            Assert.False(next.HasAnimatedProperties);
            var root = Assert.IsAssignableFrom<FrameworkElement>(System.Windows.Media.VisualTreeHelper.GetChild(next, 0));
            Assert.Equal(1d, root.Opacity);
            Assert.False(root.HasAnimatedProperties);
            Assert.True(nav.GoBack());
            Assert.Same(first, host.Content);
            Assert.Equal(PageState.Content, first.State);
            Assert.Equal(1d, first.Opacity);
        }
        finally { Swdm2.App.Ui.Controls.MotionPreferences.UserReducedMotion = reduced; }
    }

    [WpfFact]
    public async Task Immediate_Navigation_Preempts_Visuals_And_Preserves_Committed_Region_History()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        nav.Attach(host);
        var home = new DummySpherePage();
        var hub = new DummyGameHubPage();
        nav.Initialize(() => home);
        nav.SwapDirect(hub, new AppId(4000));
        var staleCalls = 0;
        nav.Navigate(() => { staleCalls++; return new DummyLibraryPage(); });
        nav.Navigate(() => { staleCalls++; return new DummySettingsPage(); });
        var downloads = new VisibilityPage();
        nav.NavigateImmediate(() => downloads);
        Assert.Same(downloads, host.Content); // No outgoing timer may delay task feedback.
        Assert.Same(downloads, nav.Current);
        Assert.Equal(PageState.Content, downloads.State);
        Assert.Equal(3, nav.GlobalStackDepth);
        Assert.Equal(1, nav.GameStackDepth); // The actual game source is recorded exactly once.
        await Task.Delay(250);
        Assert.Same(downloads, host.Content);
        Assert.Equal(2, staleCalls); // Accepted routes are real, never deferred factories.
        Assert.True(nav.GoBack());
        Assert.Same(hub, nav.Current);
        Assert.True(nav.GoBack());
        Assert.IsType<DummySettingsPage>(nav.Current);
        Assert.True(nav.GoBack());
        Assert.IsType<DummyLibraryPage>(nav.Current);
        Assert.True(nav.GoBack());
        Assert.Same(home, nav.Current);
        Assert.False(nav.GoBack());
    }

    [WpfFact]
    public async Task Immediate_Navigation_Without_History_Preserves_Previous_Real_Commits()
    {
        var nav = CreateNav();
        nav.Initialize<DummySpherePage>();
        nav.Navigate<DummyLibraryPage>();
        nav.Navigate<DummySettingsPage>();
        var next = new DummyGameHubPage();
        nav.NavigateImmediate(new AppId(4000), () => next, keepInStack: false);
        Assert.Same(next, nav.Current);
        Assert.Equal(2, nav.BackStackDepth);
        await Task.Delay(250);
        Assert.Same(next, nav.Current);
        Assert.True(nav.GoBack());
        Assert.IsType<DummyLibraryPage>(nav.Current);
        Assert.True(nav.GoBack());
        Assert.IsType<DummySpherePage>(nav.Current);
        Assert.False(nav.GoBack());
    }

    [WpfFact]
    public Task Immediate_Normal_Motion_Is_Fully_Visible_Without_Page_Enter_Clocks()
        => VerifyImmediateMotionAsync(false);

    [WpfFact]
    public Task Immediate_Reduced_Motion_Is_Mounted_Before_Return_Without_Page_Clocks()
        => VerifyImmediateMotionAsync(true);

    private static async Task VerifyImmediateMotionAsync(bool reduceMotion)
    {
        var previous = MotionPreferences.UserReducedMotion;
        MotionPreferences.UserReducedMotion = reduceMotion;
        var host = new TransitionPresenter();
        var window = new Window { Content = host, Width = 400, Height = 240, ShowInTaskbar = false };
        var nav = new PageNavigationService(); nav.Attach(host);
        var first = new VisibilityPage();
        try
        {
            nav.Initialize(() => first); window.Show(); window.UpdateLayout();
            nav.Navigate<DummyLibraryPage>(); // Interrupt a live blend with command feedback.
            var next = new DestinationVisibilityPage();
            nav.NavigateImmediate(() => next);
            window.UpdateLayout();
            Assert.Same(next, host.Content); Assert.Equal(PageState.Content, next.State);
            Assert.Equal(2, nav.BackStackDepth);
            Assert.Equal(1, host.VisualLayerCount); // No outgoing image can cover task feedback.
            var layer = host.CurrentVisualLayer!;
            Assert.Equal(1d, layer.Opacity); Assert.False(layer.HasAnimatedProperties);
            var group = (System.Windows.Media.TransformGroup)layer.RenderTransform;
            Assert.Equal(0d, ((System.Windows.Media.TranslateTransform)group.Children[1]).X);
            Assert.Equal(0d, ((System.Windows.Media.TranslateTransform)group.Children[1]).Y);
            Assert.Equal(1d, ((System.Windows.Media.ScaleTransform)group.Children[0]).ScaleX);
            Assert.Equal(1d, next.Opacity); Assert.False(next.HasAnimatedProperties);
            await Task.Delay(350);
            Assert.Same(layer, host.CurrentVisualLayer);
            Assert.Equal(1d, layer.Opacity); Assert.Equal(1, host.VisualLayerCount);
            Assert.True(nav.GoBack()); Assert.IsType<DummyLibraryPage>(nav.Current);
            Assert.True(nav.GoBack()); Assert.Same(first, host.Content);
        }
        finally { window.Close(); MotionPreferences.UserReducedMotion = previous; }
    }

    private class VisibilityPage : PageBase
    {
        public TextBlock Label { get; } = new() { Text = "Visible navigation content" };
        public VisibilityPage() => Content = new Border { Background = System.Windows.Media.Brushes.Navy, Child = Label };
    }

    private sealed class DestinationVisibilityPage : VisibilityPage { public DestinationVisibilityPage() { } }

    private static PageNavigationService CreateNav()
    {
        var host = new ContentControl();
        var nav = new PageNavigationService();
        nav.Attach(host);
        return nav;
    }

    // IA 结构对位的桩页（全局区：球体/库/设置；游戏区：GameHub/工坊分区）;
    // 与 GoBackDeadButtonTests.DummyPage 同范式（Content=new Grid()）。
    private sealed class DummySpherePage : PageBase
    {
        public DummySpherePage() => Content = new Grid();
    }

    private sealed class DummyLibraryPage : PageBase
    {
        public DummyLibraryPage() => Content = new Grid();
    }

    private sealed class DummySettingsPage : PageBase
    {
        public DummySettingsPage() => Content = new Grid();
    }

    private sealed class DummyGameHubPage : PageBase
    {
        public DummyGameHubPage() => Content = new Grid();
    }

    private sealed class DummyWorkshopPartitionPage : PageBase
    {
        public DummyWorkshopPartitionPage() => Content = new Grid();
    }
}





