namespace Orpheus;

public partial class MainWindow
{
    readonly BitmapImage fallback = new(new Uri("pack://application:,,,/Midnight.png"));
    readonly Dictionary<string, BitmapSource> thumbs = [];
    BitmapSource? bitmap;
    Identity framing = new();
    long artId;
    CancellationTokenSource decode = new();
    static BitmapSource Decode(string file, int width)
    {
        if (new FileInfo(file).Length > 32000000) throw new InvalidDataException("Choose an image under 32 MB.");
        using var stream = File.OpenRead(file);
        var meta = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        if ((long)meta.PixelHeight * meta.PixelWidth > 60000000 || meta.PixelWidth < 1 || meta.PixelHeight < 1) throw new InvalidDataException("Unsupported image size.");
        int w = meta.PixelWidth; stream.Position = 0;
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream; image.DecodePixelWidth = Math.Min(width, w); image.EndInit(); image.Freeze(); return image;
    }
    BitmapSource Thumbnail(Shelf x)
    {
        var file = x.Info.Art ?? x.Items[0].Cover;
        if (file == null) return fallback;
        if (thumbs.TryGetValue(file, out var cached)) return cached;
        try { if (thumbs.Count >= 48) thumbs.Remove(thumbs.Keys.First()); return thumbs[file] = Decode(file, 360); } catch { return fallback; }
    }
    async void SetArt(Identity identity, string? cover = null)
    {
        long id = ++artId; decode.Cancel(); decode = new(); var token = decode.Token;
        var path = identity.Art ?? cover;
        BitmapSource next = fallback;
        try { if (path != null) next = await Task.Run(() => Decode(path, 2300), token); }
        catch (OperationCanceledException) { return; }
        catch (Exception) { if (id == artId) Notify("Artwork unavailable. Using Midnight."); }
        if (id != artId) return;
        framing = identity;
        Prior.Source = Wall.Source; bitmap = next; Frame();
        if (Prior.Source != null) Animate(Wall, OpacityProperty, 0, 1, 650);
        var accent = (SolidColorBrush)Resources["Accent"];
        var color = Palette(next);
        accent.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(color, TimeSpan.FromMilliseconds(Reduced ? 1 : 800)));
    }
    static Color Palette(BitmapSource image)
    {
        var small = new TransformedBitmap(image, new ScaleTransform(30d / image.PixelWidth, 20d / image.PixelHeight));
        var pixels = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
        byte[] bytes = new byte[pixels.PixelWidth * pixels.PixelHeight * 4]; pixels.CopyPixels(bytes, pixels.PixelWidth * 4, 0);
        double r = 0, g = 0, b = 0, n = 0;
        for (int i = 0; i < bytes.Length; i += 4)
        {
            int l = bytes[i] + bytes[i + 1] + bytes[i + 2]; if (l < 110 || l > 670) continue;
            r += bytes[i + 2]; g += bytes[i + 1]; b += bytes[i]; n++;
        }
        byte C(double v) => (byte)Math.Clamp(145 + v / Math.Max(1, n) * .65, 166, 255);
        return n == 0 ? Color.FromRgb(169, 198, 255) : Color.FromRgb(C(r), C(g), C(b));
    }
    void Frame()
    {
        if (bitmap == null || ActualWidth <= 0 || ActualHeight <= 0) return;
        int w = bitmap.PixelWidth, h = bitmap.PixelHeight;
        double ratio = ActualWidth / ActualHeight;
        int cw = Math.Clamp((int)(h * ratio), 1, w), ch = Math.Clamp((int)(w / ratio), 1, h);
        var rect = new Int32Rect((int)(Math.Clamp(framing.X, 0, 1) * (w - cw)), (int)(Math.Clamp(framing.Y, 0, 1) * (h - ch)), cw, ch);
        Wall.Source = new CroppedBitmap(bitmap, rect); RefreshGlass();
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
        LoadCatalog(shelf, Preview, sheetWork.Token);
        void Axis(string name, double value, Action<double> change)
        {
            Panel.Children.Add(Text(name, 13)); var slider = new Slider { Maximum = 1, Value = value }; AutomationProperties.SetName(slider, name);
            slider.ValueChanged += (_, _) => { change(slider.Value); framing = edit; Frame(); }; Panel.Children.Add(slider);
        }
        Axis("Horizontal crop", edit.X, v => edit = edit with { X = v }); Axis("Vertical crop", edit.Y, v => edit = edit with { Y = v });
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
