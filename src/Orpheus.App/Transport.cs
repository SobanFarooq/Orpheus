namespace Orpheus;

public partial class MainWindow
{
    Task<VlcEngine> engine = null!;
    PlaybackCoordinator? player;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    bool full, shown, muted, opening;
    WindowState before;
    long launch, started, lastMove, saved;
    readonly DispatcherTimer idleTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromSeconds(5) };
    int volume = 75;
    Button pause = null!;
    Slider level = null!;
    TextBlock now = null!;
    string decoder = "Automatic";
    List<Track> savedSongs = [];
    int songIndex;
    readonly DispatcherTimer nextTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    static string Clock(long ms) => TimeSpan.FromMilliseconds(Math.Max(0, ms)).ToString(ms >= 3600000 ? @"h\:mm\:ss" : @"m\:ss");
    void SetupPlayback()
    {
        System.Windows.Interop.ComponentDispatcher.ThreadFilterMessage += PlayerMessage;
        engine = Task.Run(() => new VlcEngine(status => decoder = status));
        if (int.TryParse(prefs.GetValueOrDefault("volume"), out var v)) volume = v;
        TopBar.Children.Add(GlyphButton("\uE72B", "Back to library", Stop));
        now = Text("", 15); now.VerticalAlignment = VerticalAlignment.Center; now.Margin = new(8, 0, 24, 0); now.MaxWidth = Math.Max(300, ActualWidth - 210); now.TextWrapping = TextWrapping.Wrap; Overlay.SizeChanged += (_, _) => now.MaxWidth = Math.Max(300, Overlay.ActualWidth - 210); TopBar.Children.Add(now);
        void Add(string glyph, string name, Action action) => Transport.Children.Add(GlyphButton(glyph, name, action));
        Add("\uE892", "Previous", () => Step(-1)); Add("\uE7A7", "Back 10 seconds", () => Seek(-10000));
        pause = GlyphButton("\uE769", "Play or pause", Toggle); Transport.Children.Add(pause);
        Add("\uE7A6", "Forward 10 seconds", () => Seek(10000)); Add("\uE893", "Next", () => Step(1));
        Add("\uE767", "Mute", Mute);
        level = new Slider { Width = 108, Maximum = 100, Value = volume, IsMoveToPointEnabled = true };
        AutomationProperties.SetName(level, "Volume"); level.ValueChanged += (_, _) => SetVolume((int)level.Value); Transport.Children.Add(level);
        Add("\uE8D6", "Audio tracks", () => Picker(true)); Add("\uE7F0", "Subtitles", () => Picker(false));
        Add("\uE916", "Speed", Speed); Add("\uE740", "Fullscreen", Fullscreen); Add("\uE91B", "Fit, fill or zoom (Z)", CycleFraming);
        WireSeek(Timeline);
        idleTimer.Tick += (_, _) =>
        {
            if (!Video.IsVisible || closingLayer) { idleTimer.Stop(); return; }
            if (JumpBox.IsVisible || Overlay.IsMouseCaptureWithin || picker != null) return;
            HideControls();
        };
        Overlay.PreviewMouseDown += (_, _) => Reveal();
        Overlay.PreviewMouseUp += (_, _) => Reveal();
        timer.Tick += (_, _) => Tick(); timer.Start();
    }
    void WireSeek(Slider s)
    {
        s.PreviewMouseLeftButtonUp += (_, _) => player?.Seek((long)s.Value);
        s.PreviewKeyUp += (_, _) => player?.Seek((long)s.Value);
        s.ValueChanged += (_, _) => { if (s.IsMouseCaptureWithin) Elapsed.Text = Clock((long)s.Value); };
    }
    void PlayShelf(Shelf shelf, Track track, bool restart = false)
    {
        if (!privacy) Save("selected", shelf.Id);
        var queue = shelf.Items.Where(t => shelf.Type != Kind.Series || track.Season == 0 || t.Season != 0).ToList();
        Start(queue, queue.IndexOf(track), restart);
    }
    async void Start(IEnumerable<Track> list, int index = 0, bool restart = false, bool softwareRetry = false)
    {
        var items = list.ToList(); if (index < 0 || index >= items.Count) return;
        var t = items[index];
        Dismiss(); nextTimer.Stop();
        long ticket = ++launch;
        if (player?.Current is { Audio: true } && !t.Audio) { savedSongs = [.. player.Queue]; songIndex = player.Index; }
        opening = true; SilenceMenu(); player?.Stop();
        shown = false;
        if (!t.Audio)
        {
            EnterVideo();
            Cover.Background = new ImageBrush(Wall.Source) { Stretch = Stretch.UniformToFill }; Cover.BeginAnimation(OpacityProperty, null); Cover.Opacity = 1;
            now.Text = "Opening    /    " + t.Caption; Reveal();
        }
        else
        {
            ExitVideo();
        }
        try
        {
            var native = await engine;
            if (!t.Audio)
            {
                await Dispatcher.Yield(DispatcherPriority.Loaded);
                if (ticket != launch || !ready) return;
                Video.ApplyTemplate(); Video.UpdateLayout(); BindLayer();
                var host = Video.Template.FindName("PART_PlayerHost", Video) as System.Windows.Interop.HwndHost;
                native.Surface = host?.Handle ?? 0;
            }
            native.Software = softwareRetry || prefs.GetValueOrDefault("software") == "on";
            decoder = native.Software ? "Software decoding" : "Automatic";
            if (ticket != launch || !ready) return;
            player ??= new(native, history, (file, p) => db.Set("progress", file.Key, p));
            player.Private = privacy; player.Volume(muted ? 0 : volume); player.Start(items, index, restart); opening = false;
            started = saved = Environment.TickCount64; player.Volume(muted ? 0 : volume);
            if (t.Audio) { savedSongs = []; route = 3; Search.Clear(); Refresh(); }
            else Mini.Visibility = Collapsed;
        }
        catch (Exception ex) { Stop(); Notify("Playback could not start. Check the VLC runtime and media. " + ex.GetType().Name); }
    }
    void Tick()
    {
        AmbienceTick();
        if (player?.Current is not { } t) return;
        var f = player.Read(); long time = Environment.TickCount64;
        if (QueuePolicy.Advance(player.Session, f.Session, f.Ended))
        {
            int i = player.Index; var q = player.Queue;
            player.Stop(true);
            int repeatMode = t.Audio ? player.Repeat : videoRepeat;
            if (!t.Audio && randomVideo && q.Count > 1 && repeatMode != 2) { Start(q, (i + Random.Shared.Next(1, q.Count)) % q.Count, true); return; }
            if (repeatMode == 2) { Start(q, i, true); return; }
            if (i + 1 >= q.Count) { if (repeatMode == 1) Start(q, 0, true); else Stop(); return; }
            if (t.Season >= 0 && current?.Type == Kind.Series) { Stop(); UpNext(q, i + 1, QueuePolicy.Gap(t, q[i + 1])); }
            else Start(q, i + 1, true);
            return;
        }
        if (!shown && !t.Audio && !engine.Result.Software && (f.Failed || time - started > 7000))
        {
            Start(player.Queue, player.Index, false, true);
            now.Text = "Retrying with software decoding…";
            return;
        }
        if (f.Failed || (!shown && time - started > 12000))
        {
            Stop(); Notify("Could not decode this file. Check its location and format."); return;
        }
        if (!shown && f.Ready)
        {
            shown = true; if (full) ApplyFraming(); player.Volume(muted ? 0 : volume); playingTitle = t.Season >= 0 ? t.Title + "    /    " + t.Caption : t.Label; now.Text = playingTitle;
            Animate(Cover, OpacityProperty, 1, 0, 430); Reveal();
        }
        if (shown && time - saved >= 5000 && f.Playing) { player.Record(f); saved = time; }
        if (t.Audio) { UpdateSong(f); return; }
        if (!Timeline.IsMouseCaptureWithin)
        {
            Timeline.IsEnabled = f.Seekable && f.Length > 0; Timeline.Maximum = Math.Max(1, f.Length); Timeline.Value = Math.Max(0, f.Time);
            Elapsed.Text = Clock(f.Time); Remaining.Text = "−" + Clock(f.Length - f.Time);
        }
        pause.Content = f.Paused ? "\uE768" : "\uE769";

    }
    void UpNext(List<Track> queue, int i, bool gap)
    {
        ShowSheet(gap ? "Episode gap" : "Up next");
        Panel.Children.Add(Text(queue[i].Caption, 20));
        int seconds = 8;
        var label = Text(gap ? "An episode is missing or another version was found. Skip ahead?" : "Starting in 8 seconds");
        Panel.Children.Add(label);
        Footer.Children.Add(Btn("Play now", () => Start(queue, i, true), "Primary")); Footer.Children.Add(Btn("Cancel", () => Dismiss()));
        if (gap || prefs.GetValueOrDefault("next") == "off") return;
        EventHandler? tick = null;
        tick = (_, _) => { if (--seconds == 0) Start(queue, i, true); else label.Text = $"Starting in {seconds} seconds"; };
        nextTimer.Tick += tick; nextTimer.Start();
        sheetWork.Token.Register(() => { nextTimer.Stop(); nextTimer.Tick -= tick; });
    }
    void Step(int delta)
    {
        if (player?.Current == null) return;
        if (delta < 0 && player.Read().Time > 3500) { player.Seek(0); return; }
        Start(player.Queue, player.Index + delta, true);
    }
    void Stop()
    {
        launch++; opening = false; player?.Stop(); nextTimer.Stop();
        ExitVideo(); Mini.Visibility = Collapsed;
        Refresh(); Animate(Browse, OpacityProperty, .45, 1, 450);
        if (Actions.Children.Count > 0 && Stage.IsVisible) Actions.Children[0].Focus();
    }
    void Shutdown()
    {
        System.Windows.Interop.ComponentDispatcher.ThreadFilterMessage -= PlayerMessage;
        launch++; idleTimer.Stop(); timer.Stop(); nextTimer.Stop(); player?.Stop(); menu.Close();
        if (engine.IsCompletedSuccessfully) engine.Result.Dispose();
        else _ = engine.ContinueWith(t => t.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
    }
    void Toggle() { player?.Pause(); Reveal(); if (Video.IsVisible) Overlay.Focus(); }
    void Reveal() { if (closingLayer || !Video.IsVisible) return; lastMove = Environment.TickCount64; idleTimer.Stop(); idleTimer.Start(); Chrome.Visibility = Visible; Overlay.Cursor = Cursors.Arrow; }
    Point pointer;
    void Wake(object s, MouseEventArgs e) { var p = e.GetPosition(Overlay); if ((p - pointer).Length > 4) { pointer = p; Reveal(); } }
    void VideoClick(object s, MouseButtonEventArgs e) { if (Chrome.IsMouseOver || JumpBox.IsMouseOver) return; if (e.ClickCount == 2) Fullscreen(); else Reveal(); }
    void Seek(long offset) { if (player != null) player.Seek(player.Read().Time + offset); Reveal(); }
    void Mute() { muted = !muted; player?.Volume(muted ? 0 : volume); Reveal(); }
    void SetVolume(int value) { muted = false; volume = Math.Clamp(value, 0, 100); player?.Volume(volume); level.Value = volume; Save("volume", volume.ToString()); }
    void Picker(bool audio)
    {
        if (player?.Current == null) return;
        var menu = new ContextMenu { PlacementTarget = Chrome };
        foreach (var entry in player.Tracks(audio))
        {
            var item = new MenuItem { Header = entry.Name }; item.Click += (_, _) => player.Choose(audio, entry.Id); menu.Items.Add(item);
        }
        if (!audio)
        {
            var add = new MenuItem { Header = "Load subtitle file…" }; add.Click += (_, _) =>
            {
                var d = new OpenFileDialog { Filter = "Subtitles|*.srt;*.ass;*.vtt;*.ssa" };
                if (d.ShowDialog() == true) player.Subtitle(d.FileName);
            }; menu.Items.Add(add);
        }
        if (menu.Items.Count > 0) ShowPicker(menu);
    }
    void Speed()
    {
        var menu = new ContextMenu { PlacementTarget = Chrome };
        foreach (float rate in new[] { .5f, .75f, 1f, 1.25f, 1.5f, 2f })
        {
            var item = new MenuItem { Header = rate + " ×" }; item.Click += (_, _) => ChangeRate(rate); menu.Items.Add(item);
        }
        ShowPicker(menu);
    }
    void Keys(object s, KeyEventArgs e)
    {
        if (e.Handled) return;
        if (Video.IsVisible) { e.Handled = PlayerKey(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers, e.IsRepeat); return; }
        if (e.Key == Key.Escape) { GoBack(); e.Handled = true; return; }
        if (Modal.IsVisible) return;
        if (!Video.IsVisible && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (e.Key == Key.O) { if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) PickFolder(); else OpenFile(); }
            else if (e.Key == Key.K) Search.Focus(); else return;
            e.Handled = true; return;
        }
        if ((!Video.IsVisible && Keyboard.FocusedElement is TextBox) || Keyboard.FocusedElement is Slider || Keyboard.Modifiers != ModifierKeys.None) return;
        if (e.Key == Key.MediaNextTrack) Step(1);
        else if (e.Key == Key.MediaPreviousTrack) Step(-1);
        else if (e.Key == Key.MediaPlayPause || e.Key == Key.Space && player?.Current != null) Toggle();
        else if (e.Key == Key.Left || e.Key == Key.Right) Move(e.Key == Key.Left ? -1 : 1);
        else if (e.Key == Key.Enter && current != null && Keyboard.FocusedElement is not Button) PlayShelf(current, selected!);
        else return;
        e.Handled = true;
    }
}
