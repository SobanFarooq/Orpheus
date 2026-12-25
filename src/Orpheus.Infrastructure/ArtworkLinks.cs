using System.Net;
using System.Text.RegularExpressions;

namespace Orpheus;

public static class ArtworkLinks
{
    static bool Secure(Uri link) => link.Scheme == Uri.UriSchemeHttps && link.IsDefaultPort && link.UserInfo.Length == 0;
    public static bool ImageHost(Uri link) => Secure(link) && link.Host is
        "i.pinimg.com" or "w.wallhaven.cc" or "wallpapers.com" or "image.tmdb.org" or "assets.fanart.tv";

    static bool PinterestPage(Uri link) => Secure(link) &&
        (link.Host == "pin.it" || ((link.Host == "pinterest.com" || link.Host.EndsWith(".pinterest.com", StringComparison.Ordinal))
            && link.AbsolutePath.StartsWith("/pin/", StringComparison.Ordinal)));

    static string? Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, @"\s" + name + """\s*=\s*["']([^"']+)["']""", RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200));
        return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
    }

    // Only follow public Pin pages. Never forward a redirect to an arbitrary host.
    public static async Task<Uri> Resolve(HttpClient client, string input, CancellationToken token)
    {
        if (input.Length > 2048 || !Uri.TryCreate(input, UriKind.Absolute, out var link)) throw new InvalidDataException();
        for (int i = 0; i < 5; i++)
        {
            if (ImageHost(link)) return link;
            if (!PinterestPage(link)) throw new InvalidDataException();
            using var response = await client.GetAsync(link, token);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } next)
            {
                link = new Uri(link, next);
                continue;
            }
            response.EnsureSuccessStatusCode();
            var html = await response.Content.ReadAsStringAsync(token);
            foreach (Match match in Regex.Matches(html, @"<meta\b[^>]{1,4096}>", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
            {
                if (Attribute(match.Value, "property") != "og:image") continue;
                if (Uri.TryCreate(Attribute(match.Value, "content"), UriKind.Absolute, out var image)
                    && ImageHost(image) && image.Host == "i.pinimg.com") return image;
            }
            break;
        }
        throw new InvalidDataException("Use the direct image link for this Pin.");
    }

    public static IEnumerable<Uri> Renditions(Uri link)
    {
        if (link.Host == "i.pinimg.com" && Regex.IsMatch(link.AbsolutePath, @"^/\d+x(?:\d+)?/[0-9a-f]{2}/", RegexOptions.IgnoreCase))
            yield return new Uri(link, "/originals/" + link.AbsolutePath[(link.AbsolutePath.IndexOf('/', 1) + 1)..]);
        yield return link;
    }
}
