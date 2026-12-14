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
        Modal(Search, Stack(Field(Search, find), Field("Replace|Remplacer|استبدال", replacement)), Row(Btn(Search, Next), Btn("Replace|Remplacer|استبدال", () =>
        {
            if (find.Text != "" && box.Selection.Text.Equals(find.Text, StringComparison.CurrentCultureIgnoreCase)) box.Selection.Text = replacement.Text;
            Next();
        })));
    }
    static readonly string[] AssistLabels = ["Improve|Améliorer|تحسين", "Rewrite|Réécrire|صياغة", "Expand|Développer|توسيع", Summary, "Correct grammar|Corriger|تصحيح", "Translate|Traduire|ترجمة", "Explain|Expliquer|شرح"];
    async void Assist(string action)
    {
        if (writer == null || operation != null || document == null || session == null) return;
        var box = writer; var range = new TextRange(box.Selection.Start, box.Selection.End);
        var original = range.Text;
        if (string.IsNullOrWhiteSpace(original) || original.Length > 10000) { MessageBox.Show(this, L("Select 1–10,000 characters.|Sélectionnez 1 à 10 000 caractères.|حدد من 1 إلى 10000 حرف.")); return; }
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
            if (result.Error != Fault.None) { Dismiss(); MessageBox.Show(this, result.Error.ToString()); return; }
            Modal(action, Stack(H(part.Title), Hint("Before|Avant|قبل"), TLiteral(original), Hint("Proposed text|Proposition|النص المقترح"), TLiteral(result.Text)),
                Row(Btn("Reject|Refuser|رفض", Dismiss), Btn("Replace selection|Remplacer|استبدال", () =>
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
            try { foreach (var p in box.Document.Blocks.OfType<Paragraph>().Where(p => p.ContentEnd.CompareTo(box.Selection.Start) >= 0 && p.ContentStart.CompareTo(box.Selection.End) <= 0)) format(p); }
            finally { box.EndChange(); }
            box.Focus();
        }
        Button Cmd(string label, RoutedCommand command) => Btn(label, () => { box.Focus(); if (command.CanExecute(null, box)) command.Execute(null, box); });
        void Add(params UIElement[] buttons) { foreach (var b in buttons) commands.Children.Add(b); }
        void Unavailable(params string[] labels) { foreach (string label in labels) Add(Btn(label)); }
        void Size(int delta)
        {
            var size = selection.GetPropertyValue(TextElement.FontSizeProperty) is double d ? d : 16; Apply(TextElement.FontSizeProperty, Math.Clamp(size + delta, 8, 96));
        }
        void ContentFor(int index)
        {
            commands.Children.Clear();
            switch (index)
            {
                case 0:
                    string[] fonts = ["Times New Roman", "Arial", "Calibri", "Cambria", "Segoe UI", "Traditional Arabic"];
                    string[] sizes = ["9", "10", "11", "12", "14", "16", "18", "20", "24", "28", "32", "36"];
                    var clipboard = More(("Cut|Couper|قص", box.Cut), ("Copy|Copier|نسخ", box.Copy), ("Paste text|Coller le texte|لصق النص", box.Paste), ("Select all|Tout sélectionner|تحديد الكل", box.SelectAll));
                    clipboard.Content = Glyph("\uE77F");
                    Add(clipboard, Cmd("↶", ApplicationCommands.Undo), Cmd("↷", ApplicationCommands.Redo),
                        Pick(fonts, 0, i => Apply(TextElement.FontFamilyProperty, new FontFamily(fonts[i]))),
                        Pick(sizes, 3, i => Apply(TextElement.FontSizeProperty, int.Parse(sizes[i]) * 4d / 3)),
                        Btn("A+", () => Size(2)), Btn("A−", () => Size(-2)), Cmd("B", EditingCommands.ToggleBold), Cmd("I", EditingCommands.ToggleItalic), Cmd("U", EditingCommands.ToggleUnderline));
                    var extra = More(("Strikethrough|Barrer|يتوسطه خط", () => Apply(Inline.TextDecorationsProperty, TextDecorations.Strikethrough)),
                        ("x²", () => Apply(Inline.BaselineAlignmentProperty, BaselineAlignment.Superscript)), ("x₂", () => Apply(Inline.BaselineAlignmentProperty, BaselineAlignment.Subscript)),
                        ("Clear formatting|Effacer le style|مسح التنسيق", () => box.Selection.ClearAllProperties()),
                        ("Highlight|Surligner|تمييز", () => Apply(TextElement.BackgroundProperty, Brushes.Yellow)), ("Blue|Bleu|أزرق", () => Apply(TextElement.ForegroundProperty, Brushes.DarkBlue)), ("Black|Noir|أسود", () => Apply(TextElement.ForegroundProperty, Brushes.Black)));
                    extra.Content = "Aa ▾"; Add(extra);
                    foreach (var (align, glyph) in new[] { (TextAlignment.Left, "\uE8E4"), (TextAlignment.Center, "\uE8E3"), (TextAlignment.Right, "\uE8E2"), (TextAlignment.Justify, "\uE8E9") })
                        Add(IconButton(glyph, align.ToString(), () => Paragraphs(p => p.TextAlignment = align)));
                    string[] styles = ["Normal|Normal|عادي", TitleField, "Subtitle|Sous-titre|عنوان فرعي", "Heading 1|Titre 1|عنوان 1", "Heading 2|Titre 2|عنوان 2", "Heading 3|Titre 3|عنوان 3", "Heading 4|Titre 4|عنوان 4", "Caption|Légende|تسمية", "Quote|Citation|اقتباس"];
                    Add(Pick(styles.Select(L).Prepend(L("Styles|Styles|أنماط")), 0, i => Paragraphs(p =>
                    {
                        if (i == 0) return;
                        int index = i - 1;
                        new TextRange(p.ContentStart, p.ContentEnd).ClearAllProperties();
                        p.SetValue(DocumentSurface.HeadingProperty, index is >= 3 and <= 6 ? index - 2 : 0);
                        p.FontSize = new double[] { 16, 32, 24, 26, 23, 20, 18, 14, 16 }[index]; p.FontWeight = index is 1 or 3 or 4 or 5 or 6 ? FontWeights.Bold : FontWeights.Normal;
                        p.FontStyle = index == 8 ? FontStyles.Italic : FontStyles.Normal;
                    })), Btn("RTL", () => Paragraphs(p => p.FlowDirection = FlowDirection.RightToLeft)), Btn("LTR", () => Paragraphs(p => p.FlowDirection = FlowDirection.LeftToRight)), IconButton("\uE721", Search, FindText));
                    Unavailable("•  List|•  Liste|• قائمة", "1.  2.", "1.1");
                    break;
                case 1:
                    Add(Btn("Ω", () => AskName("Symbol|Symbole|رمز", "", s => box.Selection.Text = s)));
                    Unavailable("Table|Tableau|جدول", "Image|Image|صورة", "Equation|Équation|معادلة", "Link|Lien|رابط", "Caption|Légende|تسمية", "Footnote|Note de bas de page|حاشية", "Page break|Saut de page|فاصل صفحة", "Section break|Saut de section|فاصل مقطع", "Header|En-tête|رأس", "Footer|Pied de page|تذييل", "Page №");
                    break;
                case 2:
                    void Page(double width, double height, double margin) { document = document! with { Page = new(width, height, margin) }; LayoutSheet(); Changed(); }
                    Add(Btn("A4", () => Page(210, 297, 25)), Btn("Letter", () => Page(216, 279, 25)), Btn("↻  90°", () => Page(document!.Page.HeightMm, document.Page.WidthMm, document.Page.MarginMm)));
                    foreach (int n in new[] { 15, 25, 30 }) Add(Btn(n + " mm", () => Page(document!.Page.WidthMm, document.Page.HeightMm, n)));
                    foreach (int n in new[] { 22, 30, 38 }) Add(Btn("↕ " + n, () => Paragraphs(p => p.LineHeight = n)));
                    foreach (int n in new[] { 0, 8, 16 }) Add(Btn("¶ " + n, () => Paragraphs(p => p.Margin = new(p.Margin.Left, 0, 0, n))));
                    foreach (int n in new[] { -20, 20 }) Add(Btn(n < 0 ? "←" : "→", () => Paragraphs(p => p.Margin = new(Math.Clamp(p.Margin.Left + n, 0, 260), 0, 0, p.Margin.Bottom))));
                    break;
                case 3:
                    Unavailable("Citation|Citation|استشهاد", "Manage references|Gérer les références|إدارة المراجع", InitialTitles[13], "Footnotes|Notes|حواشٍ", InitialTitles[4], InitialTitles[5], InitialTitles[6], "Cross-reference|Renvoi|إحالة"); break;
                case 4:
                    Add(Btn(Search, FindText), Btn("Words|Mots|الكلمات", CountWords));
                    foreach (var action in AssistLabels) Add(Btn(action, () => Assist(action)));
                    Unavailable("Spelling|Orthographe|الإملاء"); break;
                case 5: Unavailable("DOCX", "PDF", "Current section|Section actuelle|القسم الحالي", "Complete thesis|Thèse complète|الرسالة كاملة"); break;
            }
        }
        var menu = new ContextMenu();
        foreach (string label in AssistLabels) { var item = new MenuItem { Header = L(label) }; item.Click += (_, _) => Assist(label); menu.Items.Add(item); }
        box.ContextMenu = menu;
        string[] labels = ["Home|Accueil|الرئيسية", "Insert|Insertion|إدراج", "Layout|Disposition|تخطيط", "References|Références|المراجع", "Review|Révision|مراجعة", "Export|Exporter|تصدير"];
        void Select(int index)
        {
            ribbonTab = index; ContentFor(index); commands.Visibility = ribbonHidden ? Visibility.Collapsed : Visibility.Visible;
            foreach (var (i, b) in tabs.Children.OfType<Button>().Index()) b.Foreground = B(i == index ? "Sky" : "Ink");
        }
        foreach (var (i, label) in labels.Index()) tabs.Children.Add(Btn(label, () => { ribbonHidden = false; Select(i); }));
        Select(ribbonTab);
        var strip = new ScrollViewer { Content = commands, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        return Stack(Frame(tabs, right: Btn("⌃", () => { ribbonHidden = !ribbonHidden; Select(ribbonTab); })), strip);
    }
}
