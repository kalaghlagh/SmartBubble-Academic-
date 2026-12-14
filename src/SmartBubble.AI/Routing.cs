using SmartBubble.Application;
using System.Text.RegularExpressions;

namespace SmartBubble.AI;

public static class Endpoints
{
    public static string Default(Vendor kind) => kind switch
    {
        Vendor.OpenAI => "https://api.openai.com/v1",
        Vendor.Anthropic => "https://api.anthropic.com/v1",
        Vendor.Gemini => "https://generativelanguage.googleapis.com/v1beta",
        Vendor.Groq => "https://api.groq.com/openai/v1",
        Vendor.DeepSeek => "https://api.deepseek.com",
        Vendor.OpenRouter => "https://openrouter.ai/api/v1",
        Vendor.Ollama => "http://127.0.0.1:11434/v1",
        Vendor.LMStudio => "http://127.0.0.1:1234/v1",
        _ => ""
    };
    public static bool ValidModel(string id) => id.Length is > 0 and <= 200 && Regex.IsMatch(id, @"^[a-zA-Z0-9][a-zA-Z0-9_./:@+-]*\z") && !id.Contains("..") && !Sensitive.Detected(id);
    public static bool Valid(Provider p)
    {
        if (!Enum.IsDefined(p.Kind) || p.Id == Guid.Empty || string.IsNullOrWhiteSpace(p.Name) || p.Name.Length > 80 ||
            p.TimeoutSeconds is < 1 or > 600 || p.OutputTokens is < 1 or > 65536 || p.Priority < 0 ||
            p.Temperature is double t && (!double.IsFinite(t) || t is < 0 or > 2) ||
            p.Model != "" && !ValidModel(p.Model) || Sensitive.Detected(p.Endpoint + " " + p.Name)) return false;
        if (!Uri.TryCreate(p.Endpoint, UriKind.Absolute, out var u) || u.UserInfo != "" || u.Query != "" || u.Fragment != "" ||
            p.Endpoint.Contains('\\') || u.Host == "" || u.AbsolutePath.Contains('%')) return false;
        if (p.Local) return u.Scheme is "http" or "https" && u.Host is "127.0.0.1" or "[::1]" or "localhost";
        return u.Scheme == "https" && !u.IsLoopback && (p.Kind == Vendor.Compatible || p.Endpoint == Default(p.Kind));
    }
}
public sealed class Router : IProviderRouter
{
    public IEnumerable<Provider> Route(Provider[] profiles, Routing routing, Generation generation)
    {
        var first = profiles.SingleOrDefault(p => p.Enabled && p.Id == (generation.Provider ?? routing.Default));
        if (first == null) yield break;
        yield return first with { Model = generation.Model ?? first.Model };
        if (!routing.Automatic || generation.Test) yield break;
        foreach (var p in profiles.Where(p => p.Enabled && p.Id != first.Id && p.Priority > 0 && p.Model != "")
            .OrderBy(p => p.Priority).ThenBy(p => p.Id))
            if (!generation.LocalOnly || p.Local) yield return p;
    }
}
