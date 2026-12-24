using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Shell;

namespace Orpheus;

public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorInfo { public int Size; public Bounds Screen, Work; public uint Flags; }
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window, out Bounds rect);
    WindowChrome? previousChrome;
    Rect restoreBounds;
    int screenWidth, screenHeight;
    double zoom = 1;
    bool fill = true;
    void Fullscreen()
    {
        if (!Video.IsVisible) return;
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!full)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref info)) return;
            var screen = info.Screen;
            screenWidth = screen.Right - screen.Left; screenHeight = screen.Bottom - screen.Top;
            before = WindowState;
            restoreBounds = RestoreBounds;
            previousChrome = WindowChrome.GetWindowChrome(this);
            full = true; fill = prefs.GetValueOrDefault("fill") != "off"; zoom = 1;
            WindowState = WindowState.Normal;
            WindowChrome.SetWindowChrome(this, null);
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            // A maximized WPF window can be constrained to the work area above the taskbar.
            Topmost = true;
            SetWindowPos(hwnd, -1, screen.Left, screen.Top, screenWidth, screenHeight, 0x0060);
        }
        else
        {
            full = false; Topmost = false;
            ResizeMode = ResizeMode.CanResize; WindowStyle = WindowStyle.SingleBorderWindow;
            WindowChrome.SetWindowChrome(this, previousChrome);
            Left = restoreBounds.Left; Top = restoreBounds.Top; Width = restoreBounds.Width; Height = restoreBounds.Height;
            WindowState = before;
        }
        ApplyFraming(); Overlay.Focus(); Reveal();
    }
    void ApplyFraming()
    {
        if (!engine.IsCompletedSuccessfully) return;
        var native = engine.Result;
        string? crop = full && fill ? $"{screenWidth}:{screenHeight}" : null;
        float scale = 0;
        if (full && zoom > 1 && native.Width > 0 && native.Height > 0)
            scale = (float)(zoom * Math.Max(screenWidth / (double)native.Width, screenHeight / (double)native.Height));
        native.SetCrop(crop, scale);
    }
    void CycleFraming()
    {
        if (!full) Fullscreen();
        if (!full) return;
        if (!fill) { fill = true; zoom = 1; }
        else if (zoom < 1.39) zoom = Math.Round(zoom + .1, 1);
        else { fill = false; zoom = 1; }
        ApplyFraming(); Reveal();
        now.Text = (!fill ? "Fit" : zoom == 1 ? "Fill" : $"Zoom {zoom:P0}") + "    /    " + player?.Current?.Caption;
    }
}
