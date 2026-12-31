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
            if (t == selected) button.Background = (Brush)FindResource("ActionFrost");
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
                if (await RemoteImage(entry?.Still ?? (t.Season < 0 ? data.Poster : ""), token) is { } still)
                {
                    image.Background = new ImageBrush(still) { Stretch = Stretch.UniformToFill };
                    if (!DynamicWallpaper && s == current && t == selected && s.Info.Art == null &&
                        t.Cover == null && entry != null && !Modal.IsVisible)
                    {
                        Prior.Source = Wall.Source;
                        bitmap = still; Frame(); Animate(Wall, OpacityProperty, 0, 1, 220);
                    }
                    return;
                }
            }
            catch (Exception) { /* Keep local titles on provider failure. */ }
            if (!token.IsCancellationRequested && await LocalStill(t, token) is { } local)
                image.Background = new ImageBrush(local) { Stretch = Stretch.UniformToFill };
        }
        return row;
    }

    async Task<BitmapSource?> LocalStill(Track t, CancellationToken token)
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
                    if (frame == null) return null;
                    if (frames.Count >= 80) frames.Remove(frames.Keys.First());
                    frames[t.Key] = frame;
                }
                return token.IsCancellationRequested ? null : frame;
            }
            finally { extraction.Release(); }
        }
        catch (Exception) { return null; }
    }

    async Task<BitmapSource?> RemoteImage(string url, CancellationToken token)
    {
        if (url.Length == 0 || !OnlinePlots || prefs.GetValueOrDefault("webArt") == "off") return null;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, networkWork.Token);
        await requests.WaitAsync(linked.Token);
        try
        {
            var art = new OnlineArt(pictures, db.Folder);
            var path = await Task.Run(() => art.Get(new(url, "Catalog"), f => Decode(f, 80), linked.Token), linked.Token);
            linked.Token.ThrowIfCancellationRequested();
            return Decode(path, 320);
        }
        finally { requests.Release(); }
    }

    async void LoadPoster(Shelf shelf, Action<BitmapSource> show, CancellationToken token, Track? playing = null)
    {
        var track = playing ?? shelf.Items[0];
        bool online = !track.Audio && OnlinePlots && prefs.GetValueOrDefault("webArt") != "off" &&
            shelf.Type is Kind.Movies or Kind.Series;
        string key = $"poster|{shelf.Id}|{shelf.Info.Name}|{shelf.Info.Year}|{track.Year}";
        if (online && thumbs.TryGetValue(key, out var cached)) { show(cached); return; }
        show(Thumbnail(playing?.Cover != null ? shelf with { Items = [playing] } : shelf, original: true));
        if (track.Audio) return;

        try
        {
            if (online)
            {
                await Task.Delay(380, token);
                var listing = await ListingFor(shelf).WaitAsync(token);
                foreach (var url in new[] { listing.Poster, listing.AlternatePoster })
                {
                    try
                    {
                        var poster = await RemoteImage(url, token);
                        token.ThrowIfCancellationRequested();
                        if (poster == null || poster.PixelHeight <= poster.PixelWidth) continue;
                        if (thumbs.Count >= 48) thumbs.Remove(thumbs.Keys.First());
                        thumbs[key] = poster;
                        show(poster);
                        return;
                    }
                    catch (Exception) when (!token.IsCancellationRequested) { /* Try the next poster source. */ }
                }
            }
        }
        catch (Exception) { /* Keep local art when the listing is unavailable. */ }
        if (!token.IsCancellationRequested && track.Cover == null && shelf.Info.Art == null &&
            await LocalStill(track, token) is { } still) show(still);
    }
}
