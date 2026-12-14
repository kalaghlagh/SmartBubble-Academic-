using Microsoft.Data.Sqlite;
using System.Text.Json;
using SmartBubble.Application;
namespace SmartBubble.Infrastructure;

public sealed partial class Store
{
    public Provider[] Providers() => All<Provider>().ToArray();
    public void Put(Provider profile) => Write(profile.Id.ToString(), profile);
    public void RemoveProvider(Guid id) => Write<Provider>(id.ToString(), null!, delete: true);
    public Routing Routing { get => All<Routing>().SingleOrDefault() ?? new(); set => Write("routing", value); }
    public bool Offline => Preferences.OfflineOnly;
    public Memory Memory(Guid project) => All<Memory>().SingleOrDefault(x => x.Project == project) ?? new(project);
    public void Put(Memory memory)
    {
        if (memory.Project == Guid.Empty || Sensitive.Detected(JsonSerializer.Serialize(memory))) throw new ArgumentException();
        Write(memory.Project.ToString(), memory);
    }
    static SqliteCommand Command(SqliteConnection db, string sql, params object[] args)
    {
        var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (index, arg) in args.Index()) cmd.Parameters.AddWithValue("$p" + index, arg is Guid g ? g.ToString() : arg);
        return cmd;
    }
    void Execute(string sql, params object[] args)
    {
        using var db = Open();
        using var cmd = Command(db, sql, args);
        cmd.ExecuteNonQuery();
    }
    public List<Chat> Chats(Guid project, string subject)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT id,title FROM chats WHERE project=$p0 AND subject=$p1 ORDER BY rowid DESC", project, subject);
        using var reader = cmd.ExecuteReader();
        List<Chat> chats = [];
        while (reader.Read()) chats.Add(new(Guid.Parse(reader.GetString(0)), project, subject, reader.GetString(1)));
        return chats;
    }
    public void Put(Chat chat)
    {
        Validate(chat.Title);
        Execute("INSERT INTO chats VALUES($p0,$p1,$p2,$p3) ON CONFLICT(id) DO UPDATE SET title=excluded.title",
            chat.Id, chat.Project, chat.Subject, chat.Title);
    }
    public void DeleteChat(Guid id) => Execute("DELETE FROM links WHERE owner=$p0; DELETE FROM chats WHERE id=$p0", id);
    public void Put(Turn turn) => Execute("INSERT INTO turns(id,chat,payload) VALUES($p0,$p1,$p2) ON CONFLICT(id) DO UPDATE SET payload=excluded.payload",
        turn.Id, turn.Chat, JsonSerializer.Serialize(turn));
    public List<Turn> Turns(Guid chat, int limit = 50)
    {
        using var db = Open();
        using var cmd = Command(db, "SELECT payload FROM turns WHERE chat=$p0 ORDER BY seq DESC LIMIT $p1", chat, Math.Clamp(limit, 1, 100));
        using var reader = cmd.ExecuteReader();
        List<Turn> list = [];
        while (reader.Read())
        {
            var turn = JsonSerializer.Deserialize<Turn>(reader.GetString(0))!;
            // A live stream belongs to its owning session. Never auto-resume a checkpoint.
            list.Add(turn.State == State.Streaming ? turn with { State = State.Failed, Result = new(Fault.Interrupted, turn.Result?.Provider ?? "", turn.Result?.Model ?? "") } : turn);
        }
        list.Reverse();
        return list;
    }
}
