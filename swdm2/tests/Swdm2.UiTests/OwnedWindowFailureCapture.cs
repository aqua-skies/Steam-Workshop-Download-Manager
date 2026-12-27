using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Drawing.Imaging;

namespace Swdm2.UiTests;

/// <summary>HWND-rendered diagnostics only: never read desktop pixels, even when the window is occluded.</summary>
public static class OwnedWindowFailureCapture
{
    public static bool Save(string path, bool explicitAppOnly = false)
    {
        try
        {
            var application = System.Windows.Application.Current;
            var target = application is not null && !application.Dispatcher.HasShutdownStarted
                ? application.Dispatcher.Invoke(() => ResolveBounds(explicitAppOnly)) : ResolveBounds(explicitAppOnly);
            if (target is null)
            {
                Console.WriteLine("[FAIL-SHOT] unavailable: no visible test-owned window");
                return false;
            }
            // Recheck identity immediately before rendering; an HWND may have closed or been reused.
            GetWindowThreadProcessId(target.Value.Handle, out var currentPid);
            if (currentPid != target.Value.ProcessId || !IsWindowVisible(target.Value.Handle)
                || IsIconic(target.Value.Handle) || !StillOwned(currentPid, explicitAppOnly))
            {
                Console.WriteLine("[FAIL-SHOT] unavailable: test-owned window changed");
                return false;
            }
            using var image = new Bitmap(target.Value.Bounds.Width, target.Value.Bounds.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(image))
            {
                graphics.Clear(Color.Black);
                var dc = graphics.GetHdc();
                try
                {
                    // PW_RENDERFULLCONTENT asks the target HWND to draw into our memory bitmap.
                    // No screen DC, CopyFromScreen, desktop BitBlt or screenshot fallback is permitted.
                    if (!PrintWindow(target.Value.Handle, dc, 2))
                    {
                        Console.WriteLine("[FAIL-SHOT] unavailable: PrintWindow did not render");
                        return false;
                    }
                }
                finally { graphics.ReleaseHdc(dc); }
            }
            if (!HasNonUniformContent(image))
            {
                Console.WriteLine("[FAIL-SHOT] unavailable: blank or uniform window render");
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            image.Save(path, ImageFormat.Png);
            Console.WriteLine($"[FAIL-SHOT] HWND-rendered diagnostic (not desktop visibility evidence): {path}");
            return true;
        }
        catch (Exception ex)
        {
            // Capture cannot change the original test verdict; avoid logging window titles or data.
            Console.WriteLine($"[FAIL-SHOT] unavailable: {ex.GetType().Name}");
            return false;
        }
    }

    private static (IntPtr Handle, int ProcessId, Rectangle Bounds)? ResolveBounds(bool explicitAppOnly)
    {
        var target = explicitAppOnly ? IntPtr.Zero : InProcessWindow();
        if (target == IntPtr.Zero) target = ExplicitAppWindow();
        if (target == IntPtr.Zero || !IsWindowVisible(target) || IsIconic(target)
            || !GetWindowRect(target, out var bounds) || !ValidBounds(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom))
            return null;
        GetWindowThreadProcessId(target, out var pid);
        return (target, pid, Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom));
    }

    private static bool StillOwned(int pid, bool explicitAppOnly)
    {
        if (!explicitAppOnly && pid == Environment.ProcessId) return true;
        var expected = Environment.GetEnvironmentVariable("SWDM2_APP_EXE");
        if (string.IsNullOrWhiteSpace(expected) || !Path.IsPathFullyQualified(expected)
            || !Path.GetFileName(expected).Equals("Swdm2.App.exe", StringComparison.OrdinalIgnoreCase)) return false;
        using var process = Process.GetProcessById(pid);
        return MatchesExecutable(expected, process.MainModule?.FileName);
    }

    private static bool HasNonUniformContent(Bitmap image)
    {
        // WPF/GPU surfaces can return success with a black/empty image. Reject these
        // conservatively; even a nonblank render does not prove desktop visibility or motion.
        var first = image.GetPixel(0, 0).ToArgb();
        for (var y = 0; y < image.Height; y += Math.Max(1, image.Height / 64))
            for (var x = 0; x < image.Width; x += Math.Max(1, image.Width / 64))
                if (image.GetPixel(x, y).ToArgb() != first) return true;
        return false;
    }

    private static IntPtr InProcessWindow()
    {
        var application = System.Windows.Application.Current;
        if (application is null || application.Dispatcher.HasShutdownStarted) return IntPtr.Zero;
        return application.Dispatcher.Invoke(() =>
        {
            var window = application.Windows.Cast<System.Windows.Window>()
                .FirstOrDefault(w => w.IsVisible && w.IsActive && w.WindowState != System.Windows.WindowState.Minimized)
                ?? application.Windows.Cast<System.Windows.Window>()
                    .FirstOrDefault(w => w.IsVisible && w.WindowState != System.Windows.WindowState.Minimized);
            if (window is null) return IntPtr.Zero;
            var handle = new WindowInteropHelper(window).Handle;
            GetWindowThreadProcessId(handle, out var pid);
            return pid == Environment.ProcessId ? handle : IntPtr.Zero;
        });
    }

    private static IntPtr ExplicitAppWindow()
    {
        var expected = Environment.GetEnvironmentVariable("SWDM2_APP_EXE");
        if (string.IsNullOrWhiteSpace(expected) || !Path.IsPathFullyQualified(expected)
            || !Path.GetFileName(expected).Equals("Swdm2.App.exe", StringComparison.OrdinalIgnoreCase))
            return IntPtr.Zero;
        // Query only the explicitly named product; do not enumerate desktop windows or other apps.
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(expected)))
        {
            using (process)
            {
                try
                {
                    if (!MatchesExecutable(expected, process.MainModule?.FileName)) continue;
                    var handle = process.MainWindowHandle;
                    GetWindowThreadProcessId(handle, out var pid);
                    if (pid == process.Id && IsWindowVisible(handle) && !IsIconic(handle)) return handle;
                }
                catch { /* exited or inaccessible: no permission to capture this candidate */ }
            }
        }
        return IntPtr.Zero;
    }

    public static bool MatchesExecutable(string? expected, string? actual)
        => !string.IsNullOrWhiteSpace(expected) && !string.IsNullOrWhiteSpace(actual)
           && Path.IsPathFullyQualified(expected) && Path.IsPathFullyQualified(actual)
           && string.Equals(Path.GetFullPath(expected), Path.GetFullPath(actual), StringComparison.OrdinalIgnoreCase);

    public static bool ValidBounds(int left, int top, int right, int bottom)
        => (long)right - left is > 0 and <= 32768 && (long)bottom - top is > 0 and <= 32768;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr handle, IntPtr dc, uint flags);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr handle, out NativeRect rectangle);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out int processId);
}
