
namespace Orpheus;

public partial class MainWindow
{
    void ApplyTheme()
    {
        if (Resources["Accent"] == null) Resources["Accent"] = new SolidColorBrush(Color.FromRgb(169, 198, 255));
        byte alpha = byte.TryParse(prefs.GetValueOrDefault("glass"), out var value) ? value : (byte)135;
        if (SystemParameters.HighContrast || prefs.GetValueOrDefault("solid") == "yes") alpha = 255;
        bool adapt = prefs.GetValueOrDefault("chameleon") != "off" && !SystemParameters.HighContrast;
        var c = artworkColor;
        var highlight = adapt ? Color.FromRgb((byte)(144 + c.R * .43), (byte)(144 + c.G * .43), (byte)(144 + c.B * .43))
            : Color.FromRgb(169, 198, 255);
        // Push reflected light toward the dominant hue, keeping the glass itself neutral.
        int low = Math.Min(c.R, Math.Min(c.G, c.B));
        int range = Math.Max(c.R, Math.Max(c.G, c.B)) - low;
        byte Light(byte channel) => (byte)(98 + 157 * (channel - low) / Math.Max(1, range));
        var reflection = adapt && range > 18
            ? Color.FromRgb(Light(c.R), Light(c.G), Light(c.B))
            : Color.FromRgb(111, 245, 206);
        Overlay.Resources["Reflection"] = Resources["Reflection"] =
            new SolidColorBrush(SystemParameters.HighContrast ? Colors.White : reflection);
        var accent = (SolidColorBrush)Resources["Accent"];
        accent.BeginAnimation(SolidColorBrush.ColorProperty, AtDisplayRate(new ColorAnimation(highlight, TimeSpan.FromMilliseconds(Reduced ? 0 : 220))));
        var tint = adapt ? Color.FromArgb(alpha, (byte)(17 + c.R * .25), (byte)(20 + c.G * .25), (byte)(28 + c.B * .25))
            : Color.FromArgb(alpha, 32, 40, 58);
        Resources["Tint"] = new SolidColorBrush(tint);
        RefreshGlass();
        // VideoView hosts the overlay in its own window.
        var glass = ((LinearGradientBrush)FindResource("VideoGlassBase")).Clone();
        if (adapt)
        {
            foreach (var stop in glass.GradientStops)
            {
                var original = stop.Color;
                stop.Color = Color.FromArgb(original.A, (byte)((original.R + tint.R) / 2),
                    (byte)((original.G + tint.G) / 2), (byte)((original.B + tint.B) / 2));
            }
        }
        // Keep glass controls neutral even when the wallpaper has a strong color cast.
        Overlay.Resources["ButtonTint"] = Resources["ButtonTint"] =
            new SolidColorBrush(Color.FromArgb(alpha, 10, 13, 16));
        glass.Opacity = alpha / 255d;
        var pill = new LinearGradientBrush(Color.FromArgb(184, 42, 44, 46), Color.FromArgb(200, 16, 18, 21), 90)
        {
            Opacity = Math.Clamp(.48 + alpha / 330d, .62, 1)
        };
        pill.GradientStops.Insert(1, new GradientStop(Color.FromArgb(168, 26, 28, 30), .5));
        Overlay.Resources["PillGlass"] = alpha == 255 ? Brushes.Black : pill;
        Overlay.Resources["VideoGlass"] = alpha == 255
            ? new SolidColorBrush(Color.FromRgb(15, 29, 46))
            : glass;
    }
    void Settings()
    {
        ShowSheet("Settings");
        Check("Floating ghost • drag to a corner or click to play", prefs.GetValueOrDefault("ghost") != "off",
            enabled => { Save("ghost", enabled ? "on" : "off"); ghost.Fade(enabled); });
        Panel.Children.Add(Text("Playback", 20));
        Panel.Children.Add(Btn("Audio equalizer", EqualizerSheet));
        Panel.Children.Add(Btn("Video pets", PetSettings));
        Check("Show clock during video playback", prefs.GetValueOrDefault("videoClock") != "off",
            v => Save("videoClock", v ? "on" : "off"));
        Check("Fill screen in fullscreen • crop edges", prefs.GetValueOrDefault("fill") != "off", v => Save("fill", v ? "on" : "off"));
        Check("Software decoding for compatibility", prefs.GetValueOrDefault("software") == "on", v => Save("software", v ? "on" : "off"));
        Check("Offer next episode countdown", prefs.GetValueOrDefault("next") != "off", v => Save("next", v ? "on" : "off"));
        Check("Private session • skip new playback history", privacy, v => { privacy = v; Refresh(); if (player != null) player.Private = v; });
        Panel.Children.Add(Text("Glass background", 20));
        Panel.Children.Add(Text(DynamicWallpaper ? "Dynamic • follows the selected title" : Wallpaper.Source == fallback ? "Midnight • built-in wallpaper" : "Custom wallpaper", 14));
        Panel.Children.Add(Row(Btn("Choose image", ChooseWallpaper), Btn("Dynamic", () => SwitchBackdrop("dynamic")), Btn("Midnight", () => SwitchBackdrop("default"))));
        if (prefs.ContainsKey("wallpaper") && prefs.GetValueOrDefault("background") != "image")
            Panel.Children.Add(Btn("Use last image", () => SwitchBackdrop("image")));
        Panel.Children.Add(Text("Dynamic uses title artwork when available. Otherwise it shows the Orpheus lake wallpaper.", 13));
        displayStatus = Text(DisplaySummary, 14);
        Panel.Children.Add(displayStatus);
        Check("Chameleon UI • match controls to artwork", prefs.GetValueOrDefault("chameleon") != "off",
            v => { Save("chameleon", v ? "on" : "off"); ApplyTheme(); });
        Check("Reduce motion", Reduced, v => Save("motion", v ? "off" : "on"));
        Check("Reduce transparency", prefs.GetValueOrDefault("solid") == "yes", v => { Save("solid", v ? "yes" : "no"); ApplyBackdrop(); ApplyTheme(); });
        Check("Refract video through controls • uses extra CPU", prefs.GetValueOrDefault("videoLens") != "off",
            v => Save("videoLens", v ? "on" : "off"));
        Panel.Children.Add(Text("Glass tint", 14));
        var glass = new Slider { Minimum = 45, Maximum = 245, Value = byte.TryParse(prefs.GetValueOrDefault("glass"), out var n) ? n : 135 };
        AutomationProperties.SetName(glass, "Glass tint"); glass.ValueChanged += (_, _) => { Save("glass", ((byte)glass.Value).ToString()); ApplyTheme(); }; Panel.Children.Add(glass);
        Check("Fetch posters, episode names, stills and summaries online", prefs.GetValueOrDefault("plots") == "on",
            v => { Save("plots", v ? "on" : "off"); Refresh(); });
        Panel.Children.Add(Text("Sends visible movie and series titles to Cinemeta or TVmaze after you stop browsing. Private sessions stay offline.", 13));
        Check("Search online for movie and series artwork", prefs.GetValueOrDefault("webArt") != "off", v => { Save("webArt", v ? "on" : "off"); Refresh(); });
        Panel.Children.Add(Text("Artwork Studio searches TVmaze and Cinemeta by title and loads images from TVmaze and MetaHub. Private sessions stay offline.", 13));
        Panel.Children.Add(Btn("Online artwork sources", ArtworkSources));
        Panel.Children.Add(Text("Offline artwork", 18));
        Panel.Children.Add(Text("Use Full HD images from a shared folder or from artwork, backdrops and extrafanart folders beside videos.", 14));
        var folder = prefs.GetValueOrDefault("artFolder");
        var folders = Row(Btn("Choose artwork folder", () =>
        {
            var picker = new OpenFolderDialog { Title = "Choose a shared artwork folder" };
            if (picker.ShowDialog(this) == true) { Save("artFolder", picker.FolderName); Settings(); }
        }));
        if (!string.IsNullOrEmpty(folder))
        {
            Panel.Children.Add(Text(folder, 13));
            folders.Children.Add(Btn("Disconnect", () => { Save("artFolder", ""); Settings(); }));
        }
        Panel.Children.Add(folders);
        Panel.Children.Add(Btn("Customize empty home background", () => Studio(null)));
        Atmosphere();
        var dir = new DirectoryInfo(Path.Combine(db.Folder, "cache"));
        var files = dir.Exists ? dir.GetFiles() : [];
        Panel.Children.Add(Text("Storage    /    " + files.Sum(f => f.Length) / 1048576 + " MB of previews", 18));
        Panel.Children.Add(Btn("Clear artwork previews • keep chosen artwork", () =>
        {
            try { foreach (var f in files) f.Delete(); Settings(); } catch (IOException) { Notify("A cached file is busy."); }
        }));
        Panel.Children.Add(Text("Keyboard shortcuts", 19));
        Panel.Children.Add(Text("Ctrl+O    Open file     ·     Ctrl+Shift+O    Add folder\nCtrl+K    Search     ·     Escape    Back\nSpace    Pause     ·     F    Fullscreen   ·   Z    Zoom     ·     M    Mute\nV    Subtitles     ·     B    Audio     ·     A    Aspect     ·     C    Crop\nShift / Alt / Ctrl / Ctrl+Alt + ← or →    3s / 10s / 1min / 5min\nCtrl + ↑ / ↓    Volume     ·     E    Frame     ·     T    Time\nS    Stop     ·     N / P    Next / Previous     ·     I    Controls\n[ / ]    Speed     ·     =    Normal speed     ·     G / H    Subtitle delay\nJ / K    Audio delay     ·     Shift+P / Shift+N    Chapter\nCtrl+T    Jump to time     ·     Shift+S    Save snapshot to Pictures\nL    Repeat     ·     R    Shuffle     ·     Ctrl+Q    Quit"));
        Panel.Children.Add(Text("Orpheus    /    LibVLC    /    " + decoder, 17));

    }
}
