namespace Orpheus;

public partial class MainWindow
{
    readonly MediaPlayer menu = new() { Volume = 0 };
    string? menuPath;
    string DefaultMenu => Path.Combine(AppContext.BaseDirectory, "assets", "ambientbackground.mp3");
    string MenuFile => prefs.GetValueOrDefault("menuFile", File.Exists(DefaultMenu) ? DefaultMenu : prefs.GetValueOrDefault("ambience", ""));
    void Atmosphere()
    {
        Panel.Children.Add(Text("Menu ambience", 20));
        var label = Text(MenuFile == "" ? "Silent" : Path.GetFileName(MenuFile));
        Panel.Children.Add(label);
        Panel.Children.Add(Row(Btn("Choose local audio", () =>
        {
            var d = new OpenFileDialog { Filter = "Local ambience|*.wav;*.mp3;*.wma;*.m4a" };
            if (d.ShowDialog() == true) { Save("menuFile", d.FileName); label.Text = d.SafeFileName; }
        }), Btn("Default", () => { Save("menuFile", File.Exists(DefaultMenu) ? DefaultMenu : ""); label.Text = MenuFile == "" ? "Silent" : Path.GetFileName(MenuFile); SilenceMenu(); }), Btn("Silence", () => { Save("menuFile", ""); label.Text = "Silent"; SilenceMenu(); })));
        var gain = new Slider { Maximum = 40, Value = int.TryParse(prefs.GetValueOrDefault("gain"), out int v) ? v : 12 };
        AutomationProperties.SetName(gain, "Menu volume"); gain.ValueChanged += (_, _) => Save("gain", ((int)gain.Value).ToString()); Panel.Children.Add(gain);
    }
    void SilenceMenu() { menu.Volume = 0; menu.Pause(); }
    void AmbienceTick()
    {
        if (opening || engine.IsCompletedSuccessfully && !engine.Result.Idle) return;
        var path = menuPath == null ? MenuFile : prefs.GetValueOrDefault("menuFile", menuPath);
        if (player?.Current != null || Video.IsVisible || path == "") return;
        if (menuPath != path)
        {
            menu.Close(); menuPath = path;
            if (!File.Exists(path)) { Notify("Menu audio is unavailable."); return; }
            menu.MediaEnded -= Loop; menu.MediaEnded += Loop;
            menu.MediaFailed -= AudioFailed; menu.MediaFailed += AudioFailed;
            menu.Volume = 0; menu.Open(new Uri(path));
        }
        double target = WindowState != WindowState.Minimized ? (int.TryParse(prefs.GetValueOrDefault("gain"), out int n) ? n : 12) / 100d : 0;
        if (menu.Volume == 0 && target > 0) menu.Play();
        menu.Volume = Math.Clamp(menu.Volume + Math.Clamp(target - menu.Volume, -.025, .025), 0, 1);
        if (menu.Volume == 0) menu.Pause();
    }
    void Loop(object? sender, EventArgs e) { menu.Position = TimeSpan.Zero; if (menu.Volume > 0 && !opening && player?.Current == null && !Video.IsVisible) menu.Play(); }
    void AudioFailed(object? sender, ExceptionEventArgs e) { SilenceMenu(); Notify("Choose another menu audio file."); }
    Slider? songSeek;
    TextBlock? songTime;
    Button? songPause;
    void MusicPage()
    {
        Music.Children.Clear(); Mini.Visibility = Collapsed;
        var active = player?.Current is { Audio: true };
        var song = active ? player!.Current : selected;
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Clamp(ActualWidth * .33, 310, 480) };
        Music.Children.Add(left);
        left.Children.Add(Text(active ? "N O W    P L A Y I N G" : "M U S I C", 13));
        if (song == null)
        {
            left.Children.Add(Text("Your music", 42)); left.Children.Add(Btn("Add folder", PickFolder, "Primary")); left.Children.Add(Btn("Open file", OpenFile));
        }
        else
        {
            var side = Math.Clamp((ActualHeight - 420) * .80, 135, 350);
            var album = library.Find(x => x.Type == Kind.Music && x.Items.Any(t => t.Key == song.Key)) ?? current;
            var art = new Border
            {
                Width = side,
                Height = side,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new(19),
                Background = new ImageBrush(album == null ? fallback : Thumbnail(album)) { Stretch = Stretch.UniformToFill }
            };
            left.Children.Add(art);
            var label = Text(active ? song.Label : song.Title, 28); label.Width = left.Width - 18; left.Children.Add(new Viewbox { StretchDirection = StretchDirection.DownOnly, MaxHeight = 84, HorizontalAlignment = HorizontalAlignment.Left, Child = label });
            left.Children.Add(Text(song.Artist, 16));
            if (album != null)
            {
                var description = Text("", 14);
                description.MaxHeight = 42;
                description.TextTrimming = TextTrimming.CharacterEllipsis;
                left.Children.Add(description);
                Describe(album, song, description);
            }
            if (active)
            {
                songTime = Text("", 13); songSeek = new Slider { IsMoveToPointEnabled = true, Width = 185 }; WireSeek(songSeek); left.Children.Add(Row(songSeek, songTime));
                songPause = GlyphButton("\uE769", "Pause or play", () => player!.Pause());
                left.Children.Add(Row(GlyphButton("\uE892", "Previous", () => Step(-1)), songPause, GlyphButton("\uE893", "Next", () => Step(1)), GlyphButton("\uE71A", "Stop", Stop),
                    Btn(new[] { "Repeat off", "Repeat all", "Repeat one" }[player!.Repeat], () => { player.Repeat = (player.Repeat + 1) % 3; MusicPage(); })));
                var volumeBar = new Slider { Maximum = 100, Value = volume, Width = 130 }; volumeBar.ValueChanged += (_, _) => SetVolume((int)volumeBar.Value);
                left.Children.Add(Row(Text("Volume", 13), volumeBar, Btn("Save queue", () => ManualEditor(player.Queue.ToArray(), "My playlist"))));
            }
            else if (current != null) left.Children.Add(Row(Btn("Play", () => PlayShelf(current, song), "Primary"), Btn("Tracks", () => Details(current)), GlyphButton("\uE712", "More", () => More(current))));
        }
        var contents = new StackPanel();
        contents.Children.Add(Btn("Audio equalizer", EqualizerSheet));
        var sidePanel = new Border
        {
            Style = (Style)FindResource("Glass"),
            Background = (Brush)FindResource("Deep"),
            Width = Math.Clamp(ActualWidth * .40, 375, 660),
            Padding = new(16),
            HorizontalAlignment = HorizontalAlignment.Right,
            Child = new WheelViewer { Content = contents, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
        };
        Music.Children.Add(sidePanel);
        if (savedSongs.Count > 0) contents.Children.Add(Btn("Return to previous queue", () => Start(savedSongs, songIndex)));
        if (active)
        {
            contents.Children.Add(Text("Up next", 22));
            for (int n = player!.Index + 1; n < player.Queue.Count; n++)
            {
                int i = n; var t = player.Queue[i]; var b = Btn(t.Label, () => Start(player.Queue, i)); b.Width = sidePanel.Width - 220;
                contents.Children.Add(Row(b, GlyphButton("\uE70E", "Move earlier", () => { player.Move(i, i - 1); MusicPage(); }),
                    GlyphButton("\uE70D", "Move later", () => { player.Move(i, i + 1); MusicPage(); }),
                    GlyphButton("\uE711", "Remove", () => { player.Queue.RemoveAt(i); MusicPage(); })));
            }
        }
        contents.Children.Add(Text("Albums & playlists", 20));
        foreach (var album in visible)
        {
            var b = Btn(album.Title, () => { if (active) PlayShelf(album, album.Items[0]); else Select(album); }); b.Width = sidePanel.Width - 175; b.ContextMenu = MenuFor(album);
            var row = Row(b);
            if (active)
            {
                row.Children.Add(GlyphButton("\uE893", "Play next", () => { player!.Queue.InsertRange(player.Index + 1, album.Items); MusicPage(); }));
                row.Children.Add(GlyphButton("\uE710", "Append", () => { player!.Queue.AddRange(album.Items); MusicPage(); }));
            }
            contents.Children.Add(row);
        }
    }
    void UpdateSong(Frame frame)
    {
        if (route != 3)
        {
            if (!Mini.IsVisible)
            {
                Mini.Margin = new(0, 0, 40, 22);
                Mini.Child = Row(GlyphButton("\uE768", "Play or pause", () => player?.Pause()), Btn(player!.Current!.Label, () => Navigate(3)), GlyphButton("\uE71A", "Stop", Stop)); Mini.Visibility = Visible;
            }
            return;
        }
        if (songSeek == null || songSeek.IsMouseCaptureWithin) return;
        songSeek.Maximum = Math.Max(1, frame.Length);
        if (!renderingProgress) songSeek.Value = Math.Max(0, frame.Time);
        songTime!.Text = Clock(frame.Time) + " / " + Clock(frame.Length);
        songPause!.Content = frame.Paused ? "\uE768" : "\uE769";
    }
}
