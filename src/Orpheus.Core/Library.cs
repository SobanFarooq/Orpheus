using System.Text.RegularExpressions;
namespace Orpheus;

public enum Kind { Mixed, Movies, Series, Music, Anime, Personal, Lectures, Playlist }
public record Source(string Root, string Name, Kind Type, bool Recursive = true, bool Watch = false);
public record Track(string Path, long Size, long Modified, string Title, string Label, bool Audio = false,
    int Season = -1, int Episode = -1, int Last = -1, string Year = "", string Artist = "", int Order = 0, string? Cover = null, long Duration = 0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Key => $"{Path.ToUpperInvariant()}|{Size}|{Modified}";
    [System.Text.Json.Serialization.JsonIgnore]
    public string Caption => Season < 0 ? Label : $"S{Season:00}  E{Episode:00}" + (Last > Episode ? $"–{Last:00}" : "") + "    " + Label;
    [System.Text.Json.Serialization.JsonIgnore]
    public string Sort => $"{Season + 1:00000}.{Episode + 1:00000}.{Order:00000000}." + Names.Natural(Path);
}
public record Identity(string Name = "", string Year = "", string Plot = "", string? Provider = null, string? Art = null,
    double X = .5, double Y = .5, bool Right = false, bool Favourite = false, string Alias = "");
public record Progress(long Position = 0, long Duration = 0, bool Watched = false, long Updated = 0)
{
    public long Resume => !Watched && Position >= Math.Min(15000, Duration > 0 ? Duration * .1 : 15000)
        && (Duration <= 0 || Position < Duration * .95) ? Position : 0;

    // A short start or a stop during credits is still a valid episode bookmark.
    public long ResumeFor(Track t) => t.Season < 0 ? Resume :
        !Watched && Position > 0 && (Duration <= 0 || Position < Duration) ? Position : 0;
}
public record Shelf(string Id, string Name, Kind Type, Track[] Items, Identity Info)
{
    public string Title => Info.Alias != "" ? Info.Alias : Info.Name != "" ? Info.Name : Name;
    public Track Continue(Dictionary<string, Progress> history)
    {
        if (Type == Kind.Series)
        {
            // Reopening an earlier episode must not rewind the whole show.
            var furthest = Items.Where(t => t.Season > 0 &&
                history.GetValueOrDefault(t.Key) is { Watched: true } or { Position: > 0 })
                .MaxBy(t => (t.Season, Math.Max(t.Last, t.Episode), history[t.Key].Updated));
            if (furthest != null)
            {
                if (history[furthest.Key].ResumeFor(furthest) > 0) return furthest;
                return Items.Where(t => t.Season > furthest.Season ||
                    t.Season == furthest.Season && t.Episode > Math.Max(furthest.Last, furthest.Episode))
                    .MinBy(t => (t.Season, t.Episode)) ?? furthest;
            }
        }
        return Items.Where(t => history.GetValueOrDefault(t.Key)?.ResumeFor(t) > 0).MaxBy(t => history[t.Key].Updated)
            ?? Items.FirstOrDefault(t => t.Season != 0 && history.GetValueOrDefault(t.Key)?.Watched != true) ?? Items[0];
    }
}
public static class Names
{
    static readonly Regex EpisodePattern = new(@"(?i)(?<![a-z0-9])(?:s(?<s>\d{1,3})[ ._-]*e|(?<s>\d{1,3})x)(?<e>\d{1,4})(?:e(?<l>\d{1,4}))?");
    static readonly Regex SeasonPattern = new(@"(?i)^(?:season|s)[ ._-]*(\d{1,3})$");
    static readonly Regex Technical = new(@"(?i)[ ._\[\(-]+(?:480p|720p|1080[pi]|2160p|4k|bluray|web-dl|x26[45]|hevc)\b.*");
    static readonly Regex YearPattern = new(@"[ ._\[(]+((?:19|20)\d{2})\b.*");
    public static string Clean(string name) => Regex.Replace(Technical.Replace(name, ""), @"[._ ]+", " ").Trim(' ', '-');
    public static string Natural(string s) => Regex.Replace(s.ToUpperInvariant(), @"\d+", m => m.Value.PadLeft(16, '0'));
    public static bool Audio(string p) => Regex.IsMatch(p, @"(?i)\.(mp3|flac|opus|m4a|wav|aac|ogg|wma|aiff|alac)$");
    public static bool Video(string p) => Regex.IsMatch(p, @"(?i)\.(mp4|mkv|webm|mov|avi|ts|m4v|mpeg|mpg|wmv|m2ts|flv|ogv|vob)$");
    public static Track Parse(string path, Kind kind, long size = 0, long modified = 0)
    {
        var folder = new DirectoryInfo(Path.GetDirectoryName(path)!);
        string stem = Path.GetFileNameWithoutExtension(path);
        var track = new Track(path, size, modified, Clean(stem), stem);
        if (Audio(path)) return track with { Audio = true, Title = folder.Name, Artist = "Unknown artist" };
        if (kind is Kind.Lectures or Kind.Playlist or Kind.Personal) return track;
        var season = SeasonPattern.Match(folder.Name);
        var match = EpisodePattern.Match(stem);
        if (!match.Success && season.Success) match = Regex.Match(stem, @"^(?<e>\d{1,3})(?!\d)");
        if (match.Success && kind != Kind.Movies)
        {
            string name = Clean(stem[..match.Index]);
            if (name == "") name = season.Success ? folder.Parent?.Name ?? folder.Name : folder.Name;
            int s = int.Parse(match.Groups["s"].Success ? match.Groups["s"].Value : season.Groups[1].Value);
            int e = int.Parse(match.Groups["e"].Value);
            string label = Clean(stem[(match.Index + match.Length)..]);
            return track with
            {
                Title = name,
                Season = s,
                Episode = e,
                Last = match.Groups["l"].Success ? int.Parse(match.Groups["l"].Value) : e,
                Label = label.Length == 0 ? $"Episode {e}" : label
            };
        }
        var year = YearPattern.Match(stem); if (year.Success && int.Parse(year.Groups[1].Value) > DateTime.UtcNow.Year + 2) return track;
        return year.Success ? track with { Title = Clean(stem[..year.Index]), Year = year.Groups[1].Value } : track;
    }
}
public static class QueuePolicy
{
    public static bool Gap(Track a, Track b) => a.Season >= 0 && (b.Season == a.Season ? b.Episode != a.Last + 1 :
        b.Season != a.Season + 1 || b.Episode != 1);
    public static bool Advance(long current, long signal, bool ended) => current == signal && ended;
}
