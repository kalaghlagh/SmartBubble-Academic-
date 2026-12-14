using SmartBubble.Application;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text;
namespace SmartBubble.AI;

public interface IProvider
{
    HttpRequestMessage Build(Provider p, Prompt? prompt);
    Task<Outcome> Read(Provider p, HttpResponseMessage response, bool discovery, Action<string> append, CancellationToken token);
}
public sealed class Protocol : IProvider
{
    static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public HttpRequestMessage Build(Provider p, Prompt? prompt)
    {
        if (prompt == null) return new(HttpMethod.Get, p.Endpoint + "/models");
        string path = p.Kind switch
        {
            Vendor.Gemini => "/models/" + Uri.EscapeDataString(p.Model) + ":streamGenerateContent?alt=sse",
            Vendor.Anthropic => "/messages",
            _ => "/chat/completions"
        };
        var tools = new[] { "library", "theses" }.Select(name => new { type = "function", function = new { name, description = "Propose listing " + name + " titles, subject to user approval", parameters = new { type = "object", properties = new { }, additionalProperties = false } } }).ToArray();
        object payload = p.Kind switch
        {
            Vendor.Gemini => new
            {
                systemInstruction = new { parts = new[] { new { text = prompt.System } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = prompt.User } } } },
                generationConfig = new { temperature = p.Temperature, maxOutputTokens = p.OutputTokens }
            },
            Vendor.Anthropic => new
            {
                model = p.Model,
                stream = true,
                max_tokens = p.OutputTokens,
                system = prompt.System,
                messages = new[] { new { role = "user", content = prompt.User } }
            },
            _ => new
            {
                model = p.Model,
                stream = true,
                temperature = p.Temperature,
                response_format = prompt.Mode == OutputMode.JsonObject ? new { type = "json_object" } : null,
                tools = prompt.Mode == OutputMode.ReadOnlyProposal ? tools : null,
                max_tokens = p.Kind == Vendor.OpenAI ? (int?)null : p.OutputTokens,
                max_completion_tokens = p.Kind == Vendor.OpenAI ? p.OutputTokens : (int?)null,
                stream_options = p.Kind == Vendor.OpenAI ? new { include_usage = true } : null,
                messages = new[] { new { role = "system", content = prompt.System }, new { role = "user", content = prompt.User } }
            }
        };
        return new(HttpMethod.Post, p.Endpoint + path) { Content = new StringContent(JsonSerializer.Serialize(payload, Json), Encoding.UTF8, "application/json") };
    }
    static JsonElement Field(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var x) ? x : default;
    static JsonElement First(JsonElement e) => e.ValueKind == JsonValueKind.Array && e.GetArrayLength() > 0 ? e[0] : default;
    static string? Str(JsonElement e, string name) => Field(e, name) is { ValueKind: JsonValueKind.String } f ? f.GetString() : null;
    static int? Number(JsonElement e, string name) => Field(e, name) is { ValueKind: JsonValueKind.Number } f && f.TryGetInt32(out var n) ? n : null;
    static ModelInfo[] Models(JsonElement root, Vendor kind)
    {
        var items = Field(root, kind == Vendor.Gemini ? "models" : "data");
        List<ModelInfo> models = [];
        foreach (var item in items.EnumerateArray())
        {
            string? id = Str(item, "id") ?? Str(item, "name");
            if (kind == Vendor.Gemini && id?.StartsWith("models/") == true) id = id[7..];
            if (id == null || !Endpoints.ValidModel(id)) continue;
            if (Field(item, "supportedGenerationMethods") is { ValueKind: JsonValueKind.Array } methods &&
                !methods.EnumerateArray().Any(x => x.GetString() == "generateContent")) continue;
            bool? Supports(string name) => Field(item, "supported_parameters") is { ValueKind: JsonValueKind.Array } opts ?
                opts.EnumerateArray().Any(x => x.GetString() == name) : null;
            models.Add(new(id, Number(item, "context_length") ?? Number(item, "inputTokenLimit") ?? Number(item, "context_window"),
                Supports("tools"), Supports("structured_outputs")));
        }
        return models.ToArray();
    }
    public static Fault Normalize(int status, string code) => status switch
    {
        401 or 403 => Fault.Authentication,
        402 => Fault.Quota,
        408 or 504 => Fault.Timeout,
        _ when code.Contains("insufficient_quota") || code.Contains("billing_error") || code.Contains("quota_exceeded") => Fault.Quota,
        429 => Fault.RateLimit,
        404 or 405 or 501 => Fault.Unsupported,
        >= 500 => Fault.Network,
        _ => Fault.Invalid
    };
    static async Task<string> Limited(Stream stream, int max, CancellationToken ct)
    {
        using var buf = new MemoryStream();
        byte[] block = new byte[8192];
        while (buf.Length < max)
        {
            int n = await stream.ReadAsync(block, ct);
            if (n == 0) break;
            buf.Write(block, 0, n);
        }
        return Encoding.UTF8.GetString(buf.GetBuffer(), 0, (int)buf.Length);
    }
    // Read bounded SSE lines even if a server never sends a newline.
    static async IAsyncEnumerable<string> Lines(Stream stream, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken token)
    {
        using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
        char[] buffer = new char[4096];
        var line = new StringBuilder();
        int count, total = 0;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), token)) != 0)
        {
            total += count;
            if (total > 16_000_000) throw new InvalidDataException();
            for (int i = 0; i < count; i++)
            {
                if (buffer[i] == '\n')
                {
                    yield return line.ToString().TrimEnd('\r');
                    line.Clear();
                }
                else
                {
                    if (line.Length >= 1_000_000) throw new InvalidDataException();
                    line.Append(buffer[i]);
                }
            }
        }
        if (line.Length != 0) yield return line.ToString();
    }
    public async Task<Outcome> Read(Provider p, HttpResponseMessage response, bool discovery, Action<string> append, CancellationToken token)
    {
        await using var stream = await response.Content.ReadAsStreamAsync(token);
        if (response.Content.Headers.ContentLength > 16_000_000) return new(Fault.Malformed, p.Name, p.Model, Reached: true);
        if (!response.IsSuccessStatusCode)
        {
            var f = Normalize((int)response.StatusCode, await Limited(stream, 16384, token));
            return new(f, p.Name, p.Model, Reached: true, Authenticated: f == Fault.Authentication ? false : null);
        }
        var result = new Outcome(Fault.None, p.Name, p.Model, Reached: true, Authenticated: p.Key != null && (!discovery || p.Kind is Vendor.OpenAI or Vendor.Gemini or Vendor.Anthropic or Vendor.Groq or Vendor.DeepSeek) ? true : null);
        if (discovery)
        {
            using var catalog = JsonDocument.Parse(await Limited(stream, 8_000_000, token));
            return result with { Models = Models(catalog.RootElement, p.Kind) };
        }

        bool done = false;
        string? proposed = null;
        var arguments = new StringBuilder();
        int? input = null, output = null;
        int chars = 0;
        void Emit(string? piece)
        {
            if (string.IsNullOrEmpty(piece)) return;
            token.ThrowIfCancellationRequested();
            chars += piece.Length;
            if (chars > 256000) throw new InvalidDataException();
            append(piece);
        }
        await foreach (var line in Lines(stream, token))
        {
            token.ThrowIfCancellationRequested();

            if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
            string data = line[5..].Trim();
            if (data == "[DONE]" && p.Kind is not (Vendor.Gemini or Vendor.Anthropic)) { done = true; break; }
            using var json = JsonDocument.Parse(data);
            var e = json.RootElement;
            if (Field(e, "error").ValueKind == JsonValueKind.Object)
            {
                var err = Field(e, "error");
                return result with
                {
                    Error = Normalize(Number(err, "code") ?? (Str(err, "type") switch
                    {
                        "rate_limit_error" => 429,
                        "authentication_error" => 401,
                        "overloaded_error" => 503,
                        _ => 400
                    }), data)
                };
            }
            var usage = Field(e, "usage");
            switch (p.Kind)
            {
                case Vendor.Anthropic:
                    if (Str(e, "type") == "message_start") usage = Field(Field(e, "message"), "usage");
                    if (Str(e, "type") == "content_block_delta" && Str(Field(e, "delta"), "type") == "text_delta")
                        Emit(Str(Field(e, "delta"), "text"));
                    input = Number(usage, "input_tokens") ?? input;
                    output = Number(usage, "output_tokens") ?? output;
                    if (Str(Field(e, "delta"), "stop_reason") == "max_tokens") return result with { Error = Fault.Interrupted };
                    done = Str(e, "type") == "message_stop";
                    break;
                case Vendor.Gemini:
                    var candidate = First(Field(e, "candidates"));
                    if (Field(Field(candidate, "content"), "parts") is { ValueKind: JsonValueKind.Array } parts)
                        foreach (var part in parts.EnumerateArray())
                            if (Field(part, "thought").ValueKind != JsonValueKind.True) Emit(Str(part, "text"));
                    usage = Field(e, "usageMetadata");
                    input = Number(usage, "promptTokenCount") ?? input;
                    output = Number(usage, "candidatesTokenCount") ?? output;
                    if (Str(candidate, "finishReason") is string finish)
                    {
                        if (finish != "STOP") return result with { Error = Fault.Interrupted };
                        done = true;
                    }
                    break;
                default:
                    var choice = First(Field(e, "choices"));
                    var delta = Field(choice, "delta");
                    if (Field(delta, "tool_calls") is { ValueKind: JsonValueKind.Array } calls)
                    {
                        foreach (var call in calls.EnumerateArray())
                        {
                            if (Number(call, "index") != 0) return result with { Error = Fault.Unsupported };
                            var function = Field(call, "function");
                            proposed = Str(function, "name") ?? proposed;
                            arguments.Append(Str(function, "arguments"));
                            if (arguments.Length > 512) return result with { Error = Fault.Malformed };
                        }
                    }
                    Emit(Str(delta, "content"));
                    if (Str(choice, "finish_reason") is "length" or "content_filter") return result with { Error = Fault.Interrupted };
                    input = Number(usage, "prompt_tokens") ?? input;
                    output = Number(usage, "completion_tokens") ?? output;
                    break;
            }
            if (done) break;
        }
        token.ThrowIfCancellationRequested();
        if (done && proposed != null)
        {
            using var args = JsonDocument.Parse(arguments.ToString());
            if (proposed is not ("library" or "theses") || args.RootElement.EnumerateObject().Any()) return result with { Error = Fault.Unsupported };
            return result with { Proposal = new(proposed, "{}"), Usage = new(input, output) };
        }
        return result with { Error = !done ? Fault.Interrupted : chars == 0 ? Fault.Malformed : Fault.None, Usage = new(input, output) };
    }
}
