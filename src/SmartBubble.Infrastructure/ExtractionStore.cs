using SmartBubble.Domain;
using System.Text.Json;
namespace SmartBubble.Infrastructure;

public sealed partial class Store
{
    public void Record(Extracted job)
    {
        ValidateHash(job.Hash);
        using var db = Open();
        using var tx = db.BeginTransaction();
        using var cmd = Command(db, """
          INSERT OR REPLACE INTO extraction(hash,key,state,payload)
          SELECT $p0,$p1,$p2,$p3 WHERE EXISTS(SELECT 1 FROM records WHERE kind='Source' AND id=$p0)
          """, job.Hash, job.Key, (int)job.State, JsonSerializer.Serialize(job));
        cmd.Transaction = tx;
        if (cmd.ExecuteNonQuery() != 1) throw new InvalidOperationException();
        cmd.CommandText = "DELETE FROM extraction WHERE hash=$p0 AND rowid NOT IN (SELECT rowid FROM extraction WHERE hash=$p0 ORDER BY rowid DESC LIMIT 6)";
        cmd.ExecuteNonQuery(); tx.Commit();
    }
    public Extracted? Lookup(string hash, string? key = null)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT payload FROM extraction WHERE hash=$p0 AND ($p1='' OR key=$p1) ORDER BY rowid DESC LIMIT 1", hash, key ?? "");
        var record = cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<Extracted>(json) : null;
        return record?.State is ExtractionState.Processing or ExtractionState.Queued ? record with { State = ExtractionState.Cancelled, Warnings = ["Interrupted. Run extraction again."] } : record;
    }
    public ExtractionState Status(string hash)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT state FROM extraction WHERE hash=$p0 ORDER BY rowid DESC LIMIT 1", hash);
        var state = (ExtractionState)Convert.ToInt32(cmd.ExecuteScalar());
        return state is ExtractionState.Queued or ExtractionState.Processing ? ExtractionState.Cancelled : state;
    }
    public void ClearExtractions() => Execute("DELETE FROM extraction");
}
