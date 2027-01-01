using Orpheus;

public class EpisodeCleanupTests
{
    [Fact]
    public void OnlyWatchedVideosInSeriesAreOffered()
    {
        var a = new Track("a.mkv", 10, 2, "Show", "A", Season: 1);
        var b = a with { Path = "b.mkv" };
        var c = a with { Path = "c.mp4", Season = 2 };
        var captions = a with { Path = "a.srt" };
        var show = new Shelf("id", "Show", Kind.Series, [c, a, b, captions, a], new());
        Dictionary<string, Progress> history = new()
        {
            [a.Key] = new(Watched: true), [b.Key] = new(500, 1000),
            [captions.Key] = new(Watched: true)
        };
        Assert.Equal(new[] { a }, EpisodeCleanup.Candidates(show, history));
        Assert.Empty(EpisodeCleanup.Candidates(show with { Type = Kind.Movies }, history));
        Assert.Empty(EpisodeCleanup.Candidates(show with { Items = [a with { Size = 11 }] }, history));
    }

    [Fact]
    public void ChangedFilesAreSkippedAndUnlinkKeepsOtherEpisodesAndProgress()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(folder.FullName, "River.S01E01.mkv");
            File.WriteAllText(path, "test");
            var a = Names.Parse(path, Kind.Series, 4, File.GetLastWriteTimeUtc(path).Ticks);
            var b = a with { Path = Path.Combine(folder.FullName, "River.S01E02.mkv"), Episode = 2 };
            Assert.True(EpisodeCleanup.Unchanged(a));
            File.AppendAllText(path, "changed");
            Assert.False(EpisodeCleanup.Unchanged(a));
            var db = new Repository(folder.FullName);
            var source = new Source(folder.FullName, "River", Kind.Series);
            db.Batch(source, [a,b], "1", true);
            db.Set("progress", a.Key, new Progress(Watched:true));
            db.UnlinkFiles([a.Key]);
            Assert.Equal(b.Key, Assert.Single(db.Known(source.Root)).Key);
            Assert.True(db.All<Progress>("progress")[a.Key].Watched);
            Assert.True(File.Exists(path));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            folder.Delete(true);
        }
    }
}
