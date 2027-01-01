using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace Orpheus;

public partial class MainWindow
{
    Window? videoLayer;
    ContextMenu? picker;
    bool closingLayer;
    int aspectIndex, cropIndex;
    float rate = 1;
    bool deinterlace, randomVideo;
    int videoRepeat;
    static readonly string[] Aspects = ["", "16:9", "4:3", "1:1", "16:10", "221:100", "235:100", "239:100", "5:4"];
    static readonly string[] Crops = ["", "16:10", "16:9", "185:100", "221:100", "235:100", "239:100", "5:3", "4:3", "5:4", "1:1"];
    void EnterVideo()
    {
        closingLayer = false;
        aspectIndex = cropIndex = 0; rate = 1; deinterlace = false;
        Overlay.IsHitTestVisible = true; Overlay.Visibility = Visible;
        WallClock.Visibility = floating || prefs.GetValueOrDefault("videoClock") == "off" ? Collapsed : Visible;
        WallClock.UpdateTime();
        VideoStage.Visibility = Visible; Browse.IsEnabled = false;
        if (videoLayer != null && !videoLayer.IsVisible) videoLayer.Show();
    }
    void BindLayer()
    {
        var layer = GetWindow(Overlay);
        if (layer == null || layer == this) return;
        if (videoLayer != layer)
        {
            videoLayer = layer;
            layer.PreviewKeyDown += Keys;
            layer.IsVisibleChanged += (_, _) =>
            {
                if (layer.IsVisible && (!Video.IsVisible || closingLayer))
                    Dispatcher.InvokeAsync(() => { if (layer.IsVisible && (!Video.IsVisible || closingLayer)) layer.Hide(); });
            };
        }
        if (!layer.IsVisible) layer.Show();
        Overlay.Focus();
    }
    void ExitVideo()
    {
        ResetCredits();
        if (floating) ToggleFloating();
        idleTimer.Stop(); closingLayer = true; JumpBox.Visibility = Collapsed;
        if (picker != null) picker.IsOpen = false;
        if (Overlay.IsMouseCaptureWithin) Mouse.Capture(null);
        if (full) Fullscreen();
        Overlay.Cursor = Cursors.Arrow;
        Overlay.IsHitTestVisible = false;
        Chrome.Visibility = Collapsed;
        Overlay.Visibility = Collapsed;
        VideoStage.Visibility = Collapsed;
        // VideoView's owned window normally hides on Unloaded, not on Visibility.Collapsed.
        if (videoLayer is { IsVisible: true }) videoLayer.Hide();
        Browse.IsEnabled = true;
        if (ready && IsVisible && WindowState != WindowState.Minimized) Focus();
    }
    void HideControls()
    {
        idleTimer.Stop(); if (Chrome.IsKeyboardFocusWithin) Overlay.Focus();
        FloatTools.Visibility = Chrome.Visibility = Collapsed; Overlay.Cursor = Cursors.None;
    }
    void ShowPicker(ContextMenu menu)
    {
        if (picker != null) picker.IsOpen = false;
        picker = menu;
        menu.Closed += (_, _) => { if (picker == menu) picker = null; if (Video.IsVisible && !closingLayer) Reveal(); };
        menu.IsOpen = true;
    }
    [DllImport("user32.dll")] static extern bool IsChild(nint parent, nint child);
    static bool OwnsInput(Window? window, nint target)
    {
        if (window?.IsVisible != true) return false;
        nint handle = new WindowInteropHelper(window).Handle;
        return handle != 0 && (target == handle || IsChild(handle, target));
    }
    void PlayerMessage(ref MSG msg, ref bool handled)
    {
        if (handled || msg.message is not (0x100 or 0x104) || !Video.IsVisible || closingLayer || picker != null || !ready) return;
        if (!OwnsInput(this, msg.hwnd) && !OwnsInput(videoLayer, msg.hwnd)) return;
        handled = PlayerKey(KeyInterop.KeyFromVirtualKey((int)msg.wParam), Keyboard.Modifiers, (msg.lParam.ToInt64() & 0x40000000) != 0);
    }
    void ChangeRate(float next)
    {
        rate = Math.Clamp(next, .25f, 4f);
        player?.Speed(rate); now.Text = $"{rate:0.##}×    /    {playingTitle}";
    }
    string playingTitle = "";
    bool PlayerKey(Key key, ModifierKeys mods, bool repeat)
    {
        const ModifierKeys ctrl = ModifierKeys.Control, shift = ModifierKeys.Shift, alt = ModifierKeys.Alt;
        if (!Video.IsVisible || closingLayer || picker != null) return false;
        if (JumpBox.IsVisible)
        {
            if (key != Key.Escape && key != Key.Enter && key != Key.Return) return false;
            if (key != Key.Escape)
            {
                var input = JumpTime.Text.Trim();
                if (input.Count(c => c == ':') == 1) input = "0:" + input;
                if (!TimeSpan.TryParse(input, out var target) || target.TotalMilliseconds < 0 || target.TotalMilliseconds > (player?.Read().Length ?? 0))
                {
                    JumpHint.Text = "Enter a time within the video (hh:mm:ss)"; return true;
                }
                player?.Seek((long)target.TotalMilliseconds);
            }
            JumpBox.Visibility = Collapsed; Overlay.Focus(); Reveal(); return true;
        }
        if (key == Key.T && mods == ctrl && player?.Read() is { Seekable: true } frame)
        {
            JumpBox.Visibility = Visible; JumpTime.Text = TimeSpan.FromMilliseconds(frame.Time).ToString(@"hh\:mm\:ss");
            JumpHint.Text = "hh:mm:ss    ·    Enter to jump    ·    Esc to cancel";
            videoLayer?.Activate(); JumpTime.Focus(); JumpTime.SelectAll(); return true;
        }
        if (key is Key.Left or Key.Right)
        {
            int delta = mods switch { shift => 3000, alt => 10000, ctrl => 60000, ctrl | alt => 300000, ModifierKeys.None => 10000, _ => 0 };
            if (delta == 0) return false;
            Seek(key == Key.Left ? -delta : delta); return true;
        }
        if ((key == Key.Up || key == Key.Down) && (mods == ctrl || mods == 0))
        {
            SetVolume(volume + (key == Key.Up ? 5 : -5)); now.Text = $"Volume {volume}%    /    {playingTitle}"; Reveal(); return true;
        }
        if (repeat && key is Key.Space or Key.F or Key.S or Key.Escape or Key.N or Key.P or Key.M) return true;
        if (key == Key.Escape) { if (floating) ToggleFloating(); else GoBack(); return true; }
        if (key == Key.F4 && mods == alt || key == Key.Q && mods == ctrl) { Close(); return true; }
        if (key == Key.O && mods == ctrl) { OpenFile(); return true; }
        if (key == Key.I && mods == 0) { if (Chrome.IsVisible || FloatTools.IsVisible) HideControls(); else Reveal(); return true; }
        if (key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt) return false;
        if (!engine.IsCompletedSuccessfully) return false;
        var native = engine.Result;
        Reveal(); now.Text = playingTitle;
        switch ((key, mods))
        {
            case (Key.M, ctrl | shift): if (!repeat) ToggleFloating(); break;
            case (Key.F, 0): Fullscreen(); break;
            case (Key.L, 0): videoRepeat = (videoRepeat + 1) % 3; now.Text = new[] { "Repeat off", "Repeat all", "Repeat one" }[videoRepeat]; break;
            case (Key.R, 0): randomVideo = !randomVideo; now.Text = randomVideo ? "Shuffle on" : "Shuffle off"; break;
            case (Key.S, shift):
                var folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (Directory.Exists(folder)) native.Snapshot(Path.Combine(folder, "Orpheus-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png"));
                break;
            case (Key.MediaPlayPause or Key.Space, 0): Toggle(); break;
            case (Key.M or Key.VolumeMute, 0): Mute(); now.Text = (muted ? "Muted" : "Sound on") + "    /    " + playingTitle; break;
            case (Key.MediaNextTrack or Key.N, 0): Step(1); break;
            case (Key.MediaPreviousTrack or Key.P, 0): if (player?.Current is { } active) Start(player.Queue, player.Index - 1, active.Season < 0); break;
            case (Key.MediaStop or Key.S, 0): Stop(); break;
            case (Key.B, 0): native.CycleTrack(true, 1); break;
            case (Key.V, 0 or shift or alt): native.CycleTrack(false, mods == alt ? -1 : mods == shift ? 0 : 1); break;
            case (Key.A, 0): native.Aspect(Aspects[aspectIndex = (aspectIndex + 1) % Aspects.Length]); break;
            case (Key.C, 0): native.SetCrop(Crops[cropIndex = (cropIndex + 1) % Crops.Length]); break;
            case (Key.D, 0): native.Deinterlace(deinterlace = !deinterlace); break;
            case (Key.Z, 0): CycleFraming(); break;
            case (Key.Z, shift): zoom = Math.Max(1, zoom - .1); ApplyFraming(); break;
            case (Key.E, 0): native.NextFrame(); break;
            case (Key.G or Key.H, 0): native.Delay(false, key == Key.G ? -50000 : 50000); break;
            case (Key.J or Key.K, 0): native.Delay(true, key == Key.J ? -50000 : 50000); break;
            case (Key.P or Key.N, shift): native.Chapter(key == Key.N); break;
            case (Key.OemPlus, 0): ChangeRate(1); break;
            case (Key.OemPlus, shift): case (Key.Add, 0): ChangeRate(rate * 1.5f); break;
            case (Key.OemMinus or Key.Subtract, 0): ChangeRate(rate / 1.5f); break;
            case (Key.OemOpenBrackets, 0): ChangeRate(rate - .1f); break;
            case (Key.OemCloseBrackets, 0): ChangeRate(rate + .1f); break;
            case (Key.T, 0): now.Text = Elapsed.Text + "   /   " + Clock(player?.Read().Length ?? 0) + "    " + playingTitle; break;
            default: return false;
        }
        return true;
    }
}
