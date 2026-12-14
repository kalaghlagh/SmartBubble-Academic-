using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SmartBubble.Domain;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    UIElement Composer(bool task)
    {
        string label = task ? "Describe a task|Décrire une tâche|صف المهمة" : "Ask about selected sources|Interroger les sources|اسأل عن المصادر";
        var box = Input(task ? vm.TaskDraft : vm.Draft, label);
        box.AcceptsReturn = true;
        box.TextWrapping = TextWrapping.Wrap;
        box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        box.MinHeight = 54; box.MaxHeight = 105; box.MaxLength = 8000;
        box.TextChanged += (_, _) => { if (task) vm.TaskDraft = box.Text; else vm.Draft = box.Text; };
        return Stack(Hint(label), box, Frame(Hint(Later), right: Btn("Send|Envoyer|إرسال")));
    }
    UIElement Brain()
    {
        var sources = vm.Sources;
        var subjects = sources.Select(s => s.Category).Concat(vm.Projects.Select(p => p.Specialization))
            .Where(x => x.Length > 0).Distinct().Order().Prepend("").ToList();
        if (!subjects.Contains(vm.Subject)) vm.Subject = "";
        if (research.Scope(vm.Active?.Id ?? Guid.Empty, vm.Subject)) { vm.Draft = ""; vm.Selected.Clear(); memoryOpen = false; }
        var filter = Input("", Search);
        var list = Stack();
        var selected = Hint("");
        void Count() => selected.Text = L("Selected sources|Sources sélectionnées|المصادر المحددة") + "   " + vm.Selected.Count;
        void Refresh()
        {
            list.Children.Clear();
            foreach (var s in sources.Where(s => (vm.Subject == "" || s.Category == vm.Subject)
                && StudioViewModel.Matches(filter.Text, s.Title, s.Author, s.Collection)))
            {
                var check = new CheckBox { Content = T(s.Title), IsChecked = vm.Selected.Contains(s.Hash), VerticalContentAlignment = VerticalAlignment.Center };
                check.Click += (_, _) => { if (check.IsChecked == true) vm.Selected.Add(s.Hash); else vm.Selected.Remove(s.Hash); Count(); };
                list.Children.Add(check);
            }
            if (list.Children.Count == 0) list.Children.Add(Hint(Empty));
            Count();
        }
        filter.TextChanged += (_, _) => Refresh();
        Refresh();
        var left = Scroll(Stack(ChatList(), H("Sources|Sources|المصادر"), Hint("Academic subject|Discipline|المادة"),
            Pick(subjects.Select(x => x == "" ? L("All subjects|Toutes les disciplines|كل المواد") : x), subjects.IndexOf(vm.Subject),
                i => { vm.Subject = subjects[i]; Render(); }), Hint("Research project|Projet de recherche|مشروع البحث"), ProjectPicker(),
            Hint(Search), filter, selected, Btn(ImportLabel, () => FileOperation(), true), list));
        var center = Conversation();
        string[] tools = ["Learn|Apprendre|تعلم","Summarize|Résumer|تلخيص","Literature review|Revue de littérature|مراجعة الأدبيات",
            "Research outline|Plan de recherche|خطة البحث","Compare studies|Comparer les études|مقارنة الدراسات",
            "Research gap analysis|Lacunes de recherche|الفجوات البحثية","Mind maps|Cartes mentales|خرائط ذهنية",
            "Flashcards|Fiches|بطاقات","Quiz and exam|Quiz et examen|اختبارات","Teaching materials|Supports de cours|مواد تعليمية"];
        var tiles = new UniformGrid { Columns = 2 };
        string[] symbols = ["\uE82D", "\uE8BC", "\uE8F1", "\uE8FD", "\uE8B1", "\uE9D9", "\uE8A7", "\uE8C8", "\uE9F9", "\uE7BE"];
        foreach (var (i, label) in tools.Index())
        {
            var button = Btn(label, () =>
            {
                if (i is 2 or 4 or 5) { MessageBox.Show(this, L("Verified research requires future retrieval tools.|La recherche vérifiée nécessite les futurs outils.|يتطلب البحث الموثق أدوات استرجاع لاحقة.")); return; }
                research.Action = Actions[i]; memoryOpen = false; Render();
            });
            button.Padding = new(3);
            var mark = T(symbols[i], 16, "AI");
            mark.FontFamily = new("Segoe MDL2 Assets");
            var caption = T(label, 12);
            mark.TextAlignment = caption.TextAlignment = TextAlignment.Center;
            button.Content = Stack(mark, caption);
            tiles.Children.Add(button);
        }
        return Panes(Card(left, 8), Card(center, 14, "Ground"), Card(Scroll(Stack(H("Academic Studio|Studio académique|الاستوديو الأكاديمي"),
            Hint(Limited), tiles, H(Artifacts), ArtifactList())), 8), 25, 28);
    }
    UIElement Agent()
    {
        var plan = Stack(T(Names[1], 20, "AI", true), Hint(Later), H("Task plan|Plan de travail|خطة المهمة"),
            Hint("Execution steps|Étapes d’exécution|خطوات التنفيذ"), Hint(Empty), Hint("Progress|Progression|التقدم"),
            new ProgressBar { IsEnabled = false, Height = 4 }, Row(Btn("Cancel|Annuler|إلغاء"), Btn("Undo|Annuler les changements|تراجع")),
            H("Approval requests|Demandes d’approbation|طلبات الموافقة"),
            Add(new UniformGrid { Columns = 2 }, Card(Stack(Hint("Before|Avant|قبل"), Hint(Empty))), Card(Stack(Hint("After|Après|بعد"), Hint(Empty)))),
            Row(Btn("Approve|Approuver|موافقة"), Btn("Reject|Refuser|رفض")));
        return Panes(Card(Scroll(Stack(H(History), Hint(Empty)))), Card(Frame(Scroll(plan), bottom: Composer(true)), 12, "Ground"),
            Card(Scroll(Stack(H("References|Références|المراجع"), Hint(Empty), H(Artifacts), Hint(Empty)))));
    }

    UIElement Editor(bool compare)
    {
        var doc = new Document(vm.Active?.Id ?? Guid.NewGuid(), new Domain.Geometry(), [], vm.Rtl ? Direction.Rtl : Direction.Ltr);
        var toolbar = Row(Btn("B"), Btn("I"), Btn("U"), Btn("¶"), Btn("≡"), Btn(Save), Hint(Later));
        var sheet = new Border
        {
            Background = Brushes.White,
            Width = doc.Page.WidthMm * 2,
            Height = doc.Page.HeightMm * 2,
            Margin = new(10),
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = compare ? "" : vm.Active?.Title,
                TextAlignment = TextAlignment.Center,
                Foreground = Brushes.Black,
                FontSize = 20,
                TextWrapping = TextWrapping.Wrap,
                Margin = new(45, 90, 45, 45)
            }
        };
        var canvas = Scroll(sheet);
        canvas.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
        var zoom = new Slider { Minimum = 40, Maximum = 180, Value = 100, Width = 95, VerticalAlignment = VerticalAlignment.Center };
        var percent = Hint("100%");
        zoom.ValueChanged += (_, _) => { sheet.LayoutTransform = new ScaleTransform(zoom.Value / 100, zoom.Value / 100); percent.Text = $"{zoom.Value:F0}%"; };
        var footer = Row(Btn("‹"), Hint("A4"), Btn("›"), zoom, percent, Hint("Preview only|Aperçu uniquement|معاينة فقط"));
        UIElement left, right, body;
        if (compare)
        {
            var s = vm.Current;
            var available = vm.Sources;
            var choose = Pick(available.Select(x => x.Title), available.FindIndex(x => x.Hash == s?.Hash), i => { vm.Current = available[i]; Render(); });
            var thumbs = Stack(H("Pages|Pages|الصفحات"), Hint(s?.Title ?? Empty));
            var original = new ContentControl { Content = Hint(Empty) };
            if (s != null)
            {
                original.Content = Stack(T(s.Title), Btn("Open copy|Ouvrir une copie|فتح نسخة", () => FileOperation(s)));
                Preview(s, original, thumbs);
            }
            left = Scroll(Stack(Btn(ImportLabel, () => FileOperation(), true), choose, thumbs, H("Structure|Structure|البنية"), Hint(Later)));
            body = Add(new UniformGrid { Columns = 2 }, Card(Frame(original, H("Original|Original|الأصل")), 5),
                Card(Frame(canvas, H("Editable host|Zone d’édition|مساحة التحرير")), 5));
            right = Scroll(Stack(H("Inspector|Inspecteur|الفاحص"), Hint("Extraction · PaddleOCR-VL 1.8"), Hint(Later),
                H("Validation|Validation|التحقق"), Hint(Empty)));
        }
        else
        {
            var outline = new TreeViewItem { Header = vm.Active?.Title, IsExpanded = true, Foreground = B("Ink") };
            outline.Items.Add(new TreeViewItem { Header = L("Title page|Page de titre|صفحة العنوان"), Foreground = B("Ink") });
            var tree = new TreeView { Background = Brushes.Transparent, BorderThickness = new(0) };
            tree.Items.Add(outline);
            left = Stack(Btn(Names[2], () => vm.Navigate(Screen.Projects)), H("Outline|Plan|المخطط"), tree);
            right = Scroll(Stack(H("Academic Assistant|Assistant académique|المساعد الأكاديمي"), Hint(Later)));
            body = canvas;
        }
        return Frame(Panes(Card(left, 6), Frame(body, bottom: footer), Card(right, 8), 22, 23), Card(toolbar, 2));
    }
}
