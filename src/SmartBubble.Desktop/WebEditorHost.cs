using Microsoft.Web.WebView2.Core;
using SmartBubble.Documents;
using SmartBubble.Domain;

namespace SmartBubble.Desktop;

// An adapter for a future trusted local editor. Phase 1 does not instantiate a browser.
public sealed class WebEditorHost : IEditorHost
{
    public bool Accept(CoreWebView2WebMessageReceivedEventArgs message) =>
        EditorBridge.Accept(message.Source, message.WebMessageAsJson);
    public Task LoadAsync(Document document, CancellationToken token) =>
        Task.FromException(new NotSupportedException("Editing is disabled."));
}
