using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PokeIdleDeck.Views;

internal sealed class FullscreenController(Window window)
{
    private Rect _bounds;
    private WindowState _state;
    public bool Active { get; private set; }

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
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);
}
