using System.Runtime.InteropServices;
using System.Windows.Interop;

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
    [DllImport("user32.dll")] static extern int SetWindowRgn(nint window, nint region, bool redraw);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint GetStyle(nint hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint SetStyle(nint hwnd, int index, nint value);
    [StructLayout(LayoutKind.Sequential)]
    struct WindowPosition { public nint Hwnd, After; public int X, Y, Width, Height; public uint Flags; }
    Bounds windowed;
    nint windowedFrame;
    int screenWidth, screenHeight;
    double zoom = 1;
    bool fill = true;
    void Fullscreen()
    {
        if (!Video.IsVisible) return;
        if (floating) ToggleFloating();
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!GetWindowRect(hwnd, out var original)) return;
        bool entering = !full;
        var target = windowed;
        if (entering)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref info)) return;
            windowed = original;
            beforeFull = Placement.Read(hwnd);
            beforeFullTopmost = Topmost;
            target = info.Screen;
            screenWidth = target.Right - target.Left;
            screenHeight = target.Bottom - target.Top;
            fill = prefs.GetValueOrDefault("fill") != "off";
            zoom = 1;
        }

        // Keep the existing WPF chrome, HWND and maximized state. Restoring to Normal
        // first would show the smaller restore rectangle while VLC is still drawing.
        const uint noActivate = 0x0010, noOwnerZOrder = 0x0200, frameChanged = 0x0020;
        const int styleIndex = -16, caption = 0x00C00000, thickFrame = 0x00040000;
        var style = GetStyle(hwnd, styleIndex);
        if (entering) windowedFrame = style & (caption | thickFrame);
        // LibVLCSharp sets overlay width and height separately. Give the first resize
        // both dimensions, scoped to this transition only.
        int width = target.Right - target.Left, height = target.Bottom - target.Top;
        WithOverlaySize(hwnd, width, height, () =>
        {
            SetStyle(hwnd, styleIndex, entering ? style & ~windowedFrame : style | windowedFrame);
            full = entering;
            if (!SetWindowPos(hwnd, entering ? -1 : -2, target.Left, target.Top,
                width, height, noActivate | noOwnerZOrder | frameChanged))
            {
                SetStyle(hwnd, styleIndex, style);
                full = !entering;
                return;
            }
            Topmost = entering;
            // WindowChrome clips maximized windows to the work area above the taskbar.
            if (entering && WindowState == WindowState.Maximized) SetWindowRgn(hwnd, 0, true);
            UpdateLayout();
        });
        if (full != entering) return;
        ApplyFraming(); Overlay.Focus(); Reveal();
    }

    void WithOverlaySize(nint hwnd, int width, int height, Action resize)
    {
        nint AlignOverlay(nint handle, int message, nint wp, nint lp, ref bool handled)
        {
            const int positionChanging = 0x0046, noSize = 1;
            if (message == positionChanging)
            {
                var pos = Marshal.PtrToStructure<WindowPosition>(lp);
                if ((pos.Flags & noSize) == 0)
                {
                    pos.Width = width; pos.Height = height;
                    Marshal.StructureToPtr(pos, lp, false);
                }
            }
            return 0;
        }
        var layer = PresentationSource.FromVisual(Overlay) as HwndSource;
        if (layer?.Handle == hwnd) layer = null;
        layer?.AddHook(AlignOverlay);
        try { resize(); }
        finally { layer?.RemoveHook(AlignOverlay); }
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
        RefreshLenses(videoOnly: true);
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
