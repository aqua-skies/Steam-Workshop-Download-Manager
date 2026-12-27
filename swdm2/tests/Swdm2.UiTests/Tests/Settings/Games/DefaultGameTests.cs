using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.App.Configuration;
using Swdm2.App.Connectivity;
using Swdm2.App.Games;
using Swdm2.App.Ui.Themes;
using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Swdm2.Core.Options;
using Swdm2.Core.Paths;
using Xunit;

namespace Swdm2.UiTests.Tests.Settings.Games;

/// <summary>
/// D5.20c/t64 默认游戏（设置页绑定游戏实物）回归：
/// 用户原话"设置里绑定游戏是一句空话"→设置页搜索选择保存=主页即时显示。
/// 沙箱真点不路由（同族）=逻辑层钉 + 桌面复跑条款。
/// </summary>
public sealed class DefaultGameTests
{
    private static PathService TmpPaths()
    {
        var tmp = Path.Combine(Path.GetTempPath(), "swdm_dg_" + Guid.NewGuid());
        return new PathService(PathMode.Portable, tmp);
    }

    /// <summary>空配置=未绑定（诚实空态，不造 sample)。</summary>
    [WpfFact]
    public void Load_NoConfig_Returns_Null()
    {
        var svc = new DefaultGameService();
        svc.Load(TmpPaths());
        Assert.Null(svc.Current);
    }

    /// <summary>Bind 写入 ConfigFile,Load 回读=AppId/Title 一致（持久化闭环）。</summary>
    [WpfFact]
    public void Bind_Persists_And_Reloads()
    {
        var paths = TmpPaths();
        var svc = new DefaultGameService();
        svc.Bind(paths, new BoundGame(322330, "Don't Starve Together", null));
        Assert.True(svc.Current!.AppId == 322330);

        var svc2 = new DefaultGameService();
        svc2.Load(paths);
        Assert.True(svc2.Current!.AppId == 322330);
        Assert.True(svc2.Current!.Title == "Don't Starve Together");
    }

    /// <summary>SettingsPageVM 选中候选=绑定+显示文本更新。</summary>
    [WpfFact]
    public void Settings_SelectGame_Binds_And_Displays()
    {
        var paths = TmpPaths();
        var svc = new DefaultGameService(); svc.Load(paths);
        var vm = new SettingsPageViewModel(paths, new FakeConnectivity(), new ThemeService(),
            storeSearch: null, defaultGame: svc);

        Assert.Equal("未绑定（搜索并选择游戏后保存）", vm.BoundGameDisplay);

        var game = new GameInfo(new AppId(322330), "Don't Starve Together");
        vm.SelectGameCommand.Execute(game);

        Assert.NotNull(vm.BoundGame);
        Assert.True(vm.BoundGame!.AppId == 322330);
        Assert.True(vm.BoundGameDisplay == "Don't Starve Together (AppId 322330)");
    }

    /// <summary>主页 VM 订阅默认游戏=绑定后卡片+Tiles+EmptyHint 立即响应。</summary>
    [WpfFact]
    public void SphereHome_Reflects_DefaultGame()
    {
        var paths = TmpPaths();
        var svc = new DefaultGameService(); svc.Load(paths);

        var home = new SphereHomePageViewModel(defaultGame: svc);
        Assert.Equal("未绑定默认游戏", home.DefaultGameTitle);
        Assert.Empty(home.Tiles);

        svc.Bind(paths, new BoundGame(322330, "Don't Starve Together", null));

        Assert.Equal("Don't Starve Together", home.DefaultGameTitle);
        Assert.True(home.Tiles.Count == 1);
        Assert.True(home.Tiles[0].AppId == 322330);
        // t65:真实游戏图标=CDN header 图 BitmapImage（UriSource=322330）
        Assert.NotNull(home.Tiles[0].Icon);
        Assert.Equal("https://cdn.cloudflare.steamstatic.com/steam/apps/322330/header.jpg",
            ((System.Windows.Media.Imaging.BitmapImage)home.Tiles[0].Icon!).UriSource.AbsoluteUri);
        Assert.Equal(System.Windows.Visibility.Collapsed, home.EmptyHintVisibility);
    }

    // ===== S0.1 守护：交错序列 SelectGame↔Save ×3 + 重启全节存活 + 写失败可见 =====
    // 重启口径=新 DefaultGameService 实例 + Load（=新进程重读 config.json 的同构断言）；
    // 配置统一单写者 ConfigStore 逐节 merge=旧版两写者全量重写互擦的根因消除。

    /// <summary>Bind→Save 交错：重启后 DefaultGame+Steam+Appearance 三节全存活。</summary>
    [WpfFact]
    public async Task Interleaved_SelectGame_Then_Save_Survives_Restart()
    {
        var paths = TmpPaths();
        var svc = new DefaultGameService(); svc.Load(paths);
        var conn = new FakeConnectivity();
        var vm = new SettingsPageViewModel(paths, conn, new ThemeService(),
            storeSearch: null, defaultGame: svc, configStore: new ConfigStore(paths));

        vm.SelectGameCommand.Execute(new GameInfo(new AppId(322330), "Don't Starve Together"));
        Assert.Equal("已绑定默认游戏：Don't Starve Together", vm.ValidationMessage);

        vm.ProxyMode = ProxyMode.Custom;
        vm.CustomProxyUrl = "http://127.0.0.1:7897";
        vm.Theme = SwdmTheme.Light;
        await vm.SaveAsync();
        Assert.Contains("已保存", vm.ValidationMessage);
        Assert.Equal(1, conn.SwitchCalls);

        AssertAllSectionsSurviveRestart(paths, 322330, "Don't Starve Together", "Custom", "Light");
    }

    /// <summary>Save→Bind 交错（反向）：重启后三节全存活（2.0.2 此顺序抹 DefaultGame）。</summary>
    [WpfFact]
    public async Task Interleaved_Save_Then_SelectGame_Survives_Restart()
    {
        var paths = TmpPaths();
        var svc = new DefaultGameService(); svc.Load(paths);
        var vm = new SettingsPageViewModel(paths, new FakeConnectivity(), new ThemeService(),
            storeSearch: null, defaultGame: svc, configStore: new ConfigStore(paths));

        vm.ProxyMode = ProxyMode.Custom;
        vm.CustomProxyUrl = "http://127.0.0.1:7897";
        vm.Theme = SwdmTheme.Light;
        await vm.SaveAsync();

        vm.SelectGameCommand.Execute(new GameInfo(new AppId(4000), "Garry's Mod"));
        Assert.Equal("已绑定默认游戏：Garry's Mod", vm.ValidationMessage);

        AssertAllSectionsSurviveRestart(paths, 4000, "Garry's Mod", "Custom", "Light");
    }

    /// <summary>任意顺序三次交替（Bind/Save 各三轮，顺序与值均轮换）：重启后仅存最新值且三节均在。</summary>
    [WpfFact]
    public async Task Interleaved_Three_Alternating_Cycles_Survive_Restart()
    {
        var paths = TmpPaths();
        var svc = new DefaultGameService(); svc.Load(paths);
        var vm = new SettingsPageViewModel(paths, new FakeConnectivity(), new ThemeService(),
            storeSearch: null, defaultGame: svc, configStore: new ConfigStore(paths));

        var games = new[] { (322330, "Don't Starve Together"), (4000, "Garry's Mod"), (730, "CS2") };
        var proxies = new[] { ProxyMode.Custom, ProxyMode.Direct, ProxyMode.SystemProxy };
        var themes = new[] { SwdmTheme.Light, SwdmTheme.Dark, SwdmTheme.FollowSystem };

        for (var round = 0; round < 3; round++)
        {
            vm.ProxyMode = proxies[round];
            if (proxies[round] == ProxyMode.Custom)
                vm.CustomProxyUrl = $"http://127.0.0.1:{7800 + round}";
            vm.Theme = themes[round];

            if (round % 2 == 0)
            {
                vm.SelectGameCommand.Execute(new GameInfo(new AppId(games[round].Item1), games[round].Item2));
                await vm.SaveAsync();
            }
            else
            {
                await vm.SaveAsync();
                vm.SelectGameCommand.Execute(new GameInfo(new AppId(games[round].Item1), games[round].Item2));
            }
        }

        AssertAllSectionsSurviveRestart(paths, 730, "CS2", "SystemProxy", "FollowSystem");
    }

    /// <summary>写失败对调用方可见且与"未绑定"可区分：锁定 config.json 后 SelectGame=绑定失败文案+持久层不变。</summary>
    [WpfFact]
    public void SelectGame_Write_Failure_Is_Visible_And_Distinct_From_Unbound()
    {
        var paths = TmpPaths();
        var conn = new FakeConnectivity();
        var svc = new DefaultGameService(); svc.Load(paths);
        var vm = new SettingsPageViewModel(paths, conn, new ThemeService(),
            storeSearch: null, defaultGame: svc, configStore: new ConfigStore(paths));

        SeedFullConfig(paths);
        using (var hold = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            vm.SelectGameCommand.Execute(new GameInfo(new AppId(322330), "Don't Starve Together"));
        }

        Assert.Contains("绑定失败", vm.ValidationMessage); // 失败显式可见
        Assert.DoesNotContain("已绑定", vm.ValidationMessage); // 与成功态可区分
        Assert.Equal(0, conn.SwitchCalls); // SelectGame 不触发重探（契约不变）

        // 写失败=持久层不变（重启读到的是存量游戏而非内存新值）
        var restarted = new DefaultGameService(); restarted.Load(paths);
        Assert.Equal(111, restarted.Current!.AppId);
    }

    /// <summary>Save 写盘失败=失败文案可见+不重探代理+持久层不变（修 2.0.2 静默吞）。</summary>
    [WpfFact]
    public async Task Save_Write_Failure_Is_Visible_Without_Retiming()
    {
        var paths = TmpPaths();
        var conn = new FakeConnectivity();
        var vm = new SettingsPageViewModel(paths, conn, new ThemeService(),
            storeSearch: null, defaultGame: null, configStore: new ConfigStore(paths));
        SeedFullConfig(paths);

        using (var hold = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            vm.ProxyMode = ProxyMode.Custom;
            vm.CustomProxyUrl = "http://127.0.0.1:7897";
            await vm.SaveAsync();
        }

        Assert.Contains("保存失败", vm.ValidationMessage);
        Assert.DoesNotContain("已保存", vm.ValidationMessage);
        Assert.Equal(0, conn.SwitchCalls); // 写失败=未重探（与成功路径 SwitchCalls=1 对照）

        var json = File.ReadAllText(paths.ConfigFile);
        Assert.Contains("\"Proxy\": \"Direct\"", json); // 存量 Steam 节未被覆盖
    }

    [WpfFact]
    public void Failed_Bind_To_Same_Game_Retries_And_Persists_After_Config_Is_Unlocked()
    {
        var paths = TmpPaths();
        SeedFullConfig(paths);
        var service = new DefaultGameService();
        service.Load(paths);
        var game = new BoundGame(4000, "Garry's Mod", null);
        using (var hold = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(service.Bind(paths, game).IsOk);
            Assert.Equal(game, service.Current);
            Assert.NotNull(service.PersistenceError);
            Assert.False(service.Bind(paths, game).IsOk);
        }
        Assert.True(service.Bind(paths, game).IsOk);
        Assert.Null(service.PersistenceError);
        var restarted = new DefaultGameService();
        restarted.Load(paths);
        Assert.Equal(game, restarted.Current);
    }

    [WpfFact]
    public void Settings_Observes_External_Confirmation_And_Reports_Temporary_Binding()
    {
        var paths = TmpPaths();
        SeedFullConfig(paths);
        var service = new DefaultGameService();
        service.Load(paths);
        var settings = new SettingsPageViewModel(paths, new FakeConnectivity(), new ThemeService(), defaultGame: service);
        var notifications = new System.Collections.Generic.List<string?>();
        settings.PropertyChanged += (_, e) => notifications.Add(e.PropertyName);
        var game = new BoundGame(4000, "Garry's Mod", null);
        using (var hold = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.False(service.Bind(paths, game).IsOk);
        Assert.Contains(nameof(settings.BoundGameDisplay), notifications);
        Assert.Contains("尚未保存", settings.BoundGameDisplay);
        Assert.Contains("保存失败", settings.ValidationMessage);
        Assert.True(service.Bind(paths, game).IsOk);
        Assert.Equal("Garry's Mod (AppId 4000)", settings.BoundGameDisplay);
    }

    /// <summary>重启断言：DefaultGame 经 DefaultGameService.Load 回读；Steam/Appearance 经落盘 JSON 断言。</summary>
    private static void AssertAllSectionsSurviveRestart(PathService paths,
        int appId, string title, string proxy, string theme)
    {
        var restarted = new DefaultGameService(); restarted.Load(paths);
        Assert.NotNull(restarted.Current);
        Assert.Equal(appId, restarted.Current!.AppId);
        Assert.Equal(title, restarted.Current.Title);

        var json = File.ReadAllText(paths.ConfigFile);
        Assert.Contains($"\"AppId\": {appId}", json); // DefaultGame 节存活
        Assert.Contains(title, json);
        Assert.Contains($"\"Proxy\": \"{proxy}\"", json); // Steam 节存活
        Assert.Contains($"\"Theme\": \"{theme}\"", json); // Appearance 节存活
    }

    /// <summary>种子配置：三节齐备（DefaultGame=AppId 111 存量游戏）。</summary>
    private static void SeedFullConfig(PathService paths)
    {
        var store = new ConfigStore(paths);
        store.UpdateSection("DefaultGame", new { AppId = 111, Title = "Seed Game", IconUrl = (string?)null });
        store.UpdateSection("Steam", new { Proxy = "Direct", CustomProxyUrl = (string?)null });
        store.UpdateSection("Appearance", new { Theme = "Dark" });
    }

    private sealed class FakeConnectivity : IConnectivityController
    {
        public int SwitchCalls;
        public ProxyMode CurrentProxyMode => ProxyMode.SystemProxy;
        public string? CustomProxyUrl => null;
#pragma warning disable CS0067
        public event EventHandler? ProxyModeChanged;
#pragma warning restore CS0067
        public Task RefreshAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SwitchProxyModeAsync(ProxyMode mode, string? customProxyUrl,
            CancellationToken ct = default)
        {
            SwitchCalls++;
            return Task.CompletedTask;
        }
    }
}
