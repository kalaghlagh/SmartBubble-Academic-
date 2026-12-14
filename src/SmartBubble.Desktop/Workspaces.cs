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
    const string Saved = UiSaved;
    const string Unsaved = UiUnsavedChanges;
    const string Failed = UiSaveFailedRetry;
    const string AddChapter = UiAddChapter;
    const string AddSection = UiAddSection;
    const string Chapter = UiChapter;
    string TextContent() => writer == null ? "" : new TextRange(writer.Document.ContentStart, writer.Document.ContentEnd).Text;
    void CountWords()
    {
        if (words != null) words.Text = L(UiWords) + "  " + TextContent().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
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
            savedState!.Text = L(UiSaving);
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
            _ = DocumentSurface.Load(target, RenderObject);
        session.Persist(next, () => throw new InvalidOperationException());
        if (redraw) Render();
    }
    readonly HashSet<Guid> folded = [];
    double treeOffset;
    UIElement Tree(Outline book)
    {
        var rows = Stack();
        var scroll = Scroll(rows);
        scroll.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = FindResource("Slim");
        scroll.Loaded += (_, _) => scroll.ScrollToVerticalOffset(treeOffset);
        scroll.ScrollChanged += (_, e) => { if (scroll.IsLoaded) treeOffset = e.VerticalOffset; };
        var children = book.Items.ToLookup(p => p.Parent);
        var ends = children.Select(g => g.Last().Id).ToHashSet();
        int hiddenBelow = int.MaxValue;
        foreach (var (item, depth) in book.Ordered())
        {
            if (depth > hiddenBelow) continue;
            var id = item.Id; var parent = children.Contains(id);
            bool expanded = !folded.Contains(id);
            hiddenBelow = parent && !expanded ? depth : int.MaxValue;
            var peers = children[item.Parent];
            bool container = item.Type is SectionType.Chapter or SectionType.Section;
            string child = item.Type == SectionType.Section ? ChildLabel : AddSection;
            void Toggle() { if (!SaveSection()) return; if (!folded.Add(id)) folded.Remove(id); Render(); }
            void InsertChild() => AskName(child, "", title => { folded.Remove(id); Switch(o => o.Insert(title, SectionType.Section, id), false); });
            var more = Options(MoreLabel, "\uE712", false,
                new(Rename, "\uE70F", () => AskName(Rename, item.Title, title => Switch(o => o.Change(id, title: title), false))),
                new(child, "\uE8A5", container ? InsertChild : null),
                new(expanded ? CollapseLabel : ExpandLabel, expanded ? "\uE70E" : "\uE70D", parent ? Toggle : null),
                new(UpLabel, "\uE74A", peers.First().Id == id ? null : () => Switch(o => o.Change(id, move: -1)), true),
                new(DownLabel, "\uE74B", ends.Contains(id) ? null : () => Switch(o => o.Change(id, move: 1))),
                new(Pending, "\uEA3A", () => Switch(o => o.Change(id, state: Completion.Pending)), true, "Muted"),
                new(Started, "\uE823", () => Switch(o => o.Change(id, state: Completion.Started)), false, "Amber"),
                new(Complete, "\uE73E", () => Switch(o => o.Change(id, state: Completion.Done)), false, "Positive"),
                new(DeleteLabel, "\uE74D", () => { if (Confirm(DeleteTree)) Switch(o => o.Without(id)); }, true, "Danger"));
            more.Tag = id;
            var row = new Grid { Height = 37, Background = B(id == book.Current ? "Selected" : "Surface"), ContextMenu = more.ContextMenu };
            foreach (double n in new[] { 25d, 24, 0, 24, 36 }) row.ColumnDefinitions.Add(new() { Width = n == 0 ? new(1, GridUnitType.Star) : new(n) });
            row.ColumnDefinitions[0].Width = new GridLength(25 + Math.Min(72, depth * 13));
            void Put(UIElement control, int column) { Grid.SetColumn(control, column); row.Children.Add(control); }
            if (parent)
            {
                var expand = Tool(expanded ? CollapseLabel : ExpandLabel, expanded ? "\uE70D" : vm.Rtl ? "\uE76B" : "\uE76C", Toggle);
                expand.Width = 24; expand.Padding = new(0); expand.HorizontalAlignment = HorizontalAlignment.Right; Put(expand, 0);
            }
            int role = Array.FindIndex(InitialTitles, t => t.Split('|').Contains(item.Title));
            string[] glyphs = ["\uE8A5", "\uEB52", "\uE73E", "\uE8D2", "\uE8FD", "\uEB9F", "\uE80A", "\uE8D2", "\uE82D", "\uE8A5", "\uE8A5", "\uE73E", "\uE897", "\uE82D", "\uE723"];
            Put(CommandGlyph(parent ? "\uE8B7" : item.Type == SectionType.Section ? "\uE8A5" : role < 0 ? "\uE8A5" : glyphs[role], "Sky"), 1);
            var open = Btn(OpenLabel, () => Switch(o => o with { Current = id }));
            open.Padding = new(2); open.Background = Brushes.Transparent; open.ToolTip = item.Title; open.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            open.Content = new TextBlock { Text = item.Title, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            Put(open, 2);
            var status = item.Status switch { Completion.Done => CommandGlyph("\uE73E", "Positive"), Completion.Started => CommandGlyph("\uE823", "Amber"), _ => CommandGlyph("\uEA3A", "Muted") };
            status.ToolTip = L(item.Status switch { Completion.Done => Complete, Completion.Started => Started, _ => Pending }); Put(status, 3); Put(more, 4);
            row.MouseEnter += (_, _) => row.Background = B(id == book.Current ? "Selected" : "Tile");
            row.MouseLeave += (_, _) => row.Background = B(id == book.Current ? "Selected" : "Surface");
            rows.Children.Add(row);
        }
        var add = Options(AddLabel, "\uE710", false, new(AddChapter, "\uE8B7", () => AskName(AddChapter, "", title => Switch(o => o.Insert(title, SectionType.Chapter), false))),
            new(AddLabel, "\uE8A5", () => AskName(TitleField, "", title => Switch(o => o.Insert(title, SectionType.Front), false))));
        return Frame(scroll, Frame(H(Structure), right: Row(add, Tool(CloseLabel, "\uE711", () => { if (SaveSection()) { structureOpen = false; Render(); } }))));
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
            var draft = data.Book(id) ?? Outline.Create(id, [L(UiDraft)]);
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
        if (compare) left.Children.Add(Btn(UiOriginal, () => { if (SaveSection()) { originalOpen = !originalOpen; Render(); } }));
        var header = Frame(T(title + "   /   " + part?.Title, 14, "Ink", true), left: left, right: Row(savedState, Btn(Save, () => SaveSection(), true)));
        if (part == null) return Frame(Tree(book), header);
        document = data.Content(part.Id) ?? new(part.Id, new(), [], !compare && ArabicDocument(vm.Active!.Language) ? Direction.Rtl : Direction.Ltr);
        activeObject = null;
        var editor = writer = DocumentSurface.Load(document, RenderObject);
        if (positions.TryGetValue(part.Id, out int offset) && editor.Document.ContentStart.GetPositionAtOffset(offset) is TextPointer point) editor.CaretPosition = point;
        editor.PreviewMouseLeftButtonDown += (_, e) =>
        {
            activeObject = null;
            for (var obj = e.OriginalSource as DependencyObject; obj is Visual; obj = VisualTreeHelper.GetParent(obj))
            {
                if (obj is FrameworkElement { Tag: Element } visual && LogicalTreeHelper.GetParent(visual) is InlineUIContainer container)
                {
                    activeObject = container; editor.Selection.Select(container.ElementStart, container.ElementEnd);
                    e.Handled = true; if (e.ClickCount == 2) Guard(EditInline); return;
                }
            }
        };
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
        var footer = Frame(Row(Hint(part.Title), words), right: Row(Hint(UiAutosave), slider, percent));
        UIElement body = scroll; UIElement side;
        if (compare)
        {
            var current = vm.Current!; var thumbs = Stack(H(UiPages));
            var sources = vm.Sources;
            side = Scroll(Stack(Pick(sources.Select(x => x.Title), sources.FindIndex(x => x.Hash == current.Hash), i => { if (SaveSection()) { vm.Current = sources[i]; Render(); } }),
                thumbs, Hint(UiExtractionUnavailable)));
            if (originalOpen)
            {
                var original = new ContentControl { Content = Btn(OpenLabel, () => FileOperation(current)) };
                body = Columns(2, Card(Frame(original, H(UiOriginal))), Frame(scroll, Hint(UiSeparateDraft)));
                Preview(current, original, thumbs);
            }
        }
        else side = Tree(book);
        return Frame(Drawer(side, body, structureOpen, 312), Stack(Card(header, 3), Ribbon()), footer);
    }
    static bool ArabicDocument(string code) => code.Trim().ToLowerInvariant() is "ar" or "arabic" or "العربية" or "عربي" || code.StartsWith("ar-", StringComparison.OrdinalIgnoreCase);
    void LayoutSheet()
    {
        var g = document!.Page;
        paper.Width = g.WidthMm * 3.78; paper.MinHeight = g.HeightMm * 3.78; paper.Padding = new(g.MarginMm * 3.78);
        foreach (var image in Controls<Image>(writer!))
        {
            var value = image.Tag as Element ?? (image.Parent as FrameworkElement)?.Tag as Element;
            if (value?.Kind == Kind.Image) image.Width = Math.Min(AvailableWidth, value.Width ?? 250);
        }
        writer!.MinHeight = paper.MinHeight - 2 * g.MarginMm * 3.78;
    }
}
