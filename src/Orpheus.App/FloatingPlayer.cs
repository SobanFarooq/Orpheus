using System.Runtime.InteropServices;
using System.Windows.Interop;
namespace Orpheus;

public partial class MainWindow
{
    bool floating, restoreTopmost;
    [StructLayout(LayoutKind.Sequential)]
    struct Placement
    {
        public int Length, Flags, Show, MinX, MinY, MaxX, MaxY;
        public Bounds Normal;
        public static Placement Read(nint hwnd)
        {
            var value = new Placement { Length = Marshal.SizeOf<Placement>() };
            return GetWindowPlacement(hwnd, ref value) ? value : default;
        }
    }
    [DllImport("user32.dll")] static extern bool GetWindowPlacement(nint hwnd, ref Placement value);
    [DllImport("user32.dll")] static extern bool SetWindowPlacement(nint hwnd, ref Placement value);
    Placement restorePlacement, beforeFull;
    bool beforeFullTopmost;
    Button miniPause = null!, nextAction = null!;
    CancellationTokenSource? warming;
    bool skipNext;

    void SetupFloating()
    {
        TopBar.Children.Add(GlyphButton("\uEE49", "Mini player (Ctrl+Shift+M)", ToggleFloating));
        FloatTools.Children.Add(GlyphButton("\uE72B", "Back to library", Stop));
        FloatTools.Children.Add(miniPause = GlyphButton("\uE769", "Play or pause", Toggle));
        FloatTools.Children.Add(GlyphButton("\uE893", "Next", () => Step(1)));
        FloatTools.Children.Add(GlyphButton("\uE923", "Restore window", ToggleFloating));
        NextTools.Children.Add(nextAction = Btn("Next episode", () => Step(1)));
        NextTools.Children.Add(GlyphButton("\uE711", "Cancel autoplay", () =>
        {
            skipNext = true;
            Countdown.Visibility = Collapsed;
            warming?.Cancel();
        }));
    }

    void ToggleFloating()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (!floating)
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref info)) return;
            restorePlacement = full ? beforeFull : Placement.Read(hwnd);
            if (restorePlacement.Length == 0) return;
            restoreTopmost = full ? beforeFullTopmost : Topmost;
            var dpi = VisualTreeHelper.GetDpi(this);
            int width = (int)Math.Round(448 * dpi.DpiScaleX), height = (int)Math.Round(252 * dpi.DpiScaleY);
            // WINDOWPLACEMENT uses workspace coordinates, including a top or left taskbar.
            int right = info.Work.Right - (info.Work.Left - info.Screen.Left) - 20;
            int bottom = info.Work.Bottom - (info.Work.Top - info.Screen.Top) - 20;
            var mini = new Placement
            {
                Length = restorePlacement.Length, Show = 1,
                Normal = new Bounds { Left = right - width, Top = bottom - height, Right = right, Bottom = bottom }
            };
            bool wasFull = full;
            var style = GetStyle(hwnd, -16);
            floating = true;
            MinWidth = 320; MinHeight = 180;
            WithOverlaySize(hwnd, width, height, () =>
            {
                if (wasFull) SetStyle(hwnd, -16, style | windowedFrame);
                full = false;
                if (!SetWindowPlacement(hwnd, ref mini))
                {
                    if (wasFull) SetStyle(hwnd, -16, style);
                    full = wasFull;
                    floating = false;
                    MinWidth = 940; MinHeight = 580;
                    return;
                }
                Topmost = true;
                UpdateLayout();
            });
            if (!floating) return;
        }
        else
        {
            if (!SetWindowPlacement(hwnd, ref restorePlacement)) return;
            floating = false;
            Topmost = restoreTopmost;
            MinWidth = 940; MinHeight = 580;
        }
        ApplyFraming();
        Companion.Opacity = floating ? 0 : 1;
        WallClock.Visibility = floating || prefs.GetValueOrDefault("videoClock") == "off" ? Collapsed : Visible;
        Reveal();
    }

    void ResetCredits()
    {
        Countdown.Visibility = Collapsed;
        warming?.Cancel(); warming?.Dispose(); warming = null;
        skipNext = false;
    }

    void Credits(Track track, Frame f)
    {
        var remaining = f.Length - f.Time;
        if (player == null || skipNext || randomVideo || videoRepeat == 2 || prefs.GetValueOrDefault("next") == "off"
            || track.Season < 0 || player.Index + 1 >= player.Queue.Count || f.Length <= 0 || !f.Ready ||
            remaining > Math.Min(60000, Math.Max(8000, f.Length / 8)) || QueuePolicy.Gap(track, player.Queue[player.Index + 1]))
        {
            Countdown.Visibility = Collapsed;
            return;
        }
        var next = player.Queue[player.Index + 1];
        if (warming == null)
        {
            warming = new();
            var token = warming.Token;
            _ = Task.Run(() => WarmFile(next.Path, token));
        }
        Countdown.Visibility = remaining <= 8000 ? Visible : Collapsed;
        nextAction.Content = $"Next  •  S{next.Season:00} E{next.Episode:00}   {Math.Max(1, (remaining + 999) / 1000)}s";
    }

    // Keep local container headers, seek index and opening packets hot in the OS file cache.
    static async Task WarmFile(string path, CancellationToken token)
    {
        try
        {
            token.ThrowIfCancellationRequested();
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, true);
            byte[] bytes = new byte[256 * 1024];
            if (file.Length > 8 * 1024 * 1024)
            {
                file.Seek(-bytes.Length, SeekOrigin.End);
                await file.ReadExactlyAsync(bytes, token);
                file.Position = 0;
            }
            for (int n = 0; n < 32; n++)
                if (await file.ReadAsync(bytes, token) == 0) break;
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or UnauthorizedAccessException) { }
    }
}
