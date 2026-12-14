using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using SmartBubble.Domain;
using SmartBubble.Application;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    SectionSession? session;
    RichTextBox? writer;
    Document? document;
    bool structureOpen, draftMode, originalOpen = true, ribbonHidden;
    int ribbonTab;
    double scale = .84;
    readonly DispatcherTimer autosave = new() { Interval = TimeSpan.FromMilliseconds(950) };
    readonly Dictionary<Guid, int> positions = [];
    TextBlock? savedState, words;
    Border paper = null!;
    const string Saved = "Saved|Enregistré|محفوظ";
    const string Unsaved = "Unsaved changes|Non enregistré|تغييرات غير محفوظة";
    const string Failed = "Save failed · retry|Échec · réessayer|تعذر الحفظ · أعد المحاولة";
    const string AddChapter = "Add chapter|Ajouter un chapitre|إضافة فصل";
    const string AddSection = "Add section|Ajouter une section|إضافة قسم";
    const string Chapter = "Chapter|Chapitre|فصل";
    string TextContent() => writer == null ? "" : new TextRange(writer.Document.ContentStart, writer.Document.ContentEnd).Text;
    void CountWords()
    {
        if (words != null) words.Text = L("Words|Mots|الكلمات") + "  " + TextContent().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
    }
    void Changed()
    {
        if (session == null || writer == null) return;
        session.Changed(); savedState!.Text = L(Unsaved); autosave.Stop(); autosave.Start();
    }
    void Auto(object? sender, EventArgs e) { autosave.Stop(); CountWords(); SaveSection(false); }
    bool SaveSection(bool report = true)
    {
        if (session == null || writer == null || document == null) return true;
        if (!session.Dirty) return true;
        autosave.Stop();
        try
        {
            savedState!.Text = L("Saving…|Enregistrement…|جار الحفظ…");
            session.Persist(session.Book.Change(document.Id), () => DocumentSurface.Capture(writer, document));
            savedState.Text = L(Saved); CountWords(); return true;
        }
        catch (Exception ex)
        {
            App.Log(ex); savedState!.Text = L(Failed);
            if (App.IsSmoke) throw;
            if (report) MessageBox.Show(this, L(Failed)); return false;
        }
    }
    void Switch(Func<Outline, Outline> change, bool redraw = true)
    {
        if (!SaveSection() || session == null) return;
        if (document != null && writer != null) positions[document.Id] = writer.Document.ContentStart.GetOffsetToPosition(writer.CaretPosition);
        var next = change(session.Book);
        if (next.Current is Guid id && next.Current != session.Book.Current && data.Content(id) is Document target)
            _ = DocumentSurface.Load(target);
        session.Persist(next, () => throw new InvalidOperationException());
        if (redraw) Render();
    }
    UIElement Tree(Outline book)
    {
        var parents = book.Items.Select(x => x.Parent).ToHashSet();
        var tree = new TreeView { Background = Brushes.Transparent, BorderThickness = new(0), Foreground = B("Ink") };
        Dictionary<Guid, TreeViewItem> nodes = [];
        foreach (var (item, _) in book.Ordered())
        {
            var id = item.Id;
            string marker = item.Status switch { Completion.Done => "✓  ", Completion.Started => "◐  ", _ => "○  " };
            var actions = new List<(string, Action)>{
                (Rename,()=>AskName(Rename,item.Title,s=>Switch(o=>o.Change(id,title:s),false))),
                ("↑  Move up|↑  Monter|↑  أعلى",()=>Switch(o=>o.Change(id,move:-1))),
                ("↓  Move down|↓  Descendre|↓  أسفل",()=>Switch(o=>o.Change(id,move:1))),
                (Pending,()=>Switch(o=>o.Change(id,state:Completion.Pending))),
                (Started,()=>Switch(o=>o.Change(id,state:Completion.Started))),
                (Complete,()=>Switch(o=>o.Change(id,state:Completion.Done))),
                (DeleteLabel,()=>{
                    if(Confirm("Delete this element, its text and all nested sections?|Supprimer cet élément, son texte et toutes ses sous-sections ?|حذف العنصر ونصه وكل الأقسام الفرعية؟"))Switch(o=>o.Without(id));
                })};
            if (item.Type is SectionType.Chapter or SectionType.Section)
            {
                string addLabel = item.Type == SectionType.Chapter ? AddSection : "Add subsection|Ajouter une sous-section|إضافة قسم فرعي";
                actions.Insert(0, (addLabel, () => AskName(addLabel, "", s => Switch(o => o.Insert(s, SectionType.Section, id), false))));
            }
            var button = Btn(item.Title, () => Switch(o => o with { Current = id }));
            button.Content = TLiteral(marker + item.Title); button.Padding = new(2); button.Background = id == book.Current ? B("Selected") : Brushes.Transparent;
            var more = More(actions.ToArray());
            var node = new TreeViewItem { IsExpanded = true, Header = Row(button, more), ContextMenu = more.ContextMenu };
            if (parents.Contains(id))
            {
                var expand = new MenuItem { Header = L("Expand|Développer|توسيع") };
                expand.Click += (_, _) => node.IsExpanded = true;
                var collapse = new MenuItem { Header = L("Collapse|Réduire|طي") };
                collapse.Click += (_, _) => node.IsExpanded = false;
                node.ContextMenu.Items.Add(expand); node.ContextMenu.Items.Add(collapse);
            }
            nodes[id] = node;
            if (item.Parent is Guid parent) nodes[parent].Items.Add(node); else tree.Items.Add(node);
        }
        var add = More((AddChapter, () => AskName(AddChapter, "", s => Switch(o => o.Insert(s, SectionType.Chapter), false))),
            ("Add element|Ajouter un élément|إضافة عنصر", () => AskName(TitleField, "", s => Switch(o => o.Insert(s, SectionType.Front), false))));
        add.Content = "+";
        return Frame(tree, Frame(H(Structure), right: Row(add, IconButton("\uE711", Cancel, () => { if (SaveSection()) { structureOpen = false; Render(); } }))));
    }
    UIElement Editor(bool compare)
    {
        draftMode = compare;
        if (compare && vm.Current == null)
        {
            var list = Stack(H(Names[3]), Btn(ImportLabel, () => FileOperation(), true));
            foreach (var src in vm.Sources) list.Children.Add(Btn(src.Title, () => { vm.Current = src; Render(); }));
            return Scroll(Pad(list));
        }
        if (compare)
        {
            var id = new Guid(Convert.FromHexString(vm.Current!.Hash[..32]));
            var draft = data.Book(id) ?? Outline.Create(id, [L("Draft|Brouillon|مسودة")]);
            if (data.Book(id) == null) data.SaveBook(draft);
            session = new(data, draft);
        }
        else if (session == null && vm.Active != null) session = new(data, data.Book(vm.Active.Id) ?? NewOutline(vm.Active.Id));
        if (session == null) return Btn(Names[2], () => vm.Navigate(Screen.Projects));
        var book = session.Book;
        var part = book.Items.Find(x => x.Id == book.Current);
        writer = null; document = null;
        savedState = Hint(Saved); words = Hint("");
        var title = compare ? vm.Current!.Title : vm.Active!.Title;
        var toggle = IconButton("\uE8FD", Structure, () => { if (SaveSection()) { structureOpen = !structureOpen; Render(); } });
        var back = Btn(compare ? ImportLabel : "‹  " + L(Names[2]), () =>
        {
            if (!SaveSection()) return;
            if (compare) FileOperation(); else vm.Navigate(Screen.Projects);
        });
        var left = Row(back, toggle);
        if (compare) left.Children.Add(Btn("Original|Original|الأصل", () => { if (SaveSection()) { originalOpen = !originalOpen; Render(); } }));
        var header = Frame(T(title + "   /   " + part?.Title, 14, "Ink", true), left: left, right: Row(savedState, Btn(Save, () => SaveSection(), true)));
        if (part == null) return Frame(Tree(book), header);
        document = data.Content(part.Id) ?? new(part.Id, new(), [], !compare && vm.Active!.Language.StartsWith("ar") ? Direction.Rtl : Direction.Ltr);
        var editor = writer = DocumentSurface.Load(document);
        if (positions.TryGetValue(part.Id, out int offset) && editor.Document.ContentStart.GetPositionAtOffset(offset) is TextPointer point) editor.CaretPosition = point;
        editor.TextChanged += (_, _) => { if (editor == writer) Changed(); }; CountWords();
        autosave.Tick -= Auto; autosave.Tick += Auto;
        paper = new Border
        {
            Background = Brushes.White,
            Child = editor,
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new(14),
            LayoutTransform = new ScaleTransform(scale, scale),
            FlowDirection = FlowDirection.LeftToRight
        };
        LayoutSheet();
        var scroll = Scroll(paper); scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        var percent = Hint($"{scale:P0}");
        var slider = new Slider { Minimum = .35, Maximum = 1.8, Value = scale, Width = 120, VerticalAlignment = VerticalAlignment.Center };
        slider.ValueChanged += (_, _) => { scale = slider.Value; percent.Text = $"{scale:P0}"; paper.LayoutTransform = new ScaleTransform(scale, scale); };
        var footer = Frame(Row(Hint(part.Title), words), right: Row(Hint("Autosave|Sauvegarde auto|حفظ تلقائي"), slider, percent));
        UIElement body = scroll; UIElement side;
        if (compare)
        {
            var current = vm.Current!; var thumbs = Stack(H("Pages|Pages|الصفحات"));
            var sources = vm.Sources;
            side = Scroll(Stack(Pick(sources.Select(x => x.Title), sources.FindIndex(x => x.Hash == current.Hash), i => { if (SaveSection()) { vm.Current = sources[i]; Render(); } }),
                thumbs, Hint("Extraction unavailable|Extraction indisponible|الاستخراج غير متاح")));
            if (originalOpen)
            {
                var original = new ContentControl { Content = Btn(OpenLabel, () => FileOperation(current)) };
                body = Columns(2, Card(Frame(original, H("Original|Original|الأصل"))), Frame(scroll, Hint("Separate draft|Brouillon indépendant|مسودة منفصلة")));
                Preview(current, original, thumbs);
            }
        }
        else side = Tree(book);
        return Frame(Drawer(side, body, structureOpen, 312), Stack(Card(header, 3), Ribbon()), footer);
    }
    void LayoutSheet()
    {
        var g = document!.Page;
        paper.Width = g.WidthMm * 3.78; paper.MinHeight = g.HeightMm * 3.78; paper.Padding = new(g.MarginMm * 3.78);
        writer!.MinHeight = paper.MinHeight - 2 * g.MarginMm * 3.78;
    }
}
