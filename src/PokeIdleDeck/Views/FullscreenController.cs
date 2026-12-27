using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using PokeIdleDeck.Models;

namespace PokeIdleDeck.Views;

internal sealed class FullscreenController(Window window)
{
    private Rect _bounds;
    private WindowState _state, _beforeMinimize;
    public bool Active { get; private set; }

    public WindowPlacement? CapturePlacement()
    {
        // F11 temporarily replaces the normal window with a monitor-sized surface.
        var bounds = Active ? _bounds : window.RestoreBounds;
        if (bounds.IsEmpty || !double.IsFinite(bounds.X + bounds.Y + bounds.Width + bounds.Height)) return null;
        var dpi = VisualTreeHelper.GetDpi(window);
        var state = Active ? _state : window.WindowState == WindowState.Minimized ? _beforeMinimize : window.WindowState;
        return new WindowPlacement(
            (int)Math.Round(bounds.Left * dpi.DpiScaleX), (int)Math.Round(bounds.Top * dpi.DpiScaleY),
            (int)Math.Round(bounds.Width * dpi.DpiScaleX), (int)Math.Round(bounds.Height * dpi.DpiScaleY),
            state == WindowState.Maximized, Active);
    }

    public void RememberState()
    {
        if (window.WindowState != WindowState.Minimized) _beforeMinimize = window.WindowState;
    }

    public void RestorePlacement(WindowPlacement placement)
    {
        if (!placement.IsValid) return;
        var region = new NativeRect
        {
            Left = placement.Left, Top = placement.Top,
            Right = placement.Left + placement.Width, Bottom = placement.Top + placement.Height
        };
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfoW(MonitorFromRect(ref region, 2), ref info)) return;
        var work = info.WorkArea;
        var dpi = VisualTreeHelper.GetDpi(window);
        var fit = placement.Fit(work.Left, work.Top, work.Right, work.Bottom,
            (int)Math.Ceiling(window.MinWidth * dpi.DpiScaleX), (int)Math.Ceiling(window.MinHeight * dpi.DpiScaleY));

        // Set the restorable rectangle on the intended monitor before maximizing.
        const uint noActivateOrZOrder = 0x0010 | 0x0004;
        var handle = new WindowInteropHelper(window).Handle;
        if (SetWindowPos(handle, 0, fit.Left, fit.Top, fit.Width, fit.Height, noActivateOrZOrder) && fit.Maximized)
            window.WindowState = WindowState.Maximized;
    }

    // WindowChrome extends the WPF client into the invisible resize frame. Measure
    // its actual overhang in window coordinates, including this monitor's DPI.
    public Thickness MaximizedPadding()
    {
        if (window.WindowState != WindowState.Maximized || !window.IsLoaded ||
            !TryGetMonitor(new WindowInteropHelper(window).Handle, out var info)) return default;

        var work = info.WorkArea;
        var start = window.PointFromScreen(new Point(work.Left, work.Top));
        var end = window.PointFromScreen(new Point(work.Right, work.Bottom));
        return new Thickness(Math.Max(0, start.X), Math.Max(0, start.Y),
            Math.Max(0, window.ActualWidth - end.X), Math.Max(0, window.ActualHeight - end.Y));
    }

    private static bool TryGetMonitor(nint handle, out MonitorInfo info)
    {
        info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        return GetMonitorInfoW(MonitorFromWindow(handle, 2), ref info);
    }

    public void Toggle()
    {
        if (Active)
        {
            window.WindowStyle = WindowStyle.SingleBorderWindow;
            window.ResizeMode = ResizeMode.CanResize;
            window.Left = _bounds.Left;
            window.Top = _bounds.Top;
            window.Width = _bounds.Width;
            window.Height = _bounds.Height;
            window.WindowState = _state;
            Active = false;
            return;
        }

        var handle = new WindowInteropHelper(window).Handle;
        if (!TryGetMonitor(handle, out var info)) return;
        _bounds = window.RestoreBounds;
        _state = window.WindowState;
        window.WindowState = WindowState.Normal;
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = ResizeMode.NoResize;
        Active = true;
        var screen = info.Screen;
        if (!SetWindowPos(handle, 0, screen.Left, screen.Top, screen.Right - screen.Left,
                screen.Bottom - screen.Top, 0x0004)) Toggle();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Screen, WorkArea;
        public int Flags;
    }

    [DllImport("user32.dll")]
    private static extern nint MonitorFromWindow(nint handle, uint flags);
    [DllImport("user32.dll")]
    private static extern nint MonitorFromRect(ref NativeRect rect, uint flags);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);
}
