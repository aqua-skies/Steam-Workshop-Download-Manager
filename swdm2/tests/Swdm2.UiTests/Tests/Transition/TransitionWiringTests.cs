using System.Windows;
using System.Windows.Controls;
using Swdm2.App.Navigation;
using Swdm2.App.Ui.Controls;
using Swdm2.App.Ui.Navigation;
using Swdm2.App.Ui.Pages;
using Xunit;

namespace Swdm2.UiTests.Tests.Transition;

/// <summary>
/// t65(D5.20d) DetailEnter 相接线+SwapDirect 逻辑层回归：
/// 用户 instruction #3「切页动态 UI」收口=贴图点击→前进四相→
/// IncomingPage=真实目标页→DetailEnter 相跟上（不再 null 跳过）。
/// 沙箱真点/截图不路由（同族）=逻辑层钉 + 桌面复跑条款。
/// </summary>
public sealed class TransitionWiringTests
{
    private sealed class DummyPage : PageBase
    {
        public DummyPage() { Content = new Grid(); }
    }

    private static PageNavigationService NewNav(out ContentControl host)
    {
        host = new ContentControl();
        // PageBase 读宿主 swdm-Motion* key（真实 MainWindow 的 PageHost 在 xaml 声明）
        host.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Swdm2.App;component/Ui/Themes/Common.xaml"),
        });
        var nav = new PageNavigationService();
        nav.Attach(host);
        nav.Initialize<DummyPage>();
        return nav;
    }

    /// <summary>SwapDirect=无动画挂树+入栈（详情进入编排路径）。</summary>
    [WpfFact]
    public void SwapDirect_Mounts_And_PushesStack()
    {
        var nav = NewNav(out var host);
        var page = new DummyPage();
        nav.SwapDirect(page);
        Assert.Same(page, host.Content);
        Assert.Equal(1, nav.BackStackDepth);
        Assert.True(page.Opacity == 1.0);
    }

    /// <summary>IncomingPage 注入=DetailEnter 相入时间线（接线=不再跳过）。</summary>
    [WpfFact]
    public void StartForward_With_IncomingPage_Includes_DetailEnter()
    {
        var textPanel = new Grid();
        var tabStrip = new Border();
        var mainArea = new Grid();
        var incoming = new DummyPage();

        var orchestrator = new PageTransitionOrchestrator();
        orchestrator.StartForward(new TransitionTargets
        {
            TextPanel = textPanel,
            TabStrip = tabStrip,
            MainArea = mainArea,
            IncomingPage = incoming,
        });

        Assert.Contains(orchestrator.Timeline,
            t => t.Phase == PageTransitionOrchestrator.Phase.DetailEnter);
        Assert.NotEqual(PageTransitionOrchestrator.TransitionState.Idle, orchestrator.State);
    }

    /// <summary>
    /// M-IA2 接线（g_ia_plan §3 / R15 三点序）：SphereProfile+SphereForwardOrder
    /// 时间线形状=mainYield 0-250→textFade 150-350（重叠 100）→tabDrawer 350-550
    /// →detailEnter 550-800。⚠️[参数待重标定] 断言锚=当前起点值，日间门
    /// （球体→主页过场读图复核+几何量化）重标定后同步更新。
    /// </summary>
    [WpfFact]
    public void Sphere_Profile_Wires_R15_Three_Step_Timeline()
    {
        var orchestrator = new PageTransitionOrchestrator();
        orchestrator.StartForward(new TransitionTargets
        {
            TextPanel = new Grid(),
            TabStrip = new Border(),
            MainArea = new Grid(),
            IncomingPage = new DummyPage(),
        }, TransitionTimingProfile.SphereProfile, PageTransitionOrchestrator.SphereForwardOrder);

        var timeline = orchestrator.Timeline;
        Assert.Equal(4, timeline.Count);
        Assert.Equal(PageTransitionOrchestrator.Phase.MainYield, timeline[0].Phase);
        Assert.Equal(0, timeline[0].StartMs);
        Assert.Equal(250, timeline[0].DurationMs);
        Assert.Equal(PageTransitionOrchestrator.Phase.TextFade, timeline[1].Phase);
        Assert.Equal(150, timeline[1].StartMs);
        Assert.Equal(200, timeline[1].DurationMs);
        Assert.Equal(PageTransitionOrchestrator.Phase.TabDrawer, timeline[2].Phase);
        Assert.Equal(350, timeline[2].StartMs);
        Assert.Equal(200, timeline[2].DurationMs);
        Assert.Equal(PageTransitionOrchestrator.Phase.DetailEnter, timeline[3].Phase);
        Assert.Equal(550, timeline[3].StartMs);
        Assert.Equal(250, timeline[3].DurationMs);
        Assert.Equal(800, timeline[3].EndMs);
        Assert.NotEqual(PageTransitionOrchestrator.TransitionState.Idle, orchestrator.State);
    }

    /// <summary>
    /// M-IA2 对齐门：SwapDirect 挂树时刻（SphereHomePage.ForwardPhaseBudgetMs）
    /// ==球体编排 detailEnter 起点=用户看见 GameHub 进入（编排/导航同口径）。
    /// </summary>
    [WpfFact]
    public void Sphere_Forward_Budget_Matches_DetailEnter_Start()
    {
        var orchestrator = new PageTransitionOrchestrator();
        orchestrator.StartForward(new TransitionTargets
        {
            TextPanel = new Grid(),
            TabStrip = new Border(),
            MainArea = new Grid(),
            IncomingPage = new DummyPage(),
        }, TransitionTimingProfile.SphereProfile, PageTransitionOrchestrator.SphereForwardOrder);

        var detailEnter = Assert.Single(orchestrator.Timeline,
            t => t.Phase == PageTransitionOrchestrator.Phase.DetailEnter);
        Assert.Equal(SphereHomePage.ForwardPhaseBudgetMs, detailEnter.StartMs);
    }

    /// <summary>M-IA2：order 参数缺省=ForwardOrder 零行为变更（TextFade 打头）。</summary>
    [WpfFact]
    public void Default_Order_Unchanged_When_Order_Omitted()
    {
        var orchestrator = new PageTransitionOrchestrator();
        orchestrator.StartForward(new TransitionTargets
        {
            TextPanel = new Grid(),
            TabStrip = new Border(),
            MainArea = new Grid(),
            IncomingPage = new DummyPage(),
        });

        Assert.Equal(PageTransitionOrchestrator.Phase.TextFade, orchestrator.Timeline[0].Phase);
        Assert.Equal(PageTransitionOrchestrator.Phase.DetailEnter, orchestrator.Timeline[3].Phase);
    }
}