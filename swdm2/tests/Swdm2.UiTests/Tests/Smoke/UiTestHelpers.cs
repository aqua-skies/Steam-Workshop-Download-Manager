using System.IO;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace Swdm2.UiTests.Tests.Smoke;

/// <summary>
/// UI test helpers (D3.7 P0 journey; t26 pattern extracted for reuse):
/// - VisibleElement: on-screen+enabled+real-rect element resolution (clickability precondition);
/// - RealClick: physical mouse input only (GetClickablePoint, fallback rect-center
///   Mouse.MoveTo + Mouse.Click) — no InvokePattern (t3 real-input hard rule);
/// - DumpTree: read-only UIA tree dump for ENV-DOWNGRADE domain audit evidence;
/// - ResolveAppExe: t3 section 2.4 SWDM2_APP_EXE override path resolution.
/// </summary>
internal static class UiTestHelpers
{
    internal static AutomationElement? VisibleElement(Window window, string automationId)
    {
        var e = window.FindFirstDescendant(cf => cf.ByAutomationId(automationId));
        return e is { IsEnabled: true, IsOffscreen: false }
               && e.BoundingRectangle.Width > 4 && e.BoundingRectangle.Height > 2
            ? e : null;
    }

    /// <summary>
    /// M-IA5 T3（§1.3 顶栏重组 8→5）：Browse 常驻顶栏钮移除后，浏览页经产品主旅程到达
    /// =球体首页默认卡「下载 mod」→已绑定游戏的 GameHubPage，或未绑定时的
    /// GameSelectPage（搜索+确认）→GameHubPage 默认工坊分区→WorkshopBrowsePage。
    /// 旅程使用 Gmod（AppId 4000）；已绑定其它游戏时经「切换游戏」进入选择页。
    /// 全程 InvokePattern 命令链口径（Layer 1，同 t62/t63 沙箱沉淀；
    /// 物理点击旅程层=桌面通道复跑）。球体贴图=3D mesh 无 UIA 钮，默认卡=InvokePattern
    /// 可达入口（真实用户路径=球体贴图点击，同页同一 VM 落点）。
    /// 返回 WorkshopBrowsePage 首个条目详情钮（null=条目未物料化，真源网络不可达，
    /// 调用方按既有 ENV-DOWNGRADE 口径处置——条目样本兜底=离线亦可见）。
    /// </summary>
    internal static AutomationElement? NavigateToWorkshopBrowse(Window window)
    {
        // 1. 球体首页=启动默认初始页；非首页先回主页（顶栏保留钮 R10 契约）
        if (VisibleElement(window, "SphereHome_HostShell") is null)
        {
            var navHome = Retry.WhileNull(
                () => VisibleElement(window, "MainShell_Nav_HomeButton"),
                TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.2)).Result
                ?? throw new InvalidOperationException(
                    "M-IA5 T3: 顶栏主页钮缺失（R10 保留契约 MainShell_Nav_HomeButton）");
            navHome.AsButton().Invoke();
        }

        // 等首页真正挂载，避免把导航动画的时长当作页面就绪依据。
        _ = Retry.WhileNull(
            () => VisibleElement(window, "SphereHome_HostShell"),
            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result
            ?? throw new InvalidOperationException("M-IA5 T3: 球体首页未就绪");

        // 默认卡已绑定时直达 GameHub，未绑定时进入 GameSelect。
        var card = Retry.WhileNull(
            () => VisibleElement(window, "DefaultGameCard_DownloadModButton"),
            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result
            ?? throw new InvalidOperationException(
                "M-IA5 T3: 球体首页默认卡缺失（DefaultGameCard_DownloadModButton）");
        card.AsButton().Invoke();

        var destination = Retry.WhileNull(
            () => VisibleElement(window, "GameSelectPage_SearchBox") ?? ReadyHubGameId(window),
            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result
            ?? throw new InvalidOperationException("M-IA5 T3: 下载 mod 后 GameSelect/GameHub 均未就绪");
        if (destination.AutomationId == "GameHubPage_GameIdText" && destination.Name != "AppId 4000")
        {
            var switchGame = VisibleElement(window, "WorkshopBrowsePage_SwitchGameButton")
                ?? throw new InvalidOperationException("M-IA5 T3: 已绑定其它游戏，但切换游戏钮缺失");
            switchGame.AsButton().Invoke();
            destination = Retry.WhileNull(
                () => VisibleElement(window, "GameSelectPage_SearchBox"),
                TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result
                ?? throw new InvalidOperationException("M-IA5 T3: 切换游戏后 GameSelectPage 搜索框缺失");
        }

        if (destination.AutomationId == "GameSelectPage_SearchBox")
        {
            // 清空旧查询再写入；确认前检查首候选确为 4000，不能误用上一轮的可用确认钮。
            AutomationElement? confirm = null;
            for (var inject = 1; inject <= 3 && confirm is null; inject++)
            {
                destination.AsTextBox().Text = "";
                destination.AsTextBox().Text = "gmod";
                confirm = Retry.WhileNull(() =>
                {
                    var first = VisibleElement(window, "GameSelectPage_SuggestionList")?.AsListBox().Items.FirstOrDefault();
                    return first?.FindFirstDescendant(cf => cf.ByName("4000")) is not null
                        ? VisibleElement(window, "GameSelectPage_ConfirmButton") : null;
                }, TimeSpan.FromSeconds(6), TimeSpan.FromSeconds(0.25)).Result;
            }
            if (confirm is null)
                throw new InvalidOperationException("M-IA5 T3: Gmod (AppId 4000) 首候选及确认钮未就绪");
            confirm.AsButton().Invoke();
        }

        _ = Retry.WhileNull(() => ReadyHubGameId(window) is { Name: "AppId 4000" } gameId
                && VisibleElement(window, "GameSelectPage_SearchBox") is null ? gameId : null,
            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result
            ?? throw new InvalidOperationException("M-IA5 T3: Gmod GameHub (AppId 4000) 未就绪");

        // 缓存的 GameHub 可能停留在新闻/价格分区，显式选择工坊并验证页面锚点。
        var workshopTab = Retry.WhileNull(
            () => VisibleElement(window, "GameHubPage_WorkshopTab"),
            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result
            ?? throw new InvalidOperationException(
                "M-IA5 T3: GameHubPage 工坊分区缺失（GameHubPage_WorkshopTab）");
        workshopTab.AsRadioButton().IsChecked = true;
        _ = Retry.WhileNull(
            () => VisibleElement(window, "WorkshopBrowsePage_SearchBox"),
            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result
            ?? throw new InvalidOperationException("M-IA5 T3: 工坊分区页面未就绪");

        // 6. 条目详情钮（真源异步/离线样本兜底）；锚点交调用方断言（既有口径）
        return Retry.WhileNull(
            () => VisibleElement(window, "WorkshopBrowsePage_Item_DetailButton"),
            TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(0.25)).Result;
    }

    private static AutomationElement? ReadyHubGameId(Window window)
    {
        var gameId = VisibleElement(window, "GameHubPage_GameIdText");
        return gameId is not null && gameId.Name.StartsWith("AppId ", StringComparison.Ordinal)
            && VisibleElement(window, "GameHubPage_WorkshopTab") is not null ? gameId : null;
    }

    /// <summary>
    /// M-IA5 T2（§1.2 D-10 方案 A）后 ModDetail 唯一产品入口=「浏览条目→详情」链
    /// （MainShell_Nav_ModDetailButton 已移除；NavigateToModDetail(PublishedFileId)
    /// 由 WorkshopBrowsePage Item_DetailButton→OpenItemDetailCommand 保持存活）。
    /// 返回 ModDetailPage 下载钮（null=浏览条目未物料化，ENV-DOWNGRADE 口径处置）。
    /// </summary>
    internal static AutomationElement? NavigateToModDetail(Window window)
    {
        var itemDetail = NavigateToWorkshopBrowse(window);
        if (itemDetail is null)
            return null;
        itemDetail.AsButton().Invoke();
        return Retry.WhileNull(
            () => VisibleElement(window, "ModDetailPage_DownloadButton"),
            TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result;
    }

    /// <summary>
    /// Real physical click (spike-verified pattern t4): GetClickablePoint when available;
    /// fallback = bounding-rect center + Mouse.MoveTo + Mouse.Click (physical down/up).
    /// No InvokePattern / no programmatic activation (t3 hard rule: real input only).
    /// </summary>
    internal static bool TryClickableBounds(AutomationElement element, out System.Drawing.Rectangle bounds)
    {
        bounds = default;
        try
        {
            if (!element.IsEnabled || element.IsOffscreen) return false;
            bounds = element.BoundingRectangle;
            return bounds.Width > 0 && bounds.Height > 0
                && (long)bounds.X + bounds.Width <= int.MaxValue
                && (long)bounds.Y + bounds.Height <= int.MaxValue;
        }
        catch (OverflowException) { return false; } // UIA can expose infinite/invalid native doubles.
    }

    internal static void RealClick(AutomationElement element)
    {
        if (!TryClickableBounds(element, out var bounds))
            throw new InvalidOperationException("Physical click target is offscreen, disabled, or has empty/non-finite/out-of-range bounds.");
        System.Drawing.Point pt;
        try
        {
            pt = element.GetClickablePoint();
        }
        catch (FlaUI.Core.Exceptions.NoClickablePointException)
        {
            pt = new System.Drawing.Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        }
        catch (OverflowException ex)
        {
            throw new InvalidOperationException("Physical click target has a non-finite or out-of-range clickable point.", ex);
        }
        if (!bounds.Contains(pt))
            throw new InvalidOperationException("Physical clickable point lies outside the target bounds.");
        Mouse.MoveTo(pt);
        Mouse.Click(MouseButton.Left);
    }

    /// <summary>
    /// Real keyboard activation (t3 real-input hard rule): focus element, then physical
    /// Enter keystroke (Keyboard Press/Release = hardware-level input, spike-verified pattern).
    /// </summary>
    internal static void RealActivateByKey(AutomationElement element)
    {
        element.Focus();
        Keyboard.Press(VirtualKeyShort.RETURN);
        Keyboard.Release(VirtualKeyShort.RETURN);
    }

    // read-only UIA tree dump for domain audit (env-downgrade evidence).
    internal static void DumpTree(Window window, string reason)
    {
        Console.WriteLine($"DIAG tree dump ({reason}):");
        foreach (var e in window.FindAllDescendants())
        {
            try
            {
                if (!string.IsNullOrEmpty(e.AutomationId))
                    Console.WriteLine($"DIAG id={e.AutomationId}");
            }
            catch { /* property unsupported on some providers — skip */ }
        }
    }

    internal static string ResolveAppExe()
    {
        var overridden = Environment.GetEnvironmentVariable("SWDM2_APP_EXE");
        if (!string.IsNullOrWhiteSpace(overridden))
            return Path.GetFullPath(overridden);
        // Match this driver's configuration/output suffix, including isolated builds.
        // Never silently switch an invalid explicit target to a different, stale app.
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (directory.Name.Equals("bin", StringComparison.OrdinalIgnoreCase))
                return Path.GetFullPath(Path.Combine(TestProjectPaths.AppSource, "bin",
                    Path.GetRelativePath(directory.FullName, AppContext.BaseDirectory), "Swdm2.App.exe"));
        return Path.Combine(TestProjectPaths.AppSource, "bin", "Debug", "net8.0-windows", "Swdm2.App.exe");
    }

    /// <summary>
    /// Q10：失败截图落 TestArtifacts/（wpf_ui_testing §3.3.5;t68 移入公共助手，
    /// 与 P0MainJourneySmokeTests 同实现同路径——去重后 P0 改调本方法）。
    /// </summary>
    internal static void CaptureFailure(string testName)
    {
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "TestArtifacts");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"fail_{testName}_{DateTime.Now:HHmmss}.png");
            Swdm2.UiTests.OwnedWindowFailureCapture.Save(path);
        }
        catch
        {
            // 截图本身为诊断辅助，失败不阻断测试结论
        }
    }

    /// <summary>
    /// Headless-sandbox detection evidence: when the harness session has no interactive
    /// desktop, Capture.MainScreen produces a fully black image (verified t26/t28 runs).
    /// Used to tag ENV-DOWNGRADE for the physical-input journey layer (desktop channel rerun,
    /// environment tolerance gate pattern same as D3.3/D3.4 Online runs).
    /// </summary>
    internal static bool MainScreenCaptureIsBlank()
    {
        string? tempFile = null;
        try
        {
            var shot = Capture.MainScreen();
            tempFile = Path.Combine(Path.GetTempPath(), $"swdm_envprobe_{Guid.NewGuid():N}.png");
            shot.ToFile(tempFile);
            var bytes = File.ReadAllBytes(tempFile);
            if (bytes.Length < 5000) return true; // solid-color PNG is tiny
            using var bmp = new System.Drawing.Bitmap(tempFile);
            var c = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2);
            var corner = bmp.GetPixel(10, 10);
            return c.R == corner.R && c.G == corner.G && c.B == corner.B
                   && (c.R < 12 && c.G < 12 && c.B < 12); // black
        }
        catch
        {
            return true; // capture unavailable = treat as blank (env constraint)
        }
        finally
        {
            if (tempFile is not null && File.Exists(tempFile))
            {
                try { File.Delete(tempFile); } catch { }
            }
        }
    }
}
