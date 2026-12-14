using Microsoft.Data.Sqlite;
using SmartBubble.Application;
using SmartBubble.Domain;
using System.Security.Cryptography;
using System.Text.Json;
using System.IO.Compression;

namespace SmartBubble.Infrastructure;

public sealed partial class Store : IStore, IResearchStore, IAcademicStore
{
    readonly string root;
    readonly string connection;
    public Store(string root)
    {
        this.root = Directory.CreateDirectory(root).FullName;
        connection = new SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "studio.db"), Pooling = false, ForeignKeys = true }.ToString();
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "PRAGMA user_version";
        switch ((long)cmd.ExecuteScalar()!)
        {
            case 0:
                cmd.CommandText = """
                    CREATE TABLE records(kind TEXT NOT NULL, id TEXT NOT NULL, payload TEXT NOT NULL,
                        PRIMARY KEY(kind,id));
                    PRAGMA user_version=1;
                    """;
                cmd.ExecuteNonQuery();
                break;
            case 1: break;
            case 2: goto Upgrade;
            case 3: goto Assets;
            case 4: goto Jobs;
            case 5: tx.Commit(); return;
            default: throw new InvalidDataException("Unsupported database version");
        }
        cmd.CommandText = """
            CREATE TABLE chats(id TEXT PRIMARY KEY, project TEXT NOT NULL,subject TEXT NOT NULL,title TEXT NOT NULL);
            CREATE INDEX scope ON chats(project,subject);
            CREATE TABLE turns(seq INTEGER PRIMARY KEY,id TEXT UNIQUE,chat TEXT NOT NULL REFERENCES chats(id) ON DELETE CASCADE,payload TEXT NOT NULL);
            CREATE INDEX history ON turns(chat,seq);
            PRAGMA user_version=2;
            """;
        cmd.ExecuteNonQuery();
    Upgrade:
        cmd.CommandText = """
            CREATE TABLE sections(id TEXT PRIMARY KEY, book TEXT NOT NULL, payload TEXT NOT NULL);
            CREATE INDEX section_book ON sections(book);
            CREATE TABLE links(owner TEXT NOT NULL, hash TEXT NOT NULL, PRIMARY KEY(owner,hash));
            CREATE TABLE knowledge(id TEXT PRIMARY KEY,owner TEXT NOT NULL,payload TEXT NOT NULL);
            CREATE INDEX knowledge_owner ON knowledge(owner);
            PRAGMA user_version=3;
            """;
        cmd.ExecuteNonQuery();
    Assets:
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS pictures(hash TEXT PRIMARY KEY,png BLOB NOT NULL);
            CREATE TABLE IF NOT EXISTS cleanup(hash TEXT PRIMARY KEY);
            PRAGMA user_version=4;
            """;
        cmd.ExecuteNonQuery();
    Jobs:
        cmd.CommandText = """
        CREATE TABLE IF NOT EXISTS extraction(hash TEXT, key TEXT, state INTEGER, payload TEXT, PRIMARY KEY(hash,key));
        PRAGMA user_version=5;
        """;
        cmd.ExecuteNonQuery(); tx.Commit();
    }
    SqliteConnection Open()
    {
        var db = new SqliteConnection(connection);
        db.Open();
        return db;
    }
    List<T> All<T>()
    {
        using var db = Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT payload FROM records WHERE kind=$kind ORDER BY rowid DESC";
        cmd.Parameters.AddWithValue("$kind", typeof(T).Name);
        using var rows = cmd.ExecuteReader();
        List<T> result = [];
        while (rows.Read()) result.Add(JsonSerializer.Deserialize<T>(rows.GetString(0))!);
        return result;
    }
    bool Write<T>(string key, T item, bool insertOnly = false, bool delete = false)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = delete ? "DELETE FROM records WHERE kind=$kind AND id=$id" :
            "INSERT INTO records VALUES($kind,$id,$data) ON CONFLICT(kind,id) DO " +
            (insertOnly ? "NOTHING" : "UPDATE SET payload=excluded.payload");
        cmd.Parameters.AddWithValue("$kind", typeof(T).Name);
        cmd.Parameters.AddWithValue("$id", key);
        if (!delete) cmd.Parameters.AddWithValue("$data", JsonSerializer.Serialize(item));
        var changed = cmd.ExecuteNonQuery();
        tx.Commit();
        return changed == 1;
    }
    public Preferences Preferences
    {
        get => All<Preferences>().SingleOrDefault() ?? new();
        set => Write("ui", value);
    }
    public List<Thesis> Projects() => All<Thesis>();
    public List<Source> Sources() => All<Source>();
    static void Validate(string title)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Length > 300) throw new ArgumentException(nameof(title));
    }
    public void Save(Thesis project)
    {
        Validate(project.Title);
        if (project.Id == Guid.Empty) throw new ArgumentException();
        Write(project.Id.ToString(), project);
    }
    public void Delete(Guid id)
    {
        if (id == Guid.Empty) throw new ArgumentException();
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = Command(db, "DELETE FROM links WHERE owner IN (SELECT id FROM chats WHERE project=$p0); DELETE FROM chats WHERE project=$p0; DELETE FROM sections WHERE book=$p0; UPDATE records SET payload=json_set(payload,'$.ThesisId',NULL) WHERE kind='Workspace' AND json_extract(payload,'$.ThesisId')=$p0; DELETE FROM records WHERE kind='Active' AND json_extract(payload,'$.Id')=$p0; DELETE FROM links WHERE owner=$p0; DELETE FROM records WHERE id=$p0 AND kind IN ('Thesis','Memory','Outline','AcademicProfile')", id);
        cmd.Transaction = tx;
        cmd.ExecuteNonQuery();
        tx.Commit();
    }
    public void Update(Source source)
    {
        Validate(source.Title);
        var old = Sources().Single(x => x.Hash == source.Hash);
        if (old.Extension != source.Extension || old.Bytes != source.Bytes) throw new InvalidDataException();
        Write(source.Hash, source);
    }

    static bool Supported(string ext) => ext is ".pdf" or ".docx" or ".jpg" or ".jpeg" or ".png"
        or ".bmp" or ".tif" or ".tiff" or ".gif" or ".webp";
    static void CheckFormat(string path, string ext)
    {
        using var stream = File.OpenRead(path);
        Span<byte> head = stackalloc byte[12];
        stream.ReadExactly(head);
        bool valid = ext switch
        {
            ".pdf" => head.StartsWith("%PDF-"u8),
            ".jpg" or ".jpeg" => head is [255, 216, 255, ..],
            ".png" => head is [137, 80, 78, 71, 13, 10, 26, 10, ..],
            ".bmp" => head.StartsWith("BM"u8),
            ".gif" => head.StartsWith("GIF8"u8),
            ".tif" or ".tiff" => head is [73, 73, 42, 0, ..] or [77, 77, 0, 42, ..],
            ".webp" => head.StartsWith("RIFF"u8) && head[8..].SequenceEqual("WEBP"u8),
            ".docx" => ValidPackage(stream),
            _ => false
        };
        if (!valid) throw new InvalidDataException();
    }
    static bool ValidPackage(Stream stream)
    {
        stream.Position = 0;
        using var zip = new ZipArchive(stream);
        return zip.GetEntry("word/document.xml") != null && zip.GetEntry("[Content_Types].xml") != null
            && !zip.Entries.Any(x => x.Name.Equals("vbaProject.bin", StringComparison.OrdinalIgnoreCase));
    }
    static async Task<string> Hash(string file, CancellationToken token)
    {
        await using var stream = File.OpenRead(file);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
    }
    public async Task<(Source Record, bool Added)> ImportAsync(string path, CancellationToken token)
    {
        var file = new FileInfo(path);
        string ext = file.Extension.ToLowerInvariant();
        if (!Supported(ext) || new Uri(file.FullName).IsUnc || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException();
        var temp = Path.Combine(root, Guid.NewGuid() + ".part");
        try
        {
            await using (var input = file.OpenRead())
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await input.CopyToAsync(output, token);
            CheckFormat(temp, ext);
            string hash = await Hash(temp, token);
            var source = new Source(hash, Path.GetFileNameWithoutExtension(path), ext, new FileInfo(temp).Length);
            Validate(source.Title);
            string archive = Path.Combine(root, hash + ".source");
            token.ThrowIfCancellationRequested();
            using var db = Open();
            using var tx = db.BeginTransaction();
            if (!File.Exists(archive)) File.Move(temp, archive);
            else if (await Hash(archive, token) != hash) throw new InvalidDataException();
            using var insert = Command(db, "INSERT OR IGNORE INTO records VALUES('Source',$p0,$p1)", hash, JsonSerializer.Serialize(source));
            insert.Transaction = tx;
            bool added = insert.ExecuteNonQuery() == 1;
            using var clear = Command(db, "DELETE FROM cleanup WHERE hash=$p0", hash);
            clear.Transaction = tx; clear.ExecuteNonQuery(); tx.Commit();
            if (added) return (source, true);
            return (Sources().Single(x => x.Hash == hash), false);
        }
        finally { File.Delete(temp); }
    }
    public async Task<string> VerifiedCopyAsync(Source source, CancellationToken token)
    {
        if (!Supported(source.Extension) || source.Hash.Length != 64 || !source.Hash.All(Uri.IsHexDigit))
            throw new InvalidDataException();
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(root, "copies")).FullName,
            Guid.NewGuid() + source.Extension);
        File.Copy(Path.Combine(root, source.Hash + ".source"), path);
        try
        {
            if (await Hash(path, token) != source.Hash) throw new InvalidDataException();
            CheckFormat(path, source.Extension);
            return path;
        }
        catch { File.Delete(path); throw; }
    }
}

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class Vault(string root) : ICredentialVault
{
    string Key(Guid provider) => Path.Combine(root, provider + ".key");
    public void Remove(Guid provider) => File.Delete(Key(provider));
    public void Save(Guid provider, byte[] secret) => File.WriteAllBytes(Key(provider),
        ProtectedData.Protect(secret, provider.ToByteArray(), DataProtectionScope.CurrentUser));
    public byte[] Read(Guid provider) => ProtectedData.Unprotect(File.ReadAllBytes(Key(provider)),
        provider.ToByteArray(), DataProtectionScope.CurrentUser);
}
