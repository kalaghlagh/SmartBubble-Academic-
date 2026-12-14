using System.Text.RegularExpressions;
namespace SmartBubble.Application;

public static partial class Sensitive
{
    [GeneratedRegex(@"(?i)(?:\b(?:sk-|gsk_|AIza|ghp_|xox[baprs]-)[\w-]{10,}|Bearer\s+\S+|(?:api[_ -]?key|password|secret|access[_ -]?token)\s*[:=]\s*\S+|-----BEGIN .*PRIVATE KEY)")]
    private static partial Regex Pattern();
    public static bool Detected(string input) => Pattern().IsMatch(input);
    public static string Redact(string input) => Pattern().Replace(input, "[redacted]");
}
