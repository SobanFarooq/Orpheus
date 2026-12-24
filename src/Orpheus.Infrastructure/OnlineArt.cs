using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;

namespace Orpheus;

public sealed record OnlinePicture(string Url, string Credit);
public sealed class OnlineArt(HttpClient client, string folder)
{
    static string Id(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    static string Field(JsonElement item, string key) => item.TryGetProperty(key, out var v) ? v.ToString() : "";
    static string Normalize(string s) => Regex.Replace(s.ToLowerInvariant(), @"[^\p{L}\p{N}]", "");
    static bool Match(JsonElement item, string title, string year, string date) =>
        Normalize(Field(item, "name")) == Normalize(title) &&
        (year == "" || Field(item, date).StartsWith(year, StringComparison.Ordinal));
    public async Task<OnlinePicture[]> Find(string title, string year, bool series, CancellationToken token)
    {
        var clean = Names.Clean(title);
        if (clean.Length == 0 || clean.Length > 180 || clean.Contains('\\') || clean.Contains('/')) return [];
        string query = Uri.EscapeDataString(clean);
        string key = Id($"v1|{series}|{clean}|{year}");
        Directory.CreateDirectory(folder);
        var manifest = Path.Combine(folder, key + ".json");
        if (File.Exists(manifest) && DateTime.UtcNow - File.GetLastWriteTimeUtc(manifest) < TimeSpan.FromDays(7))
        {
            try { return JsonSerializer.Deserialize<OnlinePicture[]>(await File.ReadAllTextAsync(manifest, token)) ?? []; }
            catch (JsonException) { }
        }
        var urls = new List<OnlinePicture>();
        if (series)
        {
            using var json = JsonDocument.Parse(await client.GetStringAsync(
                "https://api.tvmaze.com/singlesearch/shows?q=" + query + "&embed=images", token));
            var show = json.RootElement;
            if (Match(show, clean, year, "premiered"))
            {
                foreach (var image in show.GetProperty("_embedded").GetProperty("images").EnumerateArray())
                {
                    if (!image.GetProperty("resolutions").TryGetProperty("original", out var art)) continue;
                    var url = Field(art, "url");
                    if (!url.StartsWith("https://static.tvmaze.com/uploads/images/", StringComparison.Ordinal)) continue;
                    if (Field(image, "type") == "background") urls.Add(new(url, "TVmaze"));
                }
                if (urls.Count < 8)
                {
                    string id = Field(show, "id");
                    if (int.TryParse(id, out _))
                    {
                        try
                        {
                            using var episodes = JsonDocument.Parse(await client.GetStringAsync("https://api.tvmaze.com/shows/" + id + "/episodes", token));
                            foreach (var ep in episodes.RootElement.EnumerateArray())
                            {
                                if (!ep.TryGetProperty("image", out var art) || art.ValueKind != JsonValueKind.Object) continue;
                                var url = Field(art, "original");
                                if (url.StartsWith("https://static.tvmaze.com/uploads/images/", StringComparison.Ordinal)) urls.Add(new(url, "TVmaze still"));
                                if (urls.Count >= 10) break;
                            }
                        }
                        catch (HttpRequestException) { }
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
                urls.Add(new($"https://images.metahub.space/background/large/{id}/img", "Cinemeta • MetaHub"));
                urls.Add(new($"https://images.metahub.space/poster/large/{id}/img", "MetaHub poster"));
                break;
            }
        }
        var result = urls.DistinctBy(x => x.Url).Take(14).ToArray();
        if (result.Length > 0) await File.WriteAllTextAsync(manifest, JsonSerializer.Serialize(result), token);
        return result;
    }
    public async Task<string> Get(OnlinePicture picture, Action<string> validate, CancellationToken token)
    {
        var uri = new Uri(picture.Url);
        if (uri.Scheme != "https" || uri.Host is not ("static.tvmaze.com" or "images.metahub.space") || !uri.IsDefaultPort) throw new InvalidDataException();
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
