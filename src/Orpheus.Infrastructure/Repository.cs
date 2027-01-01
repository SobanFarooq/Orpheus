using Microsoft.Data.Sqlite;
using System.Text.Json;
namespace Orpheus;

public sealed class Repository
{
    public string Folder { get; }
    readonly string connection;
    SqliteConnection Open() { var db = new SqliteConnection(connection); db.Open(); return db; }
    public Repository(string folder)
    {
        Folder = Directory.CreateDirectory(folder).FullName;
        connection = new SqliteConnectionStringBuilder { DataSource = Path.Combine(folder, "library.db"), ForeignKeys = true }.ToString();
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA user_version";
        var version = (long)cmd.ExecuteScalar()!;
        if (version > 1) throw new InvalidDataException("Newer library format");
        if (version == 1) return;
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            BEGIN IMMEDIATE;
            CREATE TABLE IF NOT EXISTS sources(root TEXT PRIMARY KEY COLLATE NOCASE, data TEXT);
            CREATE TABLE IF NOT EXISTS files(id TEXT PRIMARY KEY, data TEXT);
            CREATE TABLE IF NOT EXISTS links(root TEXT COLLATE NOCASE REFERENCES sources ON DELETE CASCADE,
              id TEXT REFERENCES files, generation TEXT, PRIMARY KEY(root,id));
            CREATE TABLE IF NOT EXISTS records(kind TEXT,id TEXT,data TEXT,PRIMARY KEY(kind,id));
            PRAGMA user_version=1;
            COMMIT;
            """;
        cmd.ExecuteNonQuery();
    }
    static void Write(SqliteConnection db, string sql, params string[] args)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = sql;
        for (int i = 0; i < args.Length; i++) cmd.Parameters.AddWithValue("$p" + i, args[i]);
        cmd.ExecuteNonQuery();
    }
    IEnumerable<(string Id, T Value)> Read<T>(string sql, string arg = "")
    {
        using var db = Open();
        using var cmd = db.CreateCommand(); cmd.CommandText = sql;
        if (sql.Contains("$p0")) cmd.Parameters.AddWithValue("$p0", arg);
        using var r = cmd.ExecuteReader();
        while (r.Read()) yield return (r.GetString(0), JsonSerializer.Deserialize<T>(r.GetString(1))!);
    }
    public Dictionary<string, T> All<T>(string kind) => Read<T>("SELECT id,data FROM records WHERE kind=$p0", kind).ToDictionary();
    public void Set<T>(string kind, string id, T value)
    {
        using var db = Open();
        Write(db, "INSERT OR REPLACE INTO records VALUES($p0,$p1,$p2)", kind, id, JsonSerializer.Serialize(value));
    }
    public void Delete(string kind, string id) { using var db = Open(); Write(db, "DELETE FROM records WHERE kind=$p0 AND id=$p1", kind, id); }
    public Source[] Sources() => Read<Source>("SELECT root,data FROM sources").Select(x => x.Value).ToArray();
    public Dictionary<string, Track> Known(string root) => Read<Track>("SELECT id,data FROM links JOIN files USING(id) WHERE root=$p0", root).ToDictionary();
    public void Remove(string root) { using var db = Open(); Write(db, "DELETE FROM sources WHERE root=$p0", root); }
    public void UnlinkFiles(IEnumerable<string> keys)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM links WHERE id=$id; DELETE FROM files WHERE id=$id;";
        var id = cmd.Parameters.Add("$id", SqliteType.Text);
        foreach (var key in keys) { id.Value = key; cmd.ExecuteNonQuery(); }
        tx.Commit();
    }
    public void Batch(Source s, List<Track> batch, string generation, bool finish)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        void Exec(string sql, params string[] values)
        {
            using var cmd = db.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql;
            for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$p" + i, values[i]);
            cmd.ExecuteNonQuery();
        }
        Exec("INSERT INTO sources VALUES($p0,$p1) ON CONFLICT(root) DO UPDATE SET data=excluded.data", s.Root, JsonSerializer.Serialize(s));
        foreach (var t in batch)
        {
            Exec("INSERT OR IGNORE INTO files VALUES($p0,$p1)", t.Key, JsonSerializer.Serialize(t));
            Exec("INSERT OR REPLACE INTO links VALUES($p0,$p1,$p2)", s.Root, t.Key, generation);
        }
        if (finish) Exec("DELETE FROM links WHERE root=$p0 AND generation<>$p1", s.Root, generation);
        tx.Commit();
    }
    public List<Shelf> Library()
    {
        var meta = All<Identity>("identity");
        List<Shelf> result = [];
        HashSet<string> seen = [];
        void Add(string key, string name, Kind type, Track[] items)
        {
            if (items.Length > 0) result.Add(new(key, name, type, items, meta.GetValueOrDefault(key) ?? new()));
        }
        foreach (var s in Sources())
        {
            var items = Known(s.Root).Values.Select(t =>
            {
                if (t.Audio) return t;
                var parsed = Names.Parse(t.Path, s.Type, t.Size, t.Modified);
                return parsed with { Duration = t.Duration, Cover = t.Cover };
            }).OrderBy(t => s.Type is Kind.Playlist or Kind.Lectures or Kind.Personal ? Names.Natural(t.Path) : t.Sort, StringComparer.Ordinal).ToArray();
            if (s.Type is Kind.Playlist or Kind.Personal or Kind.Lectures)
            {
                Add("source:" + s.Root, s.Name, s.Type, items); continue;
            }
            foreach (var group in items.Where(t => seen.Add(t.Key)).GroupBy(t =>
                t.Audio ? "album:" + t.Artist + "|" + t.Title :
                t.Season >= 0 || s.Type is Kind.Series or Kind.Anime ? "series:" + s.Root + "|" + (t.Season < 0 ? s.Name : t.Title) : "movie:" + t.Key))
            {
                var t = group.First();
                bool show = group.Key.StartsWith("series:");
                Add(group.Key, show && t.Season < 0 ? s.Name : t.Title, t.Audio ? Kind.Music : show ? Kind.Series : Kind.Movies, group.ToArray());
            }
        }
        foreach (var (key, p) in All<Manual>("manual")) Add(key, p.Name, Kind.Playlist, p.Items);
        return result;
    }
}
public record Manual(string Name, Track[] Items);
