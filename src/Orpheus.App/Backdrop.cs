namespace Orpheus;

public partial class MainWindow
{
    bool DynamicWallpaper => prefs.GetValueOrDefault("background") == "dynamic";
    readonly Lazy<BitmapImage> lake = new(() => new(new Uri("pack://application:,,,/OrpheusLake.png")));

    void SetupBackdrop()
    {
        Banner.SizeChanged += (_, e) => Banner.Clip = new RectangleGeometry(new Rect(e.NewSize), 22, 22);
        if (prefs.GetValueOrDefault("background") == "desktop") Save("background", "dynamic");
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
        Save("background", mode);
        ApplyBackdrop();
        artworkColor = Palette(TitleImage);
        ApplyTheme();
        Settings();
    }

    void ApplyBackdrop()
    {
        if (bitmap != null) Frame();
        if (DynamicWallpaper) { ShowWallpaper(TitleImage); return; }
        BitmapSource image = fallback;
        if (prefs.GetValueOrDefault("background") == "image")
        {
            try { image = Decode(prefs["wallpaper"], 2560); }
            catch (Exception) { Notify("Wallpaper unavailable. Using Midnight."); }
        }
        ShowWallpaper(image);
    }

    BitmapSource TitleImage => bitmap == null || bitmap == fallback
        ? (DynamicWallpaper ? lake.Value : fallback)
        : bitmap;

    void ShowWallpaper(BitmapSource image)
    {
        if (Wallpaper.Source == image) return;
        PreviousWallpaper.Source = Wallpaper.Source;
        Wallpaper.Source = image;
        if (PreviousWallpaper.Source != null) Animate(Wallpaper, OpacityProperty, 0, 1, 420);
        RefreshGlass();
    }
}
