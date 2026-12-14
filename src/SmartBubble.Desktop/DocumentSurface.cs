using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using SmartBubble.Domain;
using Typography = SmartBubble.Domain.Typography;

namespace SmartBubble.Desktop;

internal static class DocumentSurface
{
    static Brush BrushOf(string? value, Brush fallback) => value == null ? fallback : (Brush)new BrushConverter().ConvertFromString(value)!;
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
            if (inline is Span span) { foreach (var child in Runs(span.Inlines)) yield return child; }
            else if (inline is Run or LineBreak)
                yield return new(Identity(inline), Kind.Run, inline is Run r ? r.Text : "\n", Direction: inline.FlowDirection == FlowDirection.RightToLeft ? Direction.Rtl : Direction.Ltr, Style: Format(inline));
            else throw new NotSupportedException();
        }
    }
    public static Document Capture(RichTextBox editor, Document original)
    {
        if (original.Schema != 1) throw new NotSupportedException();
        List<Element> items = [];
        foreach (var block in editor.Document.Blocks)
        {
            if (block is not Paragraph p) throw new NotSupportedException();
            var level = (int)p.GetValue(HeadingProperty);
            items.Add(new(Identity(p), level > 0 ? Kind.Heading : Kind.Paragraph, Children: Runs(p.Inlines).ToArray(),
                Direction: p.FlowDirection == FlowDirection.RightToLeft ? Direction.Rtl : Direction.Ltr, Level: level, Style: Format(p)));
        }
        return original with { Body = items.ToArray() };
    }
    public static readonly DependencyProperty HeadingProperty = DependencyProperty.RegisterAttached("Heading", typeof(int), typeof(DocumentSurface), new FrameworkPropertyMetadata(0));
    public static RichTextBox Load(Document doc)
    {
        if (doc.Schema != 1 || doc.Body.Any(x => x.Kind is not (Kind.Heading or Kind.Paragraph) || x.Source != null ||
            x.ResourceId != null || x.Children?.Any(y => y.Kind != Kind.Run || y.Source != null || y.Children != null || y.ResourceId != null) == true)) throw new NotSupportedException();
        var flow = new FlowDocument
        {
            FontFamily = new("Times New Roman"),
            FontSize = 16,
            Foreground = Brushes.Black,
            PagePadding = new(0),
            FlowDirection = doc.Direction == Direction.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
        foreach (var item in doc.Body)
        {
            var p = new Paragraph { Tag = item.Id, FlowDirection = item.Direction == Direction.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            p.SetValue(HeadingProperty, item.Level ?? (item.Kind == Kind.Heading ? 1 : 0));
            Apply(p, item.Style);
            if (item.Text != null) p.Inlines.Add(new Run(item.Text));
            foreach (var child in item.Children ?? [])
            {
                Inline r = child.Text == "\n" ? new LineBreak() : new Run(child.Text ?? "");
                r.Tag = child.Id; r.FlowDirection = child.Direction == Direction.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight; Apply(r, child.Style); p.Inlines.Add(r);
            }
            flow.Blocks.Add(p);
        }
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
