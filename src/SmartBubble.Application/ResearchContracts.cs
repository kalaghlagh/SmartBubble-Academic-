using SmartBubble.Domain;

namespace SmartBubble.Application;

public enum Vendor { OpenAI, Gemini, Anthropic, Groq, OpenRouter, DeepSeek, Compatible, Ollama, LMStudio }
public record Provider(Guid Id, Vendor Kind, string Name, string Endpoint, string Model, bool Enabled = true,
    int TimeoutSeconds = 90, int OutputTokens = 1024, double? Temperature = null, int Priority = 0, Guid? Key = null)
{
    public bool Local => Kind is Vendor.Ollama or Vendor.LMStudio;
}
public record Routing(Guid? Default = null, bool Automatic = false);
public record ModelInfo(string Id, int? Context = null, bool? Tools = null, bool? Structured = null);
public record Usage(int? Input = null, int? Output = null);
public record Prompt(string System, string User, OutputMode Mode = OutputMode.Text);
public record Challenge(CloudConsent Consent, string Operation, string Model, string Payload);
public delegate Task<CloudConsent?> Approve(Challenge challenge, CancellationToken token);
public enum Fault { None, NoProvider, Offline, Denied, Authentication, RateLimit, Quota, Network, Timeout, Unsupported, Invalid, Cancelled, Malformed, Interrupted, Storage }
public record ToolProposal(string Id, string Arguments);
public enum OutputMode { Text, JsonObject, ReadOnlyProposal }
public record Outcome(Fault Error, string Provider = "", string Model = "", Usage? Usage = null, bool Reached = false, bool? Authenticated = null, ModelInfo[]? Models = null, ToolProposal? Proposal = null);
public record Generation(Prompt Prompt, Guid? Provider = null, string? Model = null, bool LocalOnly = false, bool Test = false, OutputMode Mode = OutputMode.Text);
public interface IModelCatalog
{
    Task<Outcome> Discover(Guid provider, Approve approve, CancellationToken token);
}
public interface IProviderRouter { IEnumerable<Provider> Route(Provider[] profiles, Routing routing, Generation generation); }
public interface IResearchStore
{
    Provider[] Providers();
    void Put(Provider provider);
    void RemoveProvider(Guid id);
    Routing Routing { get; set; }
    bool Offline { get; }
    List<Chat> Chats(Guid project, string subject);
    void Put(Chat chat);
    void DeleteChat(Guid id);
    List<Turn> Turns(Guid chat, int limit = 50);
    void Put(Turn turn);
    Memory Memory(Guid project);
    void Put(Memory memory);
}
public record Chat(Guid Id, Guid Project, string Subject, string Title);
public enum State { Streaming, Complete, Cancelled, Failed }
public record Turn(Guid Id, Guid Chat, DateTimeOffset Created, string Question, string Evidence, Intent Intent,
    string Answer = "", State State = State.Streaming, Outcome? Result = null, string[]? Warnings = null, DateTimeOffset? Finished = null, Artifact? Artifact = null, string[]? SourceHashes = null);
public record Memory(Guid Project, bool Enabled = true, string Preferences = "", string Objectives = "", string Facts = "", string Decisions = "", string Summary = "");
public enum Intent { Question, Explain, Learn, Summary, Writing, Plan, Literature, Compare, Gap, Quiz, Flashcards, Teach, Document, Thesis, Ambiguous, MindMap }
public record ResearchInput(string Objective, string Evidence, Thesis? Project, string Subject, Preferences Preferences,
    Source[] Sources, Memory Memory, List<Turn> History, string Detail = "Standard", Intent? Action = null, Workspace? Space = null, Dictionary<string, string>? Profile = null);
public record Plan(Intent Intent, string Objective, string[] Context, string[] Capabilities, string[] Steps, string Expected, string[] Missing, string[] Checks);
public record Preparation(Plan Plan, Prompt Prompt, string[] EvidenceIds);
public interface IRequestBuilder { Preparation Prepare(ResearchInput input); }
public interface IResponseProcessor { Review Process(Preparation preparation, string text); }
public record Artifact(string Title, string[] Items);
public record Review(string[] Warnings, Artifact? Artifact, Intent? SemanticIntent = null);
