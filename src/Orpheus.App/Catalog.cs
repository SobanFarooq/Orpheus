using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Orpheus;

public partial class MainWindow
{
    readonly System.Net.Http.HttpClient pictures = new(new System.Net.Http.HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 8000000
    };
    async void LoadCatalog(Shelf? shelf, Action<string?> preview, CancellationToken token)
    {
        const int maxOnline = 48;
        var sources = new HashSet<string>();
        var gallery = new WrapPanel();
        var picks = new WrapPanel();
        var caption = Text("Searching for artwork…", 14);
        bool search = !privacy && prefs.GetValueOrDefault("webArt") != "off" && shelf?.Type is Kind.Series or Kind.Movies;
        var moreOnline = Btn("More online artwork", () => { });
        moreOnline.Visibility = Collapsed;
        if (search) { Panel.Children.Add(caption); Panel.Children.Add(picks); Panel.Children.Add(moreOnline); }
        var scenes = new WrapPanel();
        var title = Text("Scenes", 14);
        var t = shelf == current ? selected : shelf?.Items.FirstOrDefault();
        var exe = Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
        bool sample = t is { Audio: false } && !privacy && File.Exists(exe);
        var moreScenes = Btn("More scenes", () => { });
        moreScenes.Visibility = Collapsed;
        if (sample) { Panel.Children.Add(title); Panel.Children.Add(scenes); Panel.Children.Add(moreScenes); }
        var nearby = new WrapPanel();
        var nearbyTitle = Text("Local artwork  ·  Full HD and above", 14);
        nearbyTitle.Visibility = Collapsed;
        Panel.Children.Add(nearbyTitle);
        Panel.Children.Add(nearby);
        Panel.Children.Add(Text("Offline backgrounds  ·  Full HD and above", 14));
        Panel.Children.Add(gallery);
        async Task Add(WrapPanel target, string path, string name)
        {
            var (thumbnail, width, height) = await Task.Run(() => DecodeWithSize(path, 320), token);
            if ((target == nearby || name is "fanart.tv" or "TMDB") && (width < 1920 || height < 1080)) return;
            if (target == picks) sources.Add(name.Split(' ')[0]);
            name += $"  ·  {width} × {height}";
            token.ThrowIfCancellationRequested();
            var b = Btn(name, () => preview(path));
            b.Tag = "Image"; b.Content = null; b.ToolTip = name; b.Padding = new(0); b.Width = 144; b.Height = 81;
            b.Background = new ImageBrush(WideArt(thumbnail, 320)) { Stretch = Stretch.Uniform };
            b.Click += (_, _) =>
            {
                foreach (var item in gallery.Children.OfType<Button>().Concat(scenes.Children.OfType<Button>()).Concat(picks.Children.OfType<Button>()).Concat(nearby.Children.OfType<Button>()))
                    System.Windows.Controls.Primitives.Selector.SetIsSelected(item, item == b);
            };
            target.Children.Add(b);
        }
        try
        {
            async Task Online()
            {
                if (!search || shelf == null) return;
                var source = new OnlineArt(pictures, Path.Combine(db.Folder, "cache"), ReadToken("tmdb"), ReadToken("fanart"));
                OnlinePicture[] matches;
                try
                {
                    matches = await source.Find(shelf.Title, shelf.Info.Year != "" ? shelf.Info.Year : shelf.Items[0].Year, shelf.Type == Kind.Series, token);
                }
                catch (Exception) when (!token.IsCancellationRequested) { matches = []; }
                int index = 0;
                async Task Page()
                {
                    moreOnline.Visibility = Collapsed;
                    int goal = Math.Min(maxOnline, picks.Children.Count + 12);
                    while (index < matches.Length && picks.Children.Count < goal)
                    {
                        token.ThrowIfCancellationRequested();
                        var batch = matches.Skip(index).Take(Math.Min(3, goal - picks.Children.Count)).ToArray();
                        index += batch.Length;
                        var fetched = await Task.WhenAll(batch.Select(async picture =>
                        {
                            try { return await Task.Run(() => source.Get(picture, p => Decode(p, 240), token), token); }
                            catch (Exception) when (!token.IsCancellationRequested) { return null; }
                        }));
                        for (int i = 0; i < fetched.Length; i++)
                        {
                            if (fetched[i] is not { } file) continue;
                            try { await Add(picks, file, batch[i].Credit); }
                            catch (Exception) when (!token.IsCancellationRequested) { }
                        }
                    }
                    caption.Text = picks.Children.Count == 0 ? "No online results  ·  Offline choices below"
                        : $"{picks.Children.Count} from {string.Join(" / ", sources)}";
                    if (index < matches.Length && picks.Children.Count < maxOnline) moreOnline.Visibility = Visible;
                }
                moreOnline.Click += async (_, _) => { try { await Page(); } catch (OperationCanceledException) { } };
                await Page();
            }
            var online = Online();
            var mediaPath = t is { Audio: false } ? t.Path : null;
            var shared = prefs.GetValueOrDefault("artFolder");
            async Task Local()
            {
                var files = await Task.Run(() => LocalArtwork.Find(mediaPath, shared, token), token);
                foreach (var file in files)
                {
                    token.ThrowIfCancellationRequested();
                    try { await Add(nearby, file, Path.GetFileName(file)); }
                    catch (Exception) when (!token.IsCancellationRequested) { continue; }
                    if (nearby.Children.Count > 0) nearbyTitle.Visibility = Visible;
                }
            }
            var local = Local();
            var dir = Path.Combine(AppContext.BaseDirectory, "assets", "Catalog");
            if (Directory.Exists(dir))
                foreach (var path in Directory.EnumerateFiles(dir, "*.jpg").Order())
                {
                    var name = Path.GetFileNameWithoutExtension(path);
                    try { await Add(gallery, path, char.IsDigit(name[0]) ? "Unsplash " + name : name); }
                    catch (Exception) when (!token.IsCancellationRequested) { }
                }
            if (sample && t != null)
            {
                var clips = new[] { t }.Concat(shelf?.Type == Kind.Series ? shelf.Items.Where(x => !x.Audio) : [])
                    .DistinctBy(x => x.Key).Take(12).ToArray();
                int index = 0;
                var lengths = new Dictionary<string, long>();
                async Task ScenePage()
                {
                    moreScenes.Visibility = Collapsed;
                    title.Text = "Preparing scenes…";
                    int end = Math.Min(index + 12, 36);
                    while (index < end)
                    {
                        token.ThrowIfCancellationRequested();
                        int slot = index++;
                        var clip = clips[slot % clips.Length];
                        if (!lengths.TryGetValue(clip.Key, out var duration))
                        {
                            duration = clip.Duration > 1000 ? clip.Duration : history.GetValueOrDefault(clip.Key)?.Duration ?? 0;
                            if (duration <= 1000) duration = await ProbeDuration(exe, clip.Path, token);
                            lengths[clip.Key] = duration;
                        }
                        if (duration <= 1000) continue;
                        // Coprime step covers 36 distinct positions across the feature.
                        int percent = 5 + (slot * 7 % 36) * 90 / 36;
                        long ms = duration * percent / 100;
                        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clip.Key + "|fit|" + ms)));
                        string folder = Directory.CreateDirectory(Path.Combine(db.Folder, "cache")).FullName;
                        string path = Path.Combine(folder, hash + ".jpg");
                        try
                        {
                            if (!File.Exists(path)) await Extract(exe, clip.Path, ms, path, token);
                            if (File.Exists(path)) await Add(scenes, path, clip.Caption + "  ·  " + Clock(ms));
                        }
                        catch (Exception) when (!token.IsCancellationRequested) { }
                    }
                    title.Text = scenes.Children.Count > 0 ? $"Scenes  ·  {scenes.Children.Count}" : "No scenes available";
                    if (index < 36 && lengths.Values.Any(n => n > 1000)) moreScenes.Visibility = Visible;
                }
                moreScenes.Click += async (_, _) => { try { await ScenePage(); } catch (OperationCanceledException) { } };
                await ScenePage();
            }
            await Task.WhenAll(online, local);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (!token.IsCancellationRequested) title.Text = "Scene previews unavailable"; }
    }

    static async Task<long> ProbeDuration(string exe, string path, CancellationToken token)
    {
        var settings = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true };
        foreach (string arg in new[] { "-nostdin", "-hide_banner", "-protocol_whitelist", "file", "-i", path })
            settings.ArgumentList.Add(arg);
        using var process = Process.Start(settings)!;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        var output = process.StandardError.ReadToEndAsync();
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(true);
            token.ThrowIfCancellationRequested();
            return 0;
        }
        var match = System.Text.RegularExpressions.Regex.Match(await output, @"Duration: (\d+:\d+:\d+\.\d+)");
        return TimeSpan.TryParse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var span)
            ? (long)span.TotalMilliseconds : 0;
    }

    static async Task Extract(string exe, string path, long ms, string output, CancellationToken token, bool thumbnail = false)
    {
        var temp = output + "." + Guid.NewGuid() + ".jpg";
        var settings = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false };
        foreach (var arg in new[]{"-nostdin","-loglevel","quiet","-protocol_whitelist","file","-threads","2",
            "-ss",ms+"ms","-i",path,"-map","0:v:0","-an","-sn","-frames:v","1",
            "-vf",thumbnail ? "scale=360:202:force_original_aspect_ratio=decrease" : "scale=1920:1080:force_original_aspect_ratio=decrease:force_divisible_by=2:reset_sar=1","-q:v","3",temp})
            settings.ArgumentList.Add(arg);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var process = Process.Start(settings)!;
        try
        {
            try { await process.WaitForExitAsync(timeout.Token); }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(true);
                await process.WaitForExitAsync();
                token.ThrowIfCancellationRequested();
                return;
            }
            if (process.ExitCode == 0 && File.Exists(temp)) { Decode(temp, 200); File.Move(temp, output, true); }
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
