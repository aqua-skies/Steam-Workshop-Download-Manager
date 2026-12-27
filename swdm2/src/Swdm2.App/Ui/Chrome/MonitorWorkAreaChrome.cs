using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Swdm2.App.Ui.Chrome;

/// <summary>Keep the custom chrome inside the current monitor's usable desktop.</summary>
internal static class MonitorWorkAreaChrome
{
    private const int GetMinMaxInfo = 0x0024;
    private const uint MonitorDefaultToNearest = 2;

    internal static void Attach(Window window)
    {
        HwndSource? source = null;
        window.SourceInitialized += OnSourceInitialized;
        window.Closed += OnClosed;

        void OnSourceInitialized(object? sender, EventArgs args)
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
            source?.AddHook(WndProc);
        }

        void OnClosed(object? sender, EventArgs args)
        {
            source?.RemoveHook(WndProc);
            source = null;
            window.SourceInitialized -= OnSourceInitialized;
            window.Closed -= OnClosed;
        }

        IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != GetMinMaxInfo || lParam == IntPtr.Zero) return IntPtr.Zero;
            var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
            var bounds = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref bounds)) return IntPtr.Zero;

            var info = Marshal.PtrToStructure<MinMaxInfo>(lParam);
            ApplyWorkArea(ref info, bounds.Monitor, bounds.Work);
            // MINMAXINFO and monitor rectangles are physical pixels. Only WPF's DIP
            // minimum needs conversion, using this window's current DPI on each query.
            var transform = source?.CompositionTarget?.TransformToDevice;
            var minimum = MinimumTrackSize(window.MinWidth, window.MinHeight,
                transform?.M11 ?? 1, transform?.M22 ?? 1);
            info.MinTrackSize.X = Math.Max(info.MinTrackSize.X, minimum.X);
            info.MinTrackSize.Y = Math.Max(info.MinTrackSize.Y, minimum.Y);
            Marshal.StructureToPtr(info, lParam, false);
            handled = true;
            return IntPtr.Zero;
        }
    }

    internal static void ApplyWorkArea(ref MinMaxInfo info, NativeRect monitor, NativeRect work)
    {
        info.MaxPosition = new NativePoint { X = work.Left - monitor.Left, Y = work.Top - monitor.Top };
        info.MaxSize = new NativePoint { X = work.Right - work.Left, Y = work.Bottom - work.Top };
    }

    internal static NativePoint MinimumTrackSize(double width, double height, double scaleX, double scaleY)
        => new() { X = (int)Math.Ceiling(width * scaleX), Y = (int)Math.Ceiling(height * scaleY) };

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MinMaxInfo
    {
        public NativePoint Reserved, MaxSize, MaxPosition, MinTrackSize, MaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor, Work;
        public uint Flags;
    }
}
