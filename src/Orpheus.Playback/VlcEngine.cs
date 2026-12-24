using LibVLCSharp.Shared;
using System.Collections.Concurrent;

namespace Orpheus;

// Only the worker touches libvlc. A native wait must never hold the WPF dispatcher.
public sealed class VlcEngine : IPlaybackEngine
{
    readonly LibVLC lib = new("--no-video-title-show", "--no-metadata-network-access", "--verbose=2");
    readonly BlockingCollection<Action> work = new();
    readonly Thread worker;
    MediaPlayer? player;
    Media? media;
    volatile Frame frame = Empty(0);
    volatile (int Id, string Name)[] audioTracks = [], subtitles = [];
    volatile bool idle = true;
    public bool Idle => idle;
    public nint Surface { get; set; }
    public bool Software { get; set; }
    public int Width { get; private set; }
    public int Height { get; private set; }
    public string? Crop { get; private set; }
    long session, requested, nextTracks;
    bool audio, disposed, started;
    int gain = 75;
    static Frame Empty(long id) => new(id, 0, 0, false, false, false, false, false, false);

    public VlcEngine(Action<string> diagnostics)
    {
        lib.Log += (_, args) =>
        {
            if (args.Message.Contains("hardware decoding", StringComparison.OrdinalIgnoreCase))
                diagnostics(args.Message.Contains("D3D11", StringComparison.OrdinalIgnoreCase) ? "D3D11 hardware decoding" : "Hardware decoding");
        };
        worker = new Thread(Run) { IsBackground = true, Name = "Orpheus VLC" };
        worker.Start();
    }
    void Run()
    {
        try
        {
            while (!work.IsCompleted)
            {
                try
                {
                    if (work.TryTake(out var action, player == null ? Timeout.Infinite : 90)) action();
                    if (player is { } p && session == Interlocked.Read(ref requested)) Poll(p);
                }
                catch (Exception)
                {
                    if (session == Interlocked.Read(ref requested)) frame = Empty(session) with { Failed = true };
                    Release();
                }
            }
        }
        finally { Release(); lib.Dispose(); }
    }
    void Poll(MediaPlayer p)
    {
        var state = p.State;
        long time = p.Time;
        bool output = audio ? p.IsPlaying : p.VoutCount > 0;
        if (!started && output && (audio || media!.Statistics.DisplayedPictures > 0))
        {
            started = true;
            if (!audio)
            {
                uint w = 0, h = 0;
                p.Size(0, ref w, ref h);
                Width = (int)w; Height = (int)h;
            }
            p.Volume = gain;
        }
        if (started && Environment.TickCount64 >= nextTracks)
        {
            nextTracks = Environment.TickCount64 + 1500;
            audioTracks = p.AudioTrackDescription.Select(x => (x.Id, x.Name)).ToArray();
            subtitles = p.SpuDescription.Select(x => (x.Id, x.Name)).ToArray();
        }
        var result = new Frame(session, started ? time : 0, p.Length, state == VLCState.Playing, state == VLCState.Paused,
            started, p.IsSeekable, state == VLCState.Ended, state == VLCState.Error);
        if (session == Interlocked.Read(ref requested)) frame = result;
    }
    public void Open(long id, Track file, long start)
    {
        var hwnd = Surface;
        bool software = Software;
        if (!file.Audio && hwnd == 0) throw new InvalidOperationException("Video surface unavailable");
        Interlocked.Exchange(ref requested, id);
        idle = false;
        frame = Empty(id);
        audioTracks = []; subtitles = [];
        work.Add(() =>
        {
            if (Interlocked.Read(ref requested) != id) return;
            Release();
            session = id; lastSubtitle = -1; started = false; audio = file.Audio; nextTracks = 0;
            Width = Height = 0; Crop = null;
            if (!File.Exists(file.Path)) throw new FileNotFoundException();
            media = new(lib, file.Path, FromType.FromPath);
            if (start > 0) media.AddOption(":start-time=" + (start / 1000d).ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (software) media.AddOption(":avcodec-hw=none");
            player = new(lib) { EnableHardwareDecoding = !software, EnableKeyInput = false, EnableMouseInput = false };
            if (!audio) player.Hwnd = hwnd;
            player.Volume = 0;
            if (Interlocked.Read(ref requested) == id && !player.Play(media)) throw new IOException();
        });
    }
    public Frame Read()
    {
        var snapshot = frame;
        long id = Interlocked.Read(ref requested);
        return id == snapshot.Session ? snapshot : Empty(id);
    }
    void Send(Action<MediaPlayer> command)
    {
        long id = Interlocked.Read(ref requested);
        if (id == 0 || disposed) return;
        work.Add(() => { if (player != null && session == id && Interlocked.Read(ref requested) == id) command(player); });
    }
    public void Pause() => Send(p => p.Pause());
    public void Seek(long ms) => Send(p => p.Time = ms);
    public void Volume(int value) { Volatile.Write(ref gain, value); Send(p => { if (started) p.Volume = value; }); }
    public void Speed(float rate) => Send(p => p.SetRate(rate));
    public void Subtitle(string path) => Send(p => { p.AddSlave(MediaSlaveType.Subtitle, new Uri(path).AbsoluteUri, true); nextTracks = 0; });
    public (int, string)[] Tracks(bool audio) => audio ? audioTracks : subtitles;
    public void Choose(bool audio, int id) => Send(p => { if (audio) p.SetAudioTrack(id); else p.SetSpu(id); });
    int lastSubtitle = -1;
    public void CycleTrack(bool audio, int direction) => Send(p =>
    {
        var tracks = audio ? audioTracks : subtitles;
        if (tracks.Length == 0) return;
        int current = audio ? p.AudioTrack : p.Spu;
        int index = Array.FindIndex(tracks, t => t.Id == current);
        int id = tracks[(index + direction + tracks.Length) % tracks.Length].Id;
        if (audio) { p.SetAudioTrack(id); return; }
        if (direction == 0)
        {
            if (current >= 0) { lastSubtitle = current; id = -1; }
            else id = tracks.Any(t => t.Id == lastSubtitle && lastSubtitle >= 0) ? lastSubtitle : tracks.FirstOrDefault(t => t.Id >= 0).Id;
        }
        p.SetSpu(id);
    });
    public void Aspect(string ratio) => Send(p => p.AspectRatio = ratio.Replace("2.21:1", "221:100").Replace("2.35:1", "235:100").Replace("2.39:1", "239:100"));
    public void Chapter(bool forward) => Send(p => { if (forward) p.NextChapter(); else p.PreviousChapter(); });
    public void Snapshot(string path) => Send(p => p.TakeSnapshot(0, path, 0, 0));
    public void NextFrame() => Send(p => p.NextFrame());
    public void Delay(bool audio, long delta) => Send(p => { if (audio) p.SetAudioDelay(p.AudioDelay + delta); else p.SetSpuDelay(p.SpuDelay + delta); });
    public void Deinterlace(bool on) => Send(p => p.SetDeinterlace(on ? "yadif" : null));
    public void SetCrop(string? value, float scale = 0) => Send(p =>
    {
        p.CropGeometry = value ?? "";
        p.Scale = scale;
        Crop = p.CropGeometry;
    });
    public void Stop()
    {
        if (disposed || Interlocked.Exchange(ref requested, 0) == 0) return;
        work.Add(() => { Release(); idle = Interlocked.Read(ref requested) == 0; });
    }
    void Release()
    {
        if (player != null) { player.Stop(); player.Dispose(); player = null; }
        media?.Dispose(); media = null;
    }
    public void Dispose()
    {
        if (disposed) return;
        Stop(); disposed = true; work.CompleteAdding();
    }
}
