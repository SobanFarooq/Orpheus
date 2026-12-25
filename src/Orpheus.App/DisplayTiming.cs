using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace Orpheus;

public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MonitorDevice
    {
        public int Size;
        public Bounds Screen, Work;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
    }

    // DEVMODEW, including its display/printer union.
    [StructLayout(LayoutKind.Explicit, Size = 220)]
    struct DisplayMode
    {
        [FieldOffset(68)] public ushort Size;
        [FieldOffset(184)] public uint Frequency;
    }

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", ExactSpelling = true)]
    static extern bool ReadMonitor(nint monitor, ref MonitorDevice device);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettingsW(string device, int mode, ref DisplayMode settings);

    nint activeMonitor;
    int displayHz;
    TextBlock? displayStatus;
    string DisplaySummary => displayHz > 0 ? $"Automatic display timing  ·  {displayHz} Hz" : "Automatic display timing  ·  Windows compositor";
    bool renderingProgress;
    long sampleSession, samplePosition, sampleTimestamp;

    void SetupDisplayTiming()
    {
        var source = (HwndSource)PresentationSource.FromVisual(this);
        source.AddHook(DisplayMessage);
        Closed += (_, _) => source.RemoveHook(DisplayMessage);
        LocationChanged += (_, _) => UpdateDisplay(false);
        SizeChanged += (_, _) => UpdateDisplay(false);
        UpdateDisplay(true);
    }

    nint DisplayMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        // The fullscreen client must have no resize handles or draggable caption.
        const int hitTest = 0x0084, client = 1;
        if (full && message == hitTest) { handled = true; return client; }
        const int displayChanged = 0x007E;
        if (message == displayChanged) Dispatcher.InvokeAsync(() => UpdateDisplay(true));
        return 0;
    }

    void UpdateDisplay(bool force)
    {
        var monitor = MonitorFromWindow(new WindowInteropHelper(this).Handle, 2);
        if (!force && monitor == activeMonitor) return;
        activeMonitor = monitor;
        var device = new MonitorDevice { Size = Marshal.SizeOf<MonitorDevice>() };
        var mode = new DisplayMode { Size = (ushort)Marshal.SizeOf<DisplayMode>() };
        displayHz = ReadMonitor(monitor, ref device) && EnumDisplaySettingsW(device.Name, -1, ref mode)
            && mode.Frequency is > 1 and <= 1000 ? (int)mode.Frequency : 0;
        if (displayStatus != null) displayStatus.Text = DisplaySummary;
    }

    T AtDisplayRate<T>(T animation) where T : System.Windows.Media.Animation.Timeline
    {
        if (displayHz > 0) System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(animation, displayHz);
        return animation;
    }

    void RenderProgress(bool enable)
    {
        if (enable == renderingProgress) return;
        renderingProgress = enable;
        if (enable)
        {
            sampleSession = -1;
            CompositionTarget.Rendering += OnRenderProgress;
        }
        else CompositionTarget.Rendering -= OnRenderProgress;
    }

    void OnRenderProgress(object? sender, EventArgs args)
    {
        if (player?.Current is not { } track) return;
        var slider = track.Audio ? songSeek : Timeline;
        if (slider == null || !slider.IsVisible || slider.IsMouseCaptureWithin) return;
        var frame = player.Read();
        if (!frame.Playing || frame.Paused || !frame.Ready) return;
        long now = Environment.TickCount64;
        // VLC publishes timestamps less often than the compositor draws the progress bar.
        if (sampleSession != frame.Session || samplePosition != frame.Time)
        {
            sampleSession = frame.Session;
            samplePosition = frame.Time;
            sampleTimestamp = now;
        }
        double elapsed = Math.Min(350, now - sampleTimestamp) * (track.Audio ? 1 : rate);
        slider.Value = Math.Clamp(frame.Time + elapsed, 0, slider.Maximum);
    }
}
