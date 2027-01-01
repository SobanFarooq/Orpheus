namespace Orpheus;

public static class EpisodeCleanup
{
    public static Track[] Candidates(Shelf show, IReadOnlyDictionary<string, Progress> history) =>
        show.Type != Kind.Series ? [] : show.Items.Where(t =>
            !t.Audio && Names.Video(t.Path) && history.GetValueOrDefault(t.Key)?.Watched == true)
            .DistinctBy(t => t.Key).OrderBy(t => t.Season).ThenBy(t => t.Episode).ToArray();

    public static bool Unchanged(Track track)
    {
        var file = new FileInfo(track.Path);
        return file.Exists && file.Length == track.Size && file.LastWriteTimeUtc.Ticks == track.Modified
            && (file.Attributes & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) == 0;
    }
}
