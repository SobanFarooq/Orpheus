using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace Orpheus;

public partial class MainWindow
{
    CancellationTokenSource? captionWork;
    ConcurrentQueue<CaptionMood> cues = new();
    (int Track, int Stream, string? File) captionSource;
    (Reaction Mood, double Gaze) visualMood;
    CaptionMood? activeCue;
    long captionPosition, captionDelay;

    void StopCaptions()
    {
        captionWork?.Cancel();
        captionWork?.Dispose();
        captionWork = null;
        activeCue = null;
        cues = new();
    }

    void ReactToCaptions(string path, long position)
    {
        if (prefs.GetValueOrDefault("petCaptions") != "off")
        {
            var state = engine.Result.Caption;
            var source = (state.Track, state.Stream, state.External);
            long now = position - state.DelayMs;
            if (captionWork == null || source != captionSource || state.DelayMs != captionDelay || Math.Abs(now - Interlocked.Read(ref captionPosition)) > 1400)
            {
                StopCaptions();
                captionSource = source;
                captionDelay = state.DelayMs;
                captionWork = new();
                var token = captionWork.Token;
                var output = cues;
                Interlocked.Exchange(ref captionPosition, now);
                _ = Task.Run(() => FollowCaptions(path, state, now, output, token), token);
            }
            Interlocked.Exchange(ref captionPosition, now);
            while (cues.TryPeek(out var cue) && cue.Start <= now)
            {
                cues.TryDequeue(out _);
                if (cue.Active(now)) activeCue = cue;
            }
            if (activeCue is { } current && !current.Active(now)) activeCue = null;
        }
        var mood = reactionUntil > Environment.TickCount64 ? requestedReaction : activeCue?.Mood ?? visualMood.Mood;
        Companion.React(mood, visualMood.Gaze, !Reduced);
    }

    static string? Sidecar(string video)
    {
        string stem = Path.Combine(Path.GetDirectoryName(video)!, Path.GetFileNameWithoutExtension(video));
        foreach (string language in new[] { "", ".en", ".eng", ".en.sdh", ".english", ".en.forced" })
            foreach (string ext in new[] { ".srt", ".vtt", ".ass", ".ssa" })
                if (File.Exists(stem + language + ext)) return stem + language + ext;
        return null;
    }

    async Task FollowCaptions(string video, VlcEngine.CaptionState state, long now,
        ConcurrentQueue<CaptionMood> output, CancellationToken token)
    {
        try
        {
            string? external = state.External ?? (state.Stream < 0 ? Sidecar(video) : null);
            int index = external != null ? 0 : Math.Max(0, state.Stream);
            long offset = external == null ? Math.Max(0, now - 10000) : 0;
            var settings = new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "tools", "ffmpeg.exe"))
            {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8
            };
            foreach (string arg in new[] { "-nostdin", "-loglevel", "quiet", "-protocol_whitelist", "file", "-copyts", "-start_at_zero" })
                settings.ArgumentList.Add(arg);
            if (offset > 0) { settings.ArgumentList.Add("-ss"); settings.ArgumentList.Add(offset + "ms"); }
            foreach (string arg in new[] { "-i", external ?? video, "-map", $"0:s:{index}", "-c:s", "srt", "-f", "srt", "-flush_packets", "1", "pipe:1" })
                settings.ArgumentList.Add(arg);
            token.ThrowIfCancellationRequested();
            using var process = Process.Start(settings)!;
            try
            {
                await foreach (var cue in CaptionMood.Read(process.StandardOutput, token, includeNeutral: true))
                {
                    if (cue.End <= Interlocked.Read(ref captionPosition)) continue;
                    if (cue.Mood != Reaction.Watching) output.Enqueue(cue);
                    // Bound lookahead so large embedded tracks don't compete with playback.
                    while (cue.Start > Interlocked.Read(ref captionPosition) + 15000 || output.Count > 80)
                        await Task.Delay(200, token);
                }
            }
            finally
            {
                if (!process.HasExited) process.Kill();
                await process.WaitForExitAsync();
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // Missing and bitmap subtitles leave the visual reactions in charge.
        }
    }
}
