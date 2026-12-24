using System.Net.Http;
namespace Orpheus;

public partial class MainWindow
{
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(14) };
    Tmdb Provider() => new(http, db.Folder, () => prefs.GetValueOrDefault("online") == "off" ? null : ReadToken());
    static string Explain(Exception e) => e switch
    {
        InvalidOperationException => e.Message,
        OperationCanceledException => "Request timed out. Try again.",
        HttpRequestException => "Connection failed. Check your internet access.",
        _ => "Could not read the provider response or artwork."
    };
    void Identify(Shelf shelf, bool artOnly)
    {
        ShowSheet(artOnly ? "Find artwork" : "Identify media");
        if (prefs.GetValueOrDefault("online") == "off") { Panel.Children.Add(Text("Enable TMDB in Settings first.")); return; }
        var query = Field("Search TMDB", shelf.Title);
        var tv = Check("TV series (clear for movies)", shelf.Type == Kind.Series);
        var year = Field("Year (optional)", shelf.Items[0].Year);
        var status = Text(""); Panel.Children.Add(status);
        var results = new StackPanel(); Panel.Children.Add(results);
        CancellationTokenSource? previous = null;
        async void SearchNow()
        {
            previous?.Cancel(); previous = CancellationTokenSource.CreateLinkedTokenSource(sheetWork.Token); var token = previous.Token;
            results.Children.Clear(); status.Text = "Searching…";
            try
            {
                var found = await Provider().Search(query.Text, tv.IsChecked == true, year.Text, prefs.GetValueOrDefault("language", "en-US"), token);
                if (token.IsCancellationRequested) return;
                status.Text = found.Length == 0 ? "No matches. Try a different year or title." : "TMDB    /    " + found.Length + " results";
                foreach (var x in found)
                {
                    var b = Btn(x.Title + "    " + x.Year, () =>
                    {
                        if (artOnly) { Gallery(shelf, x.Key); return; }
                        if (MessageBox.Show(this, $"Apply {x.Title} ({x.Year}) and its description to {shelf.Title}? Your files, custom title and artwork stay unchanged.", "Confirm match", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                        var info = shelf.Info with { Name = x.Title, Plot = x.Overview, Year = x.Year, Provider = x.Key };
                        Dismiss(); Update(shelf, info); Gallery(shelf with { Info = info }, x.Key);
                    });
                    results.Children.Add(b); var desc = Text((x.Original == x.Title ? "" : x.Original + "   ·   ") + x.Overview, 14); desc.MaxHeight = 63; desc.TextTrimming = TextTrimming.CharacterEllipsis; results.Children.Add(desc);
                }
            }
            catch (Exception ex) { if (!token.IsCancellationRequested) status.Text = Explain(ex); }
        }
        query.KeyDown += (_, e) => { if (e.Key == Key.Enter) SearchNow(); }; Footer.Children.Add(Btn("Search TMDB", SearchNow, "Primary"));
    }
    async void Gallery(Shelf shelf, string key)
    {
        ShowSheet("Choose background");
        var token = sheetWork.Token; var provider = Provider(); var status = Text("Loading TMDB backdrops…"); Panel.Children.Add(status);
        Footer.Children.Add(Btn("Local artwork", () => Studio(shelf))); Footer.Children.Add(Btn("Retry", () => Gallery(shelf, key)));
        var wrap = new WrapPanel(); Panel.Children.Add(wrap);
        int choice = 0;
        try
        {
            var photos = await provider.Pictures(key, token);
            if (token.IsCancellationRequested) return;
            status.Text = photos.Length == 0 ? "No backdrops available." : "Select an image to preview on Home.";
            foreach (var pic in photos.Take(30))
            {
                string file = await provider.Fetch(pic.Path, true, token); token.ThrowIfCancellationRequested();
                var b = Btn($"{pic.Width} × {pic.Height}", async () =>
                {
                    var id = ++choice;
                    try
                    {
                        string image = await provider.Fetch(pic.Path, false, token);
                        if (id == choice && !token.IsCancellationRequested) Studio(shelf, image);
                    }
                    catch (Exception ex) { if (!token.IsCancellationRequested) status.Text = Explain(ex); }
                });
                b.Background = new ImageBrush(Decode(file, 300)) { Stretch = Stretch.UniformToFill }; b.Width = 202; b.Height = 113;
                b.Content = new Border { Background = Brushes.Black, Child = Text($"{pic.Width} × {pic.Height}", 12), VerticalAlignment = VerticalAlignment.Bottom }; wrap.Children.Add(b);
            }
        }
        catch (Exception ex) { if (!token.IsCancellationRequested) status.Text = Explain(ex); }
    }
    void ApplyTheme()
    {
        if (Resources["Accent"] == null) Resources["Accent"] = new SolidColorBrush(Color.FromRgb(169, 198, 255));
        byte alpha = byte.TryParse(prefs.GetValueOrDefault("glass"), out var value) ? value : (byte)135;
        if (SystemParameters.HighContrast || prefs.GetValueOrDefault("solid") == "yes") alpha = 255;
        Resources["Tint"] = new SolidColorBrush(Color.FromArgb(alpha, 32, 40, 58)); GlassAt(Rail); GlassAt(Capsule);
    }
    void Settings()
    {
        ShowSheet("Settings");
        Panel.Children.Add(Text("Playback", 20));
        Check("Offer next episode countdown", prefs.GetValueOrDefault("next") != "off", v => Save("next", v ? "on" : "off"));
        Check("Private session • skip new playback history", privacy, v => { privacy = v; if (player != null) player.Private = v; });
        Panel.Children.Add(Text("Appearance", 20));
        Check("Reduce motion", Reduced, v => Save("motion", v ? "off" : "on"));
        Check("Reduce transparency", prefs.GetValueOrDefault("solid") == "yes", v => { Save("solid", v ? "yes" : "no"); ApplyTheme(); });
        Panel.Children.Add(Text("Glass tint", 14));
        var glass = new Slider { Minimum = 45, Maximum = 245, Value = byte.TryParse(prefs.GetValueOrDefault("glass"), out var n) ? n : 135 };
        AutomationProperties.SetName(glass, "Glass tint"); glass.ValueChanged += (_, _) => { Save("glass", ((byte)glass.Value).ToString()); ApplyTheme(); }; Panel.Children.Add(glass);
        Atmosphere();
        Panel.Children.Add(Text("Metadata    /    TMDB", 20));
        Check("Enable manual online lookup", prefs.GetValueOrDefault("online") != "off", v => Save("online", v ? "on" : "off"));
        var language = Field("Search language", prefs.GetValueOrDefault("language", "en-US")); language.LostFocus += (_, _) => Save("language", language.Text.Trim());
        var status = Text(ReadToken() == null ? "Enter your TMDB read access token below." : "Token configured. Connection untested.");
        Panel.Children.Add(status);
        Credentials(status);
        var token = sheetWork.Token;
        Panel.Children.Add(Btn("Test connection", async () =>
        {
            try { await Provider().Test(token); status.Text = "Connected to TMDB."; } catch (Exception ex) { status.Text = Explain(ex); }
        }));
        var dir = new DirectoryInfo(Path.Combine(db.Folder, "cache"));
        var files = dir.Exists ? dir.GetFiles() : [];
        Panel.Children.Add(Text("Storage    /    " + files.Sum(f => f.Length) / 1048576 + " MB of previews", 18));
        Panel.Children.Add(Btn("Clear downloaded cache • keep chosen artwork", () =>
        {
            try { foreach (var f in files) f.Delete(); Settings(); } catch (IOException) { Notify("A cached file is busy."); }
        }));
        Panel.Children.Add(Text("Keyboard shortcuts", 19));
        Panel.Children.Add(Text("Ctrl+O    Open file     ·     Ctrl+Shift+O    Add folder\nCtrl+K    Search     ·     Escape    Back\nSpace    Pause     ·     F    Fullscreen     ·     M    Mute\nC    Subtitles     ·     A    Audio     ·     Arrows    Seek / volume"));
        Panel.Children.Add(Text("Orpheus    /    LibVLC    /    " + decoder, 17));
        Panel.Children.Add(Text("This product uses the TMDB API but is not endorsed or certified by TMDB.", 13));
    }
}
