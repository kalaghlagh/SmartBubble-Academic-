using System.IO;
using System.Text.Json;
using SmartBubble.AI;
using SmartBubble.Desktop;
using SmartBubble.Documents;
using SmartBubble.Domain;
using SmartBubble.Infrastructure;
using Xunit;

public sealed class FoundationTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("StudioTests").FullName;
    Store Open() => new(root);
    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void DocumentRoundTripsWithIdentityDirectionAndProvenance()
    {
        Element[] elements = Enum.GetValues<Kind>().Select(k => new Element(Guid.NewGuid(), k, "بحث", null,
            Direction.Rtl, new("hash", 3, 0.82), "image", 2)).ToArray();
        var doc = new Document(Guid.NewGuid(), new(), [new(Guid.NewGuid(), Kind.Paragraph, Children: elements)], Direction.Rtl);
        var json = JsonSerializer.Serialize(doc);
        var restored = JsonSerializer.Deserialize<Document>(json)!;
        Assert.Equal(json, JsonSerializer.Serialize(restored));
        Assert.Equal(elements, restored.Body.Single().Children);
        Assert.Equal(doc.Id, restored.Id);
    }
    [Fact]
    public void MigrationAndProjectLifecycleSurviveReopen()
    {
        Assert.Empty(Open().Projects());
        var p = new Thesis(Guid.NewGuid(), "أبحاث", "Sub", "Student", "PhD", "Field", "Uni", "Faculty", "Dept", "Supervisor", "2026", "ar", "logo", "template");
        Open().Save(p);
        Assert.Equal(p, Assert.Single(Open().Projects()));
        Open().Save(p with { Title = "Updated" });
        Assert.Equal("Updated", Assert.Single(Open().Projects()).Title);
        Assert.Throws<ArgumentException>(() => Open().Save(p with { Title = " " }));
        Open().Delete(p.Id);
        Assert.Empty(Open().Projects());
    }
    [Fact]
    public async Task LibraryDeduplicatesByBytesAndProtectsOriginal()
    {
        var path = Path.Combine(root, "report.pdf");
        const string contents = "%PDF-1.7\n%%EOF";
        File.WriteAllText(path, contents);
        var (source, added) = await Open().ImportAsync(path, default);
        Assert.True(added);
        var second = path + ".pdf";
        File.Copy(path, second);
        Assert.False((await Open().ImportAsync(second, default)).Added);
        Open().Update(source with { Collection = "Course", Category = "Math", Author = "Author" });
        var saved = Assert.Single(Open().Sources());
        Assert.True(StudioViewModel.Matches("OUR", saved.Title, saved.Collection));
        Assert.Equal("Math", saved.Category);
        var copy = await Open().VerifiedCopyAsync(saved, default);
        File.WriteAllText(copy, "edited");
        Assert.Equal(contents, File.ReadAllText(path));
        Assert.Equal(contents, File.ReadAllText(await Open().VerifiedCopyAsync(saved, default)));
        File.WriteAllText(Path.Combine(root, saved.Hash + ".source"), "modified");
        await Assert.ThrowsAsync<InvalidDataException>(() => Open().VerifiedCopyAsync(saved, default));
    }
    [Theory]
    [InlineData("bad.pdf")]
    [InlineData("bad.exe")]
    [InlineData("bad.docx")]
    [InlineData("bad.jpg")]
    public async Task RefusesMismatches(string name)
    {
        var file = Path.Combine(root, name);
        File.WriteAllText(file, "invalid file content");
        await Assert.ThrowsAsync<InvalidDataException>(() => Open().ImportAsync(file, default));
        Assert.Empty(Open().Sources());
        Assert.Empty(Directory.GetFiles(root, "*.part"));
    }
    [Fact]
    public async Task CancelledImportRollsBack()
    {
        var file = Path.Combine(root, "test.pdf");
        File.WriteAllText(file, "%PDF-1.7\n%%EOF");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Open().ImportAsync(file, new(true)));
        Assert.Empty(Open().Sources());
    }
    [Fact]
    public void SettingsAndNavigation()
    {
        var vm = new StudioViewModel(Open(), new ProviderManager());
        Assert.True(vm.Options.OfflineOnly);
        vm.Configure(new("fr", true));
        Assert.Equal("deux", vm.L("one|deux|ثلاثة"));
        vm.Configure(vm.Options with { Language = "ar" });
        var next = new StudioViewModel(Open(), new ProviderManager());
        Assert.True(next.Rtl && next.Options.Light);
        Assert.Equal("ثلاثة", next.L("one|deux|ثلاثة"));
        foreach (var page in Enum.GetValues<Screen>()) { next.Navigate(page); Assert.Equal(page, next.Page); }
    }
    [Fact]
    public void EditorRejectsOtherOriginsAndCommands()
    {
        const string origin = "https://editor.smartbubble.invalid/index.html", ready = "{\"type\":\"ready\"}";
        Assert.True(EditorBridge.Accept(origin, ready));
        Assert.False(EditorBridge.Accept(origin + ".other", ready));
        Assert.False(EditorBridge.Accept(origin, "{"));
        Assert.False(EditorBridge.Accept(origin, "{\"type\":\"ready\",\"cmd\":1}"));
        Assert.False(EditorBridge.Accept(origin, "{\"type\":\"execute\"}"));
    }
    [Fact]
    public async Task ProvidersFailClosed()
    {
        var provider = new ProviderManager();
        Assert.False(provider.Available);
        await Assert.ThrowsAsync<NotSupportedException>(() => provider.RequestAsync("test", null, default));
    }
    [Fact]
    public void DpapiRoundTrip()
    {
        var id = Guid.NewGuid();
        var vault = new Vault(root);
        var sample = Guid.NewGuid().ToByteArray();
        vault.Save(id, sample);
        Assert.NotEqual(sample, File.ReadAllBytes(Path.Combine(root, id + ".key")));
        Assert.Equal(sample, vault.Read(id));
    }
    [Fact]
    public async Task DocxPreviewReadsTextWithoutFollowingRelationships()
    {
        string file = Path.Combine(root, "text.docx");
        using (var zip = System.IO.Compression.ZipFile.Open(file, System.IO.Compression.ZipArchiveMode.Create))
        {
            zip.CreateEntry("[Content_Types].xml");
            using var writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open());
            writer.Write("<document><p><t>مرحبا</t></p></document>");
        }
        var result = await Open().ImportAsync(file, default);
        Assert.True(result.Added);
        Assert.Equal("مرحبا", TextPreview.Read(await Open().VerifiedCopyAsync(result.Record, default)).Trim());
    }
    [Fact]
    public void FutureSchemaIsRejected()
    {
        using (var db = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(root, "studio.db")};Pooling=False"))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "PRAGMA user_version=99";
            command.ExecuteNonQuery();
        }
        Assert.Throws<InvalidDataException>(() => Open());
    }
}
