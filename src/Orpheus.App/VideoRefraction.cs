using System.Diagnostics;
using System.Threading.Channels;

namespace Orpheus;

public partial class MainWindow
{
    const int LensWidth = 480, LensHeight = 270, LensFps = 60, LensQueue = 10;
    readonly record struct LensSample(long Time, byte[] Pixels);
    WriteableBitmap? glassFrame;
    CancellationTokenSource? glassStream;
    ChannelReader<LensSample>? samples;
    long lensSession, lensStamp, lensTime, lastLensFrame;
    double lensClock;
    bool lensPaused;

    void StopGlassStream()
    {
        if (glassStream == null) return;
        CompositionTarget.Rendering -= PresentGlass;
        engine.Result.FineTiming = false;
        glassStream.Cancel();
        glassStream.Dispose();
        glassStream = null;
        samples = null;
        glassFrame = null;
        RefreshLenses(videoOnly: true);
    }

    bool GlassVisible => WindowState != WindowState.Minimized && Overlay.IsVisible &&
        (PlaybackBar.IsVisible || FloatTools.IsVisible || Countdown.IsVisible || JumpBox.IsVisible);

    void UpdateVideoGlass(Track track, Frame frame)
    {
        if (!ClearGlass || prefs.GetValueOrDefault("videoLens") == "off" || !frame.Ready || !GlassVisible)
        {
            StopGlassStream();
            return;
        }
        if (glassStream != null) return;
        lensSession = frame.Session;
        engine.Result.FineTiming = true;
        lensStamp = Stopwatch.GetTimestamp();
        lensTime = Math.Max(0, frame.Time);
        lensClock = lensTime;
        lastLensFrame = -1;
        lensPaused = frame.Paused || !frame.Playing;
        glassStream = new();
        var token = glassStream.Token;
        var queue = Channel.CreateBounded<LensSample>(new BoundedChannelOptions(LensQueue)
        {
            SingleWriter = true, SingleReader = true
        });
        samples = queue.Reader;
        var start = lensTime;
        CompositionTarget.Rendering += PresentGlass;
        _ = Task.Run(() => SampleGlass(track.Path, start, queue.Writer, token), token);
    }

    // VLC time updates arrive in steps. Advance between them on the compositor
    // clock and correct small differences gradually without replaying old frames.
    void PresentGlass(object? sender, EventArgs args)
    {
        if (samples == null || !GlassVisible || player?.Current is not { Audio: false } track)
        {
            StopGlassStream();
            return;
        }
        var frame = player.Read();
        if (!frame.Ready || frame.Session != lensSession) { StopGlassStream(); return; }
        long now = Stopwatch.GetTimestamp();
        bool paused = frame.Paused || !frame.Playing;
        if (!lensPaused) lensClock += Stopwatch.GetElapsedTime(lensStamp, now).TotalMilliseconds * rate;
        lensStamp = now;
        if (frame.Time != lensTime)
        {
            double error = frame.Time - lensClock;
            if (Math.Abs(error) > 420 || frame.Time < lensTime - 80 || paused && Math.Abs(error) > 90)
            {
                StopGlassStream();
                UpdateVideoGlass(track, frame);
                return;
            }
            lensTime = frame.Time;
            lensClock += error * .35;
        }
        lensPaused = paused;
        lensClock = Math.Min(lensClock, lensTime + 350 * rate);
        if (paused && lastLensFrame >= 0 && lastLensFrame >= lensTime - 20) return;

        // Drop late frames in one pass. Upload at most one bitmap per refresh.
        while (samples.TryPeek(out var next) && next.Time <= lensClock + 500d / LensFps)
        {
            if (!samples.TryRead(out var sample)) break;
            if (samples.TryPeek(out next) && next.Time <= lensClock + 500d / LensFps) continue;
            if (lensClock - sample.Time > 140) continue;
            if (glassFrame == null)
            {
                var native = engine.Result;
                double aspect = native.Width / (double)Math.Max(1, native.Height);
                glassFrame = new(LensWidth, LensHeight, 96, 96 * Math.Clamp(aspect, .25, 5) * LensHeight / LensWidth,
                    PixelFormats.Bgra32, null);
                RefreshLenses(videoOnly: true);
            }
            glassFrame.WritePixels(new Int32Rect(0, 0, LensWidth, LensHeight), sample.Pixels, LensWidth * 4, 0);
            lastLensFrame = sample.Time;
            break;
        }
    }

    // VLC owns a separate HWND. Decode ahead from the same file without screen capture.
    async Task SampleGlass(string path, long start, ChannelWriter<LensSample> output, CancellationToken token)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe");
        var options = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (string arg in new[] { "-nostdin", "-loglevel", "quiet", "-protocol_whitelist", "file",
            "-ss", start + "ms", "-threads", "4", "-i", path, "-an", "-sn",
            "-filter_threads", "2", "-vf", $"scale={LensWidth}:{LensHeight}:flags=bilinear,format=yuv420p,framerate=fps={LensFps}:scene=8.2",
            "-pix_fmt", "bgra", "-f", "rawvideo", "pipe:1" }) options.ArgumentList.Add(arg);
        try
        {
            token.ThrowIfCancellationRequested();
            using var process = Process.Start(options)!;
            using var cancel = token.Register(() =>
            {
                try { if (!process.HasExited) process.Kill(); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            });
            try
            {
                // One extra slot protects the sample being copied by the UI thread.
                var buffers = new byte[LensQueue + 1][];
                for (long i = 0; await output.WaitToWriteAsync(token); i++)
                {
                    var pixels = buffers[i % buffers.Length] ??= new byte[LensWidth * LensHeight * 4];
                    await process.StandardOutput.BaseStream.ReadExactlyAsync(pixels, token);
                    output.TryWrite(new(start + i * 1000 / LensFps, pixels));
                }
            }
            finally
            {
                if (!process.HasExited) process.Kill();
                await process.WaitForExitAsync();
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // The clear tint and highlights still work when a decoder is unavailable.
        }
        finally { output.TryComplete(); }
    }
}
