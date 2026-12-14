using System.IO;
using System.Text.Json;
using SmartBubble.Desktop;
using SmartBubble.Documents;
using SmartBubble.Domain;
using SmartBubble.Infrastructure;
using UglyToad.PdfPig.Writer;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Core;
using Xunit;
using Microsoft.Data.Sqlite;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;
public class IntelligenceTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory().FullName;
    readonly Store db;
    public IntelligenceTests() { db = new(root); }
    [Fact]
    public void DamagedRecognitionIsFlaggedWithoutRewriting()
    {
        var body = new Element(Guid.NewGuid(), Kind.Run, "a�b");
        var doc = new Document(Guid.NewGuid(), new(), [body]);
        Assert.Contains("Check damaged characters.", Intelligence.Validate(doc));
        Assert.Equal("a�b", Intelligence.Plain(body));
    }
    public void Dispose() => Directory.Delete(root, true);
    string Word => Path.Combine(root, "source.docx");
    string Pdf => Path.Combine(root, "article.pdf");
    async Task<Source> Article()
    {
        var pdf = new PdfDocumentBuilder();
        var font = pdf.AddTrueTypeFont(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf")));
        var p = pdf.AddPage(610, 800);
        for (int i = 0; i < 5; i++)
        {
            p.AddText("Left column sample " + i, 12, new PdfPoint(42, 720 - i * 17), font);
            p.AddText("Right column station " + i, 12, new PdfPoint(340, 720 - i * 17), font);
        }
        pdf.AddPage(610, 800);
        pdf.AddPage(610, 800).AddText("Mesure de la température", 12, new PdfPoint(55, 400), font);
        File.WriteAllBytes(Pdf, pdf.Build()); return (await db.ImportAsync(Pdf, default)).Record;
    }
    async Task<Source> Sample()
    {
        Shell.SampleWord(Word);
        using (var doc = WordprocessingDocument.Open(Word, true))
        {
            var row = doc.MainDocumentPart!.Document.Descendants<W.TableRow>().First();
            row.Elements<W.TableCell>().Last().Remove();
            row.Elements<W.TableCell>().First().PrependChild(new W.TableCellProperties(new W.GridSpan { Val = 2 }));
        }
        return (await db.ImportAsync(Word, default)).Record;
    }
    Task<Extracted> Read(Source s, int[] pages, IPageReader? worker = null, CancellationToken token = default) => new Intelligence(db, db.StorePicture, worker).Run(s.Extension == ".pdf" ? Pdf : Word, s, pages, new(), _ => { }, token);
    [Fact]
    public async Task ParallelNativeKeepsPageOrder()
    {
        var source = await Article();
        var result = await new Intelligence(db, db.StorePicture, null, 2).Run(Pdf, source, [1, 2, 3], new(ReadMode.Native), _ => { }, default);
        Assert.Equal(new[] { 1, 2, 3 }, result.Pages.Select(x => x.Number));
        Assert.Equal(ExtractionState.Partial, result.State);
        Assert.NotEqual(Intelligence.Key(source, [1], new(), "r"), Intelligence.Key(source, [1], new(Diagnostics: true), "r"));
    }
    [Fact]
    public async Task HybridRoutingAndReadingOrder()
    {
        var result = await Read(await Article(), [1, 2, 3]);
        Assert.Equal(ExtractionState.Partial, result.State);
        Assert.Equal(InputKind.HybridPdf, Intelligence.Classify(result.Pages));
        Assert.Equal(InputKind.ScannedPdf, result.Pages[1].Kind);
        Assert.Equal(2, result.Pages[0].Columns);
        var body = result.Pages[0].Content.Body;
        string text = string.Join(" ", body.Select(Intelligence.Plain));
        Assert.True(text.Contains("Left column sample 4") && text.IndexOf("sample 4") < text.IndexOf("Right column"), text);
        Assert.All(body, b => Assert.NotNull(b.Source!.Box));
        Assert.Contains("température", Intelligence.Plain(result.Pages[2].Content.Body.First()));
    }
    [Fact]
    public async Task WordPreservesStructureAndSource()
    {
        var s = await Sample(); var original = File.ReadAllBytes(Word);
        var x = await Read(s, [1]); var doc = Assert.Single(x.Pages).Content;
        var nodes = Intelligence.Walk(doc.Body).ToArray();
        Assert.All(nodes, n => Assert.Equal(s.Hash, n.Source!.DocumentHash));
        Assert.Contains(nodes, n => n.Kind == Kind.Cell && n.Columns == 2);
        Assert.Contains(nodes, n => n.Kind == Kind.Equation && n.Text == "E = mc²");
        Assert.Contains(nodes, n => n.Kind == Kind.Run && n.Style!.Bold);
        Assert.Contains(nodes, n => n.Text == "قياس درجة حرارة المياه عند المحطة A · ٢١ °C" && n.Direction == Direction.Rtl);
        Assert.Contains(nodes, n => n.Text == "La température de l’eau varie selon la station.");
        var img = nodes.Single(n => n.Kind == Kind.Image);
        Assert.NotEmpty(new Store(root).Picture(img.ResourceId!));
        Assert.Equal(original, File.ReadAllBytes(Word));
        Assert.Equal(JsonSerializer.Serialize(doc), JsonSerializer.Serialize(JsonSerializer.Deserialize<Document>(JsonSerializer.Serialize(doc))));
    }
    [Fact]
    public async Task CacheIsScopedAndRemovedWithRecord()
    {
        var s = await Sample(); var x = await Read(s, [1]);
        Assert.Equal(ExtractionState.Extracted, new Store(root).Status(s.Hash));
        Assert.NotNull(db.Lookup(s.Hash, x.Key)); Assert.Null(db.Lookup(s.Hash, Intelligence.Key(s, [1], new(ReadMode.Native), "none")));
        Assert.NotEqual(x.Key, Intelligence.Key(s, [1], new(), "other"));
        Assert.True(db.RemoveSource(s, db.DependenciesOf(s))); Assert.Null(db.Lookup(s.Hash)); Assert.True(File.Exists(Word));
    }
    [Fact]
    public async Task SchemaFourSurvivesUpgrade()
    {
        var s = await Sample();
        using (var cn = new SqliteConnection($"Data Source={root}/studio.db;Pooling=False"))
        {
            cn.Open(); using var cmd = cn.CreateCommand(); cmd.CommandText = "DROP TABLE extraction;PRAGMA user_version=4"; cmd.ExecuteNonQuery();
        }
        var updated = new Store(root); Assert.Equal(s, Assert.Single(updated.Sources())); Assert.Equal(ExtractionState.NotExtracted, updated.Status(s.Hash));
    }
    [Fact]
    public async Task CancelStopsBeforeNextPage()
    {
        var s = await Article(); using var c = new CancellationTokenSource();
        var job = await new Intelligence(db, db.StorePicture).Run(Pdf, s, [1, 2], new(), p => { if (p.Done == 1) c.Cancel(); }, c.Token);
        Assert.Equal(ExtractionState.Cancelled, job.State); Assert.Single(job.Pages);
    }
    sealed class Fault(Exception error) : IPageReader
    {
        public string Revision => "fixture";
        public Task<PageResult> ReadAsync(string path, Source s, int page, ReadOptions options, CancellationToken ct) => Task.FromException<PageResult>(error);
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task WorkerFailureIsBounded(int input)
    {
        Exception exception = input switch { 0 => new TimeoutException(), 1 => new InsufficientMemoryException(), _ => new IOException("sensitive") };
        var x = await Read(await Article(), [2], new Fault(exception));
        Assert.Equal(ExtractionState.Failed, x.State); Assert.StartsWith(exception.GetType().Name, x.Warnings.Single()); Assert.DoesNotContain("sensitive", x.Warnings.Single());
    }
    [Fact]
    public async Task UnavailableOcrNeverInventsText()
    {
        var x = await Read(await Article(), [2]); Assert.Equal(ExtractionState.Unsupported, x.State); Assert.Empty(x.Pages.Single().Content.Body);
    }
    [Fact]
    public async Task ChangedSourceNeverUsesCachedOutput()
    {
        var s = await Sample(); await Read(s, [1]); File.AppendAllText(Word, "changed"); Assert.Equal(ExtractionState.Failed, (await Read(s, [1])).State);
    }
    [Theory]
    [InlineData("0")]
    [InlineData("2-1")]
    [InlineData("1-101")]
    [InlineData("../1")]
    [InlineData("2147483647")]
    public void BadRange(string value) => Assert.Throws<FormatException>(() => Intelligence.Range(value, 120));
    [Fact] public void RangeIsOrderedAndDistinct() => Assert.Equal(new[] { 1, 3, 4 }, Intelligence.Range("3-4,1,3", 4));
    [Fact]
    public void ValidatorRejectsBadGeometryAndCells()
    {
        var e = new Element(Guid.NewGuid(), Kind.Table, Children: [new(Guid.Empty, Kind.Row, Children: [new(Guid.Empty, Kind.Cell, Columns: -1)])], Source: new("source", 1, null, new(-1, 2, 0, 0)));
        Assert.True(Intelligence.Validate(new(Guid.Empty, new(), [e])).Count() >= 3);
    }

    [Fact]
    public async Task AlignedNumericPdfPreservesTableCells()
    {
        var pdf = new PdfDocumentBuilder(); var font = pdf.AddStandard14Font(Standard14Font.Helvetica);
        var p = pdf.AddPage(610, 800);
        string[] values = ["Site", "pH", "Temp", "A", "7.1", "20", "B", "7.3", "21"];
        for (int i = 0; i < values.Length; i++) p.AddText(values[i], 12, new PdfPoint(50 + (i % 3) * 140, 750 - 24 * (i / 3)), font);
        File.WriteAllBytes(Pdf, pdf.Build());
        var s = (await db.ImportAsync(Pdf, default)).Record;
        var job = await Read(s, [1]);
        var table = Assert.Single(Assert.Single(job.Pages).Content.Body);
        Assert.Equal(Kind.Table, table.Kind);
        Assert.Equal(values, table.Children!.SelectMany(r => r.Children!.Select(Intelligence.Plain)));
    }
    [Fact]
    public void OcrTableHandlesMalformedResults()
    {
        var result = Shell.ParseTable("<fcel>Site<fcel>pH<nl><fcel>A<fcel>7<nl>");
        Assert.Equal(2, result!.Children!.Length); Assert.Null(Shell.ParseTable("<fcel>one<nl><fcel>two<fcel>three"));
        Assert.Null(Shell.ParseTable("<script>alert(1)</script>"));
    }
    [Fact]
    public async Task SourceIsolationAndInterruptedJob()
    {
        var s = await Sample(); var other = await Article();
        db.Record(new(s.Hash, "pending", ExtractionState.Processing, [], []));
        var next = new Store(root);
        Assert.Equal(ExtractionState.Cancelled, next.Status(s.Hash));
        Assert.Equal(ExtractionState.NotExtracted, next.Status(other.Hash));
        Assert.Equal(ExtractionState.Cancelled, next.Lookup(s.Hash)!.State);
        next.ClearExtractions(); Assert.True(File.Exists(Word)); Assert.Null(next.Lookup(s.Hash));
    }
    [Fact]
    public async Task ForcedOcrDoesNotPretendNativeSucceeded()
    {
        var s = await Article(); var x = await new Intelligence(db, db.StorePicture).Run(Pdf, s, [1], new(ReadMode.Ocr), _ => { }, default);
        Assert.Equal(ExtractionState.Unsupported, x.State); Assert.Empty(x.Pages.Single().Content.Body);
    }
    [Fact]
    public async Task ActiveCancellationPreservesOtherPages()
    {
        var s = await Article(); using var c = new CancellationTokenSource();
        var task = new Intelligence(db, db.StorePicture, new WaitForStop()).Run(Pdf, s, [1, 2], new(), p => { if (p.Operation == "OCR") c.Cancel(); }, c.Token);
        var x = await task.WaitAsync(TimeSpan.FromSeconds(8));
        Assert.Equal(ExtractionState.Cancelled, x.State); Assert.Single(x.Pages);
    }
    sealed class WaitForStop : IPageReader
    {
        public string Revision => "fixture-delay";
        public async Task<PageResult> ReadAsync(string path, Source s, int page, ReadOptions options, CancellationToken ct)
        {
            await Task.Delay(Timeout.Infinite, ct); throw new InvalidOperationException();
        }
    }
}
