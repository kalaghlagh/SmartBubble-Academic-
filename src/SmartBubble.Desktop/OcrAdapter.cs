using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using SmartBubble.Domain;
using SmartBubble.Documents;
using SmartBubble.IPC;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    sealed class OcrAdapter(PageWorker worker, Func<byte[], string> picture) : IPageReader
    {
        public string Revision => "PaddleOCR-VL-1.8@" + OcrModule.Vision + " / PP-DocLayoutV4@" + OcrModule.Layout + " / b13269 / 1.32.0";
        public async Task<PageResult> ReadAsync(string path, Source source, int page, ReadOptions options, CancellationToken token)
        {
            byte[] bytes;
            bool pdf = source.Extension == ".pdf";
            if (pdf)
            {
                var image = await RenderPdf(path, page, 1550, token);
                using var buffer = new MemoryStream(); var codec = new PngBitmapEncoder(); codec.Frames.Add(BitmapFrame.Create(image)); codec.Save(buffer); bytes = buffer.ToArray();
            }
            else
            {
                if (new FileInfo(path).Length > 32000000) throw new InvalidDataException();
                bytes = await File.ReadAllBytesAsync(path, token);
            }
            var response = await worker.Request(bytes, options, token);
            return Parse(response, source, page, pdf) with { DiagnosticJson = options.Diagnostics ? response.GetRawText() : null, Rotation = options.Rotation };
        }
        internal PageResult Parse(JsonElement response, Source source, int page, bool pdf)
        {
            int w = response.GetProperty("size")[0].GetInt32(), h = response.GetProperty("size")[1].GetInt32();
            if (w is < 1 or > 4000 || h is < 1 or > 4000) throw new InvalidDataException();
            var blocks = response.GetProperty("blocks");
            if (blocks.GetArrayLength() is < 1 or > 60) throw new InvalidDataException();
            List<Element> body = []; List<string> warnings = ["OCR · Check reading order, equations and figures against the original. Coordinates refer to the processed raster."];
            foreach (var block in blocks.EnumerateArray())
            {
                int[] xy = block.GetProperty("box").EnumerateArray().Select(x => x.GetInt32()).ToArray();
                if (xy.Length != 4 || xy[0] < 0 || xy[1] < 0 || xy[2] > w || xy[3] > h || xy[0] >= xy[2] || xy[1] >= xy[3]) throw new InvalidDataException();
                var origin = new Origin(source.Hash, page, null, new(xy[0], h - xy[3], xy[2], h - xy[1], "processed-px-bottom-left"));
                var label = block.GetProperty("kind").GetString();
                if (label == null || label.Length > 40) throw new InvalidDataException();
                if (block.TryGetProperty("png", out var image))
                {
                    body.Add(new(Guid.Empty, Kind.Paragraph, Children: [new(Guid.Empty, Kind.Image, ResourceId: picture(image.GetBytesFromBase64()), Width: 320)], Source: origin)); continue;
                }
                string value = block.GetProperty("text").GetString() ?? "";
                if (value.Length is 0 or > 32000) throw new InvalidDataException();
                var d = Intelligence.DirectionOf(value);
                if (label == "table")
                {
                    if (ParseTable(value) is Element table) { body.Add(table with { Source = origin }); continue; }
                    warnings.Add("Check unparsed table markup.");
                }
                bool heading = label is "doc_title" or "paragraph_title";
                Kind kind = label switch { "display_formula" or "inline_formula" => Kind.Equation, "footnote" => Kind.Footnote, _ => Kind.Run };
                if (label == "figure_title" && body.LastOrDefault() is { } prior)
                {
                    if (prior.Kind == Kind.Table && prior.Caption == null) { body[^1] = prior with { Caption = value }; continue; }
                    if (prior.Children is [{ Kind: Kind.Image } img]) { body[^1] = prior with { Children = [img with { Caption = value }] }; continue; }
                }
                body.Add(new(Guid.Empty, heading ? Kind.Heading : Kind.Paragraph, Children: [new(Guid.Empty, kind, value, Direction: d)], Direction: d, Source: origin, Level: heading ? label == "doc_title" ? 1 : 2 : 0));
            }
            var doc = new Document(Guid.Empty, new(w * 25.4 / 72, h * 25.4 / 72), body.ToArray(), body[0].Direction);
            return Intelligence.Stamp(source, new(page, pdf ? InputKind.ScannedPdf : InputKind.Image, doc, warnings.ToArray()), "PaddleOCR-VL 1.8", "ONNX Runtime 1.32.0 + llama.cpp b13269", Revision);
        }
    }
    internal static Element? ParseTable(string value)
    {
        if (value.Length > 32000) return null;
        List<Element> rows = [];
        foreach (string line in Regex.Split(value, @"</tr>|<nl>|\r?\n", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
        {
            if (string.IsNullOrWhiteSpace(line) || line.Trim() is "</table>" or "<table>") continue;
            string[] fields;
            if (line.Contains("<fcel>"))
            {
                if (line.Contains("<lcel>") || line.Contains("<ucel>") || line.Contains("<xcel>")) return null;
                fields = line.Replace("<ecel>", "<fcel>").Split("<fcel>").Skip(1).ToArray();
            }
            else if (line.Contains("<td") || line.Contains("<th"))
            {
                if (line.Contains("span=")) return null;
                fields = Regex.Matches(line, @"<t[hd][^>]*>(.*?)</t[hd]>", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)).Select(m => m.Groups[1].Value).ToArray();
            }
            else return null;
            if (fields.Length is 0 or > 64 || rows.Count > 120) return null;
            rows.Add(new(Guid.Empty, Kind.Row, Children: fields.Select(text =>
            {
                var dir = Intelligence.DirectionOf(text);
                return new Element(Guid.Empty, Kind.Cell, Children: [new(Guid.Empty, Kind.Paragraph, Children: [new(Guid.Empty, Kind.Run, text, Direction: dir)], Direction: dir)], Direction: dir);
            }).ToArray()));
        }
        return rows.Count == 0 || rows.Any(r => r.Children!.Length != rows[0].Children!.Length) ? null : new(Guid.Empty, Kind.Table, Children: rows.ToArray());
    }
}
