using System.Threading.Channels;
namespace Orpheus;

public static class LibraryIndexer
{
    public static IEnumerable<string> Paths(Source s, CancellationToken ct)
    {
        foreach (var p in Directory.EnumerateFiles(s.Root, "*", new EnumerationOptions
        {
            RecurseSubdirectories = s.Recursive,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System
        }))
        {
            ct.ThrowIfCancellationRequested();
            if (s.Type != Kind.Music && Names.Video(p) || (s.Type is Kind.Music or Kind.Mixed or Kind.Playlist) && Names.Audio(p))
                yield return p;
        }
    }
    public static async Task Scan(Source s, Repository repo, IProgress<int> progress, CancellationToken ct)
    {
        string generation = Guid.NewGuid().ToString();
        var pipe = Channel.CreateBounded<Track>(64);
        var existing = repo.Known(s.Root);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var producer = Task.Run(async () =>
        {
            try
            {
                await Parallel.ForEachAsync(Paths(s, cancel.Token), new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = cancel.Token }, async (path, token) =>
                {
                    var f = new FileInfo(path);
                    var t = Names.Parse(path, s.Type, f.Length, f.LastWriteTimeUtc.Ticks);
                    if (existing.TryGetValue(t.Key, out var old)) t = old;
                    else t = Probe(t, repo.Folder);
                    await pipe.Writer.WriteAsync(t, token);
                });
                pipe.Writer.TryComplete();
            }
            catch (Exception ex) { pipe.Writer.TryComplete(ex); }
        });
        int count = 0;
        var batch = new List<Track>();
        try
        {
            await foreach (var t in pipe.Reader.ReadAllAsync(ct))
            {
                batch.Add(t);
                if (++count == 1 || batch.Count >= 64) { repo.Batch(s, batch, generation, false); batch.Clear(); progress.Report(count); }
            }
            ct.ThrowIfCancellationRequested();
            if (!Directory.Exists(s.Root)) throw new IOException("Source disconnected");
            repo.Batch(s, batch, generation, true);
            progress.Report(count);
        }
        finally { cancel.Cancel(); await producer; }
    }
    public static Track Probe(Track t, string folder)
    {
        var dir = Path.GetDirectoryName(t.Path)!;
        var cover = new[] { "backdrop.jpg", "fanart.jpg", "cover.jpg", "folder.jpg", "cover.png", "poster.jpg" }
            .Select(x => Path.Combine(dir, x)).FirstOrDefault(File.Exists);
        t = t with { Cover = cover };
        try
        {
            using var file = TagLib.File.Create(t.Path);
            t = t with { Duration = (long)file.Properties.Duration.TotalMilliseconds };
            if (!t.Audio) return t;
            var tag = file.Tag;
            if (tag.Pictures.FirstOrDefault()?.Data.Data is { Length: > 0 and < 12000000 } bytes)
            {
                var art = Path.Combine(folder, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)) + ".cover");
                if (!File.Exists(art)) File.WriteAllBytes(art, bytes);
                cover = art;
            }
            return t with
            {
                Label = tag.Title ?? t.Label,
                Title = tag.Album ?? t.Title,
                Artist = tag.FirstAlbumArtist ?? tag.FirstPerformer ?? t.Artist,
                Order = (int)(tag.Disc * 10000 + tag.Track),
                Cover = cover
            };
        }
        catch (Exception) { return t; }
    }
}
