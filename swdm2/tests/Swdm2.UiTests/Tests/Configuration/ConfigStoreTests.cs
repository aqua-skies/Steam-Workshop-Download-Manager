using System.IO;
using Swdm2.App.Configuration;
using System.Diagnostics;
using System.Security.AccessControl;
using Swdm2.Core.Domain;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;
using Swdm2.UiTests;
using Xunit;

namespace Swdm2.UiTests.Tests.Configuration;

/// <summary>
/// S0.1 ConfigStore 守护测试（sysfeat 2.1）：
/// - 节级 merge 语义（仅替换指定节，其余节原样保留=交错写不互擦）；
/// - 多实例同路径串行读写、不同路径独立与有界锁等待；
/// - 唯一临时文件+Move 与失败传播（原文件不变，清理本次临时文件）；
/// - 失败一律 Result 错误态显式可见（修 2.0.2 两处静默吞写 catch）。
/// 节键与 DTO 均共享产品单一常量源/测试本地类型，不复制产品常量断言。
/// </summary>
public sealed class ConfigStoreTests
{
    /// <summary>测试本地节 DTO（载荷形状=设置页/默认游戏落盘结构）。</summary>
    private sealed record FakeGame(int AppId, string? Title, string? IconUrl);

    private sealed record FakeSteam(string Proxy, string? CustomProxyUrl);

    private sealed record FakeAppearance(string Theme);

    private sealed record FakeNews(string[] Favorites);

    private sealed record FakePrice(string Currency);

    // 在首个 writer 已读完文档、序列化补丁时暂停，令其它实例确实与它重叠。
    private sealed class GatedGame(ManualResetEventSlim entered, ManualResetEventSlim release)
    {
        public int AppId
        {
            get
            {
                entered.Set();
                if (!release.Wait(TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("Test did not release the config writer.");
                return 4000;
            }
        }
    }

    private sealed class UnserializablePatch
    {
        public string Value => throw new InvalidOperationException("Cannot serialize patch.");
    }

    // 保留 ./、../ 与大小写别名，避免 PathService 先规范化而掩盖 ConfigStore 的路径锁缺陷。
    private sealed class ConfigPathAlias(IPathService paths, string configFile) : IPathService
    {
        public string Root => paths.Root;
        public PathMode Mode => paths.Mode;
        public string SteamCmdDirectory => paths.SteamCmdDirectory;
        public string LogDirectory => paths.LogDirectory;
        public string ConfigFile => configFile;
        public string CredentialsFile => paths.CredentialsFile;
        public string WorkshopContent(AppId app) => paths.WorkshopContent(app);
        public string DownloadStaging(DownloadTaskId taskId) => paths.DownloadStaging(taskId);
        public void EnsureDirectories() => paths.EnsureDirectories();
    }

    private static Task<T> OnDedicatedThread<T>(Func<T> action) => Task.Factory.StartNew(
        action, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private static PathService TmpPaths()
    {
        var tmp = TestScratch.NewDir("swdm_s01cfg_");
        return new PathService(PathMode.Portable, tmp);
    }

    private static ConfigStore NewStore(PathService paths) => new(paths);

    [WpfFact]
    public void Replacement_Allows_Delete_Sharing_Reader_And_Preserves_Target_Dacl_And_Other_Sections()
    {
        var paths = SeedAtomicConfig();
        var file = new FileInfo(paths.ConfigFile);
        var security = file.GetAccessControl(AccessControlSections.Access);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: true);
        file.SetAccessControl(security);
        var expectedDacl = file.GetAccessControl(AccessControlSections.Access)
            .GetSecurityDescriptorSddlForm(AccessControlSections.Access);
        var original = File.ReadAllText(paths.ConfigFile);
        using var reader = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete);
        var result = NewStore(paths).UpdateSection("Appearance", new FakeAppearance("Light"));
        Assert.True(result.IsOk);
        Assert.Equal("Light", NewStore(paths).ReadSection<FakeAppearance>("Appearance").Value!.Theme);
        Assert.Equal(730, NewStore(paths).ReadSection<FakeGame>("DefaultGame").Value!.AppId);
        var actualDacl = new FileInfo(paths.ConfigFile).GetAccessControl(AccessControlSections.Access)
            .GetSecurityDescriptorSddlForm(AccessControlSections.Access);
        Assert.True(expectedDacl == actualDacl, "Atomic replacement changed the target DACL.");
        using var heldContents = new StreamReader(reader);
        Assert.Equal(original, heldContents.ReadToEnd()); // Existing readers retain a complete original version.
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }

    [WpfFact]
    public async Task Transient_External_Reader_Is_Retried_Without_Losing_The_Merged_Sections()
    {
        var paths = SeedAtomicConfig();
        using var ready = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var released = new ManualResetEventSlim();
        var externalReader = Task.Factory.StartNew(() =>
        {
            using (var reader = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                ready.Set();
                if (!release.Wait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Reader release was not requested.");
            }
            released.Set();
        }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        using var observer = new ReplacementObserver(_ =>
        {
            // Release on the first observed collision, not a scheduler-dependent sleep.
            release.Set();
            released.Wait(TimeSpan.FromSeconds(2));
        });
        try
        {
            Assert.True(ready.Wait(TimeSpan.FromSeconds(2)));
            Trace.Listeners.Add(observer);
            var clock = Stopwatch.StartNew();
            var result = NewStore(paths).UpdateSection("Appearance", new FakeAppearance("Light"));
            Assert.True(result.IsOk, "A transient external reader prevented the config update.");
            Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
            Assert.Contains(unchecked((int)0x80070020), observer.Errors);
            Assert.Equal("Light", NewStore(paths).ReadSection<FakeAppearance>("Appearance").Value!.Theme);
            Assert.Equal(730, NewStore(paths).ReadSection<FakeGame>("DefaultGame").Value!.AppId);
            Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
        }
        finally
        {
            Trace.Listeners.Remove(observer);
            release.Set();
            await externalReader.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [WpfFact]
    public void Persistent_Reader_And_ReadOnly_Target_Remain_Explicit_Failures_Without_Clobbering()
    {
        foreach (var readOnly in new[] { false, true })
        {
            var paths = SeedAtomicConfig();
            var original = File.ReadAllBytes(paths.ConfigFile);
            using var observer = new ReplacementObserver();
            Trace.Listeners.Add(observer);
            try
            {
                if (readOnly) File.SetAttributes(paths.ConfigFile, FileAttributes.ReadOnly);
                using var reader = readOnly ? null
                    : new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.Read, FileShare.Read);
                var clock = Stopwatch.StartNew();
                var result = NewStore(paths).UpdateSection("Appearance", new FakeAppearance("Light"));
                Assert.False(result.IsOk);
                Assert.Equal(ConfigError.WriteFailed, result.Error);
                Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(1));
                Assert.Equal(original, File.ReadAllBytes(paths.ConfigFile));
                Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
                Assert.NotEmpty(observer.Errors);
                if (readOnly)
                {
                    Assert.Single(observer.Errors); // Access denial must never be retried.
                    Assert.Equal(unchecked((int)0x80070005), observer.Errors[0]);
                }
                else Assert.All(observer.Errors, code => Assert.Equal(unchecked((int)0x80070020), code));
            }
            finally
            {
                Trace.Listeners.Remove(observer);
                if (readOnly) File.SetAttributes(paths.ConfigFile, FileAttributes.Normal);
            }
        }
    }

    private static PathService SeedAtomicConfig()
    {
        var paths = TmpPaths();
        File.WriteAllText(paths.ConfigFile,
            """{"DefaultGame":{"AppId":730,"Title":"CS2","IconUrl":null},"Appearance":{"Theme":"Dark"}}""");
        return paths;
    }

    private sealed class ReplacementObserver(Action<int>? onFailure = null) : TraceListener
    {
        public List<int> Errors { get; } = [];
        public override void Write(string? message) { }
        public override void WriteLine(string? message) { }
        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType,
            int id, string? format, params object?[]? args)
        {
            if (args is not [string stage, int code] || stage != "Replace"
                || format?.StartsWith("ConfigStore ", StringComparison.Ordinal) != true) return;
            Errors.Add(code);
            Console.WriteLine($"[CONFIG-IO-CONTROL] stage=Replace HResult=0x{code:X8}");
            onFailure?.Invoke(code);
        }
    }

    /// <summary>文件缺失=新建仅含本节的文档（缺失不报错）。</summary>
    [WpfFact]
    public void UpdateSection_Creates_File_When_Missing()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);

        var result = store.UpdateSection("DefaultGame",
            new FakeGame(322330, "Don't Starve Together", null));

        Assert.True(result.IsOk);
        Assert.True(File.Exists(paths.ConfigFile));
        var read = store.ReadSection<FakeGame>("DefaultGame");
        Assert.True(read.IsOk);
        Assert.Equal(322330, read.Value!.AppId);
        Assert.Equal("Don't Starve Together", read.Value.Title);
    }

    /// <summary>节级 merge=写 Steam/Appearance 不抹除 DefaultGame（2.0.2 互擦根因的断言化）。</summary>
    [WpfFact]
    public void UpdateSection_Merges_Unrelated_Sections()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);

        Assert.True(store.UpdateSection("DefaultGame", new FakeGame(4000, "Garry's Mod", null)).IsOk);
        Assert.True(store.UpdateSection("Steam",
            new FakeSteam("Custom", "http://127.0.0.1:7897")).IsOk);
        Assert.True(store.UpdateSection("Appearance", new FakeAppearance("Light")).IsOk);

        Assert.Equal(4000, store.ReadSection<FakeGame>("DefaultGame").Value!.AppId);
        Assert.Equal("Custom", store.ReadSection<FakeSteam>("Steam").Value!.Proxy);
        Assert.Equal("Light", store.ReadSection<FakeAppearance>("Appearance").Value!.Theme);
    }

    [WpfFact]
    public async Task Concurrent_Instances_With_Equivalent_Paths_Preserve_All_Sections()
    {
        var paths = TmpPaths();
        Assert.True(NewStore(paths).UpdateSection("Steam", new FakeSteam("Direct", null)).IsOk);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var attempted = new CountdownEvent(3);
        var first = OnDedicatedThread(() => NewStore(paths).UpdateSection(
            "DefaultGame", new GatedGame(entered, release)));
        Task[] others = [];
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
            var appearance = new ConfigStore(new ConfigPathAlias(paths,
                Path.Combine(paths.Root.ToUpperInvariant(), ".", "CONFIG.JSON")));
            var news = new ConfigStore(new ConfigPathAlias(paths,
                Path.Combine(paths.Root, "alias", "..", "config.json")));
            var prices = NewStore(paths);
            others =
            [
                OnDedicatedThread(() =>
                {
                    attempted.Signal();
                    Assert.True(appearance.UpdateSection("Appearance", new FakeAppearance("Light")).IsOk);
                    return true;
                }),
                OnDedicatedThread(() =>
                {
                    attempted.Signal();
                    Assert.True(news.UpdateSection("News.Favorites", new FakeNews(["news-1"])).IsOk);
                    return true;
                }),
                OnDedicatedThread(() =>
                {
                    attempted.Signal();
                    Assert.True(prices.UpdateSection("PriceChannels", new FakePrice("CNY")).IsOk);
                    return true;
                }),
            ];
            Assert.True(attempted.Wait(TimeSpan.FromSeconds(2)));
            // 给未加锁实现机会完成其它写入；受保护实现会等待首 writer 释放。
            await Task.WhenAny(Task.WhenAll(others), Task.Delay(75));
        }
        finally
        {
            release.Set();
            await Task.WhenAll(others.Append(first)).WaitAsync(TimeSpan.FromSeconds(5));
        }

        Assert.True((await first).IsOk);
        var restarted = NewStore(paths);
        Assert.Equal(4000, restarted.ReadSection<FakeGame>("DefaultGame").Value!.AppId);
        Assert.Equal("Light", restarted.ReadSection<FakeAppearance>("Appearance").Value!.Theme);
        Assert.Equal(new[] { "news-1" }, restarted.ReadSection<FakeNews>("News.Favorites").Value!.Favorites);
        Assert.Equal("CNY", restarted.ReadSection<FakePrice>("PriceChannels").Value!.Currency);
        Assert.Equal("Direct", restarted.ReadSection<FakeSteam>("Steam").Value!.Proxy);
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }

    [WpfFact]
    public async Task Held_File_Gate_Bounds_Read_And_Write_Waits_And_Leaves_Other_Files_Independent()
    {
        var paths = TmpPaths();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var first = OnDedicatedThread(() => NewStore(paths).UpdateSection(
            "DefaultGame", new GatedGame(entered, release)));
        Task[] waiting = [];
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(2)));
            var read = OnDedicatedThread(() => NewStore(paths).ReadSection<FakeGame>("DefaultGame"));
            var write = OnDedicatedThread(() => NewStore(paths).UpdateSection(
                "Appearance", new FakeAppearance("Dark")));
            waiting = [read, write];

            var independentPaths = TmpPaths();
            Assert.True(NewStore(independentPaths).UpdateSection("Appearance", new FakeAppearance("Light")).IsOk);
            Assert.Equal("Light", NewStore(independentPaths).ReadSection<FakeAppearance>("Appearance").Value!.Theme);
            await Task.WhenAll(waiting).WaitAsync(TimeSpan.FromSeconds(2));
            Assert.False(read.Result.IsOk);
            Assert.Equal(ConfigError.ReadFailed, read.Result.Error);
            Assert.False(write.Result.IsOk);
            Assert.Equal(ConfigError.WriteFailed, write.Result.Error);
        }
        finally
        {
            release.Set();
            await Task.WhenAll(waiting.Append(first)).WaitAsync(TimeSpan.FromSeconds(5));
        }

        Assert.True((await first).IsOk);
        Assert.Null(NewStore(paths).ReadSection<FakeAppearance>("Appearance").Value);
        Assert.True(NewStore(paths).UpdateSection("Appearance", new FakeAppearance("Dark")).IsOk);
        Assert.Equal(4000, NewStore(paths).ReadSection<FakeGame>("DefaultGame").Value!.AppId);
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }

    [WpfFact]
    public void Malformed_Json_And_Non_Object_Roots_Are_Preserved_Without_Temporary_Files()
    {
        foreach (var json in new[] { "{broken", "[]", "null", "\"text\"" })
        {
            var paths = TmpPaths();
            File.WriteAllText(paths.ConfigFile, json);
            var original = File.ReadAllBytes(paths.ConfigFile);
            var store = NewStore(paths);

            var read = store.ReadSection<FakeGame>("DefaultGame");
            Assert.False(read.IsOk);
            Assert.Equal(ConfigError.ParseFailed, read.Error);
            var update = store.UpdateSection("DefaultGame", new FakeGame(1, "X", null));
            Assert.False(update.IsOk);
            Assert.Equal(ConfigError.ParseFailed, update.Error);
            Assert.Equal(original, File.ReadAllBytes(paths.ConfigFile));
            Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
        }
    }

    [WpfFact]
    public void Replace_Failure_Preserves_Existing_Bytes_Cleans_Temp_And_Allows_Retry()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);
        Assert.True(store.UpdateSection("DefaultGame", new FakeGame(730, "CS2", null)).IsOk);
        var original = File.ReadAllBytes(paths.ConfigFile);

        // 允许读完整配置，但禁止删除/替换，确保失败发生在写入临时文件之后。
        using (var hold = new FileStream(paths.ConfigFile, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var result = store.UpdateSection("Appearance", new FakeAppearance("Light"));
            Assert.False(result.IsOk);
            Assert.Equal(ConfigError.WriteFailed, result.Error);
            Assert.Equal(original, File.ReadAllBytes(paths.ConfigFile));
            Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
        }

        Assert.True(store.UpdateSection("Appearance", new FakeAppearance("Light")).IsOk);
        Assert.Equal(730, store.ReadSection<FakeGame>("DefaultGame").Value!.AppId);
        Assert.Equal("Light", store.ReadSection<FakeAppearance>("Appearance").Value!.Theme);
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }

    [WpfFact]
    public void Serialization_Failure_Returns_WriteFailed_And_Releases_Gate()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);
        Assert.True(store.UpdateSection("DefaultGame", new FakeGame(730, "CS2", null)).IsOk);
        var original = File.ReadAllBytes(paths.ConfigFile);

        var result = store.UpdateSection("BadPatch", new UnserializablePatch());

        Assert.False(result.IsOk);
        Assert.Equal(ConfigError.WriteFailed, result.Error);
        Assert.Equal(original, File.ReadAllBytes(paths.ConfigFile));
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
        Assert.True(NewStore(paths).UpdateSection("Appearance", new FakeAppearance("Dark")).IsOk);
    }

    [WpfFact]
    public void Unique_Temporary_File_Preserves_Unrelated_Preexisting_Leftover()
    {
        var paths = TmpPaths();
        // 普通遗留文件不是故障注入：本次成功写入也不得复用、截断或删除它。
        var leftover = paths.ConfigFile + ".tmp";
        File.WriteAllText(leftover, "unrelated leftover");

        var result = NewStore(paths).UpdateSection("DefaultGame", new FakeGame(730, "CS2", null));

        Assert.True(result.IsOk);
        Assert.Equal("unrelated leftover", File.ReadAllText(leftover));
        Assert.Equal(leftover, Assert.Single(Directory.GetFiles(paths.Root, "*.tmp")));
        Assert.Equal(730, NewStore(paths).ReadSection<FakeGame>("DefaultGame").Value!.AppId);
    }

    /// <summary>同节写入=替换（旧值消失），他节原样保留。</summary>
    [WpfFact]
    public void UpdateSection_Overwrites_Same_Section_Preserves_Others()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);
        store.UpdateSection("DefaultGame", new FakeGame(4000, "Garry's Mod", null));
        store.UpdateSection("Steam", new FakeSteam("Direct", null));

        var result = store.UpdateSection("Steam", new FakeSteam("Custom", "http://127.0.0.1:7897"));

        Assert.True(result.IsOk);
        var steam = store.ReadSection<FakeSteam>("Steam").Value!;
        Assert.Equal("Custom", steam.Proxy);
        Assert.Equal("http://127.0.0.1:7897", steam.CustomProxyUrl);
        Assert.Equal(4000, store.ReadSection<FakeGame>("DefaultGame").Value!.AppId); // 未被抹除
    }

    /// <summary>节缺失=Ok(null)（未配置空态诚实；不报错）。</summary>
    [WpfFact]
    public void ReadSection_Missing_Section_Returns_Ok_Null()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);
        store.UpdateSection("Steam", new FakeSteam("Direct", null));

        var read = store.ReadSection<FakeGame>("DefaultGame");

        Assert.True(read.IsOk);
        Assert.Null(read.Value);
    }

    /// <summary>
    /// 存量文件不可读（被独占锁定）=拒绝盲写（ReadFailed），
    /// 释放后原内容逐节存活——「未读到的节被抹除」的互擦场景断言化。
    /// </summary>
    [WpfFact]
    public void UpdateSection_Unreadable_Existing_Aborts_Without_Clobbering()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);
        store.UpdateSection("DefaultGame", new FakeGame(730, "CS2", null));
        store.UpdateSection("Steam", new FakeSteam("Direct", null));
        store.UpdateSection("Appearance", new FakeAppearance("Dark"));

        using (var hold = new FileStream(paths.ConfigFile, FileMode.Open,
            FileAccess.ReadWrite, FileShare.None))
        {
            var result = store.UpdateSection("DefaultGame", new FakeGame(999, "Transient", null));
            Assert.False(result.IsOk);
            Assert.Equal(ConfigError.ReadFailed, result.Error);
        } // 释放独占锁

        // 写被拒绝=三节原值存活（无节被抹除/改写）
        Assert.Equal(730, store.ReadSection<FakeGame>("DefaultGame").Value!.AppId);
        Assert.Equal("Direct", store.ReadSection<FakeSteam>("Steam").Value!.Proxy);
        Assert.Equal("Dark", store.ReadSection<FakeAppearance>("Appearance").Value!.Theme);
    }

    /// <summary>原子 Move 失败（目标路径被目录占据）=WriteFailed 且错误显式返回（不静默）。</summary>
    [WpfFact]
    public void UpdateSection_Move_Failure_Is_Explicit_Error()
    {
        var paths = TmpPaths();
        var store = NewStore(paths);
        // config.json 路径被目录占据=Move 目标不可替换
        Directory.CreateDirectory(paths.ConfigFile);
        var marker = Path.Combine(paths.ConfigFile, "keep.txt");
        File.WriteAllText(marker, "preserved");

        var result = store.UpdateSection("DefaultGame", new FakeGame(1, "X", null));

        Assert.False(result.IsOk);
        Assert.Equal(ConfigError.WriteFailed, result.Error);
        Assert.True(Directory.Exists(paths.ConfigFile));
        Assert.Equal("preserved", File.ReadAllText(marker));
        Assert.Empty(Directory.GetFiles(paths.Root, "*.tmp"));
    }
}
