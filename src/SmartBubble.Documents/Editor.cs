using System.Text.Json;
using SmartBubble.Domain;
using DocumentFormat.OpenXml.Packaging;
namespace SmartBubble.Documents;

public interface IDocxAdapter
{
    Document Read(WordprocessingDocument package);
}
public interface IEditorHost
{
    Task LoadAsync(Document document, CancellationToken token);
}
public static class EditorBridge
{
    // Only a readiness handshake is allowed until an editing protocol exists.
    public static bool Accept(string origin, string json)
    {
        if (origin != "https://editor.smartbubble.invalid/index.html" || json.Length > 256) return false;
        try
        {
            using var value = JsonDocument.Parse(json, new() { MaxDepth = 2 });
            var root = value.RootElement;
            return root.ValueKind == JsonValueKind.Object && root.EnumerateObject().Count() == 1
                && root.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
                && type.GetString() == "ready";
        }
        catch (JsonException) { return false; }
    }
}
