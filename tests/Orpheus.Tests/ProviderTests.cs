using System.Net;
namespace Orpheus.Tests;

public class ProviderTests
{
    sealed class Fixture(string json, HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("api.themoviedb.org", request.RequestUri?.Host);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(json) });
        }
    }
    static Tmdb Create(string json, HttpStatusCode code = HttpStatusCode.OK) => new(new HttpClient(new Fixture(json, code)), "", () => "fixture");
    [Fact]
    public async Task Ambiguous()
    {
        var service = Create("""{"results":[{"id":5,"name":"Orion","first_air_date":"2011-01-02"},{"id":6,"name":"Orion","first_air_date":"2020-01-02"}]}""");
        var matches = await service.Search("Orion", true, "", "en-US", default);
        Assert.Equal(2, matches.Length); Assert.Equal("tv/5", matches[0].Key); Assert.Equal("2020", matches[1].Year);
    }
    [Fact]
    public async Task EpisodeNames()
    {
        var service = Create("""{"episodes":[{"episode_number":2,"name":"Dawn"},{"episode_number":7,"name":""}]}""");
        var map = await service.Season("tv/5", 1, "en-US", default);
        Assert.Single(map); Assert.Equal("Dawn", map[2]);
    }
    [Fact]
    public async Task Empty()
    {
        var service = Create("""{"results":[],"backdrops":[]}""");
        Assert.Empty(await service.Search("Test", false, "", "en-US", default));
        Assert.Empty(await service.Pictures("movie/3", default));
    }
    [Theory]
    [InlineData(401, "denied")]
    [InlineData(403, "denied")]
    [InlineData(429, "limit")]
    [InlineData(404, "find")]
    [InlineData(500, "unavailable")]
    public async Task Error(int code, string message)
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Create("", (HttpStatusCode)code).Search("Test", false, "", "en", default));
        Assert.Contains(message, ex.Message);
    }
    [Fact] public async Task Cancelled() => await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Create("").Pictures("movie/1", new(true)));
    [Fact] public async Task RejectUnsafePhotoPath() => await Assert.ThrowsAsync<InvalidDataException>(() => Create("").Fetch("../x.jpg", true, default));
}
