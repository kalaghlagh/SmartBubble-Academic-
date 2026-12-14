using System.IO;
using System.Windows.Controls;
using System.Windows.Documents;
using SmartBubble.Domain;
using SmartBubble.Documents;
using DocumentFormat.OpenXml.Packaging;
using W = DocumentFormat.OpenXml.Wordprocessing;
using M = DocumentFormat.OpenXml.Math;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    internal static void SampleWord(string path)
    {
        using var file = WordprocessingDocument.Create(path, DocumentFormat.OpenXml.WordprocessingDocumentType.Document);
        var part = file.AddMainDocumentPart();
        W.Paragraph Line(string text) => new(new W.Run(new W.Text(text)));
        W.TableRow RowOf(params string[] values) => new(values.Select(x => new W.TableCell(Line(x))));
        var table = new W.Table(RowOf("Station", "pH", "Température"), RowOf("Rivière", "7.2", "19 °C"), RowOf("المصب", "7.4", "21 °C"));
        var pic = part.AddImagePart(DocumentFormat.OpenXml.Packaging.ImagePartType.Png);
        using (var stream = pic.GetStream(FileMode.Create, FileAccess.Write)) stream.Write(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII="));
        var drawing = new W.Drawing(new DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline(new DocumentFormat.OpenXml.Drawing.Graphic(new DocumentFormat.OpenXml.Drawing.GraphicData(new DocumentFormat.OpenXml.Drawing.Pictures.Picture(new DocumentFormat.OpenXml.Drawing.Pictures.BlipFill(new DocumentFormat.OpenXml.Drawing.Blip { Embed = part.GetIdOfPart(pic) }))))));
        var body = new W.Body(new W.Paragraph(new W.ParagraphProperties(new W.ParagraphStyleId { Val = "Heading1" }), new W.Run(new W.RunProperties(new W.Bold()), new W.Text("Water quality · Field observations"))),
            Line("La température de l’eau varie selon la station."), Line("قياس درجة حرارة المياه عند المحطة A · ٢١ °C"), table,
            new W.Paragraph(new M.OfficeMath(new M.Run(new M.Text("E = mc²")))), new W.Paragraph(new W.Run(drawing)));
        part.Document = new W.Document(body);
    }
    Task Snapshot(string name) => Capture("../phase3/" + name);
    async Task CheckExtraction()
    {
        Directory.CreateDirectory("artifacts/phase3");
        vm.Configure(new()); vm.Navigate(Screen.Settings);
        await Snapshot("01-settings");
        Modal(UiDocumentIntelligence, RuntimePanel(), width: 820); await Snapshot("02-runtime"); Dismiss();
        string path = Path.GetFullPath("artifacts/phase3/water.docx");
        SampleWord(path); vm.Navigate(Screen.Library);
        await vm.Import(path, default);
        var s = vm.Current!;
        await NativeCheck(); await PagePicker(s, false, false);
        await ProcessPages(s, [1], new(), false);
        var job = data.Lookup(s.Hash) ?? throw new InvalidDataException();
        if (job.State != ExtractionState.Extracted) throw new InvalidDataException(job.State.ToString());
        await Task.Delay(250); await Snapshot("05-review"); var surface = Controls<RichTextBox>(dialog!).Single(); surface.Selection.Select(surface.Document.Blocks.OfType<Table>().Single().ContentStart, surface.Document.Blocks.OfType<Table>().Single().ContentEnd); await Snapshot("08-table"); surface.CaretPosition = surface.Document.ContentEnd; surface.ScrollToEnd(); await Snapshot("09-equation"); Dismiss(); await Snapshot("13-library");
        vm.Configure(vm.Options with { Language = "ar" }); Review(s, job, false); await Task.Delay(250); await Snapshot("06-arabic"); Dismiss();
        vm.Configure(vm.Options with { Language = "fr" }); Review(s, job, false); await Task.Delay(250); await Snapshot("07-french"); Dismiss();
        vm.Configure(new()); ribbonTab = 1; structureOpen = false;
        OpenBook(vm.Projects.Single()); var chapter = session!.Book.Current;
        var other = session.Book.Items.First(x => x.Type == SectionType.Chapter && x.Id != chapter);
        ribbonTab = 1; Switch(o => o with { Current = other.Id });
        await Snapshot("10-insert");
        await ProcessPages(s, [1], new(), true);
        void Put()
        {
            UpdateLayout();
            Controls<Button>(dialog!).Single(b => Equals(b.Content, L(InsertHere))).Command.Execute(null);
            var table = writer!.Document.Blocks.OfType<Table>().Single();
            ((Paragraph)table.RowGroups[0].Rows[1].Cells[0].Blocks.FirstBlock!).Inlines.Add(new Run(" ★"));
            if (!SaveSection()) throw new InvalidDataException();
        }
        Put(); await Snapshot("11-thesis");
        Switch(o => o with { Current = chapter });
        vm.Current = s; vm.Navigate(Screen.Reformat);
        Review(s, job, true); Put(); await Task.Delay(300); await Snapshot("12-compare");
        vm.Navigate(Screen.Agent); vm.Selected.Add(s.Hash); Render(); await Snapshot("14-attachment");
        Review(s, job, false); await Task.Delay(200); Controls<Button>(dialog!).Single(b => Equals(b.Content, L(AsEvidence))).Command.Execute(null); if (!research.Evidence.Contains(s.Hash[..10]) || !research.Evidence.Contains("Température")) throw new InvalidDataException(); research.Evidence = ""; if (!data.RemoveSource(s, data.DependenciesOf(s)) || !File.Exists(path)) throw new InvalidDataException();
        vm.Selected.Clear(); vm.Current = null; vm.Navigate(Screen.Settings);
    }
#if DEBUG
    internal async Task CheckOcr()
    {
        Width = 1300; Height = 720; Corpus();
        var root = Path.GetFullPath("artifacts/ocr");
        using var runtime = new OcrModule(root, root);
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(6));
        await Task.Run(() => runtime.Probe(deadline.Token));
        var input = File.ReadAllBytes("artifacts/phase3/corpus/english.png");
        using (var stop = new CancellationTokenSource())
        {
            var request = runtime.Worker.Request(input, new ReadOptions(), stop.Token);
            await Task.Delay(2800);
            var timer = System.Diagnostics.Stopwatch.StartNew(); stop.Cancel();
            try { await request; throw new InvalidDataException(); }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { File.WriteAllText("artifacts/phase3/cancel-ms.txt", timer.Elapsed.TotalMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        }
        module = runtime; engine = null;
        Modal(UiDocumentIntelligence, RuntimePanel(), width: 820); await Task.Delay(300); await Snapshot("19-qualified-runtime"); Dismiss();
        vm.Navigate(Screen.Library);
        foreach (var (file, number, name) in new[] { ("hybrid.pdf", 4, "15-scan"), ("table.png", 1, "16-ocr-table"), ("formula.png", 1, "17-ocr-equation") })
        {
            var path = Path.GetFullPath("artifacts/phase3/corpus/" + file);
            var source = (await imports.ImportAsync(path, default)).Record;
            var run = ProcessPages(source, [number], new(), false, true);
            await Task.Delay(3000);
            await Snapshot("18-ocr-progress");
            await run;
            var job = data.Lookup(source.Hash) ?? throw new InvalidDataException();
            if (job.State != ExtractionState.Extracted) throw new InvalidDataException();
            var content = job.Pages.Single().Content;
            File.WriteAllText("artifacts/phase3/" + name + ".json", System.Text.Json.JsonSerializer.Serialize(content));
            await Task.Delay(500); await Snapshot(name); Dismiss();
            if (content.Body.Any(b => b.Source?.Page != number) ||
                number == 4 && !string.Join(" ", content.Body.Select(Intelligence.Plain)).Contains("دراسة جودة المياه") ||
                file == "table.png" && Intelligence.Walk(content.Body).Count(b => b.Kind == Kind.Cell) != 9 ||
                file == "formula.png" && !Intelligence.Walk(content.Body).Any(b => b.Kind == Kind.Equation)) throw new InvalidDataException();
            if (!data.RemoveSource(source, data.DependenciesOf(source))) throw new InvalidDataException();
        }
        module = null; engine = null;
    }
#endif
    void VerifyExtracted()
    {
        var book = data.Book(vm.Projects.Single().Id)!;
        var elements = book.Items.Where(i => i.Type == SectionType.Chapter).SelectMany(i => data.Content(i.Id)?.Body ?? []).Where(x => x.Source != null).ToArray();
        if (!Intelligence.Plain(elements.Single(x => x.Kind == Kind.Table)).Contains('★')) throw new InvalidDataException();
        var img = Intelligence.Walk(elements).Single(x => x.Kind == Kind.Image);
        if (data.Picture(img.ResourceId!).Length == 0 || img.Source?.Page != 1) throw new InvalidDataException();
    }
}
