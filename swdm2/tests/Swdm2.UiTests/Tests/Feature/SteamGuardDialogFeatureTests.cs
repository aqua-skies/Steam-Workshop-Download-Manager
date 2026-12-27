using System.IO;
using System.Runtime.InteropServices;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.UIA3;
using Swdm2.UiTests.Tests.Smoke;
using Xunit;

namespace Swdm2.UiTests.Tests.Feature;

/// <summary>
/// D4.1 #23 Steam Guard 收码弹窗（P1/Feature 套件）：
/// 触发=SWDM2_TEST_2FA 环境容忍门（AppHost 桩登录首次拒认证→2FA 弹窗链路；
/// 桩仅替换 SteamKit 真链的登录结果，弹窗/模态/键盘输入/主窗口阻塞全真）。
///
/// 断言契约（t3 §4.2 #23):
/// - 同进程弹窗真实模态阻塞主窗口（原生 owner 禁用+owner 链+IsModal；UIA state 留痕）
/// - 真实键盘输入验证码（Keyboard.Type 物理按键）→ CodeBox 文本断言
/// - 真实回车确定（RealActivateByKey)→ 弹窗关闭，主窗口恢复交互（Ready)
/// 沙箱 headless：输入不路由→ENV-DOWNGRADE Layer 1（元素契约+树转储）+桌面复跑（同 t28 门）。
/// </summary>
public sealed class SteamGuardDialogFeatureTests
{
    private const string GuardCode = "481516";

    [WpfFact]
    public void P1_23_Guard_Dialog_Modal_Blocked_And_Typed_Code_Enter()
    {
        var exe = UiTestHelpers.ResolveAppExe();
        Assert.True(File.Exists(exe), $"app exe missing (build App first): {exe}");

        var blankCapture = UiTestHelpers.MainScreenCaptureIsBlank();
        var prev = Environment.GetEnvironmentVariable("SWDM2_TEST_2FA");
        Environment.SetEnvironmentVariable("SWDM2_TEST_2FA", "1");

        Application? app = null;
        try
        {
            using var automation = new UIA3Automation();
            app = Application.Launch(exe);

            var mainWindow = Retry.WhileNull(
                () => automation.GetDesktop()
                    .FindFirstDescendant(cf => cf.ByAutomationId("MainShell").And(cf.ByProcessId(app.ProcessId)))?.AsWindow(),
                TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result;
            Assert.NotNull(mainWindow);

            var dialog = Retry.WhileNull(
                () => automation.GetDesktop()
                    .FindFirstDescendant(cf => cf.ByAutomationId("SteamGuardDialog").And(cf.ByProcessId(app.ProcessId)))?.AsWindow(),
                TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(0.25)).Result;
            Assert.NotNull(dialog); // 2FA 回调链路触发：弹窗出现
            WriteModalDiagnostics(mainWindow!, dialog!, app.ProcessId);

            // Layer 1：保留表契约（t3 §3.2)
            var codeBox = dialog!.FindFirstDescendant(cf => cf.ByAutomationId("SteamGuardDialog_CodeBox_Input"));
            Assert.NotNull(codeBox);
            var confirm = dialog.FindFirstDescendant(cf => cf.ByAutomationId("SteamGuardDialog_ConfirmButton"));
            Assert.NotNull(confirm);
            var cancel = dialog.FindFirstDescendant(cf => cf.ByAutomationId("SteamGuardDialog_CancelButton"));
            Assert.NotNull(cancel);

            // The Windows provider reported Running for a disabled owned main HWND
            // while the dialog reported IsModal=true (guard-modal-diagnostic-nov24i-runtime.log).
            // Verify native blocking AND ownership AND the dialog's modal contract;
            // Running alone is never treated as evidence of successful modality.
            AssertStrictModalOwnership(mainWindow!, dialog, app.ProcessId);

            if (blankCapture)
            {
                UiTestHelpers.DumpTree(mainWindow!, "env-downgrade: guard dialog input not routed");
                Console.WriteLine("ENV-DOWNGRADE: Steam Guard 对话框 Layer 1 契约通过；真实键盘输入层桌面复跑");
                return;
            }

            // Layer 2：真实键盘输入验证码（#23)
            dialog.Focus();
            UiTestHelpers.RealClick(codeBox!);
            codeBox!.Focus();
            Wait.UntilInputIsProcessed();
            Keyboard.Type(GuardCode);
            Wait.UntilInputIsProcessed();
            // SendInput completion is not the same as the target dispatcher having
            // applied every text event. Observe the exact value without retyping,
            // truncating the expected code or changing the application control.
            Retry.WhileFalse(() => codeBox!.AsTextBox().Text == GuardCode,
                TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(50));
            Assert.Equal(GuardCode, codeBox!.AsTextBox().Text);

            // 真实回车确定（物理 RETURN）
            UiTestHelpers.RealActivateByKey(confirm!);

            // 弹窗关闭+主窗口恢复交互（模态解除）
            var closed = Retry.WhileNull(
                () => automation.GetDesktop()
                    .FindFirstDescendant(cf => cf.ByAutomationId("SteamGuardDialog").And(cf.ByProcessId(app.ProcessId))) is null
                    ? (bool?)true : null,
                TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(0.2)).Result;
            Assert.True(closed ?? false, "Steam Guard 弹窗未在回车后关闭");

            Assert.True(IsWindowEnabled(mainWindow!.Properties.NativeWindowHandle.Value),
                "弹窗关闭后原生主窗口仍被禁用");
            Assert.False(IsMainBlocked(mainWindow!, dialog), "弹窗关闭后主窗口仍处于模态阻塞");
        }
        finally
        {
            try { app?.Kill(); } catch { }
            Environment.SetEnvironmentVariable("SWDM2_TEST_2FA", prev);
        }
    }

    private static void AssertStrictModalOwnership(Window main, Window dialog, int processId)
    {
        Assert.Equal(processId, main.Properties.ProcessId.Value);
        Assert.Equal(processId, dialog.Properties.ProcessId.Value);
        var mainHandle = main.Properties.NativeWindowHandle.Value;
        var dialogHandle = dialog.Properties.NativeWindowHandle.Value;
        Assert.NotEqual(IntPtr.Zero, mainHandle);
        Assert.NotEqual(IntPtr.Zero, dialogHandle);
        Assert.NotEqual(mainHandle, dialogHandle);
        Assert.False(IsWindowEnabled(mainHandle), "模态弹窗显示期间原生主窗口必须被禁用");
        Assert.Equal(mainHandle, GetWindow(dialogHandle, 4));
        Assert.True(dialog.Patterns.Window.TryGetPattern(out var pattern) && pattern is not null,
            "对话框必须提供WindowPattern以验证IsModal");
        Assert.True(pattern!.IsModal.Value, "对话框必须为真实模态窗口");
    }

    private static void WriteModalDiagnostics(Window main, Window dialog, int processId)
    {
        var mainHandle = main.Properties.NativeWindowHandle.Value;
        var dialogHandle = dialog.Properties.NativeWindowHandle.Value;
        var nativeOwner = GetWindow(dialogHandle, 4); // GW_OWNER
        Console.WriteLine($"[GUARD-MODAL] appPid={processId}; mainPid={main.Properties.ProcessId.Value}; dialogPid={dialog.Properties.ProcessId.Value}; mainHwnd=0x{mainHandle.ToInt64():X}; dialogHwnd=0x{dialogHandle.ToInt64():X}; nativeMainEnabled={IsWindowEnabled(mainHandle)}; dialogOwnerHwnd=0x{nativeOwner.ToInt64():X}; ownerMatchesMain={nativeOwner == mainHandle}");
        foreach (var pair in new[] { (Name: "main", Window: main), (Name: "dialog", Window: dialog) })
        {
            try
            {
                var pattern = pair.Window.Patterns.Window;
                if (pattern.TryGetPattern(out var wp) && wp is not null)
                    Console.WriteLine($"[GUARD-MODAL] {pair.Name} interactionState={wp.WindowInteractionState.Value}; isModal={wp.IsModal.Value}");
                else Console.WriteLine($"[GUARD-MODAL] {pair.Name} WindowPattern unavailable");
            }
            catch (Exception ex) { Console.WriteLine($"[GUARD-MODAL] {pair.Name} patternError={ex.GetType().Name}"); }
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr hWnd, uint command);

/// <summary>附加 UIA 状态检查；真实阻塞由原生禁用与 owner 链联合验证。</summary>
    private static bool IsMainBlocked(Window mainWindow, Window dialog)
    {
        try
        {
            var pattern = mainWindow.Patterns.Window;
            if (pattern is null || !pattern.TryGetPattern(out var wp) || wp is null)
                return false;
            return wp.WindowInteractionState.Value == WindowInteractionState.BlockedByModalWindow;
        }
        catch
        {
            return false; // UIA 提供器不支持=降级取证（不判失败）
        }
    }
}
