namespace Orpheus;

public record Frame(long Session, long Time, long Length, bool Playing, bool Paused, bool Ready, bool Seekable, bool Ended, bool Failed);
public interface IPlaybackEngine : IDisposable
{
    void Open(long id, Track file, long start);
    Frame Read();
    void Pause();
    void Seek(long ms);
    void Stop();
    void Volume(int level);
    void Speed(float rate);
    void Subtitle(string path);
    (int Id, string Name)[] Tracks(bool audio);
    void Choose(bool audio, int id);
}
public sealed class PlaybackCoordinator(IPlaybackEngine engine, Dictionary<string, Progress> progress, Action<Track, Progress> save)
{
    public List<Track> Queue { get; private set; } = [];
    public int Index { get; private set; }
    public Track? Current => active ? Queue[Index] : null;
    public long Session { get; private set; }
    public bool Private { get; set; }
    public int Repeat { get; set; }
    bool active;
    public void Start(IEnumerable<Track> items, int index, bool restart = false)
    {
        var copy = items.ToList();
        if (index < 0 || index >= copy.Count) return;
        Stop();
        Queue = copy; Index = index;
        var t = copy[index];
        engine.Open(++Session, t, restart || t.Audio ? 0 : progress.GetValueOrDefault(t.Key)?.Resume ?? 0);
        active = true;
    }
    public void Record(Frame f, bool end = false)
    {
        if (Current is not { } t || f.Session != Session || Private || (!end && f.Time <= 0)) return;
        long duration = f.Length > 0 ? f.Length : t.Duration;
        var p = new Progress(end ? duration : f.Time, duration, end, DateTime.UtcNow.Ticks);
        progress[t.Key] = p; save(t, p);
    }
    public void Stop(bool end = false)
    {
        if (!active) return;
        Record(engine.Read(), end); active = false; Session++; engine.Stop();
    }
    public void Move(int from, int to)
    {
        if (from <= Index || to <= Index || to >= Queue.Count) return;
        var t = Queue[from]; Queue.RemoveAt(from); Queue.Insert(to, t);
    }
    public void Pause() { if (active) { engine.Pause(); Record(engine.Read()); } }
    public void Seek(long time) { if (active && engine.Read().Seekable) engine.Seek(Math.Clamp(time, 0, Math.Max(0, engine.Read().Length))); }
    public Frame Read() => engine.Read();
    public void Volume(int value) => engine.Volume(value);
    public void Speed(float value) => engine.Speed(value);
    public void Subtitle(string path) => engine.Subtitle(path);
    public (int Id, string Name)[] Tracks(bool audio) => engine.Tracks(audio);
    public void Choose(bool audio, int id) => engine.Choose(audio, id);
}
