namespace SmartBubble.Application;

public record ToolDescriptor(string Id, string Description, Type InputSchema, Type OutputSchema, string[] Capabilities,
    string Permission, bool ReadOnly, bool Available, bool Approval, bool Cancellation);
public sealed class ToolRegistry(IStore store)
{
    public record ProjectTitle(Guid Id, string Title);
    public record DocumentTitle(string Hash, string Title);
    public ToolDescriptor[] Descriptors => [
        new("theses","List project titles",typeof(void),typeof(ProjectTitle[]),["metadata"],"projects.read",true,true,true,true),
        new("library","List Library titles",typeof(void),typeof(DocumentTitle[]),["metadata"],"library.read",true,true,true,true)];
    public object Read(string id, Func<ToolDescriptor, bool> authorized, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var tool = Descriptors.Single(t => t.Id == id);
        if (!authorized(tool)) throw new UnauthorizedAccessException();
        return id switch
        {
            "theses" => store.Projects().Select(x => new ProjectTitle(x.Id, x.Title)).ToArray(),
            "library" => store.Sources().Select(x => new DocumentTitle(x.Hash, x.Title)).ToArray(),
            _ => throw new NotSupportedException()
        };
    }
}
