using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace Orpheus;

public partial class MainWindow
{
    async void LoadCatalog(Shelf? shelf, Action<string?> preview, CancellationToken token)
    {
        var gallery = new WrapPanel();
        var scenes = new WrapPanel();
        var title = Text("Scenes from this video", 14);
        var t = shelf == current ? selected : shelf?.Items.FirstOrDefault();
        var exe = Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
        bool sample = t is { Audio: false, Duration: > 1000 } && !privacy && File.Exists(exe);
        Panel.Children.Add(Text("Backgrounds    /    1920 × 1080", 14));
        Panel.Children.Add(gallery);
        if (sample) { Panel.Children.Add(title); Panel.Children.Add(scenes); }
        async Task Add(WrapPanel target, string path, string name)
        {
            var thumbnail = await Task.Run(() => Decode(path, 300), token);
            token.ThrowIfCancellationRequested();
            var b = Btn(name, () => preview(path));
            b.Content = null; b.ToolTip = name; b.Padding = new(0); b.Width = 142; b.Height = 80;
            b.Background = new ImageBrush(thumbnail) { Stretch = Stretch.UniformToFill };
            b.BorderBrush = Brushes.Transparent;
            b.Click += (_, _) =>
            {
                foreach (var item in gallery.Children.OfType<Button>().Concat(scenes.Children.OfType<Button>()))
                    item.BorderBrush = item == b ? Brushes.White : Brushes.Transparent;
            };
            target.Children.Add(b);
        }
        try
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "assets", "Catalog");
            if (Directory.Exists(dir))
                foreach (var path in Directory.EnumerateFiles(dir, "*.jpg").Order())
                {
                    try { await Add(gallery, path, "Background " + (gallery.Children.Count + 1)); }
                    catch (Exception) when (!token.IsCancellationRequested) { }
                }
            if (!sample || t == null) return;
            title.Text = "Preparing scenes from this video…";
            foreach (int percent in new[] { 12, 26, 38, 53, 67, 82 })
            {
                token.ThrowIfCancellationRequested();
                long ms = t.Duration * percent / 100;
                string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(t.Key + "|" + ms)));
                string folder = Directory.CreateDirectory(Path.Combine(db.Folder, "cache")).FullName;
                string path = Path.Combine(folder, hash + ".jpg");
                if (!File.Exists(path)) await Extract(exe, t.Path, ms, path, token);
                if (File.Exists(path)) await Add(scenes, path, "Scene at " + Clock(ms));
            }
            title.Text = scenes.Children.Count > 0 ? "Scenes from this video" : "No scenes available";
        }
        catch (OperationCanceledException) { }
        catch (Exception) { if (!token.IsCancellationRequested) title.Text = "Scene previews unavailable"; }
    }

    static async Task Extract(string exe, string path, long ms, string output, CancellationToken token)
    {
        var temp = output + "." + Guid.NewGuid() + ".jpg";
        var settings = new ProcessStartInfo(exe) { CreateNoWindow = true, UseShellExecute = false };
        foreach (var arg in new[]{"-nostdin","-loglevel","quiet","-protocol_whitelist","file","-threads","2",
            "-ss",ms+"ms","-i",path,"-map","0:v:0","-an","-sn","-frames:v","1",
            "-vf","scale=1920:1080:force_original_aspect_ratio=increase,crop=1920:1080,setsar=1","-q:v","3",temp})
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
