using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Shell;

namespace Orpheus;

public partial class MainWindow
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
    bool DesktopGlass => prefs.GetValueOrDefault("background") == "desktop";
    void SetupBackdrop()
    {
        Banner.SizeChanged += (_, e) => Banner.Clip = new RectangleGeometry(new Rect(e.NewSize), 22, 22);
        ApplyBackdrop();
    }

    void ChooseWallpaper()
    {
        var dialog = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp;*.webp" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            Decode(dialog.FileName, 160);
            Save("wallpaper", dialog.FileName);
            SwitchBackdrop("image");
        }
        catch (Exception) { Notify("Choose a readable JPG or PNG image."); }
    }

    void SwitchBackdrop(string mode)
    {
        if (mode == "desktop" && !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
        {
            Notify("Desktop acrylic requires Windows 11 22H2 or later.");
            return;
        }
        Save("background", mode);
        ApplyBackdrop();
        Settings();
    }

    void ApplyBackdrop()
    {
        var source = (HwndSource)PresentationSource.FromVisual(this);
        bool desktop = DesktopGlass && !SystemParameters.HighContrast && prefs.GetValueOrDefault("solid") != "yes"
            && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621);
        var chrome = WindowChrome.GetWindowChrome(this);
        chrome.GlassFrameThickness = new Thickness(desktop ? -1 : 0);
        int type = desktop ? 3 : 1;
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621) &&
            DwmSetWindowAttribute(source.Handle, 38, ref type, sizeof(int)) != 0) desktop = false;
        var color = desktop ? Colors.Transparent : Color.FromRgb(12, 16, 25);
        source.CompositionTarget.BackgroundColor = color;
        Background = new SolidColorBrush(color);
        frosted = null;
        frostedSource = null;
        Diffuse.Source = null;
        foreach (var panel in new[] { FrostPanel, Rail, Capsule, Sheet, Mini }.Concat(Music.Children.OfType<Border>()))
            panel.SetResourceReference(Border.BackgroundProperty, panel == Sheet ? "Deep" : "Tint");
        Wallpaper.Source = DesktopGlass ? null : fallback;
        Diffuse.Opacity = DesktopGlass ? 0 : .72;
        if (prefs.GetValueOrDefault("background") == "image")
        {
            try { Wallpaper.Source = Decode(prefs["wallpaper"], 2560); }
            catch (Exception) { Notify("Wallpaper unavailable. Using Midnight."); }
        }
        RefreshGlass();
    }
}
