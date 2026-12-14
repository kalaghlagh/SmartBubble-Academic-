using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using SmartBubble.Domain;
namespace SmartBubble.Infrastructure;

public sealed partial class Store
{
    public string StorePicture(byte[] png)
    {
        if (png.Length is < 12 or > 16777216 || !png.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) throw new InvalidDataException();
        string hash = Convert.ToHexString(SHA256.HashData(png));
        Execute("INSERT OR IGNORE INTO pictures VALUES($p0,$p1)", hash, png);
        return hash;
    }
    public byte[] Picture(string hash)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT png FROM pictures WHERE hash=$p0", hash);
        if (cmd.ExecuteScalar() is not byte[] bytes || Convert.ToHexString(SHA256.HashData(bytes)) != hash) throw new InvalidDataException();
        return bytes;
    }
    static void ValidateHash(string hash)
    {
        if (hash.Length != 64 || hash.Any(c => !char.IsAsciiHexDigitUpper(c))) throw new InvalidDataException();
    }
    public Dependencies DependenciesOf(Source source)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        return InspectSource(source, tx);
    }
    static Dependencies InspectSource(Source source, SqliteTransaction tx)
    {
        ValidateHash(source.Hash);
        var db = tx.Connection!;
        using var cmd = Command(db, "SELECT payload FROM records WHERE kind='Source' AND id=$p0", source.Hash);
        cmd.Transaction = tx;
        if (cmd.ExecuteScalar() is not string json || JsonSerializer.Deserialize<Source>(json) != source) throw new InvalidOperationException();
        cmd.CommandText = "SELECT owner FROM links WHERE hash=$p0 ORDER BY owner";
        List<Guid> owners = [];
        using (var reader = cmd.ExecuteReader()) while (reader.Read()) owners.Add(Guid.Parse(reader.GetString(0)));
        cmd.CommandText = """
            SELECT (SELECT count(*) FROM knowledge k,json_each(k.payload,'$.Sources') j WHERE j.value=$p0)
                 + (SELECT count(*) FROM turns t,json_each(t.payload,'$.SourceHashes') j WHERE j.value=$p0)
            """;
        int history = Convert.ToInt32(cmd.ExecuteScalar());
        cmd.CommandText = "SELECT count(*) FROM sections WHERE book=$p0";
        cmd.Parameters[0].Value = new Guid(Convert.FromHexString(source.Hash[..32])).ToString();
        return new(owners.ToArray(), history, Convert.ToInt32(cmd.ExecuteScalar()) > 0);
    }
    public bool RemoveSource(Source source, Dependencies confirmed)
    {
        using (var db = Open())
        {
            using var tx = db.BeginTransaction();
            var actual = InspectSource(source, tx);
            if (!actual.Owners.SequenceEqual(confirmed.Owners) || actual.HasDraft != confirmed.HasDraft || actual.HistoricalReferences != confirmed.HistoricalReferences) throw new InvalidOperationException();
            using var cmd = Command(db, """
                DELETE FROM extraction WHERE hash=$p0;
                DELETE FROM links WHERE hash=$p0;
                DELETE FROM records WHERE kind='Source' AND id=$p0;
                INSERT OR IGNORE INTO cleanup VALUES($p0);
                """, source.Hash);
            cmd.Transaction = tx; cmd.ExecuteNonQuery(); tx.Commit();
        }
        return RetryCleanup(source.Hash);
    }
    public string[] PendingCleanup()
    {
        using var db = Open(); using var cmd = Command(db, "SELECT hash FROM cleanup");
        using var reader = cmd.ExecuteReader(); List<string> result = [];
        while (reader.Read()) result.Add(reader.GetString(0)); return result.ToArray();
    }
    public bool RetryCleanup(string hash)
    {
        ValidateHash(hash);
        try
        {
            using var db = Open(); using var tx = db.BeginTransaction();
            using var cmd = Command(db, "SELECT hash FROM cleanup WHERE hash=$p0 AND NOT EXISTS(SELECT 1 FROM records WHERE kind='Source' AND id=$p0) AND NOT EXISTS(SELECT 1 FROM links WHERE hash=$p0)", hash);
            cmd.Transaction = tx;
            if (cmd.ExecuteScalar() == null) return false;
            File.Delete(Path.Combine(root, hash + ".source"));
            cmd.CommandText = "DELETE FROM cleanup WHERE hash=$p0"; cmd.ExecuteNonQuery(); tx.Commit(); return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException) { return false; }
    }
}
