
namespace Orpheus;

public partial class MainWindow
{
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
        Check("Fill screen in fullscreen • crop edges", prefs.GetValueOrDefault("fill") != "off", v => Save("fill", v ? "on" : "off"));
        Check("Software decoding for compatibility", prefs.GetValueOrDefault("software") == "on", v => Save("software", v ? "on" : "off"));
        Check("Offer next episode countdown", prefs.GetValueOrDefault("next") != "off", v => Save("next", v ? "on" : "off"));
        Check("Private session • skip new playback history", privacy, v => { privacy = v; if (player != null) player.Private = v; });
        Panel.Children.Add(Text("Appearance", 20));
        Check("Reduce motion", Reduced, v => Save("motion", v ? "off" : "on"));
        Check("Reduce transparency", prefs.GetValueOrDefault("solid") == "yes", v => { Save("solid", v ? "yes" : "no"); ApplyTheme(); });
        Panel.Children.Add(Text("Glass tint", 14));
        var glass = new Slider { Minimum = 45, Maximum = 245, Value = byte.TryParse(prefs.GetValueOrDefault("glass"), out var n) ? n : 135 };
        AutomationProperties.SetName(glass, "Glass tint"); glass.ValueChanged += (_, _) => { Save("glass", ((byte)glass.Value).ToString()); ApplyTheme(); }; Panel.Children.Add(glass);
        Atmosphere();
        var dir = new DirectoryInfo(Path.Combine(db.Folder, "cache"));
        var files = dir.Exists ? dir.GetFiles() : [];
        Panel.Children.Add(Text("Storage    /    " + files.Sum(f => f.Length) / 1048576 + " MB of previews", 18));
        Panel.Children.Add(Btn("Clear artwork previews • keep chosen artwork", () =>
        {
            try { foreach (var f in files) f.Delete(); Settings(); } catch (IOException) { Notify("A cached file is busy."); }
        }));
        Panel.Children.Add(Text("Keyboard shortcuts", 19));
        Panel.Children.Add(Text("Ctrl+O    Open file     ·     Ctrl+Shift+O    Add folder\nCtrl+K    Search     ·     Escape    Back\nSpace    Pause     ·     F    Fullscreen   ·   Z    Zoom     ·     M    Mute\nC    Subtitles     ·     A    Audio     ·     Arrows    Seek / volume"));
        Panel.Children.Add(Text("Orpheus    /    LibVLC    /    " + decoder, 17));

    }
}
