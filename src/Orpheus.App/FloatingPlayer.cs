using System.Runtime.InteropServices;
using System.Windows.Interop;
namespace Orpheus;

public partial class MainWindow
{
    bool floating, restoreTopmost;
    Rect restoreRect;
    WindowState restoreState;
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
        if (full) Fullscreen();
        if (!floating)
        {
            restoreState = WindowState;
            restoreTopmost = Topmost;
            restoreRect = RestoreBounds;
            WindowState = WindowState.Normal;
            floating = Topmost = true;
            MinWidth = 320; MinHeight = 180;
            Width = 448; Height = 252;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            var hwnd = new WindowInteropHelper(this).Handle;
            if (GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref info))
            {
                var dpi = VisualTreeHelper.GetDpi(this);
                SetWindowPos(hwnd, 0, info.Work.Right - (int)(Width * dpi.DpiScaleX) - 20,
                    info.Work.Bottom - (int)(Height * dpi.DpiScaleY) - 20, 0, 0, 0x15);
            }
        }
        else
        {
            floating = false;
            Topmost = restoreTopmost;
            WindowState = WindowState.Normal;
            MinWidth = 940; MinHeight = 580;
            Left = restoreRect.Left; Top = restoreRect.Top;
            Width = restoreRect.Width; Height = restoreRect.Height;
            WindowState = restoreState;
        }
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
