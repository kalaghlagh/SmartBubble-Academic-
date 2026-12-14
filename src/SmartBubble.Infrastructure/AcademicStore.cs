using SmartBubble.Application;
using SmartBubble.Domain;
using System.Text.Json;
namespace SmartBubble.Infrastructure;

public sealed partial class Store
{
    T? Get<T>(string id)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT payload FROM records WHERE kind=$p0 AND id=$p1", typeof(T).Name, id);
        return cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<T>(json) : default;
    }
    public List<Workspace> Spaces() => All<Workspace>().OrderByDescending(w => w.Modified).ToList();
    public void SaveSpace(Workspace w)
    {
        Validate(w.Name);
        if (Sensitive.Detected(JsonSerializer.Serialize(w))) throw new ArgumentException();
        if (w.Id == Guid.Empty || Projects().Any(p => p.Id == w.Id)) throw new ArgumentException();
        Write(w.Id.ToString(), w with { Modified = DateTimeOffset.UtcNow });
    }
    public void DeleteSpace(Guid id)
    {
        if (Get<Workspace>(id.ToString()) == null) throw new ArgumentException();
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = Command(db, """
            DELETE FROM links WHERE owner IN (SELECT id FROM chats WHERE project=$p0);
            DELETE FROM chats WHERE project=$p0;
            DELETE FROM links WHERE owner=$p0;
            DELETE FROM knowledge WHERE owner=$p0;
            DELETE FROM records WHERE kind IN ('Workspace','Memory','AcademicProfile') AND id=$p0;
            """, id);
        cmd.Transaction = tx; cmd.ExecuteNonQuery(); tx.Commit();
    }
    public AcademicProfile Profile(Guid owner) => Get<AcademicProfile>(owner.ToString()) ?? new(owner, new());
    public void SaveProfile(AcademicProfile p)
    {
        if (Sensitive.Detected(JsonSerializer.Serialize(p))) throw new ArgumentException();
        Write(p.Owner.ToString(), p);
    }
    public List<Knowledge> Materials(Guid owner)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT payload FROM knowledge WHERE owner=$p0 ORDER BY rowid DESC", owner);
        using var r = cmd.ExecuteReader();
        List<Knowledge> items = [];
        while (r.Read()) items.Add(JsonSerializer.Deserialize<Knowledge>(r.GetString(0))!);
        return items;
    }
    public void SaveMaterial(Knowledge k)
    {
        Validate(k.Title);
        if (string.IsNullOrWhiteSpace(k.Text) || Get<Workspace>(k.Owner.ToString()) == null) throw new ArgumentException();
        Execute("INSERT INTO knowledge VALUES($p0,$p1,$p2) ON CONFLICT(id) DO UPDATE SET payload=excluded.payload WHERE owner=excluded.owner", k.Id, k.Owner, JsonSerializer.Serialize(k));
    }
    public void RemoveMaterial(Guid id) => Execute("DELETE FROM knowledge WHERE id=$p0", id);
    public void Link(Guid owner, string hash, bool add)
    {
        if (owner == Guid.Empty) throw new ArgumentException();
        if (!add) { Execute("DELETE FROM links WHERE owner=$p0 AND hash=$p1", owner, hash); return; }
        using var db = Open();
        using var cmd = Command(db, "INSERT INTO links SELECT $p0,$p1 WHERE EXISTS(SELECT 1 FROM records WHERE kind='Source' AND id=$p1) ON CONFLICT(owner,hash) DO UPDATE SET hash=excluded.hash", owner, hash);
        if (cmd.ExecuteNonQuery() != 1) throw new ArgumentException();
    }
    public Dictionary<Guid, int> SourceCounts()
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT owner,count(*) FROM links GROUP BY owner");
        using var reader = cmd.ExecuteReader();
        Dictionary<Guid, int> counts = [];
        while (reader.Read()) counts.Add(Guid.Parse(reader.GetString(0)), reader.GetInt32(1));
        return counts;
    }
    public string[] Links(Guid owner)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT hash FROM links WHERE owner=$p0 ORDER BY rowid", owner);
        using var r = cmd.ExecuteReader();
        List<string> result = [];
        while (r.Read()) result.Add(r.GetString(0));
        return result.ToArray();
    }
    public List<Chat> Conversations()
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT id,project,subject,title FROM chats ORDER BY (SELECT max(seq) FROM turns WHERE chat=chats.id) DESC");
        using var r = cmd.ExecuteReader();
        List<Chat> result = [];
        while (r.Read()) result.Add(new(Guid.Parse(r.GetString(0)), Guid.Parse(r.GetString(1)), r.GetString(2), r.GetString(3)));
        return result;
    }
    record Active(Guid? Id);
    public Guid? ActiveBook { get => Get<Active>("current")?.Id; set => Write("current", new Active(value)); }
    public Outline? Book(Guid id) => Get<Outline>(id.ToString());
    public Document? Content(Guid id)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT payload FROM sections WHERE id=$p0", id);
        return cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<Document>(json) : null;
    }
    public void SaveBook(Outline book, Document? section = null, Thesis? project = null)
    {
        book.Ordered();
        if (project != null) { Validate(project.Title); if (project.Id != book.Id || project.Id == Guid.Empty) throw new ArgumentException(); }
        using var db = Open();
        using var tx = db.BeginTransaction();
        int Put(string sql, params object[] values)
        {
            using var cmd = Command(db, sql, values); cmd.Transaction = tx; return cmd.ExecuteNonQuery();
        }
        void Record<T>(T item) => Put("INSERT INTO records VALUES($p0,$p1,$p2) ON CONFLICT(kind,id) DO UPDATE SET payload=excluded.payload",
            typeof(T).Name, book.Id, JsonSerializer.Serialize(item));
        if (project != null) Record(project);
        if (section != null)
        {
            if (!book.Items.Any(x => x.Id == section.Id)) throw new InvalidDataException();
            if (Put("INSERT INTO sections VALUES($p0,$p1,$p2) ON CONFLICT(id) DO UPDATE SET payload=excluded.payload WHERE book=excluded.book",
                section.Id, book.Id, JsonSerializer.Serialize(section)) != 1) throw new InvalidDataException();
        }
        using var old = Command(db, "SELECT payload FROM records WHERE kind='Outline' AND id=$p0", book.Id);
        old.Transaction = tx;
        if (old.ExecuteScalar() is string prior)
        {
            var keep = book.Items.Select(x => x.Id).ToHashSet();
            foreach (var item in JsonSerializer.Deserialize<Outline>(prior)!.Items.Where(x => !keep.Contains(x.Id)))
                Put("DELETE FROM sections WHERE id=$p0 AND book=$p1", item.Id, book.Id);
        }
        Record(book); tx.Commit();
    }
}
