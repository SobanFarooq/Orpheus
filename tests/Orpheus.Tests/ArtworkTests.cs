using System.Net;
namespace Orpheus.Tests;

public class ArtworkTests
{
    sealed class SeriesGallery : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("api.tvmaze.com", request.RequestUri!.Host);
            var json = request.RequestUri.AbsolutePath == "/shows/7/episodes"
                ? System.Text.Json.JsonSerializer.Serialize(Enumerable.Range(1, 80).Select(i =>
                    new { image = new { original = $"https://static.tvmaze.com/uploads/images/{i}.jpg" } }))
                : """{"name":"Orion","id":7,"_embedded":{"images":[]}}""";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }

    [Fact]
    public async Task ExpandedShowGalleryIncludesEarlyAndLateEpisodes()
    {
        var art = new OnlineArt(new HttpClient(new SeriesGallery()), Directory.CreateTempSubdirectory().FullName);
        var choices = await art.Find("Orion", "", true, default);
        Assert.Equal(48, choices.Length);
        Assert.EndsWith("/1.jpg", choices.First().Url);
        Assert.EndsWith("/80.jpg", choices.Last().Url);
    }

    [Fact]
    public async Task PublicPinUsesOriginalThenFallsBackToThePublishedImage()
    {
        var handler = new Fixture("""<meta content="https://i.pinimg.com/736x/ab/cd/ef/example.jpg" property="og:image">""");
        var link = await ArtworkLinks.Resolve(new HttpClient(handler), "https://www.pinterest.com/pin/123/", default);
        Assert.Equal(new[] { "https://i.pinimg.com/originals/ab/cd/ef/example.jpg", link.AbsoluteUri },
            ArtworkLinks.Renditions(link).Select(x => x.AbsoluteUri));
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData("https://i.pinimg.com/originals/photo.jpg")]
    [InlineData("https://w.wallhaven.cc/full/12/image.jpg")]
    [InlineData("https://image.tmdb.org/t/p/original/picture.jpg")]
    public async Task DirectImageLinksDoNotRequestMetadata(string url)
    {
        var handler = new Fixture("");
        Assert.Equal(url, (await ArtworkLinks.Resolve(new HttpClient(handler), url, default)).AbsoluteUri);
        Assert.Equal(0, handler.Calls);
    }

    [Theory]
    [InlineData("http://i.pinimg.com/originals/file.jpg")]
    [InlineData("https://i.pinimg.com.example.com/file.jpg")]
    [InlineData("https://www.pinterest.com/pin/123/")]
    public async Task RejectsUntrustedImageLinksAndPinMetadata(string url)
    {
        var handler = new Fixture("""<meta property="og:image" content="https://example.com/picture.jpg">""");
        await Assert.ThrowsAsync<InvalidDataException>(() => ArtworkLinks.Resolve(new HttpClient(handler), url, default));
    }

    [Fact]
    public void DiscoversLocalPacksAndNumberedArtWithoutCrossingIntoOtherTitles()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            foreach (var file in new[] { "Aster-fanart2.JPG", "backdrop1.png", "Other-background.jpg", "unrelated.png",
                "extrafanart/a.jpeg", "backdrops/b.png", "artwork/c.jpg", "artwork/notes.txt", "artwork/other/d.jpg" })
            {
                var path = Path.Combine(dir.FullName, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, "");
            }
            var shared = Path.Combine(dir.FullName, "artwork");
            var matches = LocalArtwork.Find(Path.Combine(dir.FullName, "Aster.mkv"), shared, default);
            Assert.Equal(new[] { "Aster-fanart2.JPG", "backdrop1.png", "a.jpeg", "b.png", "c.jpg" }, matches.Select(Path.GetFileName));
            Assert.Equal("c.jpg", Path.GetFileName(Assert.Single(LocalArtwork.Find(null, shared, default))));
            Assert.Empty(LocalArtwork.Find(null, null, default));
        }
        finally { dir.Delete(true); }
    }

    sealed class Gallery : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var uri = request.RequestUri!;
            Assert.Equal("https", uri.Scheme);
            Assert.Equal(uri.Host == "api.themoviedb.org" ? "Bearer read-token" : null, request.Headers.Authorization?.ToString());
            Assert.Equal(uri.Host == "webservice.fanart.tv", request.Headers.Contains("api-key"));
            var json = uri.Host switch
            {
                "api.themoviedb.org" when uri.AbsolutePath == "/3/search/movie" =>
                    """{"results":[{"title":"Aster","release_date":"2019-04-12","id":21}]}""",
                "api.themoviedb.org" when uri.AbsolutePath == "/3/movie/21/images" =>
                    """{"backdrops":[{"file_path":"/low.jpg","width":1280,"height":720},{"file_path":"/hd.jpg","width":1920,"height":1080}]}""",
                "v3-cinemeta.strem.io" when uri.AbsolutePath.StartsWith("/meta/") =>
                    throw new Exception("Artwork searches must not request trailers."),
                "v3-cinemeta.strem.io" => """{"metas":[{"name":"Aster","releaseInfo":"2019","id":"tt123"}]}""",
                "webservice.fanart.tv" when uri.AbsolutePath == "/v3/movies/tt123" =>
                    """{"moviebackground":[{"url":"https://assets.fanart.tv/fanart/movies/a.jpg"},{"url":"https://example.org/b.jpg"}]}""",
                _ => throw new Exception("Unexpected provider request")
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }

    [Fact]
    public async Task CombinesFullResolutionBackdropsAndIsolatesCredentials()
    {
        var art = new OnlineArt(new HttpClient(new Gallery()), Directory.CreateTempSubdirectory().FullName, "read-token", "key");
        var result = await art.Find("Aster", "2019", false, default);
        Assert.Equal("https://image.tmdb.org/t/p/original/hd.jpg", result[0].Url);
        Assert.Equal("https://assets.fanart.tv/fanart/movies/a.jpg", result[1].Url);
        Assert.Equal(4, result.Length);
        Assert.DoesNotContain(result, p => p.Url.Contains("ytimg.com"));
    }

    [Fact]
    public async Task SeriesCanUseMetaHubWithoutCredentials()
    {
        var handler = new Fixture("""{"name":"Orion","externals":{"imdb":"tt122"},"_embedded":{"images":[]}}""");
        var art = new OnlineArt(new HttpClient(handler), Directory.CreateTempSubdirectory().FullName);
        var result = await art.Find("Orion", "", true, default);
        Assert.Equal("https://images.metahub.space/background/large/tt122/img", Assert.Single(result).Url);
    }

    sealed class Fixture(string json) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal("https", request.RequestUri!.Scheme);
            Assert.Null(request.Headers.Authorization);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) });
        }
    }
    [Fact]
    public async Task RejectsDifferentYearsAndRemakes()
    {
        var handler = new Fixture("""{"metas":[{"name":"Aster","releaseInfo":"1992","id":"tt1"},{"name":"Aster II","releaseInfo":"2019","id":"tt2"},{"name":"Aster","releaseInfo":"2019","id":"tt3"}]}""");
        var art = new OnlineArt(new HttpClient(handler), Directory.CreateTempSubdirectory().FullName);
        var results = await art.Find("Aster", "2019", false, default);
        Assert.Equal(2, results.Length);
        Assert.All(results, r => Assert.Contains("/tt3/", r.Url));
        Assert.Equal(results, await art.Find("Aster", "2019", false, default));
        Assert.Equal(1, handler.Calls);
    }
    [Fact]
    public async Task SeriesHasSeparatePortraitSources()
    {
        var handler = new Fixture("""{"name":"Orion","externals":{"imdb":"tt122"},"image":{"medium":"https://static.tvmaze.com/uploads/images/poster.jpg"}}""");
        var art = new OnlineArt(new HttpClient(handler), Directory.CreateTempSubdirectory().FullName);
        var listing = await art.Lookup("Orion", "", true, default);
        Assert.EndsWith("/poster.jpg", listing.Poster);
        Assert.Equal("https://images.metahub.space/poster/small/tt122/img", listing.AlternatePoster);
        Assert.Empty((await art.Lookup("Other", "", true, default)).AlternatePoster);
    }

    [Fact]
    public async Task WrongSeriesReturnsNoImages()
    {
        var art = new OnlineArt(new HttpClient(new Fixture("""{"name":"Aster II"}""")), Directory.CreateTempSubdirectory().FullName);
        Assert.Empty(await art.Find("Aster", "", true, default));
    }
    [Theory]
    [InlineData("https://i.ytimg.com/vi/123456789ab/maxresdefault.jpg")]
    [InlineData("file:///C:/private")]
    [InlineData("http://static.tvmaze.com/x")]
    [InlineData("https://example.org/")]
    public async Task RejectsUnexpectedImageOrigin(string url)
    {
        var handler = new Fixture("");
        var art = new OnlineArt(new HttpClient(handler), Directory.CreateTempSubdirectory().FullName);
        await Assert.ThrowsAsync<InvalidDataException>(() => art.Get(new(url, "test"), _ => { }, default));
        Assert.Equal(0, handler.Calls);
    }
}
