using System.Net;

namespace Orpheus.Tests;

public class SceneAndDescriptionTests
{
    [Fact]
    public void LightingCutsMotionAndStillnessChangeExpression()
    {
        var meter = new SceneMeter();
        var frame = new byte[SceneMeter.Width * SceneMeter.Height];
        Assert.Equal(Reaction.Shadow, meter.Measure(frame).Mood);
        Array.Fill(frame, (byte)150);
        Assert.Equal(Reaction.Startled, meter.Measure(frame).Mood);
        for (int i = 0; i < 16; i++) meter.Measure(frame);
        Assert.Equal(Reaction.Sleepy, meter.Measure(frame).Mood);
        for (int i = 0; i < frame.Length; i++)
            if (i % SceneMeter.Width >= SceneMeter.Width / 2) frame[i] = 200;
        var reaction = meter.Measure(frame);
        Assert.Equal(Reaction.Excited, reaction.Mood);
        Assert.True(reaction.Gaze > .4);
    }

    [Fact]
    public void EpisodePlotWinsOverSeriesPlotAndMalformedXmlFallsBack()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var media = Path.Combine(folder.FullName, "Episode.mkv");
            var track = new Track(media, 0, 0, "Show", "Episode");
            File.WriteAllText(Path.Combine(folder.FullName, "tvshow.nfo"), "<tvshow><plot>Series overview</plot></tvshow>");
            File.WriteAllText(Path.ChangeExtension(media, ".nfo"), "<episodedetails><plot>Episode plot</plot></episodedetails>");
            Assert.Equal("Episode plot", Descriptions.Local(track, Kind.Series));
            File.WriteAllText(Path.ChangeExtension(media, ".nfo"), "<broken>");
            Assert.Equal("Series overview", Descriptions.Local(track, Kind.Series));
        }
        finally { folder.Delete(true); }
    }

    sealed class Provider : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string json = request.RequestUri!.AbsolutePath == "/shows/92/episodes"
                ? """[{"season":1,"number":1,"name":"Start","summary":"<p>First</p>"},{"season":2,"number":1,"name":"Return","summary":"<b>Second</b>","image":{"medium":"https://static.tvmaze.com/uploads/images/x.jpg"}},{"season":2,"number":null,"name":"Extra"}]"""
                : request.RequestUri!.Host == "api.tvmaze.com"
                ? """{"id":92,"name":"River","premiered":"2024-01-01","summary":"<p>One &amp; two.</p>"}"""
                : """{"metas":[{"name":"River","releaseInfo":"2010","description":"Wrong"},{"id":"tt123456","name":"River","releaseInfo":"2024","description":"Right"}]}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }

    [Fact]
    public async Task CatalogMatchesEpisodeWithinSeasonAndSkipsUnnumberedExtras()
    {
        using var client = new HttpClient(new Provider());
        var service = new OnlineArt(client, "");
        var listing = await service.Lookup("River", "2024", true, default);
        Assert.Equal(2, listing.Episodes.Count);
        Assert.Equal("First", listing.Episodes[(1, 1)].Plot);
        Assert.Equal("Return", listing.Episodes[(2, 1)].Name);
        Assert.Equal("Second", listing.Episodes[(2, 1)].Plot);
        Assert.EndsWith("/x.jpg", listing.Episodes[(2, 1)].Still);
        Assert.Empty((await service.Lookup("River", "2010", true, default)).Episodes);
        Assert.Contains("tt123456", (await service.Lookup("River", "2024", false, default)).Poster);
    }

    [Fact]
    public async Task OnlinePlotsMatchTitleAndYearAndStripMarkup()
    {
        using var client = new HttpClient(new Provider());
        var service = new OnlineArt(client, "");
        Assert.Equal("One & two.", await service.Synopsis("River", "2024", true, default));
        Assert.Equal("Right", await service.Synopsis("River", "2024", false, default));
        Assert.Empty(await service.Synopsis("Other", "2024", true, default));
        Assert.Empty(await service.Synopsis("River", "1990", false, default));
    }
}
