using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using DocumentFormat.OpenXml.Packaging;
using SmartBubble.Domain;
namespace SmartBubble.Documents;

static class WordReader
{
    static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main", R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static string? Val(this XElement? el, string name = "val") => el?.Attribute(W + name)?.Value;
    static int Num(string? text, int fallback = 0) => int.TryParse(text, out int n) ? n : fallback;
    static bool Flag(XElement? el) => el != null && el.Val() is not ("0" or "false" or "off");
    static XElement Xml(OpenXmlPart part)
    {
        using var stream = part.GetStream(FileMode.Open, FileAccess.Read);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 8000000 });
        return XElement.Load(reader);
    }
    public static PageResult Read(string path, Source source, Func<byte[], string> picture, CancellationToken ct)
    {
        using (var zip = ZipFile.OpenRead(path))
        {
            if (zip.Entries.Count > 1500 || zip.Entries.Sum(e => e.Length) > 64000000 || zip.Entries.Any(e => e.Length > 16000000 || e.FullName.Contains("..") || e.FullName.Contains('\\') || e.FullName.StartsWith('/') || e.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException();
        }
        using var pkg = WordprocessingDocument.Open(path, false, new OpenSettings { MaxCharactersInPart = 8000000 });
        var part = pkg.MainDocumentPart ?? throw new InvalidDataException();
        var body = Xml(part).Element(W + "body") ?? throw new InvalidDataException();
        var notes = part.FootnotesPart is { } fp ? Xml(fp) : null;
        var nums = part.NumberingDefinitionsPart is { } np ? Xml(np) : null;
        var warnings = new HashSet<string> { "Flow document. Page 1 represents the entire DOCX." };
        int count = 0;
        IEnumerable<Element> Inline(XElement p, Direction d)
        {
            foreach (var child in p.Elements())
            {
                ct.ThrowIfCancellationRequested();
                if (child.Name.LocalName is "oMath" or "oMathPara")
                {
                    yield return new(Guid.Empty, Kind.Equation, child.Value, Direction: d);
                    warnings.Add("Review linearized Office equations."); continue;
                }
                if (child.Name == W + "hyperlink")
                {
                    var uri = part.HyperlinkRelationships.FirstOrDefault(x => x.Id == child.Attribute(R + "id")?.Value)?.Uri;
                    if (uri is { IsAbsoluteUri: true } && uri.Scheme is "http" or "https" && uri.UserInfo == "") yield return new(Guid.Empty, Kind.Hyperlink, child.Value, ResourceId: uri.AbsoluteUri);
                    else { warnings.Add("Unresolved hyperlink kept as text."); yield return new(Guid.Empty, Kind.Run, child.Value); }
                    continue;
                }
                if (child.Name != W + "r") { if (child.Value.Trim().Length > 0) { warnings.Add("Check unsupported inline formatting."); yield return new(Guid.Empty, Kind.Run, child.Value, Direction: d); } continue; }
                var props = child.Element(W + "rPr");
                bool On(string k) => Flag(props?.Element(W + k));
                var name = props?.Element(W + "rFonts").Val("ascii");
                var font = name is { Length: > 0 and < 80 } && name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-') ? name : "Times New Roman";
                var ink = props?.Element(W + "color").Val();
                var style = new Typography(font, Math.Clamp(Num(props?.Element(W + "sz").Val(), 24) * 2d / 3, 5, 120), On("b"), On("i"), On("u"), On("strike"), ink is { Length: 6 } && ink.All(Uri.IsHexDigit) ? "#" + ink : null);
                foreach (var item in child.Elements())
                {
                    switch (item.Name.LocalName)
                    {
                        case "t":
                        case "tab":
                        case "cr":
                            yield return new(Guid.Empty, Kind.Run, item.Name.LocalName switch { "tab" => "\t", "cr" => "\n", _ => item.Value }, Direction: On("rtl") ? Direction.Rtl : d, Style: style); break;
                        case "br": yield return item.Val("type") == "page" ? new(Guid.Empty, Kind.PageBreak) : new(Guid.Empty, Kind.Run, "\n"); break;
                        case "footnoteReference":
                            var note = notes?.Elements().FirstOrDefault(n => n.Val("id") == item.Val("id"));
                            if (note == null) warnings.Add("Missing footnote.");
                            yield return new(Guid.Empty, Kind.Footnote, note?.Value ?? ""); break;
                        case "drawing":
                        case "pict":
                            string? id = item.Descendants().Attributes(R + "embed").FirstOrDefault()?.Value ?? item.Descendants().Attributes(R + "id").FirstOrDefault()?.Value;
                            string? hash = null;
                            if (id != null && part.Parts.FirstOrDefault(x => x.RelationshipId == id).OpenXmlPart is ImagePart img)
                            {
                                using var file = img.GetStream(FileMode.Open, FileAccess.Read); using var bytes = new MemoryStream(); file.CopyTo(bytes);
                                try { hash = picture(bytes.ToArray()); } catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or FormatException) { warnings.Add("Picture format unavailable."); }
                            }
                            if (hash != null) yield return new(Guid.Empty, Kind.Image, ResourceId: hash, Width: 300); else warnings.Add("Missing embedded image."); break;
                    }
                }
            }
        }
        IEnumerable<Element> Blocks(XElement parent, int depth)
        {
            if (depth > 5) throw new InvalidDataException();
            foreach (var p in parent.Elements())
            {
                ct.ThrowIfCancellationRequested();
                if (++count > 6000) throw new InvalidDataException();
                if (p.Name == W + "tbl")
                {
                    List<Element> rows = []; Dictionary<int, (int row, int col)> spans = [];
                    foreach (var row in p.Elements(W + "tr"))
                    {
                        List<Element> cells = []; int column = 0;
                        foreach (var cell in row.Elements(W + "tc"))
                        {
                            var prop = cell.Element(W + "tcPr"); int width = Num(prop?.Element(W + "gridSpan").Val(), 1);
                            if (width is < 1 or > 64 || column + width > 128) throw new InvalidDataException();
                            var merge = prop?.Element(W + "vMerge");
                            if (merge != null && merge.Val() != "restart" && spans.TryGetValue(column, out var start))
                            {
                                var list = rows[start.row].Children!; var old = list[start.col];
                                list[start.col] = old with { Rows = old.Rows + 1, Children = old.Children!.Concat(Blocks(cell, depth + 1).Where(x => x.Children?.Length > 0)).ToArray() };
                            }
                            else
                            {
                                spans.Remove(column);
                                if (merge?.Val() == "restart") spans[column] = (rows.Count, cells.Count);
                                else if (merge != null) warnings.Add("Invalid vertical merge.");
                                var contents = Blocks(cell, depth + 1).ToArray();
                                cells.Add(new(Guid.Empty, Kind.Cell, Children: contents, Direction: Intelligence.DirectionOf(cell.Value), Columns: width));
                            }
                            column += width;
                        }
                        rows.Add(new(Guid.Empty, Kind.Row, Children: cells.ToArray()));
                    }
                    if (rows.Count > 0) yield return new(Guid.Empty, Kind.Table, Children: rows.ToArray(), Direction: Flag(p.Element(W + "tblPr")?.Element(W + "bidiVisual")) ? Direction.Rtl : Intelligence.DirectionOf(p.Value));
                    continue;
                }
                if (p.Name != W + "p") { if (p.Name != W + "sectPr") warnings.Add("Unsupported block. Review original."); continue; }
                var pr = p.Element(W + "pPr");
                var dir = Flag(pr?.Element(W + "bidi")) ? Direction.Rtl : Intelligence.DirectionOf(p.Value);
                var style = pr?.Element(W + "pStyle").Val() ?? "";
                int level = style.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) ? Math.Clamp(Num(style[7..], 1), 1, 9) : style == "Title" ? 1 : Math.Clamp(Num(pr?.Element(W + "outlineLvl").Val(), -1) + 1, 0, 9);
                var runs = Inline(p, dir).ToList();
                if (pr?.Element(W + "sectPr") != null) runs.Add(new(Guid.Empty, Kind.SectionBreak));
                var align = pr?.Element(W + "jc").Val() switch { "both" => "Justify", "center" => "Center", "right" => "Right", "left" => "Left", _ => dir == Direction.Rtl ? "Right" : "Left" };
                var para = new Element(Guid.Empty, level > 0 ? Kind.Heading : Kind.Paragraph, Children: runs.ToArray(), Direction: dir, Level: level, Style: new(Align: align, Indent: Math.Clamp(Num(pr?.Element(W + "ind").Val("left")) / 15d, 0, 300), Spacing: Math.Clamp(Num(pr?.Element(W + "spacing").Val("after"), 120) / 15d, 0, 200)));
                if (pr?.Element(W + "numPr") is { } numbering)
                {
                    var id = numbering.Element(W + "numId").Val();
                    var abs = nums?.Elements(W + "num").FirstOrDefault(x => x.Val("numId") == id)?.Element(W + "abstractNumId").Val();
                    var def = nums?.Elements(W + "abstractNum").FirstOrDefault(x => x.Val("abstractNumId") == abs)?.Elements(W + "lvl").FirstOrDefault(x => x.Val("ilvl") == numbering.Element(W + "ilvl").Val());
                    para = new(Guid.Empty, Kind.List, def?.Element(W + "numFmt").Val() == "bullet" ? "Disc" : "Decimal", [new(Guid.Empty, Kind.ListItem, Children: [para])], dir, Level: Math.Clamp(Num(def?.Element(W + "start").Val(), 1), 1, 100000));
                }
                yield return para;
            }
        }
        var size = body.Descendants(W + "pgSz").LastOrDefault();
        var geom = new Geometry(Num(size.Val("w"), 11906) * 25.4 / 1440, Num(size.Val("h"), 16838) * 25.4 / 1440, Num(body.Descendants(W + "pgMar").LastOrDefault().Val("left"), 1440) * 25.4 / 1440);
        var settings = new PageSettings(string.Join("\n", part.HeaderParts.Select(x => Xml(x).Value)), string.Join("\n", part.FooterParts.Select(x => Xml(x).Value)));
        var doc = new Document(Guid.Empty, geom, Blocks(body, 0).ToArray(), Intelligence.DirectionOf(body.Value), Settings: settings);
        return Intelligence.Stamp(source, new(1, InputKind.Docx, doc, warnings.ToArray()), "DOCX", "Open XML SDK 3.3");
    }
}
