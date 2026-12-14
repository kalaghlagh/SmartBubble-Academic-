using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using SmartBubble.Domain;
using Typography = SmartBubble.Domain.Typography;

namespace SmartBubble.Desktop;

internal static partial class DocumentSurface
{
    internal static bool ValidLink(string url) => Uri.TryCreate(url, UriKind.Absolute, out var value) && value.Scheme is "http" or "https" && value.UserInfo == "" && value.Host != "" && !url.Any(char.IsControl);
    static Brush BrushOf(string? value, Brush fallback) => value == null ? fallback : (Brush)new BrushConverter().ConvertFromString(value)!;
    internal static bool PlainRange(TextRange range)
    {
        for (var p = range.Start; p != null && p.CompareTo(range.End) < 0; p = p.GetNextContextPosition(LogicalDirection.Forward))
            if (p.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.EmbeddedElement ||
                p.GetAdjacentElement(LogicalDirection.Forward) is TableRow or TableCell) return false;
        return true;
    }
    static readonly DependencyProperty Provenance = DependencyProperty.RegisterAttached("Provenance", typeof(Origin), typeof(DocumentSurface));
    static Origin? From(TextElement e) => (Origin?)e.GetValue(Provenance);
    static Guid Identity(TextElement element)
    {
        if (element.Tag is not Guid) element.Tag = Guid.NewGuid();
        return (Guid)element.Tag;
    }
    static Typography Format(TextElement e) => new(e.FontFamily.Source, e.FontSize, e.FontWeight == FontWeights.Bold, e.FontStyle == FontStyles.Italic,
        e is Run r && r.TextDecorations?.Any(d => d.Location == TextDecorationLocation.Underline) == true,
        e is Run s && s.TextDecorations?.Any(d => d.Location == TextDecorationLocation.Strikethrough) == true,
        e.Foreground?.ToString(), e.Background?.ToString(), (e as Paragraph)?.TextAlignment.ToString() ?? "Left",
        e is Paragraph a && double.IsFinite(a.Margin.Left) ? a.Margin.Left : 0, e is Paragraph b && double.IsFinite(b.Margin.Bottom) ? b.Margin.Bottom : 8, e is Paragraph p && double.IsFinite(p.LineHeight) ? p.LineHeight : 0,
        (e as Run)?.BaselineAlignment.ToString() ?? "Baseline");
    static void Apply(TextElement e, Typography? style)
    {
        if (style == null) return;
        e.FontFamily = new(style.Font); e.FontSize = style.Size; e.FontWeight = style.Bold ? FontWeights.Bold : FontWeights.Normal;
        e.FontStyle = style.Italic ? FontStyles.Italic : FontStyles.Normal;
        e.Foreground = BrushOf(style.Ink, Brushes.Black); e.Background = BrushOf(style.Highlight, Brushes.Transparent);
        if (e is Run run)
        {
            var lines = new TextDecorationCollection();
            if (style.Underline) lines.Add(TextDecorations.Underline[0]);
            if (style.Strike) lines.Add(TextDecorations.Strikethrough[0]);
            run.TextDecorations = lines; run.BaselineAlignment = Enum.Parse<BaselineAlignment>(style.Baseline);
        }
        if (e is Paragraph p)
        {
            p.TextAlignment = Enum.Parse<TextAlignment>(style.Align); p.Margin = new(style.Indent, 0, 0, style.Spacing);
            if (style.Line > 0) p.LineHeight = style.Line;
        }
    }

    static IEnumerable<Element> Runs(InlineCollection inlines)
    {
        foreach (var inline in inlines)
        {
            if (inline is InlineUIContainer { Child: FrameworkElement { Tag: Element item } }) yield return item;
            else if (inline is Span span) { foreach (var child in Runs(span.Inlines)) yield return child; }
            else if (inline is Run or LineBreak)
                yield return new(Identity(inline), Kind.Run, inline is Run r ? r.Text : "\n", Direction: Dir(inline), Source: From(inline), Style: Format(inline));
            else throw new NotSupportedException();
        }
    }
    static Direction Dir(TextElement item) => (FlowDirection)item.GetValue(FrameworkElement.FlowDirectionProperty) == FlowDirection.RightToLeft ? Direction.Rtl : Direction.Ltr;
    static FlowDirection Flow(Element item) => item.Direction == Direction.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    static Element CaptureBlock(Block block)
    {
        if (block is Paragraph p)
        {
            int level = (int)p.GetValue(HeadingProperty);
            return new(Identity(p), level > 0 ? Kind.Heading : Kind.Paragraph, Children: Runs(p.Inlines).ToArray(), Direction: Dir(p), Level: level, Style: Format(p), Source: From(p));
        }
        if (block is Table t)
        {
            var rows = t.RowGroups.Single().Rows;
            var children = rows.Where(r => r.Tag is not string).Select(r => new Element(Identity(r), Kind.Row, Source: From(r),
                Children: r.Cells.Select(c => new Element(Identity(c), Kind.Cell, Children: c.Blocks.Select(CaptureBlock).ToArray(), Direction: Dir(c), Source: From(c), Columns: c.ColumnSpan, Rows: c.RowSpan)).ToArray())).ToArray();
            string? caption = null;
            if (rows.FirstOrDefault(r => r.Tag is string) is TableRow label)
                caption = new TextRange(label.ContentStart, label.ContentEnd).Text.TrimEnd('\r', '\n', '\t');
            return new(Identity(t), Kind.Table, Children: children, Direction: Dir(t), Source: From(t), Caption: caption);
        }
        if (block is System.Windows.Documents.List list)
            return new(Identity(list), Kind.List, list.MarkerStyle.ToString(), list.ListItems.Select(i => new Element(Identity(i), Kind.ListItem, Source: From(i), Children: i.Blocks.Select(CaptureBlock).ToArray())).ToArray(), Dir(list), Source: From(list), Level: list.StartIndex);
        throw new NotSupportedException();
    }
    public static Document Capture(RichTextBox editor, Document original)
    {
        if (original.Schema != 1) throw new NotSupportedException();
        return original with { Body = editor.Document.Blocks.Select(CaptureBlock).ToArray() };
    }
    public static readonly DependencyProperty HeadingProperty = DependencyProperty.RegisterAttached("Heading", typeof(int), typeof(DocumentSurface), new FrameworkPropertyMetadata(0));
    static Block Restore(Element item, Func<Element, FrameworkElement> render)
    {
        if (item.ResourceId != null) throw new NotSupportedException();
        if (item.Kind == Kind.Table)
        {
            var table = NewTable(0, 0); table.Tag = item.Id; table.SetValue(Provenance, item.Source); table.FlowDirection = Flow(item);
            foreach (var row in item.Children!)
            {
                var tr = new TableRow { Tag = row.Id };
                tr.SetValue(Provenance, row.Source); table.RowGroups[0].Rows.Add(tr);
                foreach (var cell in row.Children!)
                {
                    var tc = Cell(); tc.Tag = cell.Id; tc.SetValue(Provenance, cell.Source); tc.ColumnSpan = cell.Columns; tc.RowSpan = cell.Rows; tc.FlowDirection = Flow(cell); tc.Blocks.Clear();
                    foreach (var block in cell.Children!) tc.Blocks.Add(Restore(block, render));
                    tr.Cells.Add(tc);
                }
            }
            Caption(table, item.Caption);
            return table;
        }
        if (item.Kind == Kind.List)
        {
            var list = new System.Windows.Documents.List { Tag = item.Id, MarkerStyle = Enum.Parse<TextMarkerStyle>(item.Text!), StartIndex = item.Level ?? 1, FlowDirection = Flow(item) };
            list.SetValue(Provenance, item.Source); foreach (var child in item.Children!)
            {
                var li = new ListItem { Tag = child.Id }; li.SetValue(Provenance, child.Source); list.ListItems.Add(li);
                foreach (var b in child.Children!) li.Blocks.Add(Restore(b, render));
            }
            return list;
        }
        if (item.Kind is not (Kind.Paragraph or Kind.Heading)) throw new NotSupportedException();
        var p = new Paragraph { Tag = item.Id, FlowDirection = Flow(item) };
        p.SetValue(Provenance, item.Source); p.SetValue(HeadingProperty, item.Level ?? (item.Kind == Kind.Heading ? 1 : 0)); Apply(p, item.Style);
        if (item.Text != null) p.Inlines.Add(new Run(item.Text));
        foreach (var child in item.Children ?? [])
        {
            if (child.Children != null) throw new NotSupportedException();
            if (child.Kind != Kind.Run) { p.Inlines.Add(new InlineUIContainer(render(child))); continue; }
            Inline r = child.Text == "\n" ? new LineBreak() : new Run(child.Text ?? "");
            r.Tag = child.Id; r.SetValue(Provenance, child.Source); r.FlowDirection = Flow(child); Apply(r, child.Style); p.Inlines.Add(r);
        }
        return p;
    }
    public static void Insert(RichTextBox box, IEnumerable<Element> items, Func<Element, FrameworkElement> render, bool append)
    {
        var point = box.CaretPosition;
        if (!append && point.Paragraph?.Parent != box.Document) throw new InvalidOperationException();
        Element Clone(Element e) => e with { Id = Guid.NewGuid(), Children = e.Children?.Select(Clone).ToArray() };
        var blocks = items.Select(i => Restore(Clone(i), render)).ToArray();
        if (blocks.Length == 0) throw new InvalidOperationException();
        box.BeginChange();
        try
        {
            if (append)
            {
                foreach (var block in blocks) box.Document.Blocks.Add(block);
                var end = new Paragraph();
                box.Document.Blocks.Add(end);
                box.CaretPosition = end.ContentStart;
                return;
            }
            var after = point.InsertParagraphBreak().Paragraph!;
            foreach (var block in blocks) box.Document.Blocks.InsertBefore(after, block);
            box.CaretPosition = after.ContentStart;
        }
        finally { box.EndChange(); }
    }
    public static RichTextBox Load(Document doc, Func<Element, FrameworkElement> render)
    {
        if (doc.Schema != 1) throw new NotSupportedException();
        var flow = new FlowDocument { FontFamily = new("Times New Roman"), FontSize = 16, Foreground = Brushes.Black, PagePadding = new(0), FlowDirection = doc.Direction == Direction.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        foreach (var item in doc.Body) flow.Blocks.Add(Restore(item, render));
        if (flow.Blocks.Count == 0) flow.Blocks.Add(new Paragraph { Margin = new(0, 0, 0, 8) });
        var box = new RichTextBox(flow)
        {
            BorderThickness = new(0),
            Background = Brushes.White,
            Foreground = Brushes.Black,
            CaretBrush = Brushes.Black,
            FlowDirection = flow.FlowDirection,
            AcceptsTab = true,
            AllowDrop = false,
            IsDocumentEnabled = false,
            UndoLimit = 100
        };
        DataObject.AddPastingHandler(box, (_, e) => { if (e.DataObject.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText; else e.CancelCommand(); });
        box.PreviewKeyDown += (_, e) =>
        {
            if (System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control) &&
            e.Key == System.Windows.Input.Key.L && System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift)) e.Handled = true;
        };
        return box;
    }
}
