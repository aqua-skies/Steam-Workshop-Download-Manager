using System.Windows;
using Swdm2.App.Boot;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;

namespace Swdm2.App.Ui.Pages;

/// <summary>
/// 游戏主页（GameHub，IA 重构 L1；M-IA3 主体=分区按钮组+ContentControl 宿主）。
/// <para>入口（M-IA2 接线）：</para>
/// <list type="number">
/// <item>球体贴图点击：SphereHomePage → Navigate&lt;GameHubPage&gt;(game.Id, factory)
///   （M-IA1 双栈重载=游戏区挂树）。</item>
/// <item>GameSelect 确认（回车/双击同入口）：确认链直链 GameHubPage
///   （M-IA3/L-IA2-2 收口：navigateToDetail 死参数已删）。</item>
/// <item>默认游戏卡「下载 mod」直通（R12 联动：入口指向游戏主页，工坊分区方向）。</item>
/// </list>
/// <para>分区（M-IA3 抉择 B）：RadioButton 互斥组（工坊/新闻/价格）+ContentControl
/// 宿主，0 步切换（不经 PageNavigationService/返回栈——主路径 2 步达工坊保持）。
/// 工坊=WorkshopBrowsePage 挂 shell.Browse VM（只读消费，不改 MainShellViewModel）；
/// 新闻/价格=占位分区页（真内容属 G-新闻/G-价格任务）。</para>
/// <para>§2.2 分区缓存失效守卫：工坊分区进入时 EnsureSectionGame(GameId)——持有
/// GameId ≠ 本页 GameId ⇒ VM 丢弃缓存重载（LoadFromSourceAsync 显式 GameId）；
/// CurrentGameContext 不可变快照只读订阅侧（广播归 sysfeat S1.3，未实现）。</para>
/// <para>参数化=GameId/GameName（工厂闭包注入，PageNavigationService 不持有当前
/// 游戏=§2.4）。GameId 缺失=诚实占位（不造假游戏名；分区钮禁用=无 GameId
/// 不构造分区页，Construction 守卫 §1.4 的 UI 侧补强）。</para>
/// </summary>
public partial class GameHubPage : PageBase
{
    /// <summary>游戏身份（core AppId ctor 守卫 C5-1：&gt;0）。null=未参数化（异常/测试落点）。
    /// G-IA M-IA4 §2.4 NoSecondCurrentGame：init-only=构造时参数化（工厂闭包
    /// <c>new GameHubPage { GameId = ... }</c>），页面运行期不可再改=GUI 层不持有
    /// 可变"当前游戏"状态（§2.4 授权单一持有人=DefaultGameService.Current）。</summary>
    public AppId? GameId { get; init; }

    /// <summary>游戏名（贴图/确认候选/默认游戏卡来源）。null=缺省。</summary>
    public string? GameName { get; set; }

    private WorkshopBrowsePage? _workshopSection;
    private NewsSectionPage? _newsSection;
    private PriceSectionPage? _priceSection;
    private bool _defaultSectionApplied;
    private SectionTab _activeTab;

    public GameHubPage()
    {
        InitializeComponent();
        // 分区 VM=消费 MainShellViewModel.Browse（shell 级共享；本页只读接入）。
        // GameId 经工厂闭包传递（Navigate<T>(AppId, factory)/SwapDirect 范式 §2.4）。
    }

    /// <summary>Loaded 守卫：参数化缺失=诚实占位（重挂载幂等，不造假数据）。</summary>
    private void GameHubPage_Loaded(object sender, RoutedEventArgs e)
    {
        TitleText.Text = string.IsNullOrWhiteSpace(GameName) ? "未选择游戏" : GameName;
        TitleText.ToolTip = TitleText.Text;
        // Resolve the UIA contract synchronously on every mount, including disconnected test trees.
        // SetValue replaces the deferred ElementName binding with the authoritative loaded title.
        System.Windows.Automation.AutomationProperties.SetName(CurrentGameLabel, TitleText.Text);
        GameIdText.Text = GameId is null ? "AppId：未提供" : $"AppId {GameId.Value}";

        // 未参数化=占位文本+分区钮禁用（Construction 守卫 UI 侧补强）
        PlaceholderText.Text = GameId is null
            ? "请从主页球体或游戏选择页进入。"
            : string.Empty;
        PlaceholderText.Visibility = GameId is null ? Visibility.Visible : Visibility.Collapsed;
        WorkshopTab.IsEnabled = NewsTab.IsEnabled = PriceTab.IsEnabled = GameId is not null;

        if (!_defaultSectionApplied && GameId is not null)
        {
            _defaultSectionApplied = true;
            WorkshopTab.IsChecked = true; // 默认工坊分区（R12 联动方向；触发 Checked→ShowSection）
        }
        else if (GameId is { } gameId && SectionHost.Content is WorkshopBrowsePage)
        {
            EnsureWorkshopSection(gameId); // Returning to a canceled section must restart its request.
        }
    }

    // ---- M-IA3 §2.2 分区切换（0 步：ContentControl 内容替换，不经导航栈） ----
    private void WorkshopTab_Checked(object sender, RoutedEventArgs e) => ShowSection(SectionTab.Workshop);
    private void NewsTab_Checked(object sender, RoutedEventArgs e) => ShowSection(SectionTab.News);
    private void PriceTab_Checked(object sender, RoutedEventArgs e) => ShowSection(SectionTab.Price);

    private void ShowSection(SectionTab tab)
    {
        if (SectionHost.Content is PageBase previous)
        {
            var unchanged = (tab == SectionTab.Workshop && previous is WorkshopBrowsePage)
                || (tab == SectionTab.News && previous is NewsSectionPage)
                || (tab == SectionTab.Price && previous is PriceSectionPage);
            if (unchanged)
                return;
            previous.SetNavigationActive(false);
            previous.RunExit();
        }
        // Construction 守卫运行期补强：未参数化不构造任何分区页（钮已禁用，双保险）
        if (GameId is not { } gameId)
        {
            SectionHost.Content = null;
            return;
        }
        var next = tab switch
        {
            SectionTab.Workshop => EnsureWorkshopSection(gameId),
            SectionTab.News => _newsSection ??= new NewsSectionPage(gameId),
            SectionTab.Price => _priceSection ??= new PriceSectionPage(gameId, null, GameName),
            _ => (PageBase?)null,
        };
        if (next is not null)
        {
            next.RunEnter();
            SectionHost.Present(next, Swdm2.App.Ui.Controls.PageTransitionKind.Section, (int)tab >= (int)_activeTab ? 1 : -1);
            next.SetNavigationActive(true);
            _activeTab = tab;
        }
    }

    public override void SetNavigationActive(bool active)
    {
        (SectionHost.Content as PageBase)?.SetNavigationActive(active);
        if (!active) SectionHost.Settle();
        base.SetNavigationActive(active);
    }

    public override void CancelInFlight()
    {
        (SectionHost.Content as PageBase)?.CancelInFlight();
        base.CancelInFlight();
    }

    /// <summary>
    /// 工坊分区（懒构造；DataContext=shell.Browse 只读消费）。
    /// §2.2 缓存失效守卫：EnsureSectionGame(gameId) 返回 true=旧游戏缓存已丢弃，
    /// 用唯一生产装配点（MainShellViewModel.CreateCommunityBrowseSource，S0.2/A2
    /// 契约）显式 GameId 重载；false=同游戏缓存有效（不重复请求）。
    /// </summary>
    private WorkshopBrowsePage EnsureWorkshopSection(AppId gameId)
    {
        if (_workshopSection is null)
        {
            _workshopSection = new WorkshopBrowsePage();
            if (Window.GetWindow(this)?.DataContext is MainShellViewModel shell)
                _workshopSection.DataContext = shell.Browse; // shell 级 VM（顶栏切换钮同源）
        }
        if (_workshopSection.DataContext is WorkshopBrowsePageViewModel vm
            && vm.EnsureSectionGame(gameId, GameName))
        {
            var source = MainShellViewModel.CreateCommunityBrowseSource(
                AppHost.HttpFactory, AppHost.SharedThrottler, AppHost.SharedCircuitBreaker, AppHost.Connectivity);
            _ = vm.LoadFromSourceAsync(new Swdm2.App.Connectivity.ConnectivityAwareWorkshopBrowseSource(
                source, AppHost.Connectivity), gameId); // Wait for startup connectivity; failures remain explicit.
        }
        return _workshopSection;
    }

    private void SwitchGame_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this)?.DataContext is MainShellViewModel shell)
            shell.Browse.SwitchGameCommand.Execute(null);
    }

    private enum SectionTab { Workshop, News, Price }
}

