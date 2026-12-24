using Orpheus;
public class LibraryTests
{
    [Theory]
    [InlineData(@"Suits\Season 03\Suits.S03E05.1080p.mkv", "Suits", 3, 5, 5)]
    [InlineData(@"Suits\Season 1\02 - Errors and Omissions.mp4", "Suits", 1, 2, 2)]
    [InlineData("Show.2x09.mkv", "Show", 2, 9, 9)]
    [InlineData("Show.S01E01E02.mkv", "Show", 1, 1, 2)]
    [InlineData("Show.S00E01.mkv", "Show", 0, 1, 1)]
    [InlineData("Film Title (2019) [2160p].mkv", "Film Title", -1, -1, -1)]
    [InlineData("東京 2049.mkv", "東京 2049", -1, -1, -1)]
    [InlineData("1917.mp4", "1917", -1, -1, -1)]
    public void Parse(string file, string title, int season, int episode, int last)
    {
        var t = Names.Parse(@"C:\Media\" + file, Kind.Mixed);
        Assert.Equal((title, season, episode, last), (t.Title, t.Season, t.Episode, t.Last));
    }
    [Fact] public void Order() => Assert.True(string.CompareOrdinal(Names.Natural("Lecture 2"), Names.Natural("Lecture 10")) < 0);
    [Fact]
    public void Resume()
    {
        Assert.Equal(0, new Progress(14999, 200000).Resume);
        Assert.Equal(15000, new Progress(15000, 200000).Resume);
        Assert.Equal(0, new Progress(190000, 200000).Resume);
        Assert.Equal(3000, new Progress(3000, 20000).Resume);
    }
    [Fact]
    public void Storage()
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        var repo = new Repository(root);
        var s = new Source(root, "Test", Kind.Mixed);
        var t = Names.Parse(Path.Combine(root, "Film.mp4"), Kind.Mixed, 1, 2);
        repo.Batch(s, [t], "a", true); repo.Batch(s, [t], "b", true);
        repo.Batch(s with { Root = root + "2" }, [t], "c", true);
        Assert.Single(repo.Library());
        repo.Set("progress", t.Key, new Progress(24000, 60000));
        repo.Set("identity", repo.Library()[0].Id, new Identity(Alias: "Edited"));
        repo.Remove(root);
        repo = new Repository(root);
        Assert.Equal("Edited", Assert.Single(repo.Library()).Title);
        Assert.Equal(24000, repo.All<Progress>("progress")[t.Key].Resume);
        repo.Batch(s with { Root = root + "2" }, [], "d", false);
        Assert.Single(repo.Library());
        Assert.NotEqual(t.Key, (t with { Size = 5 }).Key);
    }
}
