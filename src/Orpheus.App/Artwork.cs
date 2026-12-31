namespace Orpheus;

public partial class MainWindow
{
    readonly BitmapImage fallback = new(new Uri("pack://application:,,,/Midnight.png"));
    readonly Dictionary<string, BitmapSource> thumbs = [];
    BitmapSource? bitmap, wideFallback;
    Identity framing = new();
    long artId;
    Color artworkColor = Color.FromRgb(95, 142, 214);
    (BitmapSource? Source, double X, double Y) lastFrame;

    // Preserve the entire original. Only the soft fill behind it extends past the frame.
    static BitmapSource WideArt(BitmapSource source, int width, double x = .5, double y = .5, bool exact = false)
    {
        if (source.PixelWidth * 9 == source.PixelHeight * 16 && (!exact || source.PixelWidth == width)) return source;
        int height = width / 16 * 9;
        var blur = new Image
        {
            Source = source, Width = 160, Height = 90, Stretch = Stretch.UniformToFill,
            Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 12 }
        };
        blur.Measure(new Size(160, 90));
        blur.Arrange(new Rect(0, 0, 160, 90));
        var fill = new RenderTargetBitmap(160, 90, 96, 96, PixelFormats.Pbgra32);
        fill.Render(blur);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, width, height));
            dc.PushOpacity(.68);
            dc.DrawImage(fill, new Rect(-width * .1, -height * .1, width * 1.2, height * 1.2));
            dc.Pop();
            double scale = Math.Min((double)width / source.PixelWidth, (double)height / source.PixelHeight);
            double w = source.PixelWidth * scale, h = source.PixelHeight * scale;
            dc.DrawImage(source, new Rect((width - w) * Math.Clamp(x, 0, 1), (height - h) * Math.Clamp(y, 0, 1), w, h));
        }
        var result = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual); result.Freeze();
        return result;
    }
    CancellationTokenSource decode = new();
    static BitmapSource Decode(string file, int width) => DecodeWithSize(file, width).Image;
    static (BitmapSource Image, int Width, int Height) DecodeWithSize(string file, int width)
    {
        if (new FileInfo(file).Length > 32000000) throw new InvalidDataException("Choose an image under 32 MB.");
        using var stream = File.OpenRead(file);
        var meta = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        if ((long)meta.PixelHeight * meta.PixelWidth > 60000000 || meta.PixelWidth < 1 || meta.PixelHeight < 1) throw new InvalidDataException("Unsupported image size.");
        int w = meta.PixelWidth, h = meta.PixelHeight; stream.Position = 0;
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream; image.DecodePixelWidth = Math.Min(width, w); image.EndInit(); image.Freeze(); return (image, w, h);
    }
    BitmapSource Thumbnail(Shelf x, bool original = false)
    {
        var file = x.Info.Art ?? x.Items[0].Cover;
        if (file == null && original && DynamicWallpaper) return lake.Value;
        if (file == null) return x.Type == Kind.Music ? fallback : wideFallback ??= WideArt(fallback, 352);
        string key = original ? "original|" + file : file;
        if (thumbs.TryGetValue(key, out var cached)) return cached;
        try
        {
            if (thumbs.Count >= 48) thumbs.Remove(thumbs.Keys.First());
            return thumbs[key] = original || x.Type == Kind.Music ? Decode(file, 360) : WideArt(Decode(file, 352), 352);
        }
        catch { return original && DynamicWallpaper ? lake.Value : fallback; }
    }
    async void SetArt(Identity identity, string? cover = null)
    {
        long id = ++artId; decode.Cancel(); decode = new(); var token = decode.Token;
        var path = identity.Art ?? cover;
        BitmapSource next = fallback;
        int width = DownloadWidth;
        try { if (path != null) next = await Task.Run(() => Decode(path, width), token); }
        catch (OperationCanceledException) { return; }
        catch (Exception) { if (id == artId) Notify("Artwork unavailable. Using the built-in wallpaper."); }
        if (id != artId) return;
        framing = identity;
        Prior.Source = Wall.Source; bitmap = next; Frame();
        if (Prior.Source != null) Animate(Wall, OpacityProperty, 0, 1, 250);
        artworkColor = Palette(TitleImage);
        ApplyTheme();
    }

    static Color Palette(BitmapSource image)
    {
        var small = new TransformedBitmap(image, new ScaleTransform(40d / image.PixelWidth, 30d / image.PixelHeight));
        var pixels = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
        var bytes = new byte[pixels.PixelWidth * pixels.PixelHeight * 4];
        pixels.CopyPixels(bytes, pixels.PixelWidth * 4, 0);
        // Weight saturated midtones so shadows and bright titles do not wash out the accent.
        var groups = new Dictionary<int, (int Weight, int R, int G, int B)>();
        for (int i = 0; i < bytes.Length; i += 4)
        {
            int r = bytes[i + 2], g = bytes[i + 1], b = bytes[i];
            int peak = Math.Max(r, Math.Max(g, b));
            int saturation = peak - Math.Min(r, Math.Min(g, b));
            if (peak < 45 || saturation < 18 || bytes[i + 3] < 128) continue;
            int key = (r >> 6) * 16 + (g >> 6) * 4 + (b >> 6);
            var v = groups.GetValueOrDefault(key);
            groups[key] = (v.Weight + saturation, v.R + r * saturation, v.G + g * saturation, v.B + b * saturation);
        }
        if (groups.Count == 0) return Color.FromRgb(95, 142, 214);
        var best = groups.Values.MaxBy(v => v.Weight);
        return Color.FromRgb((byte)(best.R / best.Weight), (byte)(best.G / best.Weight), (byte)(best.B / best.Weight));
    }

    void Frame()
    {
        if (bitmap == null) return;
        var image = TitleImage;
        bool branded = DynamicWallpaper && bitmap == fallback;
        WallpaperLogo.Visibility = branded ? Visible : Collapsed;
        Grid.SetColumn(WallpaperLogo, framing.Right ? 0 : 2);
        if (lastFrame != (image, framing.X, framing.Y))
        {
            Wall.Source = branded ? image : WideArt(image, 1920, framing.X, framing.Y);
            lastFrame = (image, framing.X, framing.Y);
        }
        if (DynamicWallpaper) ShowWallpaper(image);
        RefreshGlass();
        HeroFit.HorizontalAlignment = framing.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        Shade.RenderTransformOrigin = new(.5, .5); Shade.RenderTransform = new ScaleTransform(framing.Right ? -1 : 1, 1);
    }
    Identity HomeArt() => db.All<Identity>("home").GetValueOrDefault("backdrop") ?? new();
    void Studio(Shelf? shelf, string? candidate = null)
    {
        Dismiss(); if (shelf != null) Select(shelf); ShowSheet("Artwork Studio");
        Sheet.Width = 390; Sheet.VerticalAlignment = VerticalAlignment.Bottom;
        Modal.Background = Brushes.Transparent;
        var initial = shelf?.Info ?? HomeArt();
        var edit = initial; Sheet.HorizontalAlignment = edit.Right ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        var original = edit.Art;
        var status = Text(original == null ? "Automatic artwork" : "Custom artwork locked");
        Panel.Children.Add(status);
        cancelPreview = () =>
        {
            Sheet.HorizontalAlignment = HorizontalAlignment.Right; Sheet.VerticalAlignment = VerticalAlignment.Stretch; Modal.Background = new SolidColorBrush(Color.FromArgb(85, 4, 10, 20));
            SetArt(initial, shelf?.Items[0].Cover);
        };
        void Preview(string? path)
        {
            if (path != null) { try { Decode(path, 120); } catch { status.Text = "Cannot decode this image. Try another."; return; } }
            edit = edit with { Art = path }; SetArt(edit, shelf?.Items[0].Cover);
            status.Text = path == null ? "Automatic artwork" : "Previewing custom artwork";
        }
        Panel.Children.Add(Btn("Choose local image", () =>
        {
            var d = new OpenFileDialog { Filter = "Artwork|*.png;*.jpg;*.jpeg;*.bmp;*.tif" };
            if (d.ShowDialog() == true) Preview(d.FileName);
        }));
        ArtworkDownloads(shelf, Preview, sheetWork.Token);
        LoadCatalog(shelf, Preview, sheetWork.Token);
        void Axis(string name, double value, Action<double> change)
        {
            Panel.Children.Add(Text(name, 13)); var slider = new Slider { Maximum = 1, Value = value }; AutomationProperties.SetName(slider, name);
            slider.ValueChanged += (_, _) => { change(slider.Value); framing = edit; Frame(); }; Panel.Children.Add(slider);
        }
        Axis("Horizontal position", edit.X, v => edit = edit with { X = v }); Axis("Vertical position", edit.Y, v => edit = edit with { Y = v });
        Check("Place title on the right", edit.Right, v => { edit = edit with { Right = v }; framing = edit; Sheet.HorizontalAlignment = v ? HorizontalAlignment.Left : HorizontalAlignment.Right; Frame(); });
        Footer.Children.Add(Btn("Reset", () => { foreach (var slider in Panel.Children.OfType<Slider>()) slider.Value = .5; foreach (var c in Panel.Children.OfType<CheckBox>()) c.IsChecked = false; edit = edit with { X = .5, Y = .5, Right = false }; Preview(null); }));
        Footer.Children.Add(Btn("Cancel", () => Dismiss()));
        Footer.Children.Add(Btn("Apply", () =>
        {
            try
            {
                if (edit.Art is { } file && file != original)
                {
                    string dest = Path.Combine(db.Folder, Guid.NewGuid() + ".art");
                    File.Copy(file, dest); Decode(dest, 400); edit = edit with { Art = dest };
                }
                Dismiss();
                if (shelf != null) Update(shelf, edit);
                else
                {
                    if (edit.Art != null) db.Set("home", "backdrop", edit);
                    else db.Delete("home", "backdrop");
                    SetArt(edit);
                }
            }
            catch (Exception) { status.Text = "Could not save this image. Try another."; }
        }, "Primary"));
        if (candidate != null) Preview(candidate);
    }
}
