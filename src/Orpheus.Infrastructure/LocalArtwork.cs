namespace Orpheus;

public static class LocalArtwork
{
    static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase) { ".jpeg", ".jpg", ".png" };

    public static string[] Find(string? video, string? sharedFolder, CancellationToken token)
    {
        var prefix = Path.GetFileNameWithoutExtension(video) + "-";
        var results = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void Scan(string folder, bool sidecars)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var files = Directory.EnumerateFiles(folder).Where(path =>
                {
                    token.ThrowIfCancellationRequested();
                    if (!Extensions.Contains(Path.GetExtension(path))) return false;
                    if (!sidecars) return true;
                    var name = Path.GetFileNameWithoutExtension(path);
                    if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) name = name[prefix.Length..];
                    return name.AsSpan().TrimEnd("0123456789").ToString().ToLowerInvariant() is "fanart" or "backdrop" or "background";
                });
                foreach (var path in files.Take(128).Order(StringComparer.OrdinalIgnoreCase))
                    if (seen.Add(path)) results.Add(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }

        if (Path.GetDirectoryName(video) is { Length: > 0 } folder)
        {
            Scan(folder, true);
            foreach (var sub in new[] { "extrafanart", "backdrops", "artwork" })
                Scan(Path.Combine(folder, sub), false);
        }
        if (!string.IsNullOrWhiteSpace(sharedFolder)) Scan(sharedFolder, false);
        return results.ToArray();
    }
}
