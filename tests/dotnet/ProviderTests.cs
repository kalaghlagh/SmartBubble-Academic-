using SmartBubble.AI;
using SmartBubble.Application;
using SmartBubble.Infrastructure;
using SmartBubble.Desktop;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text;
using System.IO;
using Xunit;

public sealed class ProviderTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory().FullName;
    readonly Store db;
    readonly Handler http = new();
    readonly ProviderManager manager;
    readonly HttpClient client;
    readonly ProviderViewModel vm;
    public ProviderTests()
    {
        db = new(root);
        client = new(http);
        manager = new(db, new Vault(root), client, new Protocol(), new Router());
        vm = new(db, manager);
    }
    public void Dispose() { client.Dispose(); Directory.Delete(root, true); }
    sealed class Handler : HttpMessageHandler
    {
        public int Count;
        public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Reply = (_, _) => Response(Ok);
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken t)
        {
            Count++; return Reply(r, t);
        }
    }
    const string Ok = "data: {\"choices\":[{\"delta\":{\"content\":\"Hello\"}}]}\n\ndata: {\"choices\":[],\"usage\":{\"prompt_tokens\":10,\"completion_tokens\":1}}\n\ndata: [DONE]\n";
    const string SampleKey = "fixture-only-0123456789012345";
    static Task<HttpResponseMessage> Response(string content, int status = 200) => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(content) });
    static Task<CloudConsent?> Allow(Challenge c, CancellationToken token) => Task.FromResult<CloudConsent?>(c.Consent);
    Provider Add(Vendor kind = Vendor.Ollama, int order = 0, int timeout = 10)
    {
        var p = new Provider(Guid.NewGuid(), kind, kind.ToString(), kind == Vendor.Compatible ? "https://test.invalid/v1" : Endpoints.Default(kind), "fixture-model", TimeoutSeconds: timeout, Priority: order);
        return vm.Save(p, p.Local ? null : SampleKey, false, order == 0, true);
    }
    Task<Outcome> Ask(Action<string>? receive = null, CancellationToken token = default, bool local = false) =>
        manager.Generate(new(new("system", "question"), LocalOnly: local), receive ?? (_ => { }), Allow, token);
    [Theory]
    [InlineData(Vendor.OpenAI)]
    [InlineData(Vendor.Groq)]
    [InlineData(Vendor.OpenRouter)]
    [InlineData(Vendor.DeepSeek)]
    [InlineData(Vendor.Compatible)]
    [InlineData(Vendor.LMStudio)]
    [InlineData(Vendor.Ollama)]
    [InlineData(Vendor.Anthropic)]
    [InlineData(Vendor.Gemini)]
    public async Task Protocols(Vendor kind)
    {
        db.Preferences = new(OfflineOnly: false);
        var p = Add(kind);
        string? body = null, url = null, key = null;
        http.Reply = async (r, t) =>
        {
            url = r.RequestUri!.ToString();
            body = await r.Content!.ReadAsStringAsync(t);
            key = kind switch
            {
                Vendor.Gemini => r.Headers.GetValues("x-goog-api-key").Single(),
                Vendor.Anthropic => r.Headers.GetValues("x-api-key").Single(),
                _ => r.Headers.Authorization?.Parameter
            };
            return await Response(kind switch
            {
                Vendor.Anthropic => "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"delta\":{\"type\":\"text_delta\",\"text\":\"Hello\"}}\n\ndata: {\"type\":\"message_delta\",\"usage\":{\"output_tokens\":1}}\n\ndata: {\"type\":\"message_stop\"}\n",
                Vendor.Gemini => "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Hello\"}]},\"finishReason\":\"STOP\"}],\"usageMetadata\":{\"candidatesTokenCount\":1}}\n",
                _ => Ok
            });
        };
        string answer = "";
        var outcome = await Ask(s => answer += s);
        Assert.Equal(Fault.None, outcome.Error);
        Assert.Equal(1, http.Count);
        Assert.Equal("Hello", answer);
        Assert.Equal(1, outcome.Usage!.Output);
        Assert.Equal(p.Local ? null : SampleKey, key);
        Assert.DoesNotContain(SampleKey, body);
        Assert.DoesNotContain(SampleKey, url);
        Assert.Equal(p.Endpoint + (kind switch { Vendor.Gemini => "/models/fixture-model:streamGenerateContent?alt=sse", Vendor.Anthropic => "/messages", _ => "/chat/completions" }), url);
        using var json = JsonDocument.Parse(body!);
        var e = json.RootElement;
        Assert.Equal("question", kind == Vendor.Gemini ? e.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString() :
            e.GetProperty("messages")[kind == Vendor.Anthropic ? 0 : 1].GetProperty("content").GetString());
    }
    [Fact]
    public void ConfigAndSecretLifecycle()
    {
        var p = Add(Vendor.Compatible);
        Assert.Equal(p, new Store(root).Providers().Single());
        Assert.Equal(p.Id, new Store(root).Routing.Default);
        Assert.DoesNotContain(SampleKey, Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(root, "studio.db"))));
        string keyfile = Path.Combine(root, p.Key + ".key");
        Assert.DoesNotContain(SampleKey, Encoding.ASCII.GetString(File.ReadAllBytes(keyfile)));
        var next = manager.Save(p, "replacement");
        Assert.False(File.Exists(keyfile));
        Assert.Null(manager.Save(next with { Endpoint = "https://other.invalid" }).Key);
        Assert.Empty(Directory.GetFiles(root, "*.key"));
        vm.Delete(p.Id);
        Assert.Empty(db.Providers());
        Assert.Null(db.Routing.Default);
    }
    [Theory]
    [InlineData(Vendor.Compatible, "http://example.org")]
    [InlineData(Vendor.Compatible, "https://user:pw@example.org")]
    [InlineData(Vendor.Ollama, "http://localhost.example.org")]
    [InlineData(Vendor.LMStudio, "http://127.0.0.1@remote.invalid")]
    [InlineData(Vendor.OpenAI, "https://other.invalid")]
    public void RejectUnsafeEndpoint(Vendor kind, string url) => Assert.False(Endpoints.Valid(new(Guid.NewGuid(), kind, "test", url, "")));
    [Fact]
    public async Task OfflineBlocksDiscoveryTestAndRequests()
    {
        var p = Add(Vendor.Gemini);
        Assert.Equal(Fault.Offline, (await vm.Probe(p.Id, false, Allow, default)).Error);
        Assert.Equal(Fault.Offline, (await vm.Probe(p.Id, true, Allow, default)).Error);
        Assert.Equal(Fault.Offline, (await Ask()).Error);
        Assert.Equal(0, http.Count);
    }
    [Fact]
    public async Task ConsentMustMatch()
    {
        db.Preferences = new(OfflineOnly: false);
        Add(Vendor.OpenAI);
        var result = await manager.Generate(new(new("", "objective")), _ => { }, (c, _) => Task.FromResult<CloudConsent?>(c.Consent with { PayloadHash = "wrong" }), default);
        Assert.Equal(Fault.Denied, result.Error);
        Assert.Equal(0, http.Count);
    }
    [Fact]
    public async Task ModelCatalogReportsCapabilities()
    {
        var p = Add();
        http.Reply = (_, _) => Response("""{"data":[{"id":"fixture","context_length":123,"supported_parameters":["tools"]}]}""");
        var result = await manager.Discover(p.Id, Allow, default);
        Assert.Equal(new ModelInfo("fixture", 123, true, false), Assert.Single(result.Models!));
        Assert.Null(result.Authenticated);
    }
    [Theory]
    [InlineData(401, Fault.Authentication)]
    [InlineData(402, Fault.Quota)]
    [InlineData(429, Fault.RateLimit)]
    [InlineData(404, Fault.Unsupported)]
    [InlineData(503, Fault.Network)]
    [InlineData(400, Fault.Invalid)]
    [InlineData(408, Fault.Timeout)]
    public void Normalize(int status, Fault fault) => Assert.Equal(fault, Protocol.Normalize(status, ""));
    [Fact]
    public async Task FallbackInOrder()
    {
        Add(); Add(Vendor.LMStudio, 2); Add(Vendor.Ollama, 1);
        List<int> ports = [];
        http.Reply = (r, _) => { ports.Add(r.RequestUri!.Port); return Response("", ports.Count < 3 ? 401 : 400); };
        Assert.Equal(Fault.Invalid, (await Ask()).Error);
        Assert.Equal(new[] { 11434, 11434, 1234 }, ports);
        http.Reply = (r, _) => r.RequestUri!.Port == 1234 ? Response(Ok) : Response("", 402);
        Assert.Equal("LMStudio", (await Ask()).Provider);
    }
    [Fact]
    public async Task LocalOnlyNeverFallsBackToCloud()
    {
        db.Preferences = new(OfflineOnly: false);
        Add(); Add(Vendor.OpenAI, 1);
        http.Reply = (_, _) => Response("", 401);
        Assert.Equal(Fault.Authentication, (await Ask(local: true)).Error);
        Assert.Equal(1, http.Count);
    }
    [Fact]
    public async Task MalformedAfterPartialNeverReplayed()
    {
        Add(); Add(Vendor.LMStudio, 1);
        http.Reply = (_, _) => Response(Ok.Replace("[DONE]", "{"));
        string answer = "";
        Assert.Equal(Fault.Malformed, (await Ask(s => answer += s)).Error);
        Assert.Equal("Hello", answer);
        Assert.Equal(1, http.Count);
    }
    [Fact]
    public async Task DeadlineAndRetryLimit()
    {
        Add(timeout: 1);
        http.Reply = async (_, ct) => { await Task.Delay(5000, ct); return await Response(Ok); };
        Assert.Equal(Fault.Timeout, (await Ask()).Error);
        http.Reply = (_, _) => Response("", 429);
        Assert.Equal(Fault.RateLimit, (await Ask()).Error);
        Assert.Equal(3, http.Count);
    }
    [Fact]
    public async Task StopDuringStreamKeepsPartialAndDoesNotReplay()
    {
        Add(); Add(Vendor.LMStudio, 1);
        var brain = new ResearchViewModel(db, manager, new Academic(), new Academic());
        var studio = new StudioViewModel(db, manager) { Draft = "What is a test?" };
        var task = brain.Send(studio, Allow, _ => brain.Stop(), default);
        var turn = await task;
        Assert.Equal(State.Cancelled, turn.State);
        Assert.False(brain.Busy);
        Assert.Equal("Hello", Assert.Single(new Store(root).Turns(turn.Chat)).Answer);
        Assert.Equal(1, http.Count);
    }
    [Fact]
    public async Task KnownCloudTagsBlockedOnLoopback()
    {
        var p = Add();
        manager.Save(p with { Model = "fixture:cloud" });
        Assert.Equal(Fault.Offline, (await Ask()).Error);
        Assert.Equal(0, http.Count);
    }
    [Fact]
    public async Task ErrorBodiesNeverBecomeDiagnostics()
    {
        var p = Add(Vendor.OpenAI);
        db.Preferences = new(OfflineOnly: false);
        http.Reply = (_, _) => Response("invalid credential " + SampleKey, 401);
        var result = await manager.Discover(p.Id, Allow, default);
        Assert.True(result.Reached);
        Assert.False(result.Authenticated);
        Assert.DoesNotContain(SampleKey, JsonSerializer.Serialize(result));
    }
    [Fact]
    public async Task ViewModelStreamAndMissingProvider()
    {
        var brain = new ResearchViewModel(db, manager, new Academic(), new Academic());
        var studio = new StudioViewModel(db, manager) { Draft = "Explain sampling" };
        Assert.False(studio.Available);
        var failed = await brain.Send(studio, Allow, _ => { }, default);
        Assert.Equal(Fault.NoProvider, failed.Result!.Error);
        Add();
        string text = "";
        var turn = await brain.Send(studio, Allow, s => text = s, default);
        Assert.Equal("Hello", text);
        Assert.Equal(State.Complete, turn.State);
        Assert.Equal(State.Failed, brain.History.First().State);
        Assert.Equal(1, http.Count);
    }
}
