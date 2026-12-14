using SmartBubble.Domain;
namespace SmartBubble.Application;

public interface IAcademicStore : IExtractionStore
{
    string StorePicture(byte[] png);
    byte[] Picture(string hash);
    Dependencies DependenciesOf(Source source);
    bool RemoveSource(Source source, Dependencies confirmed);
    string[] PendingCleanup();
    bool RetryCleanup(string hash);
    List<Workspace> Spaces();
    void SaveSpace(Workspace workspace);
    void DeleteSpace(Guid id);
    List<Knowledge> Materials(Guid owner);
    void SaveMaterial(Knowledge material);
    void RemoveMaterial(Guid id);
    AcademicProfile Profile(Guid owner);
    void SaveProfile(AcademicProfile profile);
    Dictionary<Guid, int> SourceCounts();
    string[] Links(Guid owner);
    void Link(Guid owner, string hash, bool add);
    List<Chat> Conversations();
    Guid? ActiveBook { get; set; }
    Outline? Book(Guid id);
    Document? Content(Guid id);
    void SaveBook(Outline book, Document? section = null, Thesis? project = null);
}

public sealed class SectionSession(IAcademicStore store, Outline initial)
{
    public Outline Book { get; private set; } = initial;
    public bool Dirty { get; private set; }
    public void Changed() => Dirty = true;
    public void Persist(Outline next, Func<Document> capture)
    {
        var document = Dirty ? capture() : null;
        if (document != null && document.Id != Book.Current) throw new InvalidDataException();
        store.SaveBook(next, document);
        Book = next; Dirty = false;
    }
}
