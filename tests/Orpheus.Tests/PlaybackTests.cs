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
