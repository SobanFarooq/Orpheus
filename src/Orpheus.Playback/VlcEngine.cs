using LibVLCSharp.Shared;
namespace Orpheus;

public sealed class VlcEngine : IPlaybackEngine
{
    readonly LibVLC lib = new("--no-video-title-show", "--no-metadata-network-access", "--verbose=2");
    readonly Action<MediaPlayer?> attach;
    MediaPlayer? player;
    Media? media;
    long session;
    bool audio, disposed;
    int gain = 75;
    public VlcEngine(Action<MediaPlayer?> attach, Action<string> diagnostics)
    {
        this.attach = attach;
        lib.Log += (_, args) =>
        {
            if (args.Message.Contains("hardware decoding", StringComparison.OrdinalIgnoreCase))
                diagnostics(args.Message.Contains("D3D11", StringComparison.OrdinalIgnoreCase) ? "D3D11 hardware decoding" : "Hardware decoding");
        };
    }
    public void Open(long id, Track file, long start)
    {
        Stop(); session = id; audio = file.Audio;
        media = new(lib, file.Path, FromType.FromPath);
        if (start > 0) media.AddOption(":start-time=" + (start / 1000d).ToString(System.Globalization.CultureInfo.InvariantCulture));
        player = new(lib) { EnableHardwareDecoding = true, EnableKeyInput = false, EnableMouseInput = false };
        player.Volume = gain;
        if (!audio) attach(player);
        if (!player.Play(media)) { Stop(); throw new IOException("VLC could not open this file."); }
    }
    public Frame Read()
    {
        if (player is not { } p) return new(session, 0, 0, false, false, false, false, false, false);
        var state = p.State;
        return new(session, p.Time, p.Length, state == VLCState.Playing, state == VLCState.Paused,
            audio ? p.IsPlaying : p.VoutCount > 0 && (media!.Statistics.DisplayedPictures > 0 || p.Time > 300),
            p.IsSeekable, state == VLCState.Ended, state == VLCState.Error);
    }
    public void Pause() => player?.Pause();
    public void Seek(long ms) { if (player != null) player.Time = ms; }
    public void Volume(int level) { gain = level; if (player != null) player.Volume = level; }
    public void Speed(float rate) => player?.SetRate(rate);
    public void Subtitle(string path) => player?.AddSlave(MediaSlaveType.Subtitle, new Uri(path).AbsoluteUri, true);
    public (int, string)[] Tracks(bool audio) => player == null ? [] : (audio ? player.AudioTrackDescription : player.SpuDescription).Select(x => (x.Id, x.Name)).ToArray();
    public void Choose(bool audio, int id) { if (audio) player?.SetAudioTrack(id); else player?.SetSpu(id); }
    public void Stop()
    {
        if (player == null) return;
        player.Stop(); if (!audio) attach(null); player.Dispose(); player = null; media?.Dispose(); media = null;
    }
    public void Dispose() { if (disposed) return; disposed = true; Stop(); lib.Dispose(); }
}
