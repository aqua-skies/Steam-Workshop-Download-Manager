using System.IO;
using Microsoft.Extensions.Configuration;
using Swdm2.App.Community;
using Swdm2.App.Configuration;
using Swdm2.App.Connectivity;
using Swdm2.App.Logging;
using Swdm2.App.Navigation;
using Swdm2.App.Session;
using Swdm2.App.ViewModels;
using Swdm2.Core.Logging;
using Swdm2.Core.Options;
using Swdm2.Core.Paths;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Limiter;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Cdn;
using Swdm2.Steam.Community;
using Swdm2.Steam.Resilience;
using Swdm2.Steam.SteamCmd;
using Swdm2.Steam.Web;
using Swdm2.Steam.Workshop;
using SteamKit2;
using Swdm2.App.News;
using Swdm2.Steam.News;

namespace Swdm2.App.Boot;

/// <summary>
/// App 装配根（D3.5b 最小可测骨架）：
/// 手工组装下载链（无 DI 容器依赖；D5 正式 UI 切 Generic Host + CommunityToolkit.Mvvm 时重构）：
/// PathService.Detect → SConfiguration → IHttpClientFactory/ICircuitBreaker（指纹头+熔断）
/// → SteamCmdDeployer/Runner → DownloadEventBus(ProgressThrottleMs) → SteamCmdProvider
/// → DownloadQueue + DownloadScheduler(queue, provider.ExecuteAsync) ——arch-20 留好的对齐装配点。
/// S0.1: ConfigStore 配置统一单写者（节级 merge 原子写 config.json）；
/// S0.2: 四客户端（SteamWebApi/CommunityPage/Comment/StoreSearch）共享可达门+节流桶+熔断器。
/// 启动=空转等入队；沙箱/不可达环境下下载会真实走 Failed（状态回显=可断言，不造假；t28 桌面绿灯）。
/// </summary>
public static class AppHost
{
    private static DownloadQueue? _queue;
    private static DownloadScheduler? _scheduler;
    private static DownloadEventBus? _bus;
    private static MainShellViewModel? _shell;
    private static SteamKitSessionManager? _session;
    private static PageNavigationService? _navigation;
    private static ConnectivityStateService? _connectivity;
    // S0.1: 配置统一单写者（DefaultGame/Steam/Appearance 节级 merge 原子写 config.json）
    private static ConfigStore? _configStore;
    // S0.2: 四客户端共享的弹性组件（装配断链族修复；A 域 StoreSearchClient 经 Shared* getter 注入）
    private static Throttler? _throttler;
    private static CircuitBreaker? _breaker;
    private static SteamWebApiClient.StateConnectivityGate? _gate;

    /// <summary>会话管理器（D4.1;#23 FlaUI 旅程与登录链入口）。</summary>
    public static SteamKitSessionManager Session
        => _session ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    public static MainShellViewModel Shell
        => _shell ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    /// <summary>页面导航服务（D5.3:返回栈+110→30ms 切页时序；MainWindow 构造时 Attach 页面容器）。</summary>
    /// <summary>D5.9 连接状态服务（状态栏数据源+代理切换）。</summary>
    public static ConnectivityStateService Connectivity
        => _connectivity ?? throw new InvalidOperationException("AppHost 未启动（先调 Start())");

    public static PageNavigationService Navigation
        => _navigation ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    /// <summary>HTTP 工厂（D5.20c:设置页默认游戏搜索 storesearch 复用同指纹通道）。</summary>
    public static SteamHttpClientFactory HttpFactory
        => _httpFactory ?? throw new InvalidOperationException("AppHost 未启动（先调 Start())");
    private static SteamHttpClientFactory? _httpFactory;
    private static INewsImageService? _newsImages;
    public static INewsImageService NewsImages
        => _newsImages ?? throw new InvalidOperationException("AppHost 未启动。");
    private static INewsSource? _newsSource;
    public static INewsSource NewsSource
        => _newsSource ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");
    private static NewsFavoritesService? _newsFavorites;
    public static NewsFavoritesService NewsFavorites
        => _newsFavorites ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    public static async Task CheckNewsModUpdatesAsync(Swdm2.Core.Domain.AppId gameId)
    {
        await Shell.Library.LoadAsync();
        await Shell.Library.CheckForUpdatesAsync(gameId);
    }

    /// <summary>S0.1: 配置统一单写者（DefaultGameService/SettingsPageVM 节级 merge 落盘的共享入口）。</summary>
    public static ConfigStore ConfigStore
        => _configStore ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    /// <summary>
    /// S0.2: 四客户端共享节流器（bucket=ThrottleBuckets.*；默认间隔沿用
    /// <see cref="Throttler.DefaultIntervals"/>，⚠️[参数待重标定] Api 100ms/Store 250ms
    /// 未复测——steam-net 域 2.1 复测后收紧，本次不新造值）。
    /// </summary>
    public static IThrottler SharedThrottler
        => _throttler ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    /// <summary>S0.2: 四客户端共享熔断器（阈值/冷却=SteamOptions；bucket 内分桶计数）。</summary>
    public static ICircuitBreaker SharedCircuitBreaker
        => _breaker ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    /// <summary>S0.2: 可达性门（包装 ConnectivityStateService=Api 端点门；Web/Store 客户端 ctor 参数）。</summary>
    public static IConnectivityGate SharedConnectivityGate
        => _gate ?? throw new InvalidOperationException("AppHost 未启动（先调 Start()）。");

    public static void Start()
    {
        var defaultPaths = PathService.Detect();
        SwdmLogging.Start(defaultPaths);
        string? configurationWarning = null;
        var config = SwdmConfiguration.LoadConfiguration(defaultPaths.ConfigFile, warning =>
        {
            configurationWarning = warning;
            SwdmLogging.Information("Runtime configuration could not be read; original preserved and defaults loaded");
        });
        var steam = config.GetSection("Steam").Get<SteamOptions>() ?? new SteamOptions();
        var download = config.GetSection("Download").Get<DownloadOptions>() ?? new DownloadOptions();

        var paths = defaultPaths;
        // Invalid saved paths must leave Settings reachable. The deployer reports the
        // configuration failure when downloading; Root/config/credentials stay put.
        try
        {
            var configured = steam.SteamCmdPath?.Trim();
            if (!string.IsNullOrEmpty(configured) && Path.IsPathFullyQualified(configured)
                && configured.All(c => c <= 127) && File.Exists(configured))
                paths = new PathService(defaultPaths.Mode, defaultPaths.Root, Path.GetDirectoryName(configured));
            paths.EnsureDirectories();
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            SwdmLogging.Warning(ex, "ConfiguredDirectoriesInitialization");
            paths = defaultPaths;
            try { paths.EnsureDirectories(); }
            catch (Exception fallback) when (fallback is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                // Read-only roots must leave the shell/Settings available; individual writes return their own errors.
                SwdmLogging.Warning(fallback, "DefaultDirectoriesInitialization");
            }
        }

        // S0.1: 配置统一单写者（App 级手工单例，对齐 ConnectivityStateService 注册惯例；
        // 无状态服务=多实例语义等价，此处单实例仅为惯例）
        _configStore = new ConfigStore(paths);

        var redaction = new RegexRedactionPolicy();
        var httpFactory = new SteamHttpClientFactory(steam);
        _httpFactory = httpFactory;
        _newsImages = new NewsImageService(httpFactory, Path.Combine(paths.Root, "cache", "news-images"));
        // D5.9(状态栏端点可达性）：IConnectivityState 数据源+代理切换（S5 工厂快照语义→切代理重建）
        _connectivity = new ConnectivityStateService(steam);
        _ = Task.Run(async () => await _connectivity.EnsureEndpointAsync(Swdm2.Steam.Connectivity.EndpointKind.Community).ConfigureAwait(false)); // Shared with an early browse request.
        // S0.2: Api 端点可达门（供 Web API/Store 客户端；创建早于四客户端=时序成立）
        _gate = new SteamWebApiClient.StateConnectivityGate(_connectivity);
        // S0.2: 四客户端共享熔断器+节流器（修装配断链族；同 breaker 实例已被
        // SteamCmdDeployer/SteamCmdProvider 使用=全 App 单熔断器分桶计数，语义不变）
        _breaker = new CircuitBreaker(SystemTimeProvider.Instance,
            steam.CircuitThreshold, steam.CircuitCooldownMs);
        _throttler = new Throttler(SystemTimeProvider.Instance); // 默认间隔，⚠️[参数待重标定] 见 SharedThrottler 注释
        var breaker = _breaker;
        var throttler = _throttler;
        // News API and Store RSS failures must not trip each other's breaker.
        var newsBreaker = new CircuitBreaker(SystemTimeProvider.Instance, threshold: 3, cooldownMs: 30_000);
        var rssBreaker = new CircuitBreaker(SystemTimeProvider.Instance, threshold: 3, cooldownMs: 30_000);
        _newsSource = new CachedNewsSource(new NewsClient(httpFactory, throttler: throttler,
            newsBreaker: newsBreaker, rssBreaker: rssBreaker, connectivity: _connectivity),
            cacheDirectory: Path.Combine(paths.Root, "cache", "news"));
        _newsFavorites = new NewsFavoritesService(_configStore);
        var deployer = new SteamCmdDeployer(paths, httpFactory, new SteamCmdProcessProbe(diagnostic: d =>
            SwdmLogging.Information($"SteamCmdProbe stage={d.Stage} exitCode={d.ExitCode} bannerDetected={d.BannerDetected} exceptionType={d.ExceptionType} nativeErrorCode={d.NativeErrorCode}")),
            breaker: breaker, configuredExePath: steam.SteamCmdPath);
        var runner = new SteamCmdRunner(redaction);

        var bus = new DownloadEventBus(Math.Max(1, download.ProgressThrottleMs));
        // D4.7 限速器（令牌桶；0=不限速默认；chunk 调度+HTTP 双点消费）
        var limiter = new TokenBucketSpeedLimiter(download.MaxSpeedBytesPerSecond);
        // D4.4 provider 链路由：SteamKit CDN 主→steamcmd 兜底（按错误类型路由）
        var queue = new DownloadQueue(bus);
        var steamCmd = new SteamCmdProvider(deployer, runner, bus, breaker, accountName: steam.AccountName, queue: queue);
        var cdnSession = new SteamKitSessionManager(timeoutSeconds: 10); // 沙箱短超时：CM 阻断→Network 快回退链
        var cdnClient = new SteamKitCdnClient(cdnSession, timeoutSeconds: download.ChunkTimeoutMs / 1000, // D4.8 锁定：Options→chunk 超时
            chunkParallelism: download.MaxChunkParallelism);
        var cdnProvider = new SteamKitCdnProvider(cdnSession, cdnClient, bus, limiter: limiter, queue: queue);
        var provider = new DownloadProviderRouter(cdnProvider, steamCmd, bus, queue: queue);
        var maxConcurrent = Math.Max(1, download.MaxConcurrentDownloads);
        var scheduler = new DownloadScheduler(queue, provider.ExecuteAsync, maxConcurrent, bus: bus);

        // D4.1:SteamKit 会话 + App 收码弹窗（A11)。SWDM2_TEST_2FA=1 环境容忍门=桩登录
        // （首次 AccountLogonDenied→弹窗收码→任意码 OK)，仅 #23 FlaUI 旅程触发；否则真链。
        var prompter = new WpfSteamGuardPrompter();
        var test2Fa = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SWDM2_TEST_2FA"));
        _session = new SteamKitSessionManager(prompter,
            logOnOverride: test2Fa ? TestGuardLogOnStub : null);

        _bus = bus;
        _queue = queue;
        _scheduler = scheduler;
        _navigation = new PageNavigationService();

        // D5.6: 详情页元数据链（Web API 主源+D2.5 社区回退+评论源共享 community-detail
        // 节流桶；装配真实源后详情页 LoadDetailAsync 按需加载，失败=VM 错误态不造假）
        // S0.2 装配断链族修复：可达门+节流桶+熔断器三依赖注入（默认 null=恒通直连的
        // 静默失效已消除；ctor 时序=connectivity#76 早于本行，就绪成立）
        var apiClient = new SteamWebApiClient(httpFactory, gate: _gate,
            throttler: throttler, breaker: breaker);
        var communitySource = new CommunityPageSource(httpFactory,
            connectivity: _connectivity, throttler: throttler, breaker: breaker);
        var commentSource = new CommunityCommentSource(httpFactory,
            connectivity: _connectivity, throttler: throttler, breaker: breaker);

        // D6.2(t59): 库页更新检查真实源=批量 GetPublishedFileDetails 链（指纹头经
        // IHttpClientFactory；节流桶(ThrottleBuckets.Api)+熔断器+可达门=S0.2 注入；
        // A 域 StoreSearchClient 装配点=MainShellViewModel，经 AppHost.Shared* getter 注入）
        var updateSource = new WorkshopUpdateChecker(apiClient, secondary: new SteamKitWorkshopMetadataSource(),
            cache: new WorkshopUpdateMetadataCache(Path.Combine(paths.Root, "cache", "workshop-updates")));

        _shell = new MainShellViewModel(paths, queue, provider, scheduler, bus,
            _connectivity, apiClient, communitySource, commentSource, updateSource, _newsFavorites, steam);
        if (configurationWarning is not null) _shell.Settings.ValidationMessage = configurationWarning;

        if (test2Fa)
        {
            // 后台触发账号登录 → 桩首次拒认证 → 弹窗（#23 真实输入断言入口）
            _ = Task.Run(async () => await _session.LoginAsync(
                new SteamSessionLogin("test2fa", "pw", null)).ConfigureAwait(false));
        }
    }

    /// <summary>#23 测试桩：首次 AccountLogonDenied（触发收码弹窗），收码后任意 5 位码 OK。</summary>
    private static async Task<(EResult Result, ulong SteamId)> TestGuardLogOnStub(
        SteamSessionLogin login, CancellationToken ct)
    {
        await Task.Delay(100, ct).ConfigureAwait(false); // 让主窗口先显示
        return string.IsNullOrEmpty(login.GuardCode)
            ? (EResult.AccountLogonDenied, 0UL)
            : (EResult.OK, 76561198000000042UL);
    }

    private static readonly object StopGate = new();
    private static Task? _stopTask;

    /// <summary>One shared shutdown lifetime; normal window closing awaits this before WPF exits.</summary>
    public static Task StopAsync()
    {
        lock (StopGate) return _stopTask ??= Task.Run(StopCoreAsync);
    }

    private static async Task StopCoreAsync()
    {
        SwdmLogging.Information("Application shutdown started");
        try
        {
            if (_scheduler is not null) await _scheduler.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            try
            {
                if (_queue is not null) await _queue.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                try
                {
                    if (_bus is not null) await _bus.DisposeAsync().ConfigureAwait(false);
                }
                finally
                {
                    try { _shell?.Dispose(); }
                    finally { _connectivity?.Dispose(); }
                }
            }
        }
        // Logging stays available for cleanup diagnostics; App.OnExit performs the final flush.
    }
}


