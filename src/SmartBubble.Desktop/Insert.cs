using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using SmartBubble.Domain;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    InlineUIContainer? activeObject;
    static readonly string[] InsertLabels = [TableLabel, PictureLabel, EquationLabel, SymbolLabel, LinkLabel, CaptionLabel, FootnoteLabel, PageBreakLabel, SectionBreakLabel, HeaderLabel, FooterLabel, NumberLabel];
    double AvailableWidth => Math.Max(50, ((document?.Page.WidthMm ?? 210) - 2 * (document?.Page.MarginMm ?? 25)) * 3.78 - 14);
    static TextBlock MathView(string source)
    {
        var text = new TextBlock { FontFamily = new("Cambria Math"), FontSize = 21, Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap, FlowDirection = FlowDirection.LeftToRight };
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] is '^' or '_' && i + 1 < source.Length)
            {
                var align = source[i] == '^' ? BaselineAlignment.Superscript : BaselineAlignment.Subscript;
                int end = source[++i] == '{' ? source.IndexOf('}', i + 1) : -1;
                string value = end > i ? source[(i + 1)..end] : source[i].ToString();
                if (end > i) i = end;
                text.Inlines.Add(new Run(value) { BaselineAlignment = align, FontSize = 14 });
            }
            else text.Inlines.Add(source[i].ToString());
        }
        return text;
    }
    FrameworkElement RenderObject(Element item)
    {
        var text = item.Text ?? "";
        FrameworkElement content;
        switch (item.Kind)
        {
            case Kind.Image:
                using (var stream = new MemoryStream(data.Picture(item.ResourceId!)))
                {
                    var image = new Image { Source = Decode(stream), Width = Math.Clamp(item.Width ?? 250, 20, AvailableWidth), Stretch = Stretch.Uniform };
                    content = string.IsNullOrWhiteSpace(item.Caption) ? image : Stack(image, new TextBlock { Text = item.Caption, TextAlignment = TextAlignment.Center, Foreground = Brushes.Black, FontStyle = FontStyles.Italic, MaxWidth = image.Width, TextWrapping = TextWrapping.Wrap });
                }
                break;
            case Kind.Equation: content = MathView(text); break;
            case Kind.Hyperlink: content = new TextBlock { Text = text, Foreground = Brushes.DarkBlue, TextDecorations = TextDecorations.Underline, ToolTip = item.ResourceId }; break;
            case Kind.Footnote: content = new TextBlock { Text = "⁎", Foreground = Brushes.DarkBlue, ToolTip = text, FontSize = 18 }; break;
            case Kind.PageBreak:
            case Kind.SectionBreak:
                content = new TextBlock { Text = "―  " + L(item.Kind == Kind.PageBreak ? PageBreakLabel : SectionBreakLabel) + "  ―", Foreground = Brushes.SlateGray, ToolTip = L(NoPagination) }; break;
            default: throw new NotSupportedException();
        }
        content.Tag = item; content.Cursor = System.Windows.Input.Cursors.Hand; content.ToolTip ??= L(EditObject);
        return content;
    }
    void PutObject(Element item, InlineUIContainer? prior = null)
    {
        var box = writer!;
        var visual = RenderObject(item);
        var pos = prior?.ElementStart ?? box.CaretPosition;
        box.BeginChange();
        try
        {
            if (prior != null) prior.SiblingInlines.Remove(prior);
            else if (!box.Selection.IsEmpty && item.Kind == Kind.Hyperlink)
            {
                box.Selection.Text = ""; pos = box.CaretPosition;
            }
            var inline = activeObject = new InlineUIContainer(visual, pos);
            box.CaretPosition = inline.ElementEnd;
            Changed();
        }
        finally { box.EndChange(); }
        box.Focus();
    }
    void InsertPicture(string path)
    {
        var file = new FileInfo(path);
        if (file.Length > 32 * 1024 * 1024 || file.Attributes.HasFlag(FileAttributes.ReparsePoint) || new Uri(file.FullName).IsUnc) throw new InvalidDataException();
        using var input = file.OpenRead();
        var frame = BitmapDecoder.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        if ((long)frame.PixelWidth * frame.PixelHeight > 32000000 || frame.PixelWidth < 1 || frame.PixelHeight < 1) throw new InvalidDataException();
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(frame));
        using var stream = new MemoryStream(); encoder.Save(stream);
        PutObject(new(Guid.NewGuid(), Kind.Image, ResourceId: data.StorePicture(stream.ToArray()), Width: Math.Min(AvailableWidth, Math.Min(frame.PixelWidth, 320))));
    }
    InlineUIContainer? SelectedObject()
    {
        var box = writer!;
        if (activeObject?.Parent != null && (box.CaretPosition.CompareTo(activeObject.ElementEnd) == 0 || box.Selection.Start.CompareTo(activeObject.ElementStart) == 0)) return activeObject;
        return box.Selection.Start.GetAdjacentElement(LogicalDirection.Forward) as InlineUIContainer ?? box.CaretPosition.GetAdjacentElement(LogicalDirection.Backward) as InlineUIContainer;
    }
    void ObjectDialog(Kind kind, InlineUIContainer? original = null)
    {
        var box = writer!;
        var item = (original?.Child as FrameworkElement)?.Tag as Element ?? new Element(Guid.NewGuid(), kind);
        var field = Input(item.Text ?? (kind == Kind.Hyperlink ? box.Selection.Text : ""));
        var url = Input(item.ResourceId ?? ""); var caption = Input(item.Caption ?? "");
        var width = Input(((int)Math.Min(AvailableWidth, item.Width ?? 240)).ToString());
        var form = Stack();
        var label = kind switch { Kind.Equation => EquationLabel, Kind.Image => PictureLabel, Kind.Footnote => FootnoteLabel, _ => LinkLabel };
        if (kind == Kind.Image)
        {
            form.Children.Add(Field(WidthLabel, width)); form.Children.Add(Field(CaptionLabel, caption));
        }
        else if (kind == Kind.Equation)
        {
            field.MaxLength = 512; field.FlowDirection = FlowDirection.LeftToRight;
            form.Children.Add(Field(EqHint, field));
            var preview = new Border { Background = Brushes.White, Padding = new(16), Child = MathView(field.Text) };
            field.TextChanged += (_, _) => preview.Child = MathView(field.Text);
            form.Children.Add(preview);
        }
        else if (kind == Kind.Hyperlink)
        {
            form.Children.Add(Field(DisplayLabel, field)); form.Children.Add(Field(Address, url));
        }
        else form.Children.Add(Field(NoteText, field));
        if (original != null) form.Children.Add(Btn(kind == Kind.Hyperlink ? Unlink : RemoveObject, () => { Dismiss(); RemoveInline(original, kind == Kind.Hyperlink); }));
        Form(label, form, () =>
        {
            if (kind == Kind.Image)
            {
                if (!int.TryParse(width.Text, out int pixels) || pixels < 20 || pixels > AvailableWidth) return false;
                item = item with { Width = pixels, Caption = caption.Text };
            }
            else
            {
                if (string.IsNullOrWhiteSpace(field.Text)) return false;
                if (kind == Kind.Hyperlink)
                {
                    if (!DocumentSurface.ValidLink(url.Text)) return false;
                    item = item with { ResourceId = url.Text };
                }
                item = item with { Text = field.Text };
            }
            PutObject(item, original); return true;
        }, after: () => box.Focus(), validation: InvalidInput);
    }
    void RemoveInline(InlineUIContainer inline, bool keepText)
    {
        var point = inline.ElementStart;
        var item = (Element)((FrameworkElement)inline.Child).Tag;
        writer!.BeginChange();
        try
        {
            inline.SiblingInlines.Remove(inline);
            if (keepText) new Run(item.Text!, point);
            Changed(); activeObject = null;
        }
        finally { writer.EndChange(); }
    }
    void EditInline()
    {
        if (SelectedObject() is InlineUIContainer inline && inline.Child is FrameworkElement { Tag: Element item })
        {
            if (item.Kind is Kind.PageBreak or Kind.SectionBreak) { if (Confirm(ConfirmRemoval)) RemoveInline(inline, false); }
            else ObjectDialog(item.Kind, inline);
        }
        else MessageBox.Show(this, L(SelectFigure));
    }
    void InsertCommand(int index)
    {
        var box = writer!;
        box.Focus();
        switch (index)
        {
            case 0:
                if (DocumentSurface.ActiveCell(box) != null) { MessageBox.Show(this, L(NoNested)); return; }
                var rows = Input("3", RowsLabel); var cols = Input("3", ColsLabel);
                Form(TableLabel, Columns(2, Field(RowsLabel, rows), Field(ColsLabel, cols)), () =>
                {
                    if (!int.TryParse(rows.Text, out var r) || !int.TryParse(cols.Text, out var c) || r is < 1 or > 100 || c is < 1 or > 20) return false;
                    DocumentSurface.InsertTable(box, r, c); Changed(); return true;
                }, InsertTab, 400, () => box.Focus(), InvalidInput); break;
            case 1:
                var dialog = new OpenFileDialog { Filter = L(PictureLabel) + "|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.gif;*.webp" };
                if (dialog.ShowDialog(this) == true) InsertPicture(dialog.FileName); break;
            case 2: ObjectDialog(Kind.Equation); break;
            case 3:
                var symbols = Row();
                foreach (char ch in "αβγδεζηθικλμνξοπρστυφχψωΓΔΘΛΞΠΣΦΨΩ±×÷∑∫√∞≈≠≤≥∂∇∝∈∉∅∩∪→↔°℃ÅµΩ²³‰©®§¶†")
                {
                    var button = Btn(ch.ToString(), () => { Dismiss(); var symbol = new Run(ch.ToString(), box.CaretPosition); box.CaretPosition = symbol.ElementEnd; box.Focus(); }); button.Width = 40; symbols.Children.Add(button);
                }
                Modal(SymbolLabel, symbols); break;
            case 4:
                if (!DocumentSurface.PlainRange(box.Selection)) { MessageBox.Show(this, L(SelectPlain)); return; }
                ObjectDialog(Kind.Hyperlink); break;
            case 5:
                if (SelectedObject() is InlineUIContainer image && image.Child is FrameworkElement { Tag: Element { Kind: Kind.Image } }) ObjectDialog(Kind.Image, image);
                else if (DocumentSurface.ActiveCell(box)?.Parent is TableRow { Parent: TableRowGroup { Parent: Table table } group })
                {
                    var caption = Input(group.Rows[0].Tag is string ? new TextRange(group.Rows[0].ContentStart, group.Rows[0].ContentEnd).Text.Trim() : "");
                    Form(CaptionLabel, caption, () => { DocumentSurface.Caption(table, caption.Text); Changed(); return true; }, after: () => box.Focus());
                }
                else MessageBox.Show(this, L(SelectFigure)); break;
            case 6: ObjectDialog(Kind.Footnote); break;
            case 7: case 8: PutObject(new(Guid.NewGuid(), index == 7 ? Kind.PageBreak : Kind.SectionBreak)); break;
            default: PageDialog(); break;
        }
    }
    void PageDialog()
    {
        var s = document!.Settings ?? new PageSettings(); var head = Input(s.Header); var foot = Input(s.Footer);
        string[] formats = ["1, 2, 3", "i, ii, iii", "I, II, III", "١، ٢، ٣"];
        Form(PageLabel, Stack(Field(HeaderLabel, head), Field(FooterLabel, foot),
            Field(PositionLabel, Pick([L(NoneLabel), L(HeaderLabel), L(FooterLabel)], s.Position, i => s = s with { Position = i })),
            Columns(2, Field(FrontLabel, Pick(formats, s.FrontFormat, i => s = s with { FrontFormat = i })), Field(MainLabel, Pick(formats, s.MainFormat, i => s = s with { MainFormat = i }))), Hint(NoPagination)), () =>
            {
                document = document with { Settings = s with { Header = head.Text, Footer = foot.Text } }; Changed(); return true;
            }, after: () => writer!.Focus());
    }
}
