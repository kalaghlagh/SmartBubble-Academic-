using SmartBubble.Domain;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
namespace SmartBubble.Documents;

static class PdfReader
{
    static Bounds Box(PdfRectangle r) => new(r.Left, r.Bottom, r.Right, r.Top);
    static string SafeFont(string? name) => new string((name ?? "").Split('+').Last().Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-').Take(80).ToArray()) is { Length: > 0 } f ? f : "Times New Roman";
    // Accept a grid only when consecutive baselines share wide, repeated gutters
    // and numeric data. Leave weaker candidates in the reading-order resolver.
    static Element? Grid(Word[] words, Source s, int page, out HashSet<Word> taken)
    {
        taken = [];
        var lines = words.GroupBy(w => Math.Round(w.Letters[0].Location.Y)).OrderByDescending(g => g.Key)
            .Select(g => g.OrderBy(w => w.BoundingBox.Left).ToArray()).ToArray();
        var grid = new List<Word[]>();
        foreach (var line in lines)
        {
            bool aligned = line.Length is >= 3 and <= 16 && line.Zip(line.Skip(1)).All(pair => pair.Second.BoundingBox.Left - pair.First.BoundingBox.Right > 12);
            if (!aligned || grid.Count > 0 && (grid[0].Length != line.Length || grid[0].Zip(line).Any(pair => Math.Abs(pair.First.BoundingBox.Left - pair.Second.BoundingBox.Left) > 4) || grid[^1][0].BoundingBox.Bottom - line[0].BoundingBox.Top > 30))
            {
                if (grid.Count >= 3) break;
                grid.Clear();
            }
            if (aligned) grid.Add(line);
        }
        if (grid.Count is < 3 or > 100 || grid.Skip(1).Any(line => line.Count(w => w.Text.Any(char.IsDigit)) < 2)) return null;
        taken = grid.SelectMany(l => l).ToHashSet();
        var bounds = new Bounds(taken.Min(w => w.BoundingBox.Left), taken.Min(w => w.BoundingBox.Bottom), taken.Max(w => w.BoundingBox.Right), taken.Max(w => w.BoundingBox.Top));
        Element Cell(Word w)
        {
            var d = Intelligence.DirectionOf(w.Text);
            return new(Guid.Empty, Kind.Cell, Children: [new(Guid.Empty, Kind.Paragraph, Children: [new(Guid.Empty, Kind.Run, w.Text, Direction: d)], Direction: d)], Direction: d, Source: new(s.Hash, page, null, Box(w.BoundingBox)));
        }
        return new(Guid.Empty, Kind.Table, Children: grid.Select(row => new Element(Guid.Empty, Kind.Row, Children: row.Select(Cell).ToArray())).ToArray(), Source: new(s.Hash, page, null, bounds));
    }
    public static PageResult Page(Page p, Source s, Func<byte[], string> picture, CancellationToken token)
    {
        var geom = new Geometry(p.Width * 25.4 / 72, p.Height * 25.4 / 72);
        if (p.Letters.Count > 50000 || p.NumberOfImages > 256) throw new InvalidDataException();
        var letters = p.Letters.DistinctBy(l => (l.Value, Math.Round(l.Location.X, 1), Math.Round(l.Location.Y, 1))).ToArray();
        string raw = string.Concat(letters.Select(x => x.Value));
        int valid = raw.Count(char.IsLetterOrDigit);
        if (valid == 0 || raw.Count(c => c == '�' || char.IsControl(c) && !char.IsWhiteSpace(c)) > valid / 5 || valid < 8 && p.NumberOfImages > 0)
            return new(p.Number, InputKind.ScannedPdf, new(Guid.Empty, geom, []), ["Empty or unreliable text layer."], p.Rotation.Value, Images: p.NumberOfImages);
        token.ThrowIfCancellationRequested();
        var words = NearestNeighbourWordExtractor.Instance.GetWords(letters).ToArray();
        var table = Grid(words, s, p.Number, out var taken);
        var blocks = RecursiveXYCut.Instance.GetBlocks(words.Where(w => !taken.Contains(w)).ToList());
        var ordered = UnsupervisedReadingOrderDetector.Instance.Get(blocks).ToList();
        bool columns = ordered.Any(a => ordered.Any(b => a.BoundingBox.Right + 16 < b.BoundingBox.Left && a.BoundingBox.Top > b.BoundingBox.Bottom && a.BoundingBox.Bottom < b.BoundingBox.Top));
        var dir = Intelligence.DirectionOf(raw);
        List<string> warnings = [];
        if (columns) warnings.Add("Check column order and possible tables.");
        if (raw.Any(c => c is >= '\u0600' and <= '\u06ff')) warnings.Add("Check PDF glyph order against the original Arabic.");
        if (letters.Length != p.Letters.Count) warnings.Add("Overlapping text removed.");
        var links = p.GetHyperlinks().Where(h => Uri.TryCreate(h.Uri, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && u.UserInfo == "").ToArray();
        double normal = letters.OrderBy(l => l.PointSize).ElementAt(letters.Length / 2).PointSize;
        List<Element> body = [];
        foreach (var block in ordered)
        {
            token.ThrowIfCancellationRequested();
            var first = block.TextLines.First().Words.First().Letters.First();
            var d = Intelligence.DirectionOf(block.Text);
            string text = d == Direction.Rtl ? string.Concat(letters.Where(l => l.Location.X >= block.BoundingBox.Left - 1 && l.Location.X <= block.BoundingBox.Right + 1 && l.Location.Y >= block.BoundingBox.Bottom - 2 && l.Location.Y <= block.BoundingBox.Top + 1).Select(l => l.Value)).Trim() : block.Text;
            if (text.Length == 0) text = block.Text;
            var font = SafeFont(first.FontName);
            var style = new Typography(font, Math.Clamp(first.PointSize * 4 / 3, 6, 96), font.Contains("Bold"), font.Contains("Italic"));
            bool heading = first.PointSize > normal * 1.18 && text.Length < 180;
            var link = links.FirstOrDefault(x => x.Text == text);
            Element run = new(Guid.Empty, link == null ? Kind.Run : Kind.Hyperlink, text, Direction: d, ResourceId: link?.Uri, Style: style);
            var element = new Element(Guid.Empty, heading ? Kind.Heading : Kind.Paragraph, Children: [run], Direction: d, Source: new(s.Hash, p.Number, null, Box(block.BoundingBox)), Level: heading ? 1 : 0, Style: style);
            if (System.Text.RegularExpressions.Regex.IsMatch(text, @"^([•▪]|\d+[.)])\s"))
            {
                var numbered = char.IsDigit(text[0]);
                element = element with { Children = [run with { Text = text[(text.IndexOf(' ') + 1)..] }] };
                element = new(Guid.Empty, Kind.List, numbered ? "Decimal" : "Disc", [new(Guid.Empty, Kind.ListItem, Children: [element])], d, Level: numbered && int.TryParse(text.Split('.', ')')[0], out int start) ? Math.Clamp(start, 1, 100000) : 1);
            }
            body.Add(element);
        }
        if (table != null)
        {
            int at = body.FindIndex(x => x.Source?.Box?.Top < table.Source?.Box?.Top);
            body.Insert(at < 0 ? body.Count : at, table);
            warnings.Add("Check inferred table structure against the original.");
        }
        foreach (var image in p.GetImages())
        {
            token.ThrowIfCancellationRequested();
            try
            {
                if ((long)image.WidthInSamples * image.HeightInSamples > 16000000) throw new InvalidDataException();
                var bytes = image.TryGetPng(out var png) ? png : image.RawBytes.ToArray();
                var hash = picture(bytes);
                var box = Box(image.BoundingBox);
                int index = body.FindIndex(x => x.Source?.Box?.Top < box.Top);
                body.Insert(index < 0 ? body.Count : index, new(Guid.Empty, Kind.Paragraph, Children: [new(Guid.Empty, Kind.Image, ResourceId: hash, Width: Math.Clamp(image.BoundingBox.Width, 30, 400))], Source: new(s.Hash, p.Number, null, box)));
            }
            catch (Exception ex) when (ex is InvalidDataException or NotSupportedException or FormatException) { warnings.Add("Image could not be decoded. Check the original."); }
        }
        return Intelligence.Stamp(s, new(p.Number, InputKind.DigitalPdf, new(Guid.Empty, geom, body.ToArray(), dir), warnings.ToArray(), p.Rotation.Value, columns ? 2 : 1, p.NumberOfImages), "native PDF", "PdfPig 0.1.16");
    }
}
