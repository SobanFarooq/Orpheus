namespace Orpheus;

public partial class MainWindow : Window
{
    readonly Repository db = new(Environment.GetEnvironmentVariable("ORPHEUS_PROFILE") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Orpheus"));
    readonly Dictionary<string, Progress> history;
    readonly Dictionary<string, string> prefs;
    List<Shelf> library = [], visible = [];
    Shelf? current;
    Track? selected;
    readonly string[] routes = ["Home", "Movies", "Series", "Music", "Library", "Favourites", "Settings"];
    int route;
    bool ready, privacy;
    internal bool Reduced => !SystemParameters.ClientAreaAnimation || prefs.GetValueOrDefault("motion") == "off";
    readonly Stack<(int Route, string Id, string Query)> back = new();
    readonly DispatcherTimer toastTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    CancellationTokenSource sheetWork = new();
    Action? cancelPreview;
    IInputElement? restoreFocus;

    partial void TestDesktop(); public MainWindow()
    {
        InitializeComponent();
        Activated += (_, _) => { if (full) Topmost = true; };
        Deactivated += (_, _) => { if (full) Topmost = false; };
        Root.PreviewMouseLeftButtonDown += (_, _) =>
        {
            if (Search.IsKeyboardFocusWithin && !Capsule.IsMouseOver && !Modal.IsVisible) Keyboard.ClearFocus();
        };
        Modal.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource != Modal) return;
            e.Handled = true; Dismiss();
        };
        history = db.All<Progress>("progress");
        prefs = db.All<string>("prefs");
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        toastTimer.Tick += (_, _) => { Toast.Visibility = Collapsed; toastTimer.Stop(); };
        string[] icons = ["\uE80F", "\uE8B2", "\uE7F4", "\uE8D6", "\uE8B7", "\uEB51", "\uE713"];
        for (int i = 0; i < routes.Length; i++)
        {
            int index = i;
            Routes.Children.Add(GlyphButton(icons[i], routes[i], () => Navigate(index)));
        }
        Arrows.Children.Add(GlyphButton("\uE76B", "Previous title", () => Move(-1)));
        Arrows.Children.Add(GlyphButton("\uE76C", "Next title", () => Move(1)));
        Search.GotKeyboardFocus += (_, _) => Animate(Capsule, WidthProperty, Capsule.Width, 348, 150);
        Search.LostKeyboardFocus += (_, _) => Animate(Capsule, WidthProperty, Capsule.Width, 276, 150);
        SizeChanged += (_, _) => { if (ready && !floating) { LayoutHome(); if (route == 3) MusicPage(); } };
        Loaded += async (_, _) =>
        {
            SetupDisplayTiming(); SetupGlass(); SetupBackdrop(); SetupPlayback(); ApplyTheme(); ready = true; LayoutHome();
            SetupGhost();
            await Reload(prefs.GetValueOrDefault("selected"));
            await OpenPaths(Environment.GetCommandLineArgs().Skip(1).ToArray());
            WatchSources(true); TestDesktop();
        };
        Closed += (_, _) => { ready = false; sheetWork.Cancel(); synopsisWork.Cancel(); pictures.Dispose(); scan?.Cancel(); foreach (var w in watchers) w.Dispose(); tilesWork.Cancel(); glassTimer.Stop(); decode.Cancel(); Shutdown(); };
    }
    void Save(string key, string value) { prefs[key] = value; db.Set("prefs", key, value); }
    void Minimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Maximize(object s, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    void Exit(object s, RoutedEventArgs e) => Close();
    void Notify(string text)
    {
        Message.Text = text; Toast.Visibility = Visible; toastTimer.Stop(); toastTimer.Start();
    }
    void Animate(Animatable target, DependencyProperty property, double from, double to, int ms) =>
        target.BeginAnimation(property, Motion(from, to, ms));
    void Animate(UIElement target, DependencyProperty property, double from, double to, int ms) =>
        target.BeginAnimation(property, Motion(from, to, ms));
    DoubleAnimation Motion(double from, double to, int ms) => AtDisplayRate(new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(Reduced ? 1 : ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    Button Btn(string label, Action action, string? style = null)
    {
        var b = new Button { Content = label.Length > 22 ? new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, Margin = new(0, 4, 0, 4) } : label };
        if (style != null) b.Style = (Style)FindResource(style);
        AutomationProperties.SetName(b, label); AutomationProperties.SetAutomationId(b, label.Replace(" ", ""));
        b.MouseMove += Shine; b.Click += (_, _) => action();
        return b;
    }
    Button GlyphButton(string glyph, string title, Action action)
    {
        var b = Btn(glyph, action, "Icon"); b.ToolTip = title;
        AutomationProperties.SetName(b, title); AutomationProperties.SetAutomationId(b, title.Replace(" ", "")); return b;
    }
    TextBlock Text(string value, double size = 15) => new() { Text = value, FontSize = size, TextWrapping = TextWrapping.Wrap, Margin = new(5, 8, 6, 8), Foreground = (Brush)FindResource("Muted") };
    StackPanel Row(params UIElement[] items)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var item in items) row.Children.Add(item); return row;
    }
    TextBox Field(string name, string value)
    {
        Panel.Children.Add(Text(name, 13));
        var input = new TextBox { Text = value }; AutomationProperties.SetName(input, name); Panel.Children.Add(input); return input;
    }
    CheckBox Check(string name, bool value, Action<bool>? action = null)
    {
        var c = new CheckBox { Content = name, IsChecked = value }; c.Click += (_, _) => action?.Invoke(c.IsChecked == true); Panel.Children.Add(c); return c;
    }
    void ShowSheet(string title)
    {
        if (!Modal.IsVisible) restoreFocus = Keyboard.FocusedElement;
        sheetWork.Cancel(); sheetWork = new();
        Toast.Visibility = Collapsed; Panel.Children.Clear(); Footer.Children.Clear(); SheetTitle.Text = title; Scroll.StopWheel(); Scroll.ScrollToTop();
        RefreshGlass(); Sheet.Width = Math.Min(560, ActualWidth * .58); Modal.Visibility = Visible; Browse.IsHitTestVisible = false; KeyboardNavigation.SetTabNavigation(Browse, KeyboardNavigationMode.None);
        Sheet.RenderTransform = new TranslateTransform(); Animate((TranslateTransform)Sheet.RenderTransform, TranslateTransform.YProperty, 14, 0, 165);
        Animate(Sheet, OpacityProperty, 0, 1, 120);
        Dispatcher.InvokeAsync(() => Sheet.MoveFocus(new(FocusNavigationDirection.First)), DispatcherPriority.Loaded);
    }
    void Dismiss(object? sender = null, RoutedEventArgs? e = null)
    {
        if (!Modal.IsVisible) return;
        sheetWork.Cancel(); Modal.Visibility = Collapsed; Browse.IsHitTestVisible = true; KeyboardNavigation.SetTabNavigation(Browse, KeyboardNavigationMode.Continue);
        cancelPreview?.Invoke(); cancelPreview = null;
        if (restoreFocus != null) Keyboard.Focus(restoreFocus);
    }
    void Navigate(int index, bool remember = true)
    {
        if (index == 6) { Settings(); return; }
        if (remember && index != route) back.Push((route, current?.Id ?? "", Search.Text));
        route = index; Search.Clear(); Refresh();
        if (index == 4) Sources();
    }
    void GoBack()
    {
        if (Modal.IsVisible) { Dismiss(); return; }
        if (full) { Fullscreen(); return; }
        if (Video.IsVisible) { Stop(); return; }
        if (back.TryPop(out var old)) { route = old.Route; Search.Text = old.Query; Refresh(old.Id); }
        else if (route != 0) Navigate(0, false);
    }
    long revision;
    async Task Reload(string? id = null)
    {
        var stamp = ++revision;
        var data = await Task.Run(db.Library);
        if (stamp != revision || !ready) return;
        library = data; Refresh(id);
    }
    void Filter(object sender, TextChangedEventArgs e) { if (ready) Refresh(); }
    void Refresh(string? id = null)
    {
        var shift = (TranslateTransform)Indicator.RenderTransform;
        Animate(shift, TranslateTransform.YProperty, shift.Y, route * 48, 145);
        for (int i = 0; i < Routes.Children.Count; i++) ((Button)Routes.Children[i]).Tag = i == route ? "ActiveRoute" : null;
        Hint.Visibility = Search.Text.Length > 0 ? Collapsed : Visible;
        string q = Search.Text.Trim();
        visible = library.Where(x => route switch
        {
            0 => x.Type != Kind.Music || q != "",
            1 => x.Type == Kind.Movies,
            2 => x.Type == Kind.Series,
            3 => x.Type == Kind.Music || x.Items.All(t => t.Audio),
            5 => x.Info.Favourite,
            _ => true
        }).Where(x => x.Title.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Items.Any(t => t.Label.Contains(q, StringComparison.OrdinalIgnoreCase) || t.Artist.Contains(q, StringComparison.OrdinalIgnoreCase)))
        .OrderByDescending(x => x.Items.Max(t => history.GetValueOrDefault(t.Key)?.Updated ?? 0)).ToList();
        Select(visible.Find(x => x.Id == (id ?? current?.Id)) ?? visible.FirstOrDefault(), false);
    }
    void Move(int delta)
    {
        if (visible.Count > 0) Select(visible[(visible.IndexOf(current!) + delta + visible.Count) % visible.Count]);
    }
    void Select(Shelf? x, bool deliberate = true)
    {
        current = x;
        if (deliberate && x != null && !privacy) Save("selected", x.Id);
        selected = x?.Continue(history);
        DrawGuide(x);
        Diffuse.Visibility = route == 3 ? Visible : Collapsed; Stage.Visibility = route == 3 ? Collapsed : Visible; Music.Visibility = route == 3 ? Visible : Collapsed;
        SetArt(x?.Info ?? HomeArt(), selected?.Cover);
        if (route == 3) { MusicPage(); return; }
        DataContext = HomeModel.Create(x, selected, routes[route], Search.Text, library.Count); FitHeading();
        Summary.Visibility = Visible;
        Summary.ToolTip = null;
        Summary.Text = ((HomeModel)DataContext).Description;
        Describe(x, selected, Summary);
        Actions.Children.Clear();
        Heading.ContextMenu = null; Episode.Visibility = Watch.Visibility = Collapsed;
        if (x == null)
        {
            Actions.Children.Add(Primary("\uE8E5", "Open file", OpenFile));
            Actions.Children.Add(Btn("Add folder", PickFolder));
            if (library.Count > 0) Actions.Children.Add(Btn("Library", () => Navigate(4)));
        }
        else
        {
            var t = selected!;
            var state = history.GetValueOrDefault(t.Key) ?? new();
            if (x.Type != Kind.Movies || state.Resume > 0)
            {
                Episode.Text = (state.Resume > 0 ? "Continue watching    ·    " : "") + (x.Type == Kind.Movies ? Clock(state.Position) : t.Caption);
                Episode.Visibility = Visible;
            }
            if (state.Duration > 0 && state.Position > 0) { Watch.Visibility = Visible; Fill.Width = 282 * Math.Clamp((double)state.Position / state.Duration, 0, 1); }
            Actions.Children.Add(Primary("\uE768", state.Resume > 0 ? "Resume" : "Play", () => PlayShelf(x, t)));
            Actions.Children.Add(Btn(x.Type == Kind.Series ? "Episodes" : "Details", () => Details(x)));
            Actions.Children.Add(GlyphButton(x.Info.Favourite ? "\uEB52" : "\uEB51", "Toggle favourite", () => Favourite(x)));
            Actions.Children.Add(GlyphButton("\uE712", "More", () => More(x)));
            Heading.ContextMenu = MenuFor(x);
        }
        Strip.Visibility = visible.Count > 0 ? Visible : Collapsed;
        Section.Text = route == 0 ? (Search.Text != "" ? "Search results" : "Your library") : routes[route];
        Arrows.Visibility = visible.Count > 1 ? Visible : Collapsed;
        Animate(Hero, OpacityProperty, .45, 1, 135); DrawTiles(); RefreshGlass();
    }
    Button Primary(string glyph, string name, Action action)
    {
        var b = Btn(name, action, "Primary"); b.Content = Row(new TextBlock { Text = glyph, FontFamily = new("Segoe MDL2 Assets"), VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 10, 0) }, new TextBlock { Text = name }); return b;
    }
    void FitHeading()
    {
        var title = (DataContext as HomeModel)?.Title ?? "";
        double estimate = Math.Sqrt(1.35 * Hero.Width * Math.Max(110, ActualHeight * .23) / Math.Max(1, title.Length));
        Heading.FontSize = Math.Min(ActualHeight < 690 ? 48 : Math.Clamp(ActualWidth * .055, 54, 88), Math.Max(19, estimate));
        Heading.LineHeight = Heading.FontSize * 1.16;
    }
    void LayoutHome()
    {
        bool small = ActualHeight < 690;
        Stage.Margin = new(126, 96, 40, small ? 28 : 40);
        Guide.Width = Math.Clamp(ActualWidth * .235, 240, 340);
        Hero.Width = Math.Max(425, ActualWidth * .43); Heading.FontSize = small ? 48 : Math.Clamp(ActualWidth * .055, 54, 88);
        Heading.LineHeight = Heading.FontSize * 1.1; Heading.MaxHeight = double.PositiveInfinity; FitHeading();
        Summary.MaxHeight = small ? 52 : 77; Frame(); DrawTiles();
    }
    void DrawTiles()
    {
        tilesWork.Cancel(); tilesWork = new(); Tiles.Children.Clear(); if (route == 3 || current == null) return;
        double height = Math.Min(ActualHeight * .226, 226);
        int idx = visible.IndexOf(current);
        foreach (var item in visible.Skip(Math.Max(0, idx - 2)).Take(9))
        {
            bool active = item == current;
            var b = Btn(item.Title, () => Select(item));
            b.Padding = new(0); b.Margin = new(4, 3, 10, 3); b.Background = Brushes.Transparent;
            var label = new TextBlock { Text = item.Title, TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 38, FontSize = 14 };
            var surface = new Border { CornerRadius = new(14) };
            surface.Child = new Border
            {
                CornerRadius = new(9), VerticalAlignment = VerticalAlignment.Bottom, Margin = new(5, 0, 5, 8),
                Background = new SolidColorBrush(Color.FromArgb(160, 4, 7, 15)),
                Child = new Viewbox { StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new(6, 4, 6, 4), Child = label }
            };
            void ShowTile(BitmapSource source)
            {
                // Keep the original proportions for posters, local backdrops and video frames.
                double ratio = (double)source.PixelWidth / source.PixelHeight;
                b.Width = Math.Min(height * ratio, ActualWidth * .22);
                b.Height = b.Width / ratio;
                label.Width = Math.Max(42, b.Width - 22);
                surface.Background = new ImageBrush(source) { Stretch = Stretch.Uniform };
            }
            LoadPoster(item, ShowTile, tilesWork.Token);
            b.Tag = "Image"; b.ToolTip = item.Title; b.Content = surface; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.VerticalContentAlignment = VerticalAlignment.Stretch;
            System.Windows.Controls.Primitives.Selector.SetIsSelected(b, active);
            b.ContextMenu = MenuFor(item); b.RenderTransformOrigin = new(.5, .5);
            var scale = new ScaleTransform(); b.RenderTransform = scale;
            void Lift(double v) { Animate(scale, ScaleTransform.ScaleXProperty, scale.ScaleX, v, 105); Animate(scale, ScaleTransform.ScaleYProperty, scale.ScaleY, v, 105); }
            b.MouseEnter += (_, _) => Lift(1.035); b.MouseLeave += (_, _) => Lift(1);
            Tiles.Children.Add(b);
        }
    }
}
public record HomeModel(string Kicker, string Title, string Description)
{
    public static HomeModel Create(Shelf? x, Track? t, string route, string query, int count)
    {
        if (x == null || t == null) return new("O R P H E U S    /    " + route.ToUpperInvariant(), query != "" ? "No results" : count == 0 ? "Your cinema" : route,
            query != "" ? "Try another title, episode or artist." : count == 0 ? "Open a file or bring your favourite films, series and music together in one library." : "No titles here yet. Open a file or browse your library.");
        string kind = x.Type switch { Kind.Movies => "MOVIE", Kind.Series => "TV SERIES", Kind.Music => "ALBUM", _ => "PLAYLIST" };
        var year = x.Info.Year != "" ? x.Info.Year : t.Year;
        int seasons = x.Items.Select(y => y.Season).Distinct().Count();
        string info = x.Type == Kind.Movies ? (t.Duration > 0 ? $"{Math.Ceiling(t.Duration / 60000d)} min   ·   " : "") + Path.GetExtension(t.Path).TrimStart('.').ToUpperInvariant() :
            x.Type == Kind.Series ? $"{seasons} season{(seasons == 1 ? "" : "s")}   ·   {x.Items.Length} episode{(x.Items.Length == 1 ? "" : "s")}" : $"{x.Items.Length} items";
        return new(kind + (year == "" ? "" : "     /     " + year) + "     /     " + info, x.Title, x.Info.Plot);
    }
}
