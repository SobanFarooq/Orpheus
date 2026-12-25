using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Orpheus;

public static class Descriptions
{
    public static string Plain(string value)
    {
        var text = System.Net.WebUtility.HtmlDecode(Regex.Replace(value, "<[^>]*>", " "));
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    public static string Local(Track track, Kind kind)
    {
        var dir = Path.GetDirectoryName(track.Path)!;
        var paths = new List<string> { Path.ChangeExtension(track.Path, ".nfo") };
        if (kind == Kind.Series)
        {
            paths.Add(Path.Combine(dir, "tvshow.nfo"));
            if (Regex.IsMatch(Path.GetFileName(dir), @"(?i)^season[ ._-]*\d+$") && Directory.GetParent(dir) is { } parent)
                paths.Add(Path.Combine(parent.FullName, "tvshow.nfo"));
        }
        else if (kind == Kind.Movies) paths.Add(Path.Combine(dir, "movie.nfo"));
        else if (kind == Kind.Music) paths.Add(Path.Combine(dir, "album.nfo"));
        foreach (string path in paths)
        {
            if (!File.Exists(path)) continue;
            try
            {
                using var stream = File.OpenRead(path);
                using var reader = XmlReader.Create(stream, new XmlReaderSettings { MaxCharactersInDocument = 1_000_000, DtdProcessing = DtdProcessing.Prohibit });
                var root = XElement.Load(reader);
                foreach (string field in new[] { "plot", "outline", "review" })
                    if (root.Element(field) is { } node && Plain(node.Value) is { Length: > 0 } plot) return plot;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or XmlException) { }
        }
        try
        {
            using var media = TagLib.File.Create(track.Path, TagLib.ReadStyle.None);
            return Plain(media.Tag.Description ?? "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { return ""; }
    }

    public static string Fallback(Shelf shelf, Track track)
    {
        var names = shelf.Items.Select(t => t.Label).Where(s => !string.IsNullOrWhiteSpace(s)).Take(3);
        return shelf.Type switch
        {
            Kind.Series => string.Join("  ·  ", shelf.Items.Where(t => t.Season == track.Season && t != track)
                .Take(3).Select(t => t.Label)) is { Length: > 0 } others ? $"Also in this season — {others}" : "",
            Kind.Music => (track.Artist.Length > 0 ? track.Artist + " · " : "") + string.Join("  /  ", names),
            Kind.Movies => "",
            _ => string.Join("  /  ", names)
        };
    }
}
