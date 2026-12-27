using Swdm2.App.Ui.Pages;
using System.IO;
using System.Threading.Tasks;

using Swdm2.App.Games;
using Swdm2.Steam.Web;
using System.Windows.Input;
using Swdm2.App.Boot;
using Swdm2.App.Library;
using Swdm2.App.Logging;
using Swdm2.App.Community;
using Swdm2.App.Connectivity;
using Swdm2.App.ViewModels;
using Swdm2.App.Views;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Community;
// t59: 别名规避（Steam.Workshop.WorkshopBrowsePage=缓存载体 ≠ UI 页 WorkshopBrowsePage)
using Swdm2.Steam.Workshop;
using IWorkshopUpdateSource = Swdm2.Steam.Workshop.IWorkshopUpdateSource;
using WorkshopUpdateChecker = Swdm2.Steam.Workshop.WorkshopUpdateChecker;

namespace Swdm2.App.ViewModels;

/// <summary>
/// 主壳 VM（D3.5b 最小骨架；D5.3 导航改 PageNavigationService 返回栈）：
/// - 顶栏五钮命令（M-IA5 §1.3：Back/主页/下载/库/设置；Browse/GameSelect/ModDetail
///   常驻钮+命令已按方案 A 移除，页内入口直链 AppHost.Navigation）；
/// - 详情页下载命令的导航回调=入队后跳下载页（#10 旅程：任务行出现）；
/// - 皮肤级壳（侧栏 t2 §2.6/主题状态栏连通文本 D5.9）留后续。
/// 页面容器替换由 PageNavigationService 驱动（110→30ms 切页时序+返回栈）。
/// </summary>
public sealed class MainShellViewModel : ViewModelBase, IDisposable
{
    private readonly DownloadsPageViewModel _downloads;
    private readonly ModDetailPageViewModel _modDetail;
    private readonly GameSelectPageViewModel _gameSelect;
    // [arch-20 t44] D5.5 浏览页 VM
    private readonly WorkshopBrowsePageViewModel _browse;
    // D5.12 库页 VM
    private readonly LibraryPageViewModel _library;
    // D5.15 球体主页 VM（用户 2026-10-03 亲定：进入即球体主页=替换原主页）
    private readonly SphereHomePageViewModel _sphereHome;
    // D5.18 设置页 VM
    private readonly SettingsPageViewModel _settings;
    private readonly Func<PublishedFileId, CancellationToken, Task<Swdm2.Core.Results.Result<WorkshopItem, SteamError>>> _loadNewsMod;
    private readonly Func<WorkshopItem, Task> _enqueueNewsMod;
    private readonly Swdm2.App.News.NewsFavoritesService _newsFavorites;

    /// <summary>详情页 VM（MainWindow 初始化默认页时取 DataContext）。</summary>
    public ModDetailPageViewModel ModDetail => _modDetail;

    /// <summary>下载页 VM（导航工厂取 DataContext）。</summary>
    public DownloadsPageViewModel Downloads => _downloads;

    /// <summary>游戏选择页 VM（D5.4:联想搜索+中英别名+即时反馈）。</summary>
    public GameSelectPageViewModel GameSelect => _gameSelect;

    /// <summary>[arch-20 t44] D5.5 工坊浏览页 VM。</summary>
    public WorkshopBrowsePageViewModel Browse => _browse;

    /// <summary>D5.12 库页 VM（P0 旅程 5 载体）。</summary>
    public LibraryPageViewModel Library => _library;

    /// <summary>D5.15 球体主页 VM（默认主页）。</summary>
    public SphereHomePageViewModel SphereHome => _sphereHome;

    /// <summary>D5.18 设置页 VM。</summary>
    public SettingsPageViewModel Settings => _settings;

    /// <summary>D5.9 状态栏连接 VM（MainWindow 状态栏绑定源）。</summary>
    public ConnectivityBarViewModel Connectivity { get; }

    // M-IA5 §1.3：NavigateModDetailCommand/NavigateBrowseCommand/NavigateGameSelectCommand
    // 随顶栏三常驻钮删除（无 UI 纽带=死命令，按键有效性纪律）；页内入口直链 AppHost
    // .Navigation（球体贴图/GameHub 分区/默认卡/设置页），无悬空引用（grep 证据见
    // out_ia5_t2_grep.txt）。
    public ICommand NavigateDownloadsCommand { get; }
    /// <summary>D5.19/t62:返回上一页（用户"没有返回入口"整改）。</summary>
    public ICommand GoBackCommand { get; }
    public ICommand NavigateLibraryCommand { get; } // D5.12
    public ICommand NavigateSphereHomeCommand { get; } // D5.15
    public ICommand NavigateSettingsCommand { get; } // D5.18

    public MainShellViewModel(
        IPathService paths,
        IDownloadQueue queue,
        IDownloadProvider provider,
        DownloadScheduler scheduler,
        IDownloadEventBus bus,
        IConnectivityController? connectivity = null,
        ISteamWebApiClient? api = null,
        ICommunitySource? community = null,
        ICommentSource? comments = null,
        IWorkshopUpdateSource? updateSource = null, Swdm2.App.News.NewsFavoritesService? newsFavorites = null,
        Swdm2.Core.Options.SteamOptions? steamOptions = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(bus);
        if (connectivity is null) throw new ArgumentNullException(nameof(connectivity));

        // D5.4 机械修复保留双向注入（IConnectivityState 订阅+IConnectivityController 命令；
        // 运行时实例=ConnectivityStateService 同时实现两者——归属 arch-20 t48)
        Connectivity = new ConnectivityBarViewModel((Swdm2.Steam.Connectivity.IConnectivityState)connectivity, connectivity);
        _downloads = new DownloadsPageViewModel(bus, openCompletion: row =>
        {
            Swdm2.App.Logging.SwdmLogging.Information("CompletionDetails phase=requested");
            var dialog = new DownloadCompleteDialog
            {
                TaskTitle = row.FileName,
                ProductPath = row.DestinationDirectory,
                Owner = System.Windows.Application.Current?.MainWindow,
            };
            dialog.Loaded += (_, _) => Swdm2.App.Logging.SwdmLogging.Information("CompletionDetails phase=loaded");
            try { dialog.ShowDialog(); }
            finally { Swdm2.App.Logging.SwdmLogging.Information("CompletionDetails phase=finished"); }
        });
        // D5.6: 真详情加载链（API→社区回退→评论；null=未装配=VM 错误态不造假）
        _modDetail = new ModDetailPageViewModel(
            paths, queue, _downloads, provider, scheduler, NavigateToDownloads,
            api, community, comments);
        // D5.4: 游戏选择页（在线源可选——网络熔断时本地别名兜底）。
        // M-IA3/L-IA2-2 compat 收口：navigateToDetail 死参数已删（M-IA2 改向后
        // 确认链终点唯一=GameHubPage，g_ia_plan §3）；缺省=AppHost 直链
        // GameHubPage（注入式 navigateToGameHub 落点=测试记录器；生产走缺省
        // =顶栏命令同范式）。旧 NavigateToModDetail 兼容锚点同步移除。
        // [arch-20 t44] D5.5 浏览页（合成千项；网络源 D5.x 同契约注入）
        // D5.20b(t63):条目级动作接线——详情跳转传真实物品 id+下载入队（队列契约不变）
        // D9.1(t67):顶栏当前游戏（DefaultGameService 即时响应）+切换钮→GameSelect+样本标注
        // t68(D9.2):**真实工坊条目**=CommunityWorkshopBrowseSource 社区 HTML 源
        // （SampleData 接线删除=用户"全是假数据"整改；初始空+加载失败 ErrorMessage 显式原因）
        var defaultGame = new DefaultGameService();
        defaultGame.Load(paths);
        var storeSearchClient = new StoreSearchClient(AppHost.HttpFactory,
            gate: AppHost.SharedConnectivityGate, throttler: AppHost.SharedThrottler,
            breaker: AppHost.SharedCircuitBreaker);
        _gameSelect = new GameSelectPageViewModel(navigateToGameHub:
            game => ConfirmSelectedGame(paths, defaultGame, game), storeSearch: storeSearchClient);
        _browse = new WorkshopBrowsePageViewModel(
            Array.Empty<WorkshopBrowseItem>(), // t68:空起步（真源到达前不显假数据）
            openDetail: item => NavigateToModDetail(
                new PublishedFileId((ulong)item.Id)),
            downloadTaskFactory: item =>
            {
                var app = item.AppId ?? throw new InvalidOperationException("所选工坊物品缺少所属游戏 AppId，无法下载。");
                var workshopItem = new WorkshopItem(
                    new PublishedFileId((ulong)item.Id), app, item.Title);
                return new DownloadTask(DownloadTaskId.New(), workshopItem, app,
                    Path.Combine(paths.WorkshopContent(app), workshopItem.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                {
                    Provider = DownloadProvider.SteamCmd,
                    TotalBytes = workshopItem.FileSize,
                };
            },
            queue: queue,
            downloads: _downloads,
            provider: provider,
            scheduler: scheduler,
            navigateToDownloads: NavigateToDownloads,
            defaultGame: defaultGame,
            switchGame: () => AppHost.Navigation.Navigate<GameSelectPage>(
                () => new GameSelectPage { DataContext = _gameSelect }),
            isSampleData: false); // t68:真源=社区 HTML(L4D2 默认 appid 550)
        // t68(D9.2):Browse 真源加载（fire-and-forget;失败=VM ErrorMessage 显式原因不静默）
        _ = LoadBrowseRealAsync(_browse, defaultGame);
        // D5.12: 库页（P0 旅程 5 载体；LocalLibraryScanner 轻扫，D6.1 替换真实库管理）
        // D6.2(t59): 注入真实更新检查源+下载队列（角标/Hint 不阻塞；入队询问才下载）
        var enqueueCoordinator = new DownloadEnqueueCoordinator(_downloads, queue, provider, scheduler, bus);
        _newsFavorites = newsFavorites ?? new Swdm2.App.News.NewsFavoritesService();
        _loadNewsMod = async (id, ct) =>
        {
            var result = api is null
                ? Swdm2.Core.Results.Result<WorkshopItem, SteamError>.Fail(SteamError.InvalidConfiguration)
                : await api.GetPublishedFileDetailsAsync(id, ct);
            ct.ThrowIfCancellationRequested();
            // Community provides its own verified page identity/type when the anonymous API omits type.
            if (result.IsOk && result.Value?.IsCollection is not null || community is null) return result;
            return await community.EnrichDetailAsync(id, ct);
        };
        _enqueueNewsMod = item => enqueueCoordinator.EnqueueAsync(new DownloadTask(DownloadTaskId.New(), item, item.AppId,
            Path.Combine(paths.WorkshopContent(item.AppId), item.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)))
        { Provider = DownloadProvider.SteamCmd, TotalBytes = item.FileSize });
        _library = new LibraryPageViewModel(new LocalLibraryScanner(paths), paths, updateSource, queue, newsFavorites,
            enqueueDownload: enqueueCoordinator.EnqueueAsync, onUpdatesEnqueued: NavigateToDownloads,
            confirmUpdates: Swdm2.App.Views.ConfirmUpdateDialog.ConfirmAsync);

        // D5.3: 导航委托 PageNavigationService（返回栈+时序）
        // D5.19/t62: 返回上一页（PageNavigationService.GoBack;用户"没有返回入口"整改）
        GoBackCommand = new RelayCommand(
            () => AppHost.Navigation.GoBack(),
            () => AppHost.Navigation.BackStackDepth > 0);
        NavigateDownloadsCommand = new RelayCommand(
            () => AppHost.Navigation.Navigate<DownloadsPage>(
                () => new DownloadsPage { DataContext = _downloads }));
        // D5.12: 库页导航（契约 id MainShell_Nav_LibraryButton;P0 旅程 5「下载→库」)
        NavigateLibraryCommand = new RelayCommand(
            () => AppHost.Navigation.Navigate<LibraryPage>(
                () => new LibraryPage { DataContext = _library }));

        // D5.15: 球体主页（贴图点击→跳该游戏 mod 选择页；开始/下载钮直通）
        // D5.20c:默认游戏服务=设置页绑定后主页即时响应（单例共享=顶栏 L113 提前创建）
        _sphereHome = new SphereHomePageViewModel(
            navigateToGameSelect: _ => AppHost.Navigation.Navigate<GameSelectPage>(
                () => new GameSelectPage { DataContext = _gameSelect }),
            // D9.1(t67) 死钮修复：开始游戏=steam://run/{appid} 协议拉起
            // （Steam 客户端协议；未装/失败记脱敏诊断且不阻塞 UI。未绑定时 VM 侧禁用）
            startGame: () =>
            {
                var g = defaultGame.Current;
                if (g is null) return;
                StartGame(g.AppId);
            },
            downloadMod: () => AppHost.Navigation.Navigate<GameSelectPage>(
                () => new GameSelectPage { DataContext = _gameSelect }),
            defaultGame: defaultGame);
        NavigateSphereHomeCommand = new RelayCommand(
            () => AppHost.Navigation.Navigate<Ui.Pages.SphereHomePage>(
                () => new Ui.Pages.SphereHomePage { DataContext = _sphereHome }));

        // D5.18: 设置页（契约 id MainShell_Nav_SettingsButton;主页空态「前往设置」入口）
        // D5.20c:默认游戏搜索=复用 t43 GameAliasTable+storesearch 在线合并
        // S0.2(装配断链族修复）：StoreSearchClient 第四客户端=经 AppHost.Shared*
        // 注入可达门+共享节流器/熔断器（消除 ctor 全 null 的可达门恒通/无节流/无熔断静默失效）
        _settings = new SettingsPageViewModel(paths, AppHost.Connectivity,
            new Ui.Themes.ThemeService(),
            steamOptions: steamOptions,
            storeSearch: storeSearchClient,
            defaultGame: defaultGame,
            configStore: AppHost.ConfigStore); // S0.1:设置页落盘走 App 级单写者实例
        NavigateSettingsCommand = new RelayCommand(
            () => AppHost.Navigation.Navigate<Ui.Pages.Settings.SettingsPage>(
                () => new Ui.Pages.Settings.SettingsPage { DataContext = _settings }));
    }

    public NewsSectionPageViewModel CreateNewsSectionViewModel(AppId gameId, Swdm2.Steam.News.INewsSource source)
        => new(gameId, source, favorites: _newsFavorites, checkModUpdates: AppHost.CheckNewsModUpdatesAsync,
            loadRelatedMod: _loadNewsMod, enqueueRelatedMod: _enqueueNewsMod, onRelatedModEnqueued: NavigateToDownloads);

    private void ConfirmSelectedGame(IPathService paths, DefaultGameService defaultGame, GameInfo game)
    {
        var result = defaultGame.Bind(paths, new BoundGame(game.Id.Value, game.Name, null));
        if (!result.IsOk)
            _gameSelect.ReportBindingFailure($"已临时选择：{game.Name}；默认游戏保存失败（{result.Error}），请重试。即将进入该游戏。");
        AppHost.Navigation.SwitchGame(game.Id);
        AppHost.Navigation.Navigate<GameHubPage>(game.Id,
            () => new GameHubPage { GameId = game.Id, GameName = game.Name });
    }

    /// <summary>
    /// t68(D9.2):Browse=真实工坊条目加载。appid=绑定默认游戏（未绑定=L4D2 550,
    /// 1.x 实测公开可匿名下载的热门工坊）。失败=VM ErrorMessage 中文原因（网络
    /// 受限不装 SampleData;用户原话"拉取到的全是假数据"整改）。
    /// S0.2/A2:source=CreateCommunityBrowseSource 唯一生产装配点（节流/熔断注入）;
    /// app=ResolveBrowseAppId 哨兵（SN-W1①:Current=null/AppId=0 两形态兜底）。
    /// </summary>
    internal static async Task LoadBrowseRealAsync(
        WorkshopBrowsePageViewModel vm, DefaultGameService defaultGame,
        Func<IWorkshopBrowseSource>? sourceFactory = null)
    {
        try
        {
            var app = ResolveBrowseAppId(defaultGame);
            var source = sourceFactory?.Invoke() ?? new Swdm2.App.Connectivity.ConnectivityAwareWorkshopBrowseSource(
                CreateCommunityBrowseSource(AppHost.HttpFactory,
                    AppHost.SharedThrottler, AppHost.SharedCircuitBreaker, AppHost.Connectivity), AppHost.Connectivity);
            await vm.LoadFromSourceAsync(source, app).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            SwdmLogging.Warning(ex, "BrowseLoad");
            // VM.LoadFromSourceAsync 内部已 ErrorMessage 展示（双保险）
        }
    }

    internal static void StartGame(int appId, Action<int>? launch = null)
    {
        try
        {
            if (launch is not null) launch(appId);
            else System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                $"steam://run/{appId}") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SwdmLogging.Warning(ex, "SteamGameLaunch");
        }
    }

    /// <summary>
    /// SN-W1①:browse 路径 appId 哨兵（t68 兜底逻辑内联提取=可测契约）。
    /// Current=null（未配置/未启动）或 AppId&lt;=0（ReadConfigured 不出 Current
    /// 的边界形态经反射注入）两形态均落哨兵 AppId(550)(L4D2,1.x 实测公开可匿名
    /// 下载的热门工坊），不抛。契约测=CommunityWorkshopBrowseAssemblyTests
    /// （ResolveBrowseAppId_* 三例）。
    /// </summary>
    internal static AppId ResolveBrowseAppId(DefaultGameService defaultGame)
    {
        ArgumentNullException.ThrowIfNull(defaultGame);
        return defaultGame.Current is { AppId: > 0 }
            ? new AppId(defaultGame.Current.AppId)
            : new AppId(550);
    }

    /// <summary>
    /// S0.2/A2:CommunityWorkshopBrowseSource **唯一生产装配点**（LoadBrowseRealAsync
    /// 的 source 来源；蒸汽域 ctor 签名 CommunityWorkshopBrowseSource.cs:66-70)。
    /// 消除旧装配（只传 factory→cache/throttler/breaker 全 null）的静默失效：
    /// breaker null=ResiliencePipeline 永不熔断（"可达恒通"根因）、throttler null=
    /// 无节流。装配守护测=CommunityWorkshopBrowseAssemblyTests。
    /// - cache **故意 null**:AsyncCache TTL 归 core C6/S1.3 分区缓存批次统一接
    ///   （IA 重构 S1.3 分区缓存+在途取消），本批引 cache=范围扩大风险；
    /// - throttler/breaker=AppHost.Shared*(AppHost.cs:80/84;getter 未启动即抛=
    ///   fail-fast;AppHost.Start 创建 :111-116 早于 _shell 构造 :165,时序成立）;
    /// - timeout/endpointOverride/cacheTtl 用类默认（⚠️[参数待重标定]不新造值）。
    /// </summary>
    internal static CommunityWorkshopBrowseSource CreateCommunityBrowseSource(
        Swdm2.Steam.Web.IHttpClientFactory factory,
        Swdm2.Steam.Resilience.IThrottler throttler,
        Swdm2.Steam.Resilience.ICircuitBreaker breaker,
        Swdm2.Steam.Connectivity.IConnectivityState? connectivity = null)
        => new CommunityWorkshopBrowseSource(
            factory,
            cache: null, // S1.3:AsyncCache TTL 归 core 域分区缓存批次统一接，本批不引
            throttler: throttler,
            breaker: breaker,
            connectivity: connectivity);

    /// <summary>#10 旅程：详情页下载入队后跳下载页。</summary>
    public void NavigateToDownloads()
        => AppHost.Navigation.NavigateImmediate<DownloadsPage>(
            () => new DownloadsPage { DataContext = _downloads });

    /// <summary>
    /// D5.20b(t63):Browse 条目点击→详情页，传真实 PublishedFileId
    /// （TryLoadAsync 立即加载真实详情：标题/描述/作者/依赖；sample 横幅转隐藏）。
    /// 页面 Loaded 见 CurrentId 已加载不重复请求。
    /// M-IA5 §1.2 方案 A：ModDetail 唯一顶栏外入口=Browse 条目/旅程链（无参重载
    /// 零调用点已删，全仓 grep 证据见 out_ia5_t2_grep.txt）。
    /// </summary>
    public void NavigateToModDetail(PublishedFileId id)
    {
        _ = _modDetail.TryLoadAsync(id);
        AppHost.Navigation.Navigate<ModDetailPage>(
            () => new ModDetailPage { DataContext = _modDetail });
    }

    public void Dispose()
    {
        _downloads.Dispose();
    }
}
