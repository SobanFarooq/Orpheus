using System.Net;
namespace Orpheus.Tests;

public class ArtworkTests
{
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
    public async Task WrongSeriesReturnsNoImages()
    {
        var art = new OnlineArt(new HttpClient(new Fixture("""{"name":"Aster II"}""")), Directory.CreateTempSubdirectory().FullName);
        Assert.Empty(await art.Find("Aster", "", true, default));
    }
    [Theory]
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
