using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;

namespace Orpheus;

public sealed record OnlinePicture(string Url, string Credit);
public sealed class OnlineArt(HttpClient client, string folder, string? tmdbToken = null, string? fanartKey = null)
{
    static string Id(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    static string Field(JsonElement item, string key) => item.TryGetProperty(key, out var v) ? v.ToString() : "";
    static string Normalize(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{N}]", "");
    static bool Match(JsonElement item, string title, string year, string date) =>
        Normalize(Field(item, "name")) == Normalize(title) &&
        (year == "" || Field(item, date).StartsWith(year, StringComparison.Ordinal));
    public sealed record EpisodeInfo(string Name, string Plot, string Still);
    public sealed record Listing(string Plot = "", string Poster = "")
    {
        public Dictionary<(int Season, int Number), EpisodeInfo> Episodes { get; } = [];
    }
    public async Task<string> Synopsis(string title, string year, bool series, CancellationToken token) =>
        (await Lookup(title, year, series, token, false)).Plot;

    static string Picture(JsonElement item)
    {
        if (!item.TryGetProperty("image", out var image) || image.ValueKind != JsonValueKind.Object) return "";
        var url = Field(image, "medium");
        return url.StartsWith("https://static.tvmaze.com/uploads/images/", StringComparison.Ordinal) ? url : "";
    }

    public async Task<Listing> Lookup(string title, string year, bool series, CancellationToken token, bool episodes = true)
    {
        string clean = Names.Clean(title);
        if (clean.Length is 0 or > 180 || clean.IndexOfAny(['/', '\\']) >= 0) return new();
        string query = Uri.EscapeDataString(clean);
        string url = series ? "https://api.tvmaze.com/singlesearch/shows?q=" + query
            : "https://v3-cinemeta.strem.io/catalog/movie/top/search=" + query + ".json";
        using var doc = JsonDocument.Parse(await client.GetStringAsync(url, token));
        if (series)
        {
            var show = doc.RootElement;
            if (!Match(show, clean, year, "premiered")) return new();
            var result = new Listing(Descriptions.Plain(Field(show, "summary")), Picture(show));
            if (episodes && int.TryParse(Field(show, "id"), out int showId))
            {
                try
                {
                    using var list = JsonDocument.Parse(await client.GetStringAsync($"https://api.tvmaze.com/shows/{showId}/episodes?specials=1", token));
                    foreach (var e in list.RootElement.EnumerateArray())
                    {
                        if (!int.TryParse(Field(e, "season"), out int season) || !int.TryParse(Field(e, "number"), out int number)) continue;
                        result.Episodes.TryAdd((season, number), new(Descriptions.Plain(Field(e, "name")),
                            Descriptions.Plain(Field(e, "summary")), Picture(e)));
                    }
                }
                catch (Exception ex) when (ex is System.Net.Http.HttpRequestException or JsonException || ex is TaskCanceledException && !token.IsCancellationRequested) { }
            }
            return result;
        }
        foreach (var item in doc.RootElement.GetProperty("metas").EnumerateArray())
        {
            if (!Match(item, clean, year, "releaseInfo")) continue;
            string plot = Field(item, "description");
            string id = Field(item, "id");
            var poster = Regex.IsMatch(id, "^tt[0-9]+$") ? $"https://images.metahub.space/poster/small/{id}/img" : "";
            if (plot.Length > 0) return new(Descriptions.Plain(plot), poster);
            if (!Regex.IsMatch(id, "^tt[0-9]+$")) continue;
            using var details = JsonDocument.Parse(await client.GetStringAsync(
                $"https://v3-cinemeta.strem.io/meta/movie/{id}.json", token));
            var meta = details.RootElement.GetProperty("meta");
            if (Field(meta, "id") == id) return new(Descriptions.Plain(Field(meta, "description")), poster);
        }
        return new();
    }

    public async Task<OnlinePicture[]> Find(string title, string year, bool series, CancellationToken token)
    {
        var clean = Names.Clean(title);
        if (clean.Length == 0 || clean.Length > 180 || clean.Contains('\\') || clean.Contains('/')) return [];
        string query = Uri.EscapeDataString(clean);
        string key = Id($"v4|{tmdbToken != null}|{fanartKey != null}|{series}|{clean}|{year}");
        Directory.CreateDirectory(folder);
        var manifest = Path.Combine(folder, key + ".json");
        if (File.Exists(manifest) && DateTime.UtcNow - File.GetLastWriteTimeUtc(manifest) < TimeSpan.FromDays(7))
        {
            try { return JsonSerializer.Deserialize<OnlinePicture[]>(await File.ReadAllTextAsync(manifest, token)) ?? []; }
            catch (JsonException) { }
        }
        var tmdb = tmdbToken == null ? Task.FromResult(Array.Empty<OnlinePicture>())
            : TryProvider(() => TmdbPictures(clean, year, series, token), token);
        var standard = await TryProvider(() => StandardPictures(clean, query, year, series, token), token);
        var result = (await tmdb).Concat(standard).DistinctBy(x => x.Url).Take(64).ToArray();
        if (result.Length > 0 && tmdbToken == null && fanartKey == null)
            await File.WriteAllTextAsync(manifest, JsonSerializer.Serialize(result), token);
        return result;
    }

    static async Task<OnlinePicture[]> TryProvider(Func<Task<OnlinePicture[]>> load, CancellationToken token)
    {
        try { return await load(); }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException
            or InvalidOperationException or JsonException or KeyNotFoundException or FormatException or InvalidDataException)
        { return []; }
    }

    async Task<OnlinePicture[]> TmdbPictures(string title, string year, bool series, CancellationToken token)
    {
        var tmdb = new Tmdb(client, folder, () => tmdbToken);
        var matches = await tmdb.Search(title, series, year, "en", token);
        var match = matches.FirstOrDefault(x => (year == "" || year == x.Year) &&
            (Normalize(x.Title) == Normalize(title) || Normalize(x.Original) == Normalize(title)));
        if (match == null) return [];
        var images = await tmdb.Pictures(match.Key, token);
        return images.Where(x => x.Width >= 1920 && x.Height >= 1080 &&
                Regex.IsMatch(x.Path, @"^/[a-zA-Z0-9_-]+\.(jpg|png)$"))
            .Take(20).Select(x => new OnlinePicture("https://image.tmdb.org/t/p/original" + x.Path, "TMDB")).ToArray();
    }

    async Task<OnlinePicture[]> Fanart(string id, bool series, CancellationToken token)
    {
        var kind = series ? "tv" : "movies";
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://webservice.fanart.tv/v3/{kind}/{id}");
        request.Headers.Add("api-key", fanartKey);
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
        var images = data.RootElement.GetProperty(series ? "showbackground" : "moviebackground");
        return images.EnumerateArray().Select(x => Field(x, "url"))
            .Where(url => url.StartsWith("https://assets.fanart.tv/fanart/", StringComparison.Ordinal))
            .Take(20).Select(url => new OnlinePicture(url, "fanart.tv")).ToArray();
    }

    async Task<OnlinePicture[]> TrailerArt(string id, bool series, CancellationToken token)
    {
        using var doc = JsonDocument.Parse(await client.GetStringAsync(
            $"https://v3-cinemeta.strem.io/meta/{(series ? "series" : "movie")}/{id}.json", token));
        var meta = doc.RootElement.GetProperty("meta");
        if (Field(meta, "id") != id || !meta.TryGetProperty("trailers", out var trailers)) return [];
        return trailers.EnumerateArray()
            .Where(t => Field(t, "type") == "Trailer")
            .Select(t => Field(t, "source"))
            .Where(code => Regex.IsMatch(code, @"^[a-zA-Z0-9_-]{11}$"))
            .Distinct().Take(16)
            .Select(code => new OnlinePicture($"https://i.ytimg.com/vi/{code}/maxresdefault.jpg", "YouTube trailer"))
            .ToArray();
    }

    async Task<OnlinePicture[]> StandardPictures(string clean, string query, string year, bool series, CancellationToken token)
    {
        var urls = new List<OnlinePicture>();
        if (series)
        {
            using var json = JsonDocument.Parse(await client.GetStringAsync(
                "https://api.tvmaze.com/singlesearch/shows?q=" + query + "&embed=images", token));
            var show = json.RootElement;
            if (Match(show, clean, year, "premiered"))
            {
                if (show.TryGetProperty("externals", out var ids) && ids.ValueKind == JsonValueKind.Object)
                {
                    var imdb = Field(ids, "imdb");
                    if (Regex.IsMatch(imdb, "^tt[0-9]+$"))
                    {
                        urls.Add(new($"https://images.metahub.space/background/large/{imdb}/img", "MetaHub"));
                        urls.AddRange(await TryProvider(() => TrailerArt(imdb, true, token), token));
                    }
                    if (fanartKey != null && int.TryParse(Field(ids, "thetvdb"), out int tvdb) && tvdb > 0)
                        urls.AddRange(await TryProvider(() => Fanart(tvdb.ToString(), true, token), token));
                }
                foreach (var image in show.GetProperty("_embedded").GetProperty("images").EnumerateArray())
                {
                    if (!image.GetProperty("resolutions").TryGetProperty("original", out var art)) continue;
                    var url = Field(art, "url");
                    if (!url.StartsWith("https://static.tvmaze.com/uploads/images/", StringComparison.Ordinal)) continue;
                    if (Field(image, "type") == "background") urls.Add(new(url, "TVmaze"));
                }
                if (urls.Count < 48)
                {
                    string id = Field(show, "id");
                    if (int.TryParse(id, out _))
                    {
                        try
                        {
                            using var episodes = JsonDocument.Parse(await client.GetStringAsync("https://api.tvmaze.com/shows/" + id + "/episodes", token));
                            var all = episodes.RootElement;
                            int count = all.GetArrayLength();
                            // Spread stills over all seasons instead of stopping after the first few episodes.
                            int slots = Math.Min(48 - urls.Count, count);
                            for (int i = 0; i < slots; i++)
                            {
                                var ep = all[i * (count - 1) / Math.Max(1, slots - 1)];
                                if (!ep.TryGetProperty("image", out var art) || art.ValueKind != JsonValueKind.Object) continue;
                                var url = Field(art, "original");
                                if (url.StartsWith("https://static.tvmaze.com/uploads/images/", StringComparison.Ordinal)) urls.Add(new(url, "TVmaze still"));
                            }
                        }
                        catch (Exception ex) when (!token.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or JsonException) { }
                    }
                }
                foreach (var image in show.GetProperty("_embedded").GetProperty("images").EnumerateArray())
                {
                    if (Field(image, "type") != "poster" || !image.GetProperty("resolutions").TryGetProperty("original", out var art)) continue;
                    urls.Add(new(Field(art, "url"), "TVmaze poster"));
                }
            }
        }
        else
        {
            using var json = JsonDocument.Parse(await client.GetStringAsync("https://v3-cinemeta.strem.io/catalog/movie/top/search=" + query + ".json", token));
            foreach (var item in json.RootElement.GetProperty("metas").EnumerateArray())
            {
                if (!Match(item, clean, year, "releaseInfo")) continue;
                var id = Field(item, "id");
                if (!Regex.IsMatch(id, "^tt[0-9]+$")) continue;
                if (fanartKey != null)
                    urls.AddRange(await TryProvider(() => Fanart(id, false, token), token));
                urls.Add(new($"https://images.metahub.space/background/large/{id}/img", "MetaHub"));
                urls.AddRange(await TryProvider(() => TrailerArt(id, false, token), token));
                urls.Add(new($"https://images.metahub.space/poster/large/{id}/img", "MetaHub poster"));
                break;
            }
        }
        return urls.ToArray();
    }
    public async Task<string> Get(OnlinePicture picture, Action<string> validate, CancellationToken token)
    {
        var uri = new Uri(picture.Url);
        if (uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length != 0 ||
            (uri.Host is not ("static.tvmaze.com" or "images.metahub.space" or "i.ytimg.com") && !ArtworkLinks.ImageHost(uri)))
            throw new InvalidDataException();
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, Id(picture.Url) + ".image");
        if (File.Exists(path))
        {
            try { validate(path); return path; } catch (Exception) { File.Delete(path); }
        }
        var temp = path + "." + Guid.NewGuid();
        using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentType?.MediaType?.StartsWith("image/") != true) throw new InvalidDataException();
        try
        {
            await using (var output = File.Create(temp))
            {
                using var input = await response.Content.ReadAsStreamAsync(token);
                var buffer = new byte[65536];
                int length;
                while ((length = await input.ReadAsync(buffer, token)) > 0)
                {
                    if (output.Length + length > 24000000) throw new InvalidDataException();
                    await output.WriteAsync(buffer.AsMemory(0, length), token);
                }
            }
            validate(temp); token.ThrowIfCancellationRequested();
            File.Move(temp, path, true); return path;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
