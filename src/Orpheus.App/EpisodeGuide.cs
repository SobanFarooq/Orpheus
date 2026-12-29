namespace Orpheus;

public partial class MainWindow
{
    readonly Dictionary<(string, string, Kind), Task<OnlineArt.Listing>> listings = [];
    readonly SemaphoreSlim requests = new(3);
    CancellationTokenSource guideWork = new(), networkWork = new();

    async Task<OnlineArt.Listing> ListingFor(Shelf shelf)
    {
        if (!OnlinePlots || shelf.Type is not (Kind.Movies or Kind.Series)) return new();
        var title = shelf.Info.Name.Length > 0 ? shelf.Info.Name : shelf.Name;
        var year = shelf.Info.Year.Length > 0 ? shelf.Info.Year : shelf.Items[0].Year;
        var key = (title, year, shelf.Type);
        if (!listings.TryGetValue(key, out var task))
        {
            if (listings.Count >= 120) listings.Remove(listings.Keys.First());
            listings[key] = task = Fetch(networkWork.Token);
        }
        try { return await task; }
        catch { if (listings.GetValueOrDefault(key) == task) listings.Remove(key); throw; }

        async Task<OnlineArt.Listing> Fetch(CancellationToken token)
        {
            await requests.WaitAsync(token);
            try { return await new OnlineArt(pictures, db.Folder).Lookup(title, year, shelf.Type == Kind.Series, token); }
            finally { requests.Release(); }
        }
    }

    void DrawGuide(Shelf? shelf)
    {
        guideWork.Cancel(); guideWork.Dispose(); guideWork = new();
        if (!OnlinePlots) { networkWork.Cancel(); networkWork.Dispose(); networkWork = new(); listings.Clear(); }
        GuideRows.Children.Clear();
        bool series = shelf?.Items.Length > 1;
        Guide.Visibility = shelf == null || route == 3 || (!series && visible.Count < 2) ? Collapsed : Visible;
        if (Guide.Visibility == Collapsed || shelf == null) return;
        GuideTitle.Text = series ? "Episodes" : "More to watch";
        int last = -2;
        var rows = series ? shelf.Items.Select(t => (shelf, t)) :
            visible.Where(s => s != shelf && !s.Items[0].Audio).Take(12).Select(s => (s, s.Continue(history)));
        GuideScroll.ScrollToTop();
        foreach (var (s, t) in rows)
        {
            if (series && t.Season >= 0 && last != t.Season)
            {
                last = t.Season;
                GuideRows.Children.Add(Text(last == 0 ? "Specials" : "Season " + last, 13));
            }
            var button = Btn(t.Caption, () => { if (series) PlayShelf(s, t); else Select(s); });
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.Padding = new(5);
            button.Background = new SolidColorBrush(Color.FromArgb(t == selected ? (byte)55 : (byte)9, 255, 255, 255));
            button.Content = GuideContent(s, t, series ? t.Caption : s.Title, double.NaN, guideWork.Token);
            GuideRows.Children.Add(button);
        }
    }

    FrameworkElement GuideContent(Shelf s, Track t, string caption, double width, CancellationToken token)
    {
        var row = new DockPanel { Width = width };
        var image = new Border { Width = 90, Height = 56, CornerRadius = new(13), Margin = new(0, 0, 9, 0),
            Background = new ImageBrush(Thumbnail(s)) { Stretch = Stretch.UniformToFill } };
        var name = new TextBlock { Text = caption, FontSize = 13, TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 36 };
        var plot = new TextBlock { FontSize = 12, Foreground = Brushes.WhiteSmoke, Opacity = .86,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 33, FontWeight = FontWeights.Normal };
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(name); words.Children.Add(plot);
        row.Children.Add(image); row.Children.Add(words);
        ScrollViewer viewport = double.IsNaN(width) ? GuideScroll : Scroll;
        row.Loaded += Begin;
        row.Unloaded += (_, _) => viewport.ScrollChanged -= CheckPosition;
        void Begin(object sender, RoutedEventArgs args)
        {
            if (token.IsCancellationRequested) return;
            viewport.ScrollChanged += CheckPosition;
            CheckPosition(null, null);
        }
        void CheckPosition(object? sender, ScrollChangedEventArgs? args)
        {
            if (token.IsCancellationRequested || !row.IsLoaded) return;
            var top = row.TranslatePoint(new Point(), viewport).Y;
            if (top < -240 || top > viewport.ActualHeight + 160) return;
            viewport.ScrollChanged -= CheckPosition;
            row.Loaded -= Begin;
            Load();
        }
        async void Load()
        {
            try
            {
                await Task.Delay(350, token);
                var data = await ListingFor(s).WaitAsync(token);
                token.ThrowIfCancellationRequested();
                var entry = data.Episodes.GetValueOrDefault((t.Season, t.Episode));
                if (entry?.Name is { Length: > 0 }) name.Text = caption.Replace(t.Caption, (t with { Label = entry.Name }).Caption);
                plot.Text = entry?.Plot ?? (t.Season < 0 ? data.Plot : "");
                row.ToolTip = new TextBlock { Text = (name.Text + "\n" + plot.Text).Trim(), MaxWidth = 380, TextWrapping = TextWrapping.Wrap };
                if (await RemoteImage(entry?.Still ?? (t.Season < 0 ? data.Poster : ""), image, token))
                {
                    if (s == current && t == selected && s.Info.Art == null && t.Cover == null && entry != null &&
                        image.Background is ImageBrush { ImageSource: BitmapSource still } && !Modal.IsVisible)
                    {
                        Prior.Source = Wall.Source;
                        bitmap = still; Frame(); Animate(Wall, OpacityProperty, 0, 1, 220);
                    }
                    return;
                }
            }
            catch (Exception) { /* Keep local titles on provider failure. */ }
            if (!token.IsCancellationRequested) await LocalStill(t, image, token);
        }
        return row;
    }

    async Task LocalStill(Track t, Border target, CancellationToken token)
    {
        try
        {
            await extraction.WaitAsync(token);
            try
            {
                if (!frames.TryGetValue(t.Key, out var frame))
                {
                    frame = await Task.Run(() => ShellPicture.Read(t.Path), token);
                    var exe = Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
                    if (frame == null && !privacy && File.Exists(exe))
                    {
                        var temp = Path.Combine(db.Folder, Guid.NewGuid() + ".jpg");
                        try
                        {
                            await Extract(exe, t.Path, t.Duration > 10000 ? Math.Min(30000, t.Duration / 5) : 0, temp, token, true);
                            if (File.Exists(temp)) frame = Decode(temp, 360);
                        }
                        finally { File.Delete(temp); }
                    }
                    if (frame == null) return;
                    if (frames.Count >= 80) frames.Remove(frames.Keys.First());
                    frames[t.Key] = frame;
                }
                if (!token.IsCancellationRequested) target.Background = new ImageBrush(frame) { Stretch = Stretch.UniformToFill };
            }
            finally { extraction.Release(); }
        }
        catch (Exception) { /* Missing or busy media keeps its title artwork. */ }
    }

    async Task<bool> RemoteImage(string url, Border surface, CancellationToken token)
    {
        if (url.Length == 0 || !OnlinePlots || prefs.GetValueOrDefault("webArt") == "off") return false;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, networkWork.Token);
        await requests.WaitAsync(linked.Token);
        try
        {
            var art = new OnlineArt(pictures, db.Folder);
            var path = await Task.Run(() => art.Get(new(url, "Catalog"), f => Decode(f, 80), linked.Token), linked.Token);
            linked.Token.ThrowIfCancellationRequested();
            surface.Background = new ImageBrush(Decode(path, 320)) { Stretch = Stretch.UniformToFill };
            return true;
        }
        finally { requests.Release(); }
    }

    async void LoadPoster(Shelf s, Border surface, CancellationToken token)
    {
        try
        {
            if (!s.Items[0].Audio && s.Items[0].Cover == null && s.Info.Art == null)
                await LocalStill(s.Items[0], surface, token);
            if (!OnlinePlots || s.Info.Art != null || prefs.GetValueOrDefault("webArt") == "off") return;
            await Task.Delay(380, token);
            var data = await ListingFor(s).WaitAsync(token);
            await RemoteImage(data.Poster, surface, token);
        }
        catch (Exception) { /* Local artwork stays visible. */ }
    }
}
