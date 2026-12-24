using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
namespace Orpheus;

public record MatchResult(string Key, string Title, string Year, string Overview, string Original);
public record Picture(string Path, int Width, int Height);
public interface IMetadataProvider
{
    Task<MatchResult[]> Search(string query, bool tv, string year, string language, CancellationToken token);
    Task<Picture[]> Pictures(string key, CancellationToken token);
    Task<Dictionary<int, string>> Season(string key, int number, string language, CancellationToken token);
    Task<string> Fetch(string path, bool preview, CancellationToken token);
}
public sealed class Tmdb(HttpClient http, string folder, Func<string?> credential) : IMetadataProvider
{
    string? imageBase;
    async Task<JsonElement> Get(string path, CancellationToken token)
    {
        string? secret = credential();
        if (string.IsNullOrWhiteSpace(secret)) throw new InvalidOperationException("Add your TMDB read access token in Settings and enable manual lookup.");
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.themoviedb.org/3/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        using var response = await http.SendAsync(request, token);
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException(response.StatusCode switch
        {
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Access denied. Check your TMDB token.",
            HttpStatusCode.NotFound => "TMDB could not find this title.",
            HttpStatusCode.TooManyRequests => "Rate limit reached. Retry later. " + response.Headers.RetryAfter,
            _ => "TMDB is unavailable. Try again later."
        });
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token)); return doc.RootElement.Clone();
    }
    static string Value(JsonElement element, string name) => element.TryGetProperty(name, out var v) ? v.ToString() : "";
    public async Task<MatchResult[]> Search(string query, bool tv, string year, string language, CancellationToken token)
    {
        string type = tv ? "tv" : "movie";
        string path = $"search/{type}?query={Uri.EscapeDataString(query)}&language={Uri.EscapeDataString(language)}";
        if (int.TryParse(year, out int y)) path += "&" + (tv ? "first_air_date_year" : "primary_release_year") + "=" + y;
        var doc = await Get(path, token);
        return doc.GetProperty("results").EnumerateArray().Select(x => new MatchResult(type + "/" + Value(x, "id"), Value(x, tv ? "name" : "title"),
            Value(x, tv ? "first_air_date" : "release_date").Split('-')[0], Value(x, "overview"), Value(x, tv ? "original_name" : "original_title"))).ToArray();
    }
    public async Task<Dictionary<int, string>> Season(string key, int number, string language, CancellationToken token)
    {
        var doc = await Get(key + "/season/" + number + "?language=" + Uri.EscapeDataString(language), token);
        return doc.GetProperty("episodes").EnumerateArray().Where(x => Value(x, "name").Length > 0)
            .ToDictionary(x => x.GetProperty("episode_number").GetInt32(), x => Value(x, "name"));
    }
    public async Task<Picture[]> Pictures(string key, CancellationToken token)
    {
        var doc = await Get(key + "/images?include_image_language=null,en", token);
        return doc.GetProperty("backdrops").EnumerateArray().Select(x => new Picture(Value(x, "file_path"), x.GetProperty("width").GetInt32(), x.GetProperty("height").GetInt32())).ToArray();
    }
    public async Task Test(CancellationToken token)
    {
        var doc = await Get("configuration", token); var url = Value(doc.GetProperty("images"), "secure_base_url");
        if (!url.StartsWith("https://image.tmdb.org/", StringComparison.Ordinal)) throw new InvalidDataException();
        imageBase = url;
    }
    public async Task<string> Fetch(string path, bool preview, CancellationToken token)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(path, @"^/[a-zA-Z0-9_-]+\.(jpg|png)$")) throw new InvalidDataException();
        string size = preview ? "w300" : "w1280";
        string dir = Directory.CreateDirectory(Path.Combine(folder, "cache")).FullName;
        string dest = Path.Combine(dir, size + "-" + path[1..]);
        if (File.Exists(dest)) return dest;
        if (imageBase == null) await Test(token);
        using var response = await http.GetAsync(imageBase + size + path, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(token);
        string temp = dest + "." + Guid.NewGuid();
        try
        {
            await using (var file = File.Create(temp))
            {
                byte[] buffer = new byte[65536]; int n;
                while ((n = await stream.ReadAsync(buffer, token)) > 0)
                {
                    if (file.Length + n > 24000000) throw new InvalidDataException();
                    await file.WriteAsync(buffer.AsMemory(0, n), token);
                }
            }
            token.ThrowIfCancellationRequested(); File.Move(temp, dest, true); return dest;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
