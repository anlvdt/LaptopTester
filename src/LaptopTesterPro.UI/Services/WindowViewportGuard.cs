using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using LaptopTesterPro.UI.Views;

namespace LaptopTesterPro.UI.Services;

/// <summary>
/// Keeps secondary windows inside the usable area of their current monitor.
/// Bounds are converted from physical pixels to WPF DIPs, so the same dialog
/// remains usable at 100%, 125%, 150%, and 175% display scaling.
/// </summary>
internal static class WindowViewportGuard
{
    private const uint MonitorDefaultToNearest = 2;
    private static bool _registered;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(
            typeof(Window),
            FrameworkElement.LoadedEvent,
            new RoutedEventHandler(OnWindowLoaded));
    }

    private static void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not Window window
            || window is MainWindow
            || window is FullScreenTestWindow)
            return;

        try
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;

            var monitor = MonitorFromWindow(handle, MonitorDefaultToNearest);
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return;

            var dpi = VisualTreeHelper.GetDpi(window);
            var maxWidth = Math.Max(320, (info.Work.Right - info.Work.Left) / dpi.DpiScaleX - 24);
            var maxHeight = Math.Max(240, (info.Work.Bottom - info.Work.Top) / dpi.DpiScaleY - 24);

            window.MaxWidth = Math.Min(window.MaxWidth, maxWidth);
            window.MaxHeight = Math.Min(window.MaxHeight, maxHeight);
            if (window.MinWidth > maxWidth) window.MinWidth = maxWidth;
            if (window.MinHeight > maxHeight) window.MinHeight = maxHeight;
            if (!double.IsNaN(window.Width) && window.Width > maxWidth) window.Width = maxWidth;
            if (!double.IsNaN(window.Height) && window.Height > maxHeight) window.Height = maxHeight;
        }
        catch
        {
            // Layout protection is fail-soft; a dialog must still be allowed to open.
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public RectNative Monitor;
        public RectNative Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
