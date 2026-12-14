using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using SmartBubble.Application;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    void FindText()
    {
        var find = Input("", Search); var replacement = Input("");
        var box = writer!;
        void Next()
        {
            if (find.Text == "") return;
            for (var p = box.Selection.End; p != null; p = p.GetNextContextPosition(LogicalDirection.Forward))
            {
                if (p.GetPointerContext(LogicalDirection.Forward) != TextPointerContext.Text) continue;
                var index = p.GetTextInRun(LogicalDirection.Forward).IndexOf(find.Text, StringComparison.CurrentCultureIgnoreCase);
                if (index < 0) continue;
                box.Selection.Select(p.GetPositionAtOffset(index)!, p.GetPositionAtOffset(index + find.Text.Length)!);
                box.Selection.Start.Paragraph?.BringIntoView(); return;
            }
            box.CaretPosition = box.Document.ContentStart;
        }
        Modal(Search, Stack(Field(Search, find), Field(ReplaceLabel, replacement)), Row(Btn(Search, Next), Btn(ReplaceLabel, () =>
        {
            if (find.Text != "" && box.Selection.Text.Equals(find.Text, StringComparison.CurrentCultureIgnoreCase)) box.Selection.Text = replacement.Text;
            Next();
        })));
    }
    static readonly string[] AssistLabels = [UiImprove, UiRewrite, ExpandLabel, Summary, UiCorrectGrammar, UiTranslate, UiExplain];
    async void Assist(string action)
    {
        if (writer == null || operation != null || document == null || session == null) return;
        var box = writer; var range = new TextRange(box.Selection.Start, box.Selection.End);
        if (!DocumentSurface.PlainRange(range)) { MessageBox.Show(this, L(SelectPlain)); return; }
        var original = range.Text;
        if (string.IsNullOrWhiteSpace(original) || original.Length > 10000) { MessageBox.Show(this, L(UiSelect110000Characters)); return; }
        if (!SaveSection()) return;
        var part = session.Book.Items.Single(p => p.Id == document.Id);
        var project = draftMode ? null : vm.Active;
        operation = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        var token = operation.Token;
        var preview = TLiteral("…");
        Modal(action, Stack(H(part.Title), Hint(original), preview), Btn(Cancel, () => operation?.Cancel()));
        try
        {
            var pending = dialog;
            var result = await research.Revise(project, part.Title, L(action), original, vm.Options, Consent, token);
            if (closing || dialog != pending) return;
            if (token.IsCancellationRequested) { Dismiss(); return; }
            if (result.Error != Fault.None) { Dismiss(); MessageBox.Show(this, L(ReviewFailure)); return; }
            Modal(action, Stack(H(part.Title), Hint(UiBefore), TLiteral(original), Hint(UiProposedText), TLiteral(result.Text)),
                Row(Btn(UiReject, Dismiss), Btn(UiReplaceSelection, () =>
                {
                    if (writer == box && range.Text == original) { box.BeginChange(); try { range.Text = result.Text; } finally { box.EndChange(); } Dismiss(); box.Focus(); }
                }, true)));
        }
        catch (Exception ex) { Dismiss(); Error(ex); }
        finally { operation.Dispose(); operation = null; if (closing) Close(); }
    }
    UIElement Ribbon()
    {
        var box = writer!;
        var selection = box.Selection;
        var commands = Row();
        var tabs = Row();
        void Apply(DependencyProperty prop, object value) { box.Focus(); box.Selection.ApplyPropertyValue(prop, value); }
        void Paragraphs(Action<Paragraph> format)
        {
            box.BeginChange();
            try { foreach (var p in (DocumentSurface.ActiveCell(box)?.Blocks ?? box.Document.Blocks).OfType<Paragraph>().Where(p => p.ContentEnd.CompareTo(box.Selection.Start) >= 0 && p.ContentStart.CompareTo(box.Selection.End) <= 0)) format(p); }
            finally { box.EndChange(); }
            box.Focus();
        }

        void Add(params UIElement[] buttons) { foreach (var b in buttons) commands.Children.Add(b); }
        void Divide() => Add(new Border { Width = 1, Height = 22, Margin = new(5), Background = B("Line") });
        void Cmd(string name, string icon, RoutedCommand command) => Add(Tool(name, icon, () => { box.Focus(); if (command.CanExecute(null, box)) command.Execute(null, box); }));
        void Size(int delta) => Apply(TextElement.FontSizeProperty, Math.Clamp((selection.GetPropertyValue(TextElement.FontSizeProperty) is double size ? size : 16) + delta, 8, 96));
        void Space()
        {
            Add(Options(SpaceLabel, "\uE8E9", false, new[] { 22, 30, 38 }.Select(n => new Option(n.ToString(), "\uE8E9", () => Paragraphs(p => p.LineHeight = n))).ToArray()),
                Options(ParaLabel, "¶", false, new[] { 0, 8, 16 }.Select(n => new Option(n.ToString(), "¶", () => Paragraphs(p => p.Margin = new(double.IsFinite(p.Margin.Left) ? p.Margin.Left : 0, 0, 0, n)))).ToArray()));
            foreach (int n in new[] { -20, 20 }) Add(Tool(n < 0 ? OutdentLabel : IndentLabel, n < 0 ? "←" : "→", () => Paragraphs(p => p.Margin = new(Math.Clamp((double.IsFinite(p.Margin.Left) ? p.Margin.Left : 0) + n, 0, 260), 0, 0, (double.IsFinite(p.Margin.Bottom) ? p.Margin.Bottom : 8)))));

        }
        void Page(double width, double height, double margin) { document = document! with { Page = new(width, height, margin) }; LayoutSheet(); Changed(); }
        void ContentFor(int index)
        {
            commands.Children.Clear();
            switch (index)
            {
                case 0:
                    Cmd(UndoLabel, "\uE7A7", ApplicationCommands.Undo); Cmd(RedoLabel, "\uE7A6", ApplicationCommands.Redo);
                    Add(Options(CopyLabel, "\uE77F", false, new(CutLabel, "\uE8C6", box.Cut), new(CopyLabel, "\uE8C8", box.Copy), new(PasteLabel2, "\uE77F", box.Paste), new(PasteText, "\uE8C9", () => { if (Clipboard.ContainsText()) box.Selection.Text = Clipboard.GetText(); }), new(SelectAllLabel, "\uE8B3", box.SelectAll)));
                    Divide();
                    string[] fonts = ["Times New Roman", "Arial", "Calibri", "Cambria", "Segoe UI", "Traditional Arabic"];
                    string[] sizes = ["9", "10", "11", "12", "14", "16", "18", "20", "24", "28", "32", "36"];
                    var size = Pick(sizes, 3, i => Apply(TextElement.FontSizeProperty, int.Parse(sizes[i]) * 4d / 3)); size.MinWidth = 54;
                    Add(Pick(fonts, 0, i => Apply(TextElement.FontFamilyProperty, new FontFamily(fonts[i]))), size);
                    Cmd(BoldLabel, "\uE8DD", EditingCommands.ToggleBold);
                    Cmd(ItalicLabel, "\uE8DB", EditingCommands.ToggleItalic);
                    Cmd(UnderLabel, "\uE8DC", EditingCommands.ToggleUnderline);
                    Add(Options(ColorLabel, "\uE8D2", false,
                        new(Larger, "A+", () => Size(2)), new(Smaller, "A−", () => Size(-2)),
                        new(StrikeLabel, "S̶", () => Apply(Inline.TextDecorationsProperty, TextDecorations.Strikethrough)),
                        new(SuperLabel, "x²", () => Apply(Inline.BaselineAlignmentProperty, BaselineAlignment.Superscript)),
                        new(SubLabel, "x₂", () => Apply(Inline.BaselineAlignmentProperty, BaselineAlignment.Subscript)),
                        new(ClearLabel, "\uE894", () => selection.ClearAllProperties(), true),
                        new(HighlightLabel, "\uE7E6", () => Apply(TextElement.BackgroundProperty, Brushes.Yellow)),
                        new(BlueInk, "\uE790", () => Apply(TextElement.ForegroundProperty, Brushes.DarkBlue)), new(BlackInk, "\uE790", () => Apply(TextElement.ForegroundProperty, Brushes.Black))));
                    Divide();
                    foreach (var (align, name, glyph) in new[] { (TextAlignment.Left, LeftLabel, "\uE8E4"), (TextAlignment.Center, CenterLabel, "\uE8E3"), (TextAlignment.Right, RightLabel, "\uE8E2"), (TextAlignment.Justify, JustifyLabel, "☰") })
                        Add(Tool(name, glyph, () => Paragraphs(p => p.TextAlignment = align)));
                    Add(Tool(GoRtl, "⇤", () => Paragraphs(p => p.FlowDirection = FlowDirection.RightToLeft)), Tool(GoLtr, "⇥", () => Paragraphs(p => p.FlowDirection = FlowDirection.LeftToRight)));
                    Divide();
                    string[] styles = [UiNormal, TitleField, UiSubtitle, UiHeading1, UiHeading2, UiHeading3, UiHeading4, UiCaption, UiQuote];
                    Add(Pick(styles.Select(L).Prepend(L(StylesLabel)), 0, i => Paragraphs(p =>
                    {
                        if (i == 0) return;
                        int index = i - 1;
                        new TextRange(p.ContentStart, p.ContentEnd).ClearAllProperties();
                        p.SetValue(DocumentSurface.HeadingProperty, index is >= 3 and <= 6 ? index - 2 : 0);
                        p.FontSize = new double[] { 16, 32, 24, 26, 23, 20, 18, 14, 16 }[index]; p.FontWeight = index is 1 or 3 or 4 or 5 or 6 ? FontWeights.Bold : FontWeights.Normal;
                        p.FontStyle = index == 8 ? FontStyles.Italic : FontStyles.Normal;
                    })));
                    Cmd(BulletLabel, "\uE8FD", EditingCommands.ToggleBullets);
                    Cmd(NumList, "\uE8B3", EditingCommands.ToggleNumbering);
                    Add(Tool(MultiList, "\uE8FD", null)); Space(); Divide();
                    Add(Tool(Search, "\uE721", FindText), Tool(ReplaceLabel, "\uE8AB", FindText)); break;
                case 1:
                    Add(Tool(ExtractLabel, "\uE8E5", PickSource, true)); Divide();
                    string[] icons = ["\uE80A", "\uEB9F", "∑", "Ω", "\uE71B", "\uE8D2", "x¹", "\uE7C3", "\uE8B3", "\uE8A5", "\uE8A5", "#"];
                    foreach (var (i, name) in InsertLabels.Index())
                    {
                        if (i is 5 or 7 or 9) Divide();
                        Add(Tool(name, icons[i], () => InsertCommand(i), i < 7));
                    }
                    Divide();
                    Add(Tool(EditObject, "\uE70F", EditInline, true));
                    void TableAction(string op)
                    {
                        if (op.EndsWith('-') || op == "delete") if (!Confirm(ConfirmRemoval)) return;
                        if (!DocumentSurface.ChangeTable(box, op)) MessageBox.Show(this, L(TableTip)); else { Changed(); box.Focus(); }
                    }
                    Add(Options(TableTools, "\uE8FD", false, new(RowPlus, "\uE710", () => TableAction("row+")), new(ColPlus, "\uE710", () => TableAction("col+")), new(RowMinus, "\uE738", () => TableAction("row-"), true), new(ColMinus, "\uE738", () => TableAction("col-")), new(TableDelete, "\uE74D", () => TableAction("delete"), true, "Danger")));
                    break;

                case 2:
                    Add(Options(PaperLabel, "\uE8A5", true, new("A4", "\uE8A5", () => Page(210, 297, 25)), new("Letter", "\uE8A5", () => Page(216, 279, 25))),
                        Options(MarginLabel, "\uE739", true, new[] { 15, 25, 30 }.Select(n => new Option(n + " mm", "\uE739", () => Page(document!.Page.WidthMm, document.Page.HeightMm, n))).ToArray()),
                        Tool(OrientationLabel, "\uE7AD", () => Page(document!.Page.HeightMm, document.Page.WidthMm, document.Page.MarginMm), true),
                        Tool(PageLabel, "\uE713", PageDialog, true)); Divide(); Space(); break;
                case 3:
                    foreach (var (name, icon) in new[] { (CitationLabel, "״"), (InitialTitles[13], "\uE82D"), (InitialTitles[4], "\uE8FD"), (InitialTitles[5], "\uEB9F"), (InitialTitles[6], "\uE80A"), (CrossLabel, "\uE71B") }) Add(Tool(name, icon, null, true));
                    break;
                case 4:
                    Add(Tool(Search, "\uE721", FindText, true), Tool(ReplaceLabel, "\uE8AB", FindText, true), Tool(CountLabel, "#", CountWords, true), Tool(SpellLabel, "\uE73E", null, true));
                    Divide(); Add(Tool(AcademicReview, "\uE8A1", null, true));
                    foreach (var (i, action) in AssistLabels.Index()) Add(Tool(action, AssistIcon(i), () => Assist(action), true)); break;
                case 5:
                    Add(Tool("PDF", "\uEA90", null, true), Tool("DOCX", "\uE8A5", null, true)); Divide(); Add(Tool(CurrentLabel, "\uE8A5", null, true), Tool(EntireLabel, "\uE82D", null, true)); break;
            }
        }
        string AssistIcon(int i) => new[] { "\uE70F", "\uE8AB", "\uE710", "\uE8FD", "\uE73E", "\uE774", "\uE897" }[i];
        box.ContextMenu = Options(EditObject, "\uE70F", false, new[] { new Option(EditObject, "\uE70F", EditInline) }.Concat(AssistLabels.Select((label, i) => new Option(label, AssistIcon(i), () => Assist(label), i == 0))).ToArray()).ContextMenu;
        string[] labels = [HomeTab, InsertTab, LayoutTab, Refs, ReviewTab, ExportTab];
        string[] glyphs = ["\uE80F", "\uE710", "\uE8A5", "\uE82D", "\uE8A1", "\uEDE1"];
        void Select(int index)
        {
            ribbonTab = index; ContentFor(index); Highlight(); commands.Visibility = ribbonHidden ? Visibility.Collapsed : Visibility.Visible;
            foreach (var (i, b) in tabs.Children.OfType<Button>().Index()) b.Background = i == index ? B("Selected") : Brushes.Transparent;
        }
        foreach (var (i, label) in labels.Index()) tabs.Children.Add(Tool(label, glyphs[i], () => { ribbonHidden = false; Select(i); }, true));
        void Highlight()
        {
            foreach (var b in commands.Children.OfType<Button>())
            {
                bool on = b.Tag switch
                {
                    BoldLabel => Equals(selection.GetPropertyValue(TextElement.FontWeightProperty), FontWeights.Bold),
                    ItalicLabel => Equals(selection.GetPropertyValue(TextElement.FontStyleProperty), FontStyles.Italic),
                    UnderLabel => selection.GetPropertyValue(Inline.TextDecorationsProperty) is TextDecorationCollection lines && lines.Any(x => x.Location == TextDecorationLocation.Underline),
                    _ => false
                };
                b.Background = on ? B("Selected") : Brushes.Transparent;
            }
        }
        box.SelectionChanged += (_, _) => Highlight();
        Select(ribbonTab);
        var strip = new ScrollViewer { Content = commands, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        strip.PreviewMouseWheel += (_, e) => { strip.ScrollToHorizontalOffset(strip.HorizontalOffset - e.Delta); e.Handled = true; };
        return Stack(Frame(tabs, right: Tool(ToggleRibbon, "\uE70E", () => { ribbonHidden = !ribbonHidden; Select(ribbonTab); })), strip);
    }
}
