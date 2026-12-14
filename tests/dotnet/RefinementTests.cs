using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Microsoft.Data.Sqlite;
using SmartBubble.Application;
using SmartBubble.Desktop;
using SmartBubble.Domain;
using SmartBubble.Infrastructure;
using Xunit;
using Element = SmartBubble.Domain.Element;

public sealed class RefinementTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory().FullName;
    Store Open() => new(root);
    public void Dispose() => Directory.Delete(root, true);
    string Original => Path.Combine(root, "external.pdf");
    async Task<Source> Import(Store store)
    {
        await File.WriteAllTextAsync(Original, "%PDF-1.7\nExternal document\n%%EOF");
        return (await store.ImportAsync(Original, default)).Record;
    }
    [Fact]
    public async Task UnlinkedDeleteNeverRemovesOriginal()
    {
        var db = Open(); var s = await Import(db);
        var bytes = File.ReadAllBytes(Original);
        Assert.True(db.RemoveSource(s, db.DependenciesOf(s)));
        Assert.Empty(Open().Sources()); Assert.Empty(db.PendingCleanup());
        Assert.Equal(bytes, File.ReadAllBytes(Original)); Assert.Empty(Directory.GetFiles(root, "*.source"));
        Assert.False(db.RetryCleanup(s.Hash));
    }
    [Fact]
    public async Task StaleConfirmationCannotRemoveNewLinks()
    {
        var db = Open(); var s = await Import(db);
        var old = db.DependenciesOf(s); var owner = Guid.NewGuid();
        db.SaveSpace(new(owner, true, "Algebra")); db.Link(owner, s.Hash, true);
        Assert.Throws<InvalidOperationException>(() => db.RemoveSource(s, old));
        Assert.Single(Open().Sources()); Assert.Single(db.Links(owner));
        var actual = db.DependenciesOf(s); Assert.Equal(owner, Assert.Single(actual.Owners));
        Assert.True(db.RemoveSource(s, actual)); Assert.Empty(db.Links(owner));
        Assert.Throws<ArgumentException>(() => db.Link(owner, s.Hash, true));
        Assert.Single(db.Spaces());
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LockedArchiveQueuesCleanupAndReimportCancelsIt(bool reimport)
    {
        var db = Open(); var s = await Import(db);
        var path = Path.Combine(root, s.Hash + ".source");
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(db.RemoveSource(s, db.DependenciesOf(s)));
            Assert.Empty(db.Sources()); Assert.Equal(s.Hash, Assert.Single(Open().PendingCleanup()));
        }
        if (reimport) await Import(db);
        Assert.Equal(!reimport, Open().RetryCleanup(s.Hash));
        Assert.Equal(reimport, File.Exists(path)); Assert.True(File.Exists(Original));
        Assert.Empty(Open().PendingCleanup());
        Assert.Throws<InvalidDataException>(() => db.RetryCleanup("../external.pdf"));
    }
    [Fact]
    public async Task SharedPictureSurvivesLibraryRemoval()
    {
        var db = Open();
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII=");
        var path = Path.Combine(root, "photo.png"); await File.WriteAllBytesAsync(path, png);
        var source = (await db.ImportAsync(path, default)).Record;
        var key = db.StorePicture(png); Assert.Equal(key, db.StorePicture(png)); Assert.Equal(source.Hash, key);
        Assert.True(db.RemoveSource(source, db.DependenciesOf(source)));
        Assert.Equal(png, Open().Picture(key)); Assert.Equal(png, File.ReadAllBytes(path));
    }
    [Fact]
    public async Task CopyOfPopulatedVersionThreeMigrates()
    {
        var db = Open(); var source = await Import(db); var book = Outline.Create(Guid.NewGuid());
        book = book.Change(book.Items[0].Id, state: Completion.Done);
        var id = book.Current!.Value; var w = new Workspace(Guid.NewGuid(), false, "Project");
        db.SaveSpace(w); db.Link(w.Id, source.Hash, true);
        db.SaveBook(book, new(id, new(), [new(Guid.NewGuid(), Kind.Paragraph, "Legacy text")]), new(book.Id, "Legacy"));
        var provider = new Provider(Guid.NewGuid(), Vendor.Ollama, "Server", "http://localhost:11434", "local");
        var chat = new Chat(Guid.NewGuid(), w.Id, "", "History"); db.Put(chat); db.Put(provider);
        var copy = Directory.CreateDirectory(Path.Combine(root, "v3")).FullName;
        var path = Path.Combine(copy, "studio.db"); File.Copy(Path.Combine(root, "studio.db"), path);
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open(); using var cmd = connection.CreateCommand();
            cmd.CommandText = "DROP TABLE pictures; DROP TABLE cleanup; PRAGMA user_version=3"; cmd.ExecuteNonQuery();
        }
        var next = new Store(copy);
        Assert.Equal("Legacy text", next.Content(id)!.Body[0].Text);
        Assert.Equal(book.Items, next.Book(book.Id)!.Items); Assert.Equal("Legacy", Assert.Single(next.Projects()).Title);
        Assert.Equal(provider, Assert.Single(next.Providers())); Assert.Equal(chat, Assert.Single(next.Conversations()));
        Assert.Equal(source.Hash, Assert.Single(next.Links(w.Id))); Assert.Empty(next.PendingCleanup());
    }
    static void Sta(Action body)
    {
        Exception? error = null;
        var t = new Thread(() => { try { body(); } catch (Exception e) { error = e; } });
        t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }
    [Fact]
    public void TableSplitsAtCaretAndRestoresFormattedCells() => Sta(() =>
    {
        var original = new Document(Guid.NewGuid(), new(), [new(Guid.NewGuid(), Kind.Paragraph, "BeforeAfter")]);
        var box = DocumentSurface.Load(original, _ => throw new InvalidOperationException());
        var run = (Run)((Paragraph)box.Document.Blocks.FirstBlock!).Inlines.FirstInline!;
        box.CaretPosition = run.ContentStart.GetPositionAtOffset(6)!;
        Assert.Throws<ArgumentException>(() => DocumentSurface.InsertTable(box, 0, 3));
        var table = DocumentSurface.InsertTable(box, 2, 2);
        var cell = table.RowGroups[0].Rows[0].Cells[0];
        ((Paragraph)cell.Blocks.FirstBlock!).Inlines.Add(new Run("مرحبا") { FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.RightToLeft });
        DocumentSurface.Caption(table, "Results");
        var doc = DocumentSurface.Capture(box, original);
        Assert.Equal("Before", doc.Body[0].Children![0].Text);
        Assert.Equal("After", doc.Body[2].Children![0].Text);
        var restored = DocumentSurface.Load(JsonSerializer.Deserialize<Document>(JsonSerializer.Serialize(doc))!, _ => throw new InvalidOperationException());
        var second = DocumentSurface.Capture(restored, doc);
        Assert.Equal(doc.Body[1].Id, Assert.Single(second.Captions()).Target);
        var text = second.Body[1].Children![0].Children![0].Children![0].Children!.Single(x => x.Text == "مرحبا");
        Assert.True(text.Style!.Bold); Assert.Equal(Direction.Rtl, text.Direction);
    });
    [Fact]
    public void TableOperationsRespectMinimumAndUndo() => Sta(() =>
    {
        var box = DocumentSurface.Load(new(Guid.NewGuid(), new(), []), _ => throw new InvalidOperationException());
        var window = new Window { Content = box, Width = 400, Height = 200, ShowInTaskbar = false, ShowActivated = false, Opacity = 0 };
        window.Show(); box.UpdateLayout();
        try
        {
            DocumentSurface.InsertTable(box, 1, 1);
            Assert.False(DocumentSurface.ChangeTable(box, "row-")); Assert.False(DocumentSurface.ChangeTable(box, "col-"));
            Assert.True(DocumentSurface.ChangeTable(box, "row+")); Assert.True(DocumentSurface.ChangeTable(box, "col+"));
            Assert.True(DocumentSurface.ChangeTable(box, "delete")); Assert.Empty(box.Document.Blocks.OfType<Table>());
            box.Undo(); Assert.Single(box.Document.Blocks.OfType<Table>()); box.Redo(); Assert.Empty(box.Document.Blocks.OfType<Table>());
        }
        finally { window.Close(); }
    });
    [Theory]
    [InlineData("https://example.org/a", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("file:///C:/report", false)]
    [InlineData("https://user:secret@example.org", false)]
    public void LinkPolicy(string address, bool ok) => Assert.Equal(ok, DocumentSurface.ValidLink(address));
    [Fact]
    public void CaptionsFollowAssemblyOrder()
    {
        var book = Outline.Create(Guid.NewGuid(), ["First", "Second"]);
        var doc = book.Assemble(id => new(id, new(), [new(Guid.NewGuid(), Kind.Paragraph, Children: [new(Guid.NewGuid(), Kind.Image, Caption: "Figure")]), new(Guid.NewGuid(), Kind.Table, Caption: "Data")]));
        Assert.Equal(new[] { 1, 1, 2, 2 }, doc.Captions().Select(x => x.Number));
    }
}
