using SmartBubble.Application;
using SmartBubble.Domain;
using System.Text;
using System.IO;
using System.Diagnostics;
namespace SmartBubble.Desktop;

public sealed class ProviderViewModel(IResearchStore data, IProviderManager manager)
{
    public Provider[] Profiles => data.Providers();
    public Routing Routing => data.Routing;
    public Provider Save(Provider p, string? secret, bool forget, bool primary, bool fallback)
    {
        var saved = manager.Save(p, secret, forget);
        data.Routing = new(primary ? saved.Id : Routing.Default, fallback);
        return saved;
    }
    public void Delete(Guid id) => manager.Remove(id);
    public Task<Outcome> Probe(Guid id, bool inference, Approve consent, CancellationToken token) => inference ?
        manager.Generate(new(new("Reply with OK.", "Connection test"), id, Test: true), _ => { }, consent, token) :
        manager.Discover(id, consent, token);
}

public sealed class ResearchViewModel(IResearchStore data, IProviderManager manager, IRequestBuilder builder, IResponseProcessor processor)
{
    public Workspace? Space { get; private set; }
    public void Refresh(Workspace latest)
    {
        if (Space?.Id != latest.Id) throw new InvalidOperationException();
        Space = latest;
    }
    public void Bind(StudioViewModel vm, Workspace? space, Thesis? thesis, string subject, IEnumerable<string> hashes)
    {
        Space = space;
        vm.Active = thesis; vm.Subject = subject; vm.Selected.Clear(); vm.Selected.UnionWith(hashes);
        vm.Draft = ""; Scope(space?.Id ?? thesis?.Id ?? Guid.Empty, subject); Select(null);
    }
    public async Task<(Fault Error, string Text)> Revise(Thesis? thesis, string section, string action, string excerpt, Preferences preferences, Approve consent, CancellationToken token)
    {
        var storage = data as IAcademicStore;
        var profile = storage?.Profile(Guid.Empty).Fields ?? new();
        if (storage != null && thesis != null) foreach (var pair in storage.Profile(thesis.Id).Fields) profile[pair.Key] = pair.Value;
        var settings = preferences with { Language = string.IsNullOrWhiteSpace(thesis?.Language) ? preferences.Language : thesis.Language };
        var prepared = builder.Prepare(new(action + " · Return only proposed text", excerpt, thesis, section, settings, [], thesis == null ? new(Guid.Empty) : data.Memory(thesis.Id), [], Action: Intent.Writing, Profile: profile));
        var answer = new StringBuilder();
        var result = await manager.Generate(new(prepared.Prompt, LocalOnly: preferences.OfflineOnly), s => answer.Append(s), consent, token);
        return (result.Error, answer.ToString());
    }
    public Chat? Current { get; private set; }
    readonly Dictionary<string, List<string>> excerpts = [];
    string evidence = "";
    public string Evidence
    {
        get => evidence + string.Concat(excerpts.Values.SelectMany(list => list).Select(x => "\n" + x));
        set { evidence = value; excerpts.Clear(); }
    }
    public void AddExcerpt(string hash, string text)
    {
        if (!excerpts.TryGetValue(hash, out var list)) excerpts.Add(hash, list = []);
        list.Add(text);
    }
    public void Detach(string hash) => excerpts.Remove(hash);
    public Intent? Action;
    public string Detail = "Standard";
    public Guid? ProviderId;
    public string? Model;
    public Guid Project { get; private set; }
    public string Subject { get; private set; } = "";
    public List<Chat> Chats => data.Chats(Project, Subject);
    public List<Turn> History => Current == null ? [] : data.Turns(Current.Id);
    public Memory Memory => data.Memory(Project);
    public void Remember(Memory memory)
    {
        if (Project != memory.Project) throw new InvalidOperationException();
        data.Put(memory);
    }
    public bool Scope(Guid project, string subject)
    {
        if (project == Project && subject == Subject) return false;
        Project = project;
        Subject = subject;
        Select(null);
        return true;
    }
    public void Select(Chat? chat)
    {
        if (chat != null && (chat.Project != Project || chat.Subject != Subject)) throw new InvalidOperationException();
        Current = chat;
        Action = null;
        Evidence = "";
    }
    public void Rename(string title)
    {
        var chat = Current! with { Title = title.Trim() };
        data.Put(chat);
        Current = chat;
    }
    public void Delete() { data.DeleteChat(Current!.Id); Select(null); }
    CancellationTokenSource? running;
    public bool Busy => running != null;
    public void Stop() => running?.Cancel();
    public Task<Turn> Send(StudioViewModel vm, Approve consent, Action<string> display, CancellationToken token)
    {
        if (Busy || Project != (Space?.Id ?? vm.Active?.Id ?? Guid.Empty) || Subject != vm.Subject) throw new InvalidOperationException();
        var storage = data as IAcademicStore;
        var profile = storage?.Profile(Guid.Empty).Fields ?? new();
        if (storage != null && Project != Guid.Empty) foreach (var pair in storage.Profile(Project).Fields) profile[pair.Key] = pair.Value;
        var preferences = vm.Options with
        {
            Language = string.IsNullOrWhiteSpace(Space?.Language) ? profile.GetValueOrDefault("Language", vm.Options.Language) : Space.Language,
            Citation = string.IsNullOrWhiteSpace(Space?.Citation) ? vm.Options.Citation : Space.Citation
        };
        var prep = builder.Prepare(new(vm.Draft.Trim(), Evidence, vm.Active, Subject, preferences,
            vm.Sources.Where(x => vm.Selected.Contains(x.Hash)).ToArray(), Memory, History, Detail, Action, Space, profile));
        if (prep.Plan.Missing.Length > 0) throw new InvalidDataException();
        if (Current == null)
        {
            var chat = new Chat(Guid.NewGuid(), Project, Subject, prep.Plan.Objective[..Math.Min(60, prep.Plan.Objective.Length)]);
            data.Put(chat);
            Current = chat;
        }
        if (storage != null)
        {
            foreach (var hash in storage.Links(Current.Id).Except(vm.Selected)) storage.Link(Current.Id, hash, false);
            foreach (var hash in vm.Selected) storage.Link(Current.Id, hash, true);
        }
        var turn = new Turn(Guid.NewGuid(), Current.Id, DateTimeOffset.UtcNow, prep.Plan.Objective, Evidence, prep.Plan.Intent, SourceHashes: vm.Selected.ToArray());
        data.Put(turn);
        running = CancellationTokenSource.CreateLinkedTokenSource(token);
        return Generate(turn, prep, new(prep.Prompt, ProviderId, Model, vm.Options.OfflineOnly), consent, display, running);
    }
    async Task<Turn> Generate(Turn turn, Preparation prep, Generation request, Approve consent, Action<string> display, CancellationTokenSource cts)
    {
        try
        {
            return await Task.Run(async () =>
            {
                var output = new StringBuilder();
                var clock = Stopwatch.StartNew();
                long shown = -100, saved = -1000;
                void Append(string piece)
                {
                    output.Append(piece);
                    if (clock.ElapsedMilliseconds - shown >= 70) { display(output.ToString()); shown = clock.ElapsedMilliseconds; }
                    if (clock.ElapsedMilliseconds - saved >= 1000) { data.Put(turn with { Answer = output.ToString() }); saved = clock.ElapsedMilliseconds; }
                }
                var result = await manager.Generate(request, Append, consent, cts.Token);
                if (cts.IsCancellationRequested) result = result with { Error = Fault.Cancelled };
                string text = output.ToString();
                var review = processor.Process(prep, text);
                var final = turn with
                {
                    Answer = text,
                    Result = result,
                    Intent = review.SemanticIntent ?? turn.Intent,
                    Finished = DateTimeOffset.UtcNow,
                    Artifact = result.Error == Fault.None ? review.Artifact : null,
                    Warnings = result.Error == Fault.None ? review.Warnings : [],
                    State = result.Error switch { Fault.None => State.Complete, Fault.Cancelled => State.Cancelled, _ => State.Failed }
                };
                data.Put(final);
                return final;
            });
        }
        finally { running = null; cts.Dispose(); }
    }
}
