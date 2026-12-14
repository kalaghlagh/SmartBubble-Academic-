using SmartBubble.Application;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace SmartBubble.AI;

public sealed class ProviderManager(IResearchStore? store = null, ICredentialVault? vault = null, HttpClient? client = null,
    IProvider? protocol = null, IProviderRouter? router = null) : IProviderManager
{
    readonly SemaphoreSlim gate = new(1);
    public bool Available => store != null && store.Providers().Any(x => x.Enabled && x.Model != "" && (!store.Offline || x.Local));
    public static HttpClient Transport() => new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        UseProxy = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    { Timeout = Timeout.InfiniteTimeSpan };
    public Provider Save(Provider profile, string? replaceKey = null, bool forget = false)
    {
        profile = profile with { Endpoint = profile.Endpoint.TrimEnd('/') };
        if (!Endpoints.Valid(profile) || replaceKey?.Length > 4096 || replaceKey?.Any(c => c < '!' || c > '~') == true) throw new ArgumentException();
        var old = store!.Providers().SingleOrDefault(p => p.Id == profile.Id);
        Guid? key = forget || old?.Kind != profile.Kind || old.Endpoint != profile.Endpoint ? null : old.Key;
        if (!string.IsNullOrEmpty(replaceKey) && !forget)
        {
            key = Guid.NewGuid();
            var secret = Encoding.UTF8.GetBytes(profile.Endpoint + "\n" + replaceKey);
            try { vault!.Save(key.Value, secret); }
            finally { CryptographicOperations.ZeroMemory(secret); }
        }
        profile = profile with { Key = key };
        try { store.Put(profile); }
        catch { if (key is Guid created && key != old?.Key) vault!.Remove(created); throw; }
        if (old?.Key is Guid prior && prior != key) vault!.Remove(prior);
        if (store.Routing.Default == null) store.Routing = new(profile.Id);
        return profile;
    }
    public void Remove(Guid id)
    {
        var old = store!.Providers().Single(x => x.Id == id);
        store.RemoveProvider(id);
        if (old.Key is Guid key) vault!.Remove(key);
        if (store.Routing.Default == id) store.Routing = new();
    }
    public async Task<string> RequestAsync(string prompt, CloudConsent? consent, CancellationToken token)
    {
        if (!Available) throw new NotSupportedException();
        var buffer = new StringBuilder();
        var result = await Generate(new(new("", prompt), LocalOnly: true), s => buffer.Append(s), (_, _) => Task.FromResult<CloudConsent?>(null), token);
        if (result.Error != Fault.None) throw new InvalidOperationException(result.Error.ToString());
        return buffer.ToString();
    }
    public Task<Outcome> Discover(Guid provider, Approve approve, CancellationToken token) =>
        Run(new(new("", ""), provider, Test: true), true, _ => { }, approve, token);
    public Task<Outcome> Generate(Generation request, Action<string> append, Approve approve, CancellationToken token) =>
        Run(request, false, append, approve, token);
    async Task<Outcome> Run(Generation request, bool discover, Action<string> append, Approve approve, CancellationToken token)
    {
        if (store == null) return new(Fault.NoProvider);
        try { await gate.WaitAsync(token).ConfigureAwait(false); }
        catch (OperationCanceledException) { return new(Fault.Cancelled); }
        try
        {
            var result = new Outcome(Fault.NoProvider);
            foreach (var p in router!.Route(store.Providers(), store.Routing, request))
            {
                if (!p.Local && (store.Offline || request.LocalOnly))
                {
                    if (result.Error == Fault.NoProvider) result = new(Fault.Offline, p.Name, p.Model);
                    continue;
                }
                if (!Endpoints.Valid(p) || !discover && p.Model.Length == 0) return new(Fault.Invalid, p.Name, p.Model);
                if (!discover && p.Kind == Vendor.Ollama && (p.Model.EndsWith("-cloud", StringComparison.OrdinalIgnoreCase) || p.Model.Contains(":cloud", StringComparison.OrdinalIgnoreCase))) return new(Fault.Offline, p.Name, p.Model);
                if (request.Mode != OutputMode.Text && p.Kind is Vendor.Gemini or Vendor.Anthropic)
                {
                    result = new(Fault.Unsupported, p.Name, p.Model);
                    continue;
                }
                bool partial = false;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    token.ThrowIfCancellationRequested();
                    result = await Attempt(p, discover ? null : request.Prompt with { Mode = request.Mode }, s => { partial = true; append(s); }, approve, token).ConfigureAwait(false);
                    if (partial || request.Test || result.Error is not (Fault.RateLimit or Fault.Network) || attempt == 1) break;
                    await Task.Delay(500, token).ConfigureAwait(false);
                }
                if (partial || result.Error is not (Fault.Network or Fault.RateLimit or Fault.Quota or Fault.Timeout or Fault.Unsupported or Fault.Authentication)) return result;
            }
            return result;
        }
        catch (OperationCanceledException) { return new(Fault.Cancelled); }
        finally { gate.Release(); }
    }
    async Task<Outcome> Attempt(Provider p, Prompt? prompt, Action<string> append, Approve approve, CancellationToken token)
    {
        bool reached = false;
        Outcome Fail(Fault error) => new(error, p.Name, p.Model, Reached: reached);
        try
        {
            using var message = protocol!.Build(p, prompt);
            if (!p.Local)
            {
                if (store!.Offline) return Fail(Fault.Offline);
                var payload = message.Content == null ? "" : await message.Content.ReadAsStringAsync(token);
                var challenge = new CloudConsent(Guid.NewGuid(), message.RequestUri!.AbsoluteUri,
                    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))), DateTimeOffset.UtcNow.AddMinutes(3));
                var granted = await approve(new(challenge, prompt == null ? "GET models" : "POST inference", p.Model, payload), token);
                if (granted != challenge || challenge.Expires <= DateTimeOffset.UtcNow) return Fail(Fault.Denied);
                if (store.Offline) return Fail(Fault.Offline);
            }
            token.ThrowIfCancellationRequested();
            if (p.Kind == Vendor.Anthropic) message.Headers.Add("anthropic-version", "2023-06-01");
            if (p.Key is Guid id)
            {
                var bytes = vault!.Read(id);
                try
                {
                    string bound = Encoding.UTF8.GetString(bytes);
                    if (!bound.StartsWith(p.Endpoint + "\n", StringComparison.Ordinal)) return Fail(Fault.Authentication);
                    string key = bound[(p.Endpoint.Length + 1)..];
                    if (p.Kind == Vendor.Gemini) message.Headers.Add("x-goog-api-key", key);
                    else if (p.Kind == Vendor.Anthropic) message.Headers.Add("x-api-key", key);
                    else message.Headers.Authorization = new("Bearer", key);
                }
                finally { CryptographicOperations.ZeroMemory(bytes); }
            }
            else if (!p.Local && p.Kind != Vendor.Compatible) return Fail(Fault.Authentication);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(p.TimeoutSeconds));
            using var response = await client!.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
            reached = true;
            var parsed = await protocol.Read(p, response, prompt == null, append, deadline.Token).ConfigureAwait(false);
            if (parsed.Proposal != null && prompt?.Mode != OutputMode.ReadOnlyProposal) return parsed with { Error = Fault.Unsupported, Proposal = null };
            return parsed;
        }
        catch (OperationCanceledException) { return Fail(token.IsCancellationRequested ? Fault.Cancelled : Fault.Timeout); }
        catch (Exception ex) when (ex is FileNotFoundException or CryptographicException or UnauthorizedAccessException) { return Fail(Fault.Authentication); }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or InvalidOperationException) { return Fail(Fault.Malformed); }
        catch (Exception ex) when (ex is HttpRequestException or IOException) { return Fail(Fault.Network); }
        catch (Exception) { return Fail(Fault.Invalid); }
    }
}
