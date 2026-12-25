using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Orpheus;

public partial class MainWindow
{
    int DownloadWidth => prefs.GetValueOrDefault("artWidth") switch { "3840" => 3840, "2560" => 2560, _ => 1920 };
    static string ArtHash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..24];

    async Task<string> DownloadArtwork(string input, string folder, int width, CancellationToken token)
    {
        var link = await ArtworkLinks.Resolve(pictures, input, token);
        var cache = new OnlineArt(pictures, Path.Combine(db.Folder, "cache"));
        foreach (var image in ArtworkLinks.Renditions(link))
        {
            var dest = Path.Combine(folder, $"{ArtHash(image.AbsoluteUri)}-{width}.jpg");
            if (File.Exists(dest)) return dest;
            string file;
            try { file = await Task.Run(() => cache.Get(new(image.AbsoluteUri, image.Host), p => Decode(p, 160), token), token); }
            catch (Exception) when (image != link && !token.IsCancellationRequested) { continue; }
            Directory.CreateDirectory(folder);
            await SaveSizedArtwork(file, dest, width, token);
            return dest;
        }
        throw new InvalidDataException();
    }

    static async Task SaveSizedArtwork(string file, string dest, int width, CancellationToken token)
    {
        var source = await Task.Run(() => Decode(file, width), token);
        token.ThrowIfCancellationRequested();
        var fitted = WideArt(source, width, exact: true);
        await Task.Run(() =>
        {
            var temp = dest + "." + Guid.NewGuid();
            try
            {
                using (var stream = File.Create(temp))
                {
                    var encoder = new JpegBitmapEncoder { QualityLevel = 94 };
                    encoder.Frames.Add(BitmapFrame.Create(fitted));
                    encoder.Save(stream);
                }
                token.ThrowIfCancellationRequested();
                File.Move(temp, dest, true);
            }
            finally { File.Delete(temp); }
        }, token);
    }

    void ArtworkDownloads(Shelf? shelf, Action<string?> preview, CancellationToken token)
    {
        string folder = Path.Combine(db.Folder, "downloads", ArtHash(shelf?.Id ?? "home"));
        var options = new StackPanel();
        var gallery = new WrapPanel();
        var open = Btn("Open downloaded artwork", () =>
        {
            try { Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true }); }
            catch (Exception) { Notify("Unable to open the artwork folder."); }
        });
        open.Visibility = Collapsed;
        var imported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var status = Text("Paste up to 24 public Pin links or direct images from Pinterest, Wallhaven, Wallpapers.com, TMDB or fanart.tv, one per line. Smaller images will be enlarged.", 13);
        var input = new TextBox { AcceptsReturn = true, MaxHeight = 105, MinHeight = 46, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        AutomationProperties.SetName(input, "Artwork links");
        void SearchArt(bool pinterest)
        {
            var title = shelf?.Title ?? "cinematic landscape";
            var query = Uri.EscapeDataString(title + (shelf?.Type == Kind.Series ? " TV show" : shelf?.Type == Kind.Movies ? " movie" : ""));
            var size = $"{DownloadWidth}x{DownloadWidth * 9 / 16}";
            var url = pinterest ? $"https://www.pinterest.com/search/pins/?q={query}%20wallpaper%20{size}"
                : $"https://wallhaven.cc/search?q={query}&atleast={size}&ratios=16x9";
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception) { status.Text = "Unable to open your browser."; }
        }
        void AddDownload(string file)
        {
            if (!imported.Add(file)) return;
            var (thumb, width, height) = DecodeWithSize(file, 320);
            var label = $"Downloaded  ·  {width} × {height}";
            var button = Btn(label, () => preview(file));
            button.Tag = "Image"; button.ToolTip = label; button.Content = null;
            button.Width = 144; button.Height = 81; button.Padding = new(0);
            button.Background = new ImageBrush(thumb);
            gallery.Children.Insert(0, button);
            open.Visibility = Visible;
        }

        if (!privacy && prefs.GetValueOrDefault("webArt") != "off")
        {
            var toggle = Btn("Pinterest & web images", () => options.Visibility = options.IsVisible ? Collapsed : Visible);
            options.Visibility = Collapsed;
            Panel.Children.Add(toggle);
            Panel.Children.Add(options);
            options.Children.Add(Text("Search in your browser", 14));
            options.Children.Add(Row(Btn("Pinterest", () => SearchArt(true)), Btn("Wallhaven", () => SearchArt(false))));
            var resolution = Text("", 14);
            void SizeLabel() => resolution.Text = $"Download size  ·  {DownloadWidth} × {DownloadWidth * 9 / 16}";
            SizeLabel();
            options.Children.Add(resolution);
            var sizes = new WrapPanel();
            foreach (var width in new[] { 1920, 2560, 3840 })
                sizes.Children.Add(Btn($"{width * 9 / 16}p", () => { Save("artWidth", width.ToString()); SizeLabel(); }));
            options.Children.Add(sizes);
            options.Children.Add(status);
            options.Children.Add(input);
            var download = Btn("Download & preview", () => { });
            options.Children.Add(download);
            download.Click += async (_, _) =>
            {
                var links = input.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
                if (links.Length is 0 or > 24) { status.Text = "Enter between 1 and 24 links."; return; }
                download.IsEnabled = sizes.IsEnabled = input.IsEnabled = false;
                var failed = new List<string>();
                int width = DownloadWidth;
                try
                {
                    for (int i = 0; i < links.Length; i++)
                    {
                        status.Text = $"Downloading {i + 1} of {links.Length}…";
                        try
                        {
                            var file = await DownloadArtwork(links[i], folder, width, token);
                            token.ThrowIfCancellationRequested();
                            AddDownload(file);
                            if (i == failed.Count) preview(file);
                        }
                        catch (Exception) when (!token.IsCancellationRequested) { failed.Add(links[i]); }
                    }
                    input.Text = string.Join(Environment.NewLine, failed);
                    status.Text = $"Saved {links.Length - failed.Count} of {links.Length} at {width} × {width * 9 / 16}." +
                        (failed.Count > 0 ? " For unavailable Pins, try a direct i.pinimg.com image link." : " Select an image and choose Apply.");
                }
                catch (OperationCanceledException) { }
                finally { download.IsEnabled = sizes.IsEnabled = input.IsEnabled = true; }
            };
        }
        Panel.Children.Add(open);
        Panel.Children.Add(gallery);
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder, "*.jpg").OrderByDescending(File.GetLastWriteTimeUtc).Take(48).Reverse())
            try { AddDownload(file); } catch (Exception) { /* Ignore unreadable downloads. */ }
    }
}
