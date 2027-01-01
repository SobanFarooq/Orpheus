namespace Orpheus.Tests;

public class PlaybackTests
{
    sealed class Engine : IPlaybackEngine
    {
        public Frame State = new(0, 0, 90000, false, false, false, false, false, false);
        public long Opened;
        public void Open(long id, Track file, long start) { Opened = start; State = State with { Session = id, Time = start }; }
        public Frame Read() => State;
        public void Stop() => State = State with { Time = 0 };
        public void Pause() => State = State with { Paused = true };
        public void Seek(long time) => State = State with { Time = time };
        public void Dispose() { }
        public void Volume(int level) { }
        public void Speed(float rate) { }
        public void Subtitle(string path) { }
        public (int, string)[] Tracks(bool audio) => [];
        public void Choose(bool audio, int id) { }
    }
    readonly Track first = new("a", 1, 1, "Test", "Episode", Season: 1, Episode: 1, Last: 2);
    readonly Engine engine = new();
    readonly Dictionary<string, Progress> progress = [];

    static Track Episode(int season, int number) =>
        new($"Show.S{season}E{number}.mkv", 1, 1, "Show", "Episode", Season: season, Episode: number, Last: number);

    [Fact]
    public void LaterEpisodesSurviveAnOlderRewatchAndResumeEvenDuringCredits()
    {
        var tracks = Enumerable.Range(1, 12).Select(i => Episode(6, i)).ToArray();
        var shelf = new Shelf("series", "Show", Kind.Series, tracks, new());
        progress[tracks[2].Key] = new(1498267, 2505546, false, 40);
        progress[tracks[8].Key] = new(2448177, 2481151, false, 10);
        var p = new PlaybackCoordinator(engine, progress, (_, _) => { });
        Assert.Equal(tracks[8], shelf.Continue(progress));
        p.Start(tracks, 8);
        Assert.Equal(2448177, engine.Opened);
        p.Stop();
        progress[tracks[9].Key] = new(2543402, 2637930, false, 20);
        progress[tracks[10].Key] = new(8152, 2603231, false, 30);
        Assert.Equal(tracks[10], shelf.Continue(progress));
        p.Start(tracks, 10);
        Assert.Equal(8152, engine.Opened);
        Assert.False(progress[tracks[8].Key].Watched);
    }

    [Fact]
    public void CompletionAdvancesPastEarlierPartialsAndSpecials()
    {
        var tracks = new[] { Episode(0, 1), Episode(1, 1), Episode(1, 2), Episode(2, 1) };
        var shelf = new Shelf("series", "Show", Kind.Series, tracks, new());
        progress[tracks[1].Key] = new(40000, 90000);
        progress[tracks[2].Key] = new(Watched: true);
        Assert.Equal(tracks[3], shelf.Continue(progress));
        progress[tracks[3].Key] = new(Watched: true);
        Assert.Equal(tracks[3], shelf.Continue(progress));
    }

    [Fact]
    public void SeekThenCloseDoesNotOverwriteBookmarkWithStaleFrame()
    {
        var p = new PlaybackCoordinator(engine, progress, (_, _) => { });
        p.Start([first], 0);
        var stale = engine.State = engine.State with { Time = 20000, Seekable = true };
        p.Seek(73000);
        engine.State = stale;
        p.Stop();
        p.Start([first], 0);
        Assert.Equal(73000, engine.Opened);
    }
    [Fact]
    public void BeforeStopAndReplacement()
    {
        var p = new PlaybackCoordinator(engine, progress, (_, _) => { });
        p.Start([first], 0); long old = p.Session;
        engine.State = engine.State with { Time = 19000 };
        p.Start([first], 0);
        Assert.Equal(19000, engine.Opened);
        Assert.False(QueuePolicy.Advance(p.Session, old, true));
        p.Stop(); p.Stop(); Assert.Null(p.Current);
        Assert.Equal(19000, progress[first.Key].Position);
    }
    [Fact]
    public void CancelOpeningAndPrivate()
    {
        var p = new PlaybackCoordinator(engine, progress, (_, _) => throw new Exception());
        p.Start([first], 0); p.Stop(); p.Private = true;
        p.Start([first], 0); engine.State = engine.State with { Time = 41000 }; p.Pause(); p.Stop(true);
        Assert.Empty(progress);
    }
    [Fact]
    public void FailedSeekAndNaturalEnd()
    {
        var p = new PlaybackCoordinator(engine, progress, (_, _) => { });
        p.Start([first], 0); p.Seek(80000); Assert.Equal(0, engine.State.Time);
        p.Stop(true); Assert.True(progress[first.Key].Watched); Assert.Equal(0, progress[first.Key].Resume);
    }
    [Theory]
    [InlineData(1, 3, false)]
    [InlineData(1, 4, true)]
    [InlineData(2, 1, false)]
    [InlineData(1, 1, true)]
    public void Gaps(int season, int ep, bool gap) => Assert.Equal(gap, QueuePolicy.Gap(first, first with { Season = season, Episode = ep }));
    [Fact]
    public void ManualOrder()
    {
        var repo = new Repository(Directory.CreateTempSubdirectory().FullName);
        var second = first with { Path = "b" };
        repo.Set("manual", "manual:id", new Manual("Sequence", [first, second, first]));
        repo.Set("manual", "manual:id", new Manual("Sequence", [second, first, first]));
        Assert.Equal(new[] { second, first, first }, new Repository(repo.Folder).Library().Single().Items);
    }
}
