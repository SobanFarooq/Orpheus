namespace Orpheus;

public partial class MainWindow
{
    Task<VlcEngine> engine = null!;
    PlaybackCoordinator? player;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    bool full, shown, muted, opening;
    long launch, started, saved;
    readonly DispatcherTimer idleTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromSeconds(3) };
    int volume = 75;
    static readonly Geometry PlayShape = Geometry.Parse("M2,0 L21,12 2,24 Z");
    static readonly Geometry PauseShape = Geometry.Parse("M1,1 H9 V23 H1 Z M14,1 H22 V23 H14 Z");
    readonly System.Windows.Shapes.Path playSymbol = new() { Width = 23, Height = 24, Fill = Brushes.White, Data = PauseShape };
    Button pause = null!;
    Slider level = null!;
    CancellationTokenSource? playingArtWork;

    void ClearPlayingArt()
    {
        StopGlassStream();
        playingArtWork?.Cancel();
        playingArtWork?.Dispose();
        playingArtWork = null;
        PlayingArt.Fill = null;
    }

    void SetPlayingArt(Track track)
    {
        var shelf = current?.Items.Contains(track) == true ? current :
            library.FirstOrDefault(s => s.Items.Contains(track));
        if (shelf == null || shelf.Type == Kind.Playlist)
            shelf = new Shelf(track.Key, track.Title, Kind.Personal, [track], new());
        PlayingName.Text = shelf.Title;
        PlayingName.ToolTip = shelf.Title;
        playingTitle = track.Season >= 0 ? track.Caption :
            string.Join("   ·   ", new[] { track.Year, Path.GetExtension(track.Path).TrimStart('.').ToUpperInvariant() }
                .Where(value => value.Length > 0));
        playingArtWork = new();
        var token = playingArtWork.Token;
        LoadPoster(shelf, source =>
        {
            if (!token.IsCancellationRequested)
                PlayingArt.Fill = new ImageBrush(source) { Stretch = Stretch.UniformToFill };
        }, token, track);
    }
    string decoder = "Automatic";
    List<Track> savedSongs = [];
    int songIndex;

    static string Clock(long ms) => TimeSpan.FromMilliseconds(Math.Max(0, ms)).ToString(ms >= 3600000 ? @"h\:mm\:ss" : @"m\:ss");
    void SetupPlayback()
    {
        System.Windows.Interop.ComponentDispatcher.ThreadFilterMessage += PlayerMessage;
        var initialBands = CurrentBands();
        var audioPref = prefs.GetValueOrDefault("audioTrack", "");
        var captionPref = prefs.GetValueOrDefault("captionTrack", "");
        engine = Task.Run(() =>
        {
            var native = new VlcEngine(status => decoder = status)
            {
                PreferredAudio = audioPref,
                PreferredCaptions = captionPref,
                PreferenceChanged = (sound, value) => Dispatcher.InvokeAsync(() =>
                {
                    if (ready && !privacy) Save(sound ? "audioTrack" : "captionTrack", value);
                })
            };
            if (initialBands != null) native.SetEqualizer(initialBands);
            return native;
        });
        if (int.TryParse(prefs.GetValueOrDefault("volume"), out var v)) volume = v;
        TopBar.Children.Add(GlyphButton("\uE72B", "Back to library", Stop));
        TopBar.Children.Add(GlyphButton("\uE7FC", "Video pets", PetMenu));
        SetupFloating();
        void PlaceWidgets()
        {
            double offset = PlaybackBar.IsVisible ? PlaybackBar.LayoutTransform.TransformBounds(new Rect(PlaybackBar.RenderSize)).Height + Chrome.Margin.Bottom + 12 : 0;
            Companion.Margin = new(0, 0, 28, Math.Max(22, offset));
            WallClock.Margin = new(28, 0, 0, Math.Max(26, offset));
        }
        PlaybackBar.IsVisibleChanged += (_, _) => PlaceWidgets();
        PlaybackBar.SizeChanged += (_, _) => PlaceWidgets();
        Button Add(StackPanel group, string glyph, string name, Action action)
        {
            var button = GlyphButton(glyph, name, action);
            group.Children.Add(button);
            return button;
        }
        var previous = Add(Transport, "\uE892", "Previous", () => Step(-1)); Add(Transport, "\uE7A7", "Back 10 seconds", () => Seek(-10000));
        pause = GlyphButton("\uE769", "Play or pause", Toggle);
        pause.Width = pause.Height = 54;
        pause.Content = playSymbol;
        pause.Margin = new(8, 0, 8, 0);
        Transport.Children.Add(pause);
        Add(Transport, "\uE7A6", "Forward 10 seconds", () => Seek(10000));
        var next = Add(Transport, "\uE893", "Next", () => Step(1));
        previous.Content = new System.Windows.Shapes.Path
        {
            Fill = Brushes.White, Data = Geometry.Parse("M0,0 H3 V18 H0 Z M18,0 L4,9 18,18 Z")
        };
        next.Content = new System.Windows.Shapes.Path
        {
            Fill = Brushes.White, Data = Geometry.Parse("M15,0 H18 V18 H15 Z M0,0 L14,9 0,18 Z")
        };
        Add(VolumeControls, "\uE767", "Mute", Mute);
        level = new Slider { Width = 108, Cursor = Cursors.Hand, Maximum = 100, Value = volume, IsMoveToPointEnabled = true };
        AutomationProperties.SetName(level, "Volume"); level.ValueChanged += (_, _) => SetVolume((int)level.Value); VolumeControls.Children.Add(level);
        Add(ViewControls, "\uE8D6", "Audio tracks", () => Picker(true)); Add(ViewControls, "\uE7F0", "Subtitles", () => Picker(false));
        Add(ViewControls, "\uE916", "Speed", Speed); Add(ViewControls, "\uE740", "Fullscreen", Fullscreen); Add(ViewControls, "\uE91B", "Fit, fill or zoom (Z)", CycleFraming);
        foreach (var group in new[] { TopBar, VolumeControls, Transport, ViewControls })
            foreach (var key in group.Children.OfType<Button>())
            {
                key.Style = (Style)FindResource("TransportKey");
                if (group == ViewControls) key.Width = key.Height = 38;
            }
        level.Style = (Style)FindResource("GlassSlider");
        PlaybackBar.MouseEnter += (_, _) => Animate(BarShade, OpacityProperty, BarShade.Opacity, 1, 140);
        PlaybackBar.MouseLeave += (_, _) => Animate(BarShade, OpacityProperty, BarShade.Opacity, 0, 150);
        Timeline.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (!Timeline.CaptureMouse()) return;
            e.Handled = true;
            PreviewPosition(e.GetPosition(Timeline));
        };
        Timeline.PreviewMouseMove += (_, e) =>
        {
            if (!Timeline.IsMouseCaptured || e.LeftButton == MouseButtonState.Pressed)
                PreviewPosition(e.GetPosition(Timeline));
        };
        Timeline.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (!Timeline.IsMouseCaptured) return;
            PreviewPosition(e.GetPosition(Timeline));
            Timeline.ReleaseMouseCapture();
            player?.Seek((long)Timeline.Value);
            e.Handled = true;
        };
        Timeline.PreviewKeyUp += (_, e) =>
        {
            if (e.Key is Key.PageUp or Key.PageDown or Key.Home or Key.End)
                player?.Seek((long)Timeline.Value);
        };
        idleTimer.Tick += (_, _) =>
        {
            if (!Video.IsVisible || closingLayer) { idleTimer.Stop(); return; }
            if (JumpBox.IsVisible || Overlay.IsMouseCaptureWithin || picker != null) return;
            HideControls();
        };
        Overlay.PreviewTouchDown += (_, _) => Reveal();
        Overlay.PreviewMouseDown += (_, _) => Reveal();
        Overlay.PreviewMouseUp += (_, _) => Reveal();
        timer.Tick += (_, _) => Tick(); timer.Start();
    }
    void PreviewPosition(Point point)
    {
        // Use the track's thumb geometry so clicks and drags agree at both ends.
        if (Timeline.Template.FindName("PART_Track", Timeline) is not System.Windows.Controls.Primitives.Track track) return;
        double thumb = track.Thumb.ActualWidth;
        if (track.ActualWidth <= thumb) return;
        double x = Timeline.TranslatePoint(point, track).X;
        double fraction = Math.Clamp((x - thumb / 2) / (track.ActualWidth - thumb), 0, 1);
        long position = (long)Math.Round(fraction * Timeline.Maximum);
        Timeline.ToolTip = Clock(position);
        if (!Timeline.IsMouseCaptured) return;
        Timeline.Value = position;
        Elapsed.Text = Clock(position);
        Remaining.Text = "−" + Clock((long)Timeline.Maximum - position);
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
        Dismiss(); ResetCredits();
        long ticket = ++launch;
        if (player?.Current is { Audio: true } && !t.Audio) { savedSongs = [.. player.Queue]; songIndex = player.Index; }
        opening = true; SilenceMenu(); player?.Stop();
        StopPet();
        ClearPlayingArt();
        shown = false;
        if (!t.Audio)
        {
            SetPlayingArt(t);
            Timeline.IsEnabled = false;
            Cover.Background = !Video.IsVisible && !Reduced && Wall.Source != null
                ? new ImageBrush(Wall.Source) { Stretch = Stretch.UniformToFill } : Brushes.Black;
            EnterVideo();
            Cover.BeginAnimation(OpacityProperty, null); Cover.Opacity = 1;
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
        if (player?.Current is not { } t) { RenderProgress(false); return; }
        var f = player.Read(); long time = Environment.TickCount64;
        RenderProgress(!Reduced && WindowState != WindowState.Minimized && f.Ready && f.Playing && !f.Paused &&
            (t.Audio ? songSeek?.IsVisible == true : Timeline.IsVisible));
        if (QueuePolicy.Advance(player.Session, f.Session, f.Ended))
        {
            int i = player.Index; var q = player.Queue;
            player.Stop(true);
            int repeatMode = t.Audio ? player.Repeat : videoRepeat;
            if (!t.Audio && randomVideo && q.Count > 1 && repeatMode != 2) { Start(q, (i + Random.Shared.Next(1, q.Count)) % q.Count, true); return; }
            if (repeatMode == 2) { Start(q, i, true); return; }
            if (i + 1 >= q.Count) { if (repeatMode == 1) Start(q, 0, true); else Stop(); return; }
            if (t.Season >= 0 && skipNext) { Stop(); return; }
            if (t.Season >= 0 && (QueuePolicy.Gap(t, q[i + 1]) || prefs.GetValueOrDefault("next") == "off"))
            { Stop(); UpNext(q, i + 1, QueuePolicy.Gap(t, q[i + 1])); }
            else Start(q, i + 1, q[i + 1].Season < 0);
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
            shown = true; if (full) ApplyFraming(); player.Volume(muted ? 0 : volume); now.Text = playingTitle;
            Animate(Cover, OpacityProperty, 1, 0, 210); Reveal();
        }
        if (shown && time - saved >= 2000 && f.Playing) { player.Record(f); saved = time; }
        if (t.Audio) { UpdateSong(f); return; }
        Credits(t, f);
        UpdateVideoGlass(t, f);
        UpdatePet(t, f);
        if (WallClock.IsVisible) WallClock.UpdateTime();
        if (!Timeline.IsMouseCaptureWithin)
        {
            Timeline.IsEnabled = f.Seekable && f.Length > 0; Timeline.Maximum = Math.Max(1, f.Length);
            if (!renderingProgress) Timeline.Value = Math.Max(0, f.Time);
            Elapsed.Text = Clock(f.Time); Remaining.Text = "−" + Clock(f.Length - f.Time);
        }
        playSymbol.Data = f.Paused ? PlayShape : PauseShape;
        miniPause.Content = f.Paused ? "\uE768" : "\uE769";

    }
    void UpNext(List<Track> queue, int i, bool gap)
    {
        ShowSheet(gap ? "Episode gap" : "Up next");
        Panel.Children.Add(Text(queue[i].Caption, 20));

        var label = Text(gap ? "An episode is missing or another version was found. Skip ahead?" : "Autoplay is off. Play the next episode?");
        Panel.Children.Add(label);
        Footer.Children.Add(Btn("Play now", () => Start(queue, i), "Primary")); Footer.Children.Add(Btn("Cancel", () => Dismiss()));
    }
    void Step(int delta)
    {
        if (player?.Current == null) return;
        if (delta < 0 && player.Read().Time > 3500) { player.Seek(0); return; }
        Start(player.Queue, player.Index + delta, player.Current.Season < 0);
    }
    void Stop()
    {
        ClearPlayingArt();
        StopPet();
        launch++; opening = false; player?.Stop();
        ExitVideo(); Mini.Visibility = Collapsed;
        Refresh(); Animate(Browse, OpacityProperty, .45, 1, 190);
        if (Actions.Children.Count > 0 && Stage.IsVisible) Actions.Children[0].Focus();
    }
    void Shutdown()
    {
        ClearPlayingArt();
        StopPet();
        ResetCredits(); guideWork.Cancel(); networkWork.Cancel();
        RenderProgress(false);
        System.Windows.Interop.ComponentDispatcher.ThreadFilterMessage -= PlayerMessage;
        launch++; idleTimer.Stop(); timer.Stop(); player?.Stop(); menu.Close();
        if (engine.IsCompletedSuccessfully) engine.Result.Dispose();
        else _ = engine.ContinueWith(t => t.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
    }
    void Toggle() { player?.Pause(); Reveal(); if (Video.IsVisible) Overlay.Focus(); }
    void Reveal() { if (closingLayer || !Video.IsVisible) return; idleTimer.Stop(); idleTimer.Start(); Chrome.Visibility = floating ? Collapsed : Visible; FloatTools.Visibility = floating ? Visible : Collapsed; Overlay.Cursor = Cursors.Arrow; }
    Point pointer;
    void Wake(object s, MouseEventArgs e) { var p = e.GetPosition(Overlay); if ((p - pointer).Length > 4) { pointer = p; Reveal(); } }
    void VideoClick(object s, MouseButtonEventArgs e) { if (Chrome.IsMouseOver || JumpBox.IsMouseOver || FloatTools.IsMouseOver || Countdown.IsMouseOver) return; if (e.ClickCount == 2) Fullscreen(); else if (floating && Mouse.LeftButton == MouseButtonState.Pressed) DragMove(); else Reveal(); }
    void Seek(long offset) { if (player != null) player.Seek(player.Read().Time + offset); Reveal(); }
    void Mute() { muted = !muted; player?.Volume(muted ? 0 : volume); Reveal(); }
    void SetVolume(int value) { muted = false; volume = Math.Clamp(value, 0, 100); player?.Volume(volume); level.Value = volume; Save("volume", volume.ToString()); }
    void Picker(bool audio)
    {
        if (player?.Current == null) return;
        var menu = new ContextMenu { PlacementTarget = Chrome };
        if (audio) menu.Items.Add(EqualizerMenu());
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
