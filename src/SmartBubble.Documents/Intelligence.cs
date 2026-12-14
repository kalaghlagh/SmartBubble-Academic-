using SmartBubble.Domain;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using UglyToad.PdfPig;
namespace SmartBubble.Documents;

public record ReadOptions(ReadMode Mode = ReadMode.Automatic, int Rotation = 0, bool Contrast = false, double Deskew = 0, bool Denoise = false, bool Diagnostics = false);
public interface IPageReader
{
    string Revision { get; }
    Task<PageResult> ReadAsync(string path, Source source, int page, ReadOptions options, CancellationToken token);
}
public record Stage(int Page, int Done, int Total, string Operation);
public sealed class Intelligence(IExtractionStore store, Func<byte[], string> picture, IPageReader? ocr = null, int nativeWorkers = 1)
{
    readonly SemaphoreSlim gate = new(1);
    public const string Version = "udm1-native2-pdfpig0.1.16-openxml3.3";
    public static string Key(Source file, int[] pages, ReadOptions options, string revision) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { file.Hash, file.Extension, pages, options, revision, Version })));
    public static int[] Range(string range, int count)
    {
        if (count is < 1 or > 5000 || range.Length > 10000) throw new FormatException();
        SortedSet<int> result = [];
        foreach (var item in range.Split(','))
        {
            var parts = item.Split('-');
            if (parts.Length > 2 || !int.TryParse(parts[0], out int start) || !int.TryParse(parts[^1], out int end) || start < 1 || end < start || end > count) throw new FormatException();
            for (int i = start; i <= end; i++) result.Add(i);
            if (result.Count > 100) throw new FormatException();
        }
        return result.ToArray();
    }
    public static InputKind Classify(IEnumerable<PageResult> pages)
    {
        var kinds = pages.Select(p => p.Kind).Distinct().ToArray();
        return kinds.Length == 0 ? InputKind.Unsupported : kinds.Length == 1 ? kinds[0] : InputKind.HybridPdf;
    }
    public static Direction DirectionOf(string text)
    {
        foreach (char c in text) if (char.IsLetter(c)) return c is >= '\u0590' and <= '\u08ff' or >= '\ufb50' and <= '\ufeff' ? Direction.Rtl : Direction.Ltr;
        return Direction.Ltr;
    }
    public static IEnumerable<Element> Walk(IEnumerable<Element> items)
    {
        foreach (var item in items) { yield return item; foreach (var child in Walk(item.Children ?? [])) yield return child; }
    }
    public static string Plain(Element item) => item.Kind == Kind.Image ? "" : item.Children == null ? item.Text ?? "" : string.Join(item.Kind switch { Kind.Row => "\t", Kind.Table or Kind.List => "\n", _ => "" }, item.Children.Select(Plain));
    public static PageResult Stamp(Source s, PageResult page, string method, string version, string? revision = null)
    {
        int order = 0;
        Guid Id(int i) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"{s.Hash}/{page.Number}/{method}/{i}"))[..16]);
        Element Map(Element e)
        {
            int n = ++order;
            return e with { Id = Id(n), Source = new(s.Hash, page.Number, e.Source?.Confidence, e.Source?.Box, n, method, version, revision, n.ToString()), Children = e.Children?.Select(Map).ToArray() };
        }
        var doc = page.Content with { Id = Id(0), Body = page.Content.Body.Select(Map).ToArray() };
        return page with { Content = doc, Warnings = page.Warnings.Concat(Validate(doc)).Distinct().ToArray() };
    }
    public static IEnumerable<string> Validate(Document doc)
    {
        if (doc.Body.Length == 0) yield return "No readable content. Check OCR availability.";
        HashSet<(string, Bounds)> seen = [];
        int order = 0;
        foreach (var e in Walk(doc.Body))
        {
            if (e.Source is Origin o)
            {
                if (o.Order <= order) yield return "Check reading order.";
                order = o.Order;
                if (o.Box is Bounds b)
                {
                    if (!(b.Left >= 0 && b.Bottom >= 0 && b.Right > b.Left && b.Top > b.Bottom && b.Right <= doc.Page.WidthMm * 72 / 25.4 + 1 && b.Top <= doc.Page.HeightMm * 72 / 25.4 + 1)) yield return "Check page coordinates.";
                    if (!seen.Add((Plain(e), b))) yield return "Check duplicate block.";
                }
            }
            if (e.Kind == Kind.Image && string.IsNullOrEmpty(e.ResourceId)) yield return "Missing picture.";
            if (e.Kind == Kind.Hyperlink && string.IsNullOrEmpty(e.ResourceId)) yield return "Broken link.";
            if (e.Text is { Length: > 1200 } text && text.Chunk(120).Select(chunk => new string(chunk)).Distinct().Count() < text.Length / 240)
                yield return "Possible repeated output. Compare against the source.";
            if (e.Text?.Contains('�') == true) yield return "Check damaged characters.";
            if (e.Kind == Kind.Paragraph && Plain(e).Length > 0 && DirectionOf(Plain(e)) != e.Direction) yield return "Review mixed text direction.";
            if (e.Kind == Kind.Table && (e.Children is not { Length: > 0 } rows || rows.Any(r => r.Kind != Kind.Row || r.Children == null || r.Children.Any(c => c.Kind != Kind.Cell || c.Columns < 1 || c.Rows < 1 || c.Rows > rows.Length)))) yield return "Invalid table or merged cells.";
            if (e.Kind == Kind.Citation) yield return "Unsupported reference.";
        }
    }
    public Task<Extracted> Run(string path, Source source, int[] pages, ReadOptions options, Action<Stage> progress, CancellationToken ct, bool force = false) => Task.Run(async () =>
    {
        var key = Key(source, pages, options, ocr?.Revision ?? "none");
        List<PageResult> done = [];
        Extracted Save(ExtractionState state, params string[] warnings)
        {
            var result = new Extracted(source.Hash, key, state, done.ToArray(), warnings);
            store.Record(result); return result;
        }
        progress(new(0, 0, pages.Length, "Queued"));
        await gate.WaitAsync(ct);
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 160_000_000 || Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)) != source.Hash) throw new InvalidDataException();
            stream.Position = 0;
            using var pdf = source.Extension == ".pdf" ? PdfDocument.Open(stream) : null;
            if (pages.Length == 0 || !Range(string.Join(",", pages), pdf?.NumberOfPages ?? 1).SequenceEqual(pages)) throw new FormatException();
            if (!force && store.Lookup(source.Hash, key) is { State: ExtractionState.Extracted } cached) { store.Record(cached); return cached; }
            Save(ExtractionState.Processing);
            long size = 0;
            // Independent readers for explicit native batches. Never share a PDF across threads.
            int width = pdf != null && options.Mode == ReadMode.Native ? Math.Clamp(nativeWorkers, 1, 2) : 1;
            foreach (var batch in pages.Chunk(width))
            {
                ct.ThrowIfCancellationRequested();
                PageResult[] parallel = [];
                if (batch.Length > 1)
                {
                    progress(new(batch[0], done.Count, pages.Length, "Reading batch"));
                    parallel = await Task.WhenAll(batch.Select(index => Task.Run(() =>
                    {
                        using var reader = PdfDocument.Open(path);
                        return PdfReader.Page(reader.GetPage(index), source, picture, ct);
                    }, ct)));
                }
                foreach (int n in batch)
                {
                    ct.ThrowIfCancellationRequested();
                    progress(new(n, done.Count, pages.Length, "Reading"));
                    if (GC.GetGCMemoryInfo() is var mem && mem.MemoryLoadBytes > 0 && mem.MemoryLoadBytes > mem.HighMemoryLoadThresholdBytes) throw new InsufficientMemoryException();
                    PageResult page;
                    if (parallel.Length > 0) page = parallel[Array.IndexOf(batch, n)];
                    else if (source.Extension == ".docx") page = WordReader.Read(path, source, picture, ct);
                    else if (pdf != null && options.Mode != ReadMode.Ocr) page = PdfReader.Page(pdf.GetPage(n), source, picture, ct);
                    else page = new(n, pdf == null ? InputKind.Image : InputKind.ScannedPdf, new(Guid.Empty, new(), []), []);
                    bool needs = page.Kind is InputKind.ScannedPdf or InputKind.Image;
                    if (options.Mode == ReadMode.Ocr || needs && options.Mode == ReadMode.Automatic)
                    {
                        if (ocr == null || page.Kind == InputKind.Docx) page = page with { Content = page.Content with { Body = [] }, Warnings = ["OCR unavailable. Use native mode for digital text."] };
                        else
                        {
                            progress(new(n, done.Count, pages.Length, "OCR"));
                            using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            timer.CancelAfter(TimeSpan.FromMinutes(5));
                            try { page = await ocr.ReadAsync(path, source, n, options, timer.Token).WaitAsync(timer.Token); }
                            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new TimeoutException(); }
                        }
                    }
                    else if (needs) page = page with { Warnings = ["No usable native text. OCR required."] };
                    ct.ThrowIfCancellationRequested();
                    if ((size += JsonSerializer.SerializeToUtf8Bytes(page).Length) > 24000000) throw new InvalidDataException();
                    done.Add(page); progress(new(n, done.Count, pages.Length, "Validated"));
                }
            }
            ct.ThrowIfCancellationRequested();
            int good = done.Count(x => x.Content.Body.Length > 0);
            return Save(good == 0 ? ExtractionState.Unsupported : good < pages.Length ? ExtractionState.Partial : ExtractionState.Extracted);
        }
        catch (OperationCanceledException) { return Save(ExtractionState.Cancelled, "Cancelled. Review completed pages only."); }
        catch (Exception ex) when (ex is InsufficientMemoryException or not OutOfMemoryException) { return Save(done.Count > 0 ? ExtractionState.Partial : ExtractionState.Failed, ex.GetType().Name + " — check file, page selection and memory. Missing pages: " + string.Join(",", pages.Except(done.Select(x => x.Number)))); }
        finally { gate.Release(); }
    });
}
