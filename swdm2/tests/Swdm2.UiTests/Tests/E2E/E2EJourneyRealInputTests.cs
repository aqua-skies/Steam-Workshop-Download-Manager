using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;
using Swdm2.UiTests.Tests.Smoke;

namespace Swdm2.UiTests.Tests.E2E;

/// <summary>
/// D10.1(t70): 全链真实输入实跑——用户原话「你自己有没有实地测试过
/// 从选择游戏到选择mod到下载mod」。每步=物理鼠标/键盘+截图+UIA 副证+时间戳。
/// 链：①启动→主页球体 ②设置→gmod→选 Garry's Mod ③浏览→真实条目
/// ④条目详情→真实标题/作者 ⑤下载→任务行→真实完成详情路径。
/// 每次运行使用全新测试专属portable载荷，落盘仅验该root的content/4000/&lt;pubfile&gt;。
/// 失败步骤如实记录（退货归属），不假绿。
/// </summary>
public class E2EJourneyRealInputTests
{
    private static string T() => DateTime.Now.ToString("HH:mm:ss");
    private static readonly string ShotDir =
        Path.Combine(AppContext.BaseDirectory, "e2e_shots");

    private static void Shot(string name)
    {
        try
        {
            Directory.CreateDirectory(ShotDir);
            var path = Path.Combine(ShotDir, $"{name}_{DateTime.Now:HHmmss}_{Guid.NewGuid():N}.png");
            if (OwnedWindowFailureCapture.Save(path, explicitAppOnly: true))
                Console.WriteLine($"E2E-SHOT {name}: {path} @{T()}");
            else
                Console.WriteLine($"E2E-SHOT unavailable {name}: no step image obtained @{T()}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"E2E-SHOT-FAIL {name}: {ex.GetType().Name} @{T()}");
        }
    }

    private static string Elapsed(Stopwatch sw) => $"{sw.Elapsed.TotalSeconds:F1}s";

    // Query only the launched process; diagnostics must never obscure the test failure.
    private static bool ProcessEvidence(Process? process, out string evidence)
    {
        if (process is null) { evidence = "process=unavailable"; return false; }
        try
        {
            process.Refresh();
            var exited = process.HasExited;
            evidence = $"pid={process.Id}; hasExited={exited}";
            if (exited)
            {
                try { evidence += $"; exitCode={process.ExitCode}; exitCodeHex=0x{unchecked((uint)process.ExitCode):X8}"; }
                catch (Exception ex) { evidence += $"; exitCodeUnavailable={ex.GetType().Name}"; }
                try { evidence += $"; exitUtc={process.ExitTime.ToUniversalTime():O}"; }
                catch (Exception ex) { evidence += $"; exitTimeUnavailable={ex.GetType().Name}"; }
            }
            return exited;
        }
        catch (Exception ex) { evidence = $"processQueryUnavailable={ex.GetType().Name}"; return false; }
    }

    /// <summary>
    /// 验证式物理导航点击：物理点击后校验目标页标记 id 出现；未路由=重试（≤3)。
    /// 前台锁间歇吞物理输入（t63/t66 实测同族）=需重试+如实记录每跳尝试次数。
    /// </summary>
    private static bool RealClickNav(Window window, string navId,
        string markerId, string stepName)
    {
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var nav = Retry.WhileNull(
                () => UiTestHelpers.VisibleElement(window, navId),
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result;
            if (nav is null)
            {
                Console.WriteLine($"E2E [STEP {stepName}] nav {navId} absent (attempt {attempt}) @{T()}");
                continue;
            }

            window.Focus();
            Thread.Sleep(300);
            UiTestHelpers.RealClick(nav); // 物理鼠标
            Thread.Sleep(900);
            var marker = window.FindFirstDescendant(cf => cf.ByAutomationId(markerId));
            if (marker is { IsEnabled: true, IsOffscreen: false }
                && marker.BoundingRectangle.Width > 4)
            {
                Console.WriteLine($"E2E [STEP {stepName}] nav physical click routed " +
                                  $"(attempt {attempt}) @{T()}");
                return true;
            }

            Console.WriteLine($"E2E [STEP {stepName}] physical click attempt {attempt} " +
                              $"not routed (foreground lock?) @{T()}");
        }

        return false;
    }

    private static string CreateOwnedPortablePayload(string sourceExe)
    {
        Assert.True(Path.IsPathFullyQualified(sourceExe) && File.Exists(sourceExe)
            && Path.GetFileName(sourceExe).Equals("Swdm2.App.exe", StringComparison.OrdinalIgnoreCase),
            "E2E requires an explicit absolute SWDM2_APP_EXE built payload.");
        var root = Path.Combine(Path.GetTempPath(), $"swdm2-e2e-owned-{Guid.NewGuid():N}");
        Assert.False(Directory.Exists(root));
        Directory.CreateDirectory(root);
        var source = Path.GetDirectoryName(sourceExe)!;
        var denied = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "config.json", "credentials.bin", "steamcmd.exe", "cache", "caches", "logs", "steamcmd", "downloads", "data", "TestArtifacts", "e2e_shots" };
        void CopyPayloadDirectory(string from, string to, bool topLevel)
        {
            Assert.False((File.GetAttributes(from) & FileAttributes.ReparsePoint) != 0, "Payload directory cannot be a link.");
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from))
            {
                var name = Path.GetFileName(file);
                if (denied.Contains(name)) continue;
                if (topLevel && !(name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".deps.json", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".runtimeconfig.json", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("appsettings.json", StringComparison.OrdinalIgnoreCase))) continue;
                Assert.False((File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0, "Payload file cannot be a link.");
                File.Copy(file, Path.Combine(to, name), overwrite: false);
            }
            foreach (var directory in Directory.GetDirectories(from))
            {
                var name = Path.GetFileName(directory);
                if (denied.Contains(name)) continue;
                // Only packaged resources/native runtimes/localizations, never arbitrary runtime data.
                if (topLevel && !(name.Equals("runtimes", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Assets", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Resources", StringComparison.OrdinalIgnoreCase)
                    || System.Text.RegularExpressions.Regex.IsMatch(name, @"^[a-z]{2}(?:-[A-Za-z]{2,4})?$"))) continue;
                CopyPayloadDirectory(directory, Path.Combine(to, name), false);
            }
        }
        CopyPayloadDirectory(source, root, true);
        foreach (var required in new[] { "Swdm2.App.exe", "Swdm2.App.dll", "Swdm2.App.deps.json", "Swdm2.App.runtimeconfig.json", "appsettings.json" })
            Assert.True(File.Exists(Path.Combine(root, required)), $"Built payload is missing required file: {required}");
        // Shipped defaults are required to boot, but must not redirect this isolated run
        // to an existing SteamCMD installation or another data root.
        using (var defaults = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "appsettings.json"))))
        {
            foreach (var setting in new[] { (Section: "Steam", Key: "SteamCmdPath"), (Section: "Path", Key: "CustomRoot") })
                if (defaults.RootElement.TryGetProperty(setting.Section, out var section)
                    && section.TryGetProperty(setting.Key, out var value))
                    Assert.True(value.ValueKind == JsonValueKind.Null
                        || value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString()),
                        "Built defaults must not redirect outside the E2E owned portable root.");
        }
        File.WriteAllText(Path.Combine(root, "swdm2.portable"), string.Empty);
        return Path.Combine(root, Path.GetFileName(sourceExe));
    }

    private static string ValidateOwnedProductPath(string productPath, string contentRoot)
    {
        Assert.True(Path.IsPathFullyQualified(productPath), "Completion ProductPath must be absolute.");
        var canonical = Path.GetFullPath(productPath);
        var relative = Path.GetRelativePath(contentRoot, canonical);
        var parts = relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(!Path.IsPathRooted(relative) && parts.Length >= 1 && parts.All(part => part != "..")
            && ulong.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var pubfile) && pubfile > 0,
            "Completion ProductPath must belong to this run's content/4000/<positive pubfile>.");
        // Check the owned root's SteamCMD/content ancestry before any traversal.
        for (var ancestor = new DirectoryInfo(contentRoot); ancestor is not null; ancestor = ancestor.Parent)
        {
            Assert.False((ancestor.Attributes & FileAttributes.ReparsePoint) != 0, "Owned content ancestry cannot redirect.");
            if (ancestor.Name.StartsWith("swdm2-e2e-owned-", StringComparison.Ordinal)) break;
        }
        var current = contentRoot;
        foreach (var part in parts)
        {
            current = Path.Combine(current, part);
            Assert.True(Directory.Exists(current), "Completion directory must exist.");
            Assert.False((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0, "Completion directory cannot redirect outside the owned root.");
        }
        return canonical;
    }

    private static List<string> OwnedFiles(string directory)
    {
        var files = new List<string>();
        foreach (var entry in Directory.GetFileSystemEntries(directory))
        {
            var attributes = File.GetAttributes(entry);
            Assert.False((attributes & FileAttributes.ReparsePoint) != 0, "Downloaded content cannot redirect outside the owned root.");
            if ((attributes & FileAttributes.Directory) != 0) files.AddRange(OwnedFiles(entry));
            else files.Add(entry);
        }
        return files;
    }

    [WpfFact(Timeout = 15 * 60 * 1000)]
    public async Task E2E_Select_Game_Browse_Detail_Download_Lands()
    {
        var sourceExe = Environment.GetEnvironmentVariable("SWDM2_APP_EXE");
        Assert.False(string.IsNullOrWhiteSpace(sourceExe), "E2E requires explicit SWDM2_APP_EXE.");

        if (UiTestHelpers.MainScreenCaptureIsBlank())
        {
            Console.WriteLine($"E2E [{T()}] ENV-DOWNGRADE: no interactive desktop; " +
                              "rerun on the desktop channel (t28/t38 gate)");
            return;
        }

        var exe = CreateOwnedPortablePayload(sourceExe!);
        var ownedRoot = Path.GetDirectoryName(exe)!;
        var contentDir = Path.Combine(ownedRoot, "steamcmd", "steamapps", "workshop", "content", "4000");
        Assert.False(Directory.Exists(Path.Combine(ownedRoot, "steamcmd")), "Payload must not include old SteamCMD or content.");
        Directory.CreateDirectory(contentDir);
        Assert.Empty(Directory.GetFileSystemEntries(contentDir));
        File.WriteAllText(Path.Combine(ownedRoot, "e2e-initial-content.txt"),
            $"checkedUtc={DateTimeOffset.UtcNow:O}\nportableMarkerPresent={File.Exists(Path.Combine(ownedRoot, "swdm2.portable"))}\ncontentRoot={contentDir}\nentryCount=0\n");
        Console.WriteLine($"E2E [{T()}] === START ownedPortableRoot={ownedRoot}; content4000InitiallyEmpty=true ===");
        using var automation = new UIA3Automation();
        Application? app = null;
        Process? launchedProcess = null;
        var failures = new List<string>();
        string? verifiedDetailTitle = null;
        Environment.SetEnvironmentVariable("SWDM2_APP_EXE", exe);
        try
        {
            app = Application.Launch(exe);
            // Retain a process handle while alive so exit status survives process teardown.
            try
            {
                launchedProcess = Process.GetProcessById(app.ProcessId);
                _ = launchedProcess.Handle;
            }
            catch (Exception ex) { Console.WriteLine($"E2E process handle unavailable: {ex.GetType().Name}"); }
            var sw = Stopwatch.StartNew();
            var window = Retry.WhileNull(
                () => automation.GetDesktop()
                    .FindFirstDescendant(cf => cf.ByAutomationId("MainShell").And(cf.ByProcessId(app.ProcessId)))?.AsWindow(),
                TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(0.2)).Result;
            sw.Stop();
            Assert.NotNull(window);
            window!.Focus();
            Console.WriteLine($"E2E [{T()}] STEP1-PASS launch+MainShell in {Elapsed(sw)}");
            Shot("01_home_sphere");

            // ---------- STEP2 设置→默认游戏→gmod→选 Garry's Mod ----------
            sw.Restart();
            if (!RealClickNav(window, "MainShell_Nav_SettingsButton",
                    "SettingsPage_Game_SearchTextBox", "2-nav-settings"))
            {
                failures.Add("STEP2: 设置页导航物理点击 3 次未路由（前台锁）");
                Console.WriteLine($"E2E [{T()}] STEP2-FAIL settings nav not routed (3 attempts)");
            }
            else
            {
                var searchBox = Retry.WhileNull(
                    () => UiTestHelpers.VisibleElement(window, "SettingsPage_Game_SearchTextBox"),
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result;
                Assert.NotNull(searchBox);
                // 物理打字验证：文本框内容==gmod 才算路由（前台锁可能吞键
                // 盘=重试打字≤3 次；zh-CN 会话默认微软拼音 IME 会把字母组合
                // 成拼音（boxText="g'mo'd")=先物理按 Shift 切英文模式=真实用户动作）
                var typedOk = false;
                for (var tAttempt = 1; tAttempt <= 3 && !typedOk; tAttempt++)
                {
                    searchBox.Focus();
                    await Task.Delay(200);
                    if (tAttempt == 1) // 切 IME 英文模式一次（Shift 按下/释放）
                    {
                        Keyboard.Press(VirtualKeyShort.SHIFT);
                        Keyboard.Release(VirtualKeyShort.SHIFT);
                        await Task.Delay(300);
                    }
                    else
                    {
                        // 未路由：清场重试（物理键全选+删除）
                        searchBox.Focus();
                        Keyboard.Press(VirtualKeyShort.CONTROL); Keyboard.Type("a");
                        Keyboard.Release(VirtualKeyShort.CONTROL);
                        Keyboard.Type(VirtualKeyShort.BACK);
                    }

                    Keyboard.Type("gmod"); // 物理键盘输入
                    await Task.Delay(400);
                    var tb = searchBox.AsTextBox();
                    var text = tb?.Text ?? "";
                    Console.WriteLine(
                        $"E2E [{T()}] STEP2a typed gmod attempt {tAttempt}: boxText=\"{text}\"");
                    typedOk = text.Contains("gmod");
                }

                Console.WriteLine($"E2E [{T()}] STEP2a typing routed={typedOk}; waiting suggestions...");
                await Task.Delay(1500); // 防抖 350ms + 请求 + 渲染
                Shot("02_gmod_suggestions");

                var suggestList = Retry.WhileNull(
                    () => window.FindFirstDescendant(cf => cf.ByAutomationId("SettingsPage_Game_SuggestionsList")),
                    TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result;
                AutomationElement? gmodItem = null;
                if (suggestList is null)
                {
                    failures.Add("STEP2: 联想列表未出现（网络/防抖）");
                    Console.WriteLine($"E2E [{T()}] STEP2-FAIL suggestions list absent");
                }
                else
                {
                    foreach (var item in suggestList.FindAllChildren())
                    {
                        var name = item.Name ?? "";
                        if (name.Contains("Garry", StringComparison.OrdinalIgnoreCase))
                        {
                            gmodItem = item;
                            break;
                        }
                    }

                    if (gmodItem is null)
                    {
                        // 证据：转储联想条目真名（排查名不对/编码/子件承载文本）
                        var names = suggestList.FindAllChildren()
                            .Select(i => i.Name ?? "(noname)").ToArray();
                        Console.WriteLine(
                            $"E2E [{T()}] STEP2-FAIL no Garry item; suggestion names=[" +
                            string.Join(" | ", names) + "]");
                        failures.Add("STEP2: 联想无 Garry's Mod 条目");
                    }
                    else
                    {
                        window.Focus();
                        // The Settings ScrollViewer may clip suggestions below the search box.
                        // Scroll with the mouse, then reacquire both item and its actual button.
                        var gmodButton = Retry.WhileNull(() =>
                        {
                            var currentList = window.FindFirstDescendant(
                                cf => cf.ByAutomationId("SettingsPage_Game_SuggestionsList"));
                            var currentItem = currentList?.FindAllChildren().FirstOrDefault(item =>
                                (item.Name ?? "").Contains("Garry", StringComparison.OrdinalIgnoreCase));
                            var button = currentItem?.FindFirstDescendant(
                                cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Button));
                            var saveFooter = window.FindFirstDescendant(cf => cf.ByAutomationId("SettingsPage_SaveButton"));
                            var safeBottom = saveFooter?.BoundingRectangle.Top - 16;
                            if (button is not null && UiTestHelpers.TryClickableBounds(button, out var buttonBounds)
                                && UiTestHelpers.TryClickableBounds(window, out var windowBounds)
                                && safeBottom is { } bottom && buttonBounds.Bottom < bottom
                                && windowBounds.Contains(buttonBounds)) return button;
                            var currentSearch = window.FindFirstDescendant(
                                cf => cf.ByAutomationId("SettingsPage_Game_SearchTextBox"));
                            if (currentSearch is not null && UiTestHelpers.TryClickableBounds(currentSearch, out var searchBounds))
                                Mouse.MoveTo(new System.Drawing.Point(searchBounds.X + searchBounds.Width / 2,
                                    Math.Min(searchBounds.Y + searchBounds.Height / 2, (safeBottom ?? searchBounds.Bottom) - 8)));
                            else if (UiTestHelpers.TryClickableBounds(window, out var scrollBounds))
                                Mouse.MoveTo(new System.Drawing.Point(scrollBounds.X + scrollBounds.Width / 2,
                                    scrollBounds.Y + scrollBounds.Height / 2));
                            else throw new InvalidOperationException("Settings window has no valid physical scroll target.");
                            Mouse.Scroll(-3); // real wheel input routed to the Settings scroll area
                            return null;
                        }, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result;
                        Assert.NotNull(gmodButton);
                        UiTestHelpers.RealClick(gmodButton); // physical click on the freshly resolved button
                        await Task.Delay(800);
                        var bound = window.FindFirstDescendant(
                            cf => cf.ByAutomationId("SettingsPage_Game_BoundDisplay"));
                        var boundText = bound?.Name ?? "(unset)";
                        Assert.Contains("Garry", boundText, StringComparison.OrdinalIgnoreCase);
                        Assert.Contains("4000", boundText);
                        Console.WriteLine(
                            $"E2E [{T()}] STEP2-PASS selected Garry's Mod, bound=\"{boundText}\" in {Elapsed(sw)}");
                        Shot("03_game_bound");
                    }
                }
            }

            // ---------- STEP3 浏览工坊→真实条目（社区 HTML 真源） ----------
            // Keep real game selection in this journey. An empty card has ChooseGame;
            // a bound card goes DownloadMod -> GameHub -> explicit SwitchGame.
            // Then physically type gmod+Enter -> GameHub's workshop section.
            sw.Restart();
            var step3Nav = RealClickNav(window, "MainShell_Nav_HomeButton",
                    "DefaultGameCard_DownloadModButton", "3a-nav-home");
            if (step3Nav)
            {
                step3Nav = UiTestHelpers.VisibleElement(window, "DefaultGameCard_ChooseGameLink") is not null
                    ? RealClickNav(window, "DefaultGameCard_ChooseGameLink",
                        "GameSelectPage_SearchBox", "3b-nav-gameselect")
                    : RealClickNav(window, "DefaultGameCard_DownloadModButton",
                        "GameHubPage_GameIdText", "3b-nav-bound-hub")
                      && RealClickNav(window, "WorkshopBrowsePage_SwitchGameButton",
                        "GameSelectPage_SearchBox", "3c-nav-gameselect");
            }
            var step3Hub = false;
            if (step3Nav)
            {
                var gsSearch = window.FindFirstDescendant(
                    cf => cf.ByAutomationId("GameSelectPage_SearchBox"));
                if (gsSearch is not null)
                {
                    gsSearch.Focus();
                    Wait.UntilInputIsProcessed();
                    Thread.Sleep(300);
                    Keyboard.Press(VirtualKeyShort.CONTROL); Keyboard.Type("a");
                    Keyboard.Release(VirtualKeyShort.CONTROL);
                    Keyboard.Type("gmod"); // 物理键盘输入（本地别名零网络命中）
                    Wait.UntilInputIsProcessed();
                    // Windows can retain a separate Chinese IME state for this
                    // newly focused field. Observed composition was "g mo d",
                    // which had not committed a SearchTerm at all.
                    var inputHint = UiTestHelpers.VisibleElement(window, "GameSelectPage_StatusHint")?.Name;
                    if (gsSearch.AsTextBox().Text != "gmod" || inputHint == "输入游戏名搜索（中英均可）")
                    {
                        Keyboard.Press(VirtualKeyShort.SHIFT); Keyboard.Release(VirtualKeyShort.SHIFT);
                        Wait.UntilInputIsProcessed();
                        Keyboard.Press(VirtualKeyShort.CONTROL); Keyboard.Press(VirtualKeyShort.KEY_A);
                        Keyboard.Release(VirtualKeyShort.KEY_A); Keyboard.Release(VirtualKeyShort.CONTROL);
                        Keyboard.Type(VirtualKeyShort.BACK);
                        Keyboard.Type("gmod");
                        Wait.UntilInputIsProcessed();
                    }
                    var typedSearch = Retry.WhileNull(() =>
                    {
                        var current = UiTestHelpers.VisibleElement(window, "GameSelectPage_SearchBox");
                        var confirm = UiTestHelpers.VisibleElement(window, "GameSelectPage_ConfirmButton");
                        return current?.AsTextBox().Text == "gmod" && confirm is not null ? current : null;
                    }, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result;
                    var observedSearch = UiTestHelpers.VisibleElement(window, "GameSelectPage_SearchBox");
                    Console.WriteLine($"E2E [{T()}] STEP3-INPUT text=\"{observedSearch?.AsTextBox().Text ?? "<absent>"}\"; hubPresent={UiTestHelpers.VisibleElement(window, "GameHubPage_WorkshopTab") is not null}");
                    Shot("04_game_select_typed");
                    Assert.NotNull(typedSearch);
                    Assert.Equal("gmod", typedSearch!.AsTextBox().Text);
                    typedSearch.Focus();
                    Wait.UntilInputIsProcessed();
                    Keyboard.Press(VirtualKeyShort.RETURN);
                    Keyboard.Release(VirtualKeyShort.RETURN);
                    step3Hub = Retry.WhileNull(
                        () => window.FindFirstDescendant(
                            cf => cf.ByAutomationId("GameHubPage_WorkshopTab")),
                        TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(0.5)).Result is not null;
                }
            }
            if (!step3Nav || !step3Hub)
            {
                failures.Add("STEP3: 主页/默认卡/确认链物理输入未路由（前台锁）");
                Console.WriteLine(
                    $"E2E [{T()}] STEP3-FAIL nav chain not routed " +
                    $"(step3Nav={step3Nav} step3Hub={step3Hub})");
                Shot("04_browse_navfail");
            }
            else
            {
                var itemDetail = Retry.WhileNull(
                    () => UiTestHelpers.VisibleElement(window, "WorkshopBrowsePage_Item_DetailButton"),
                    TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(0.5)).Result;
                if (itemDetail is null)
                {
                    failures.Add("STEP3: 浏览条目未物料化（真源网络不可达）");
                    Console.WriteLine($"E2E [{T()}] STEP3-FAIL browse items not materialized (60s)");
                    Shot("04_browse_empty");
                }
                else
                {
                    // 真源证据：当前游戏/条目数/示例横幅状态（区分真源 vs fallback)
                    var gameLabel = window.FindFirstDescendant(
                        cf => cf.ByAutomationId("WorkshopBrowsePage_CurrentGameLabel"))?.Name;
                    var countLabel = window.FindFirstDescendant(
                        cf => cf.ByAutomationId("WorkshopBrowsePage_ItemCountLabel"))?.Name;
                    var sampleBanner = window.FindFirstDescendant(
                        cf => cf.ByAutomationId("WorkshopBrowsePage_SampleBanner"));
                    var sampleOn = sampleBanner is { IsEnabled: true, IsOffscreen: false };
                    Console.WriteLine(
                        $"E2E [{T()}] STEP3-CTX game=\"{gameLabel}\" count=\"{countLabel}\" " +
                        $"sampleBannerOn={sampleOn}");
                    var items = window.FindAllDescendants()
                        .Where(e => e.AutomationId == "WorkshopBrowsePage_Item_DetailButton")
                        .ToList();
                    Console.WriteLine(
                        $"E2E [{T()}] STEP3-PASS browse real items={items.Count} in {Elapsed(sw)}");
                    Shot("04_browse_real_items");

                    // ---------- STEP4 条目详情→真实标题/作者/预览 ----------
                    sw.Restart();
                    window.Focus();
                    itemDetail = Retry.WhileNull(
                        () => UiTestHelpers.VisibleElement(window, "WorkshopBrowsePage_Item_DetailButton"),
                        TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result;
                    Assert.NotNull(itemDetail);
                    UiTestHelpers.RealClick(itemDetail); // 物理点「详情」
                    var titleEl = Retry.WhileNull(
                        () => UiTestHelpers.VisibleElement(window, "ModDetailPage_TitleText"),
                        TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(0.3)).Result;
                    if (titleEl is null)
                    {
                        failures.Add("STEP4: 详情页标题未出现");
                        Console.WriteLine($"E2E [{T()}] STEP4-FAIL detail title absent");
                    }
                    else
                    {
                        // 社区回退富化=异步（v8 实测 1.7s 读到 demo 兜底，2s 后任务行
                        // 已显真名）：标题轮询 ≤10s 等「非 demo 标题」出现
                        var title = titleEl.Name;
                        var demoAt = Elapsed(sw);
                        bool UnresolvedTitle(string value) => string.IsNullOrWhiteSpace(value)
                            || value == "请选择工坊物品" || value.Contains("示例 mod") || value.Contains("Download Demo");
                        for (var i = 0; i < 20 && UnresolvedTitle(title); i++)
                        {
                            await Task.Delay(500);
                            titleEl = UiTestHelpers.VisibleElement(window, "ModDetailPage_TitleText");
                            title = titleEl?.Name ?? title;
                        }

                        // 真条目详情不应显 demo 兜底标题（v5/v6/v8 实测：富化完成后
                        // 应换真名；持久 demo=产品缺陷；瞬态 demo 已等富化消除）
                        if (UnresolvedTitle(title))
                            failures.Add($"STEP4: 真条目详情=demo 兜底标题 \"{title}\"（富化后仍 demo?)");
                        else verifiedDetailTitle = title;
                        var banner = window.FindFirstDescendant(
                            cf => cf.ByAutomationId("ModDetailPage_SampleBanner"));
                        var sampleShown = banner is { IsEnabled: true, IsOffscreen: false };
                        Console.WriteLine(
                            $"E2E [{T()}] STEP4-PASS detail title=\"{title}\" sampleBanner={sampleShown} " +
                            $"in {Elapsed(sw)} (demo at {demoAt} before enrich)");
                        // STEP4 证据：错误横幅（API 401 匿名=详情加载失败诚实态）
                        var errEl = window.FindFirstDescendant(
                            cf => cf.ByAutomationId("ModDetailPage_ErrorMessageText"));
                        Console.WriteLine(
                            $"E2E [{T()}] STEP4-CTX detail error=\"{errEl?.Name ?? "(none)"}\"");
                        Shot("05_detail_real");

                        // ---------- STEP5 下载→任务行→落盘 ----------
                        sw.Restart();
                        var downloadBtn = Retry.WhileNull(
                            () => UiTestHelpers.VisibleElement(window, "ModDetailPage_DownloadButton"),
                            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result;
                        if (downloadBtn is null)
                        {
                            failures.Add("STEP5: 详情页下载钮不可见");
                            Console.WriteLine($"E2E [{T()}] STEP5-FAIL download button absent");
                        }
                        else
                        {
                            var btnRect = downloadBtn.BoundingRectangle;
                            var winRect = window.BoundingRectangle;
                            // 按钮矩形中心是否在窗口可见区内（v3 实测按钮 y=887 落
                            // 底缘外=点击出界被任务栏吞；出界=物理 Enter 激活兜底）
                            var clickableInWindow = btnRect.Y >= winRect.Y
                                                     && btnRect.Bottom <= winRect.Bottom - 8;
                            Console.WriteLine(
                                $"E2E [{T()}] STEP5-CTX downloadBtn rect=({btnRect.X},{btnRect.Y}) " +
                                $"{btnRect.Width:F0}x{btnRect.Height:F0} enabled={downloadBtn.IsEnabled} " +
                                $"inWindow={clickableInWindow} (winBottom={winRect.Bottom:F0})");
                            window.Focus();
                            if (clickableInWindow)
                            {
                                UiTestHelpers.RealClick(downloadBtn); // 物理鼠标
                            }
                            else
                            {
                                // 物理键盘激活（真实输入口径；焦点在钮+物理 Enter)
                                downloadBtn.Focus();
                                Keyboard.Press(VirtualKeyShort.RETURN);
                                Keyboard.Release(VirtualKeyShort.RETURN);
                            }
                            Console.WriteLine($"E2E [{T()}] STEP5a clicked download (mode={(clickableInWindow ? "mouse" : "enter")})");
                            await Task.Delay(1500);
                            // 点击后副证：详情页错误/状态变化+是否自动跳下载页
                            UiTestHelpers.DumpTree(window, "e2e step5 after download click");
                            var autoNav = UiTestHelpers.VisibleElement(window,
                                "DownloadsPage_TaskList_Items");
                            Console.WriteLine(
                                $"E2E [{T()}] STEP5-CTX autoNavToDownloads={autoNav is not null}");
                            if (!RealClickNav(window, "MainShell_Nav_DownloadsButton",
                                    "DownloadsPage_TaskList_Items", "5-nav-downloads"))
                            {
                                failures.Add("STEP5: 下载页导航物理点击 3 次未路由（前台锁）");
                                Console.WriteLine($"E2E [{T()}] STEP5-FAIL downloads nav not routed");
                            }
                            else
                            {
                                try
                                {
                                    // crash-context 证据：进下载页先 dump（驱动级崩点定位）
                                    UiTestHelpers.DumpTree(window, "e2e step5 downloads page");
                                    var row = Retry.WhileNull(
                                        () => UiTestHelpers.VisibleElement(window, "DownloadsPage_TaskList_Item"),
                                        TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(0.3)).Result;
                                if (row is null)
                                {
                                    failures.Add("STEP5: 下载页任务行未出现");
                                    Console.WriteLine($"E2E [{T()}] STEP5-FAIL task row absent (30s)");
                                }
                                else
                                {
                                    Shot("06_download_row");
                                    var fileNameEl = row.FindFirstDescendant(
                                        cf => cf.ByAutomationId("DownloadsPage_TaskList_Item_FileNameText"));
                                    var fileName = fileNameEl?.Name ?? "";
                                    Assert.False(string.IsNullOrWhiteSpace(verifiedDetailTitle), "A real detail title must resolve before downloading.");
                                    Assert.Equal(verifiedDetailTitle, fileName);
                                    Assert.False(string.IsNullOrWhiteSpace(fileName), "The actual download task must expose its title.");
                                    Console.WriteLine(
                                        $"E2E [{T()}] STEP5-PASS task row appeared, file=\"{fileName}\" in {Elapsed(sw)}");

                                    // 等完成（≤10min,steamcmd 匿名下载）
                                    sw.Restart();
                                    string lastState = "?";
                                    var done = false;
                                    string? waitFailure = null;
                                    while (sw.Elapsed < TimeSpan.FromMinutes(10))
                                    {
                                        if (ProcessEvidence(launchedProcess, out var processState))
                                        {
                                            waitFailure = $"应用进程已退出 after {Elapsed(sw)}; {processState}";
                                            break;
                                        }
                                        var rowCur = Retry.WhileNull(
                                            () => UiTestHelpers.VisibleElement(window, "DownloadsPage_TaskList_Item"),
                                            TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(0.5)).Result;
                                        if (rowCur is null)
                                        {
                                            var exited = ProcessEvidence(launchedProcess, out processState);
                                            waitFailure = exited
                                                ? $"应用进程已退出 after {Elapsed(sw)}; {processState}"
                                                : $"任务行消失 after {Elapsed(sw)} (5s reacquire exhausted); {processState}";
                                            break;
                                        }
                                        var stateEl = rowCur.FindFirstDescendant(
                                            cf => cf.ByAutomationId("DownloadsPage_TaskList_Item_StateText"));
                                        lastState = stateEl?.Name ?? lastState;
                                        if (lastState == "完成") { done = true; break; }

                                        if (lastState == "失败" || lastState == "已取消")
                                        {
                                            waitFailure = $"下载终态={lastState} after {Elapsed(sw)}";
                                            break;
                                        }

                                        await Task.Delay(2000);
                                    }

                                    Console.WriteLine(
                                        $"E2E [{T()}] STEP5-wait done={done} state=\"{lastState}\" after {Elapsed(sw)}");
                                    if (!done)
                                    {
                                        waitFailure ??= $"下载等待达到 10min 预算 after {Elapsed(sw)}";
                                        failures.Add($"STEP5: {waitFailure}; state=\"{lastState}\"");
                                    }

                                    Shot("07_download_state");

                                    // Inspect only the completed task's real ProductPath in this fresh portable run.
                                    if (done)
                                    {
                                        var completedRow = UiTestHelpers.VisibleElement(window, "DownloadsPage_TaskList_Item");
                                        Assert.True(completedRow is not null, "Completed download row disappeared before opening completion details.");
                                        var detailsButton = completedRow!.FindFirstDescendant(
                                            cf => cf.ByAutomationId("DownloadsPage_TaskList_Item_CompletionButton"));
                                        Assert.True(detailsButton is not null, "Completed row has no completion-details button.");
                                        Console.WriteLine($"E2E [{T()}] STEP5-completion-click enabled={detailsButton!.IsEnabled}; offscreen={detailsButton.IsOffscreen}; buttonBounds={detailsButton.BoundingRectangle}; windowBounds={window.BoundingRectangle}");
                                        UiTestHelpers.RealClick(detailsButton!);
                                        var details = Retry.WhileNull(
                                            () => automation.GetDesktop().FindFirstDescendant(cf =>
                                                cf.ByProcessId(app.ProcessId).And(cf.ByName("下载完成详情")))?.AsWindow(),
                                            TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result;
                                        Assert.True(details is not null, "Completion-details dialog did not appear within 10s after one physical click; download state had already reached Completed.");
                                        string productPath;
                                        try
                                        {
                                            var texts = details!.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text))
                                                .Select(element => element.Name ?? string.Empty).ToArray();
                                            Assert.Contains(fileName, texts);
                                            productPath = Assert.Single(texts.Where(Path.IsPathFullyQualified));
                                        }
                                        finally
                                        {
                                            var close = details!.FindFirstDescendant(cf => cf.ByAutomationId("OkButton"));
                                            Assert.NotNull(close);
                                            UiTestHelpers.RealClick(close!);
                                        }
                                        var landedPath = ValidateOwnedProductPath(productPath, contentDir);
                                        var landedFiles = OwnedFiles(landedPath);
                                        Assert.NotEmpty(landedFiles);
                                        var payloadFiles = landedFiles.Where(file => !Path.GetFileName(file)
                                            .Equals(".swdm-installed.json", StringComparison.OrdinalIgnoreCase)).ToArray();
                                        Assert.NotEmpty(payloadFiles);
                                        var payloadBytes = payloadFiles.Sum(file => new FileInfo(file).Length);
                                        Assert.True(payloadBytes > 0, "An installed baseline alone is not downloaded content.");
                                        long totalBytes = 0;
                                        var manifest = new List<string> { "relativePath\tbytes\tsha256" };
                                        foreach (var file in landedFiles.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                                        {
                                            var size = new FileInfo(file).Length;
                                            using var stream = File.OpenRead(file);
                                            var hash = Convert.ToHexString(SHA256.HashData(stream));
                                            totalBytes = checked(totalBytes + size);
                                            manifest.Add($"{Path.GetRelativePath(landedPath, file)}\t{size}\t{hash}");
                                        }
                                        Assert.True(totalBytes > 0, "Completed content must contain positive bytes.");
                                        var manifestPath = Path.Combine(ownedRoot, "e2e-landed-files.tsv");
                                        File.WriteAllLines(manifestPath, manifest);
                                        Console.WriteLine($"E2E [{T()}] STEP6-PASS ProductPath={landedPath}; files={landedFiles.Count}; bytes={totalBytes}; payloadBytes={payloadBytes}; manifest={manifestPath}; initiallyEmpty=true");
                                        Shot("08_landed");
                                    }
                                }
                                }
                                catch (Exception ex)
                                {
                                    // 驱动级崩前最后证据（不可恢复的硬崩不在此.catch 范围）
                                    ProcessEvidence(launchedProcess, out var exceptionProcessState);
                                    Console.WriteLine($"E2E [{T()}] STEP5-EXC process after {Elapsed(sw)}: {exceptionProcessState}");
                                    failures.Add($"STEP5: 下载行/完成详情/落盘验证异常 after {Elapsed(sw)}; {exceptionProcessState}; {ex.GetType().Name}: {ex.Message[..Math.Min(180, ex.Message.Length)]}");
                                    Console.WriteLine(
                                        $"E2E [{T()}] STEP5-EXC {ex.GetType().Name}: " +
                                        $"{ex.Message[..Math.Min(100, ex.Message.Length)]}");
                                    Shot("07_row_exception");
                                }
                            }
                        }
                    }
                }
            }

            // ---------- 汇总 ----------
            Console.WriteLine($"E2E [{T()}] === SUMMARY failures={failures.Count} ===");
            foreach (var f in failures)
                Console.WriteLine($"E2E-FAIL {f}");
            if (failures.Count == 0)
                Console.WriteLine("E2E-PASS full journey real-input e2e complete");
            else
                Console.WriteLine("E2E-PARTIAL 部分步骤失败（已如实记录+退货归属）");
            Assert.Empty(failures);
        }
        catch
        {
            Shot("failure_before_cleanup");
            throw;
        }
        finally
        {
            // Capture natural exit status BEFORE cleanup kills a still-running app.
            ProcessEvidence(launchedProcess, out var finalProcessState);
            var evidence = $"observedUtc={DateTimeOffset.UtcNow:O}\nphase=before-cleanup\n{finalProcessState}\n";
            Console.WriteLine($"E2E [{T()}] PROCESS before-cleanup: {finalProcessState}");
            try { File.WriteAllText(Path.Combine(ownedRoot, "e2e-process-evidence.txt"), evidence); }
            catch (Exception ex) { Console.WriteLine($"E2E process evidence write unavailable: {ex.GetType().Name}"); }
            try { app?.Kill(); } catch { /* cleanup */ }
            try { launchedProcess?.Dispose(); } catch { /* diagnostic handle cleanup */ }
            Environment.SetEnvironmentVariable("SWDM2_APP_EXE", sourceExe);
        }
    }
}
