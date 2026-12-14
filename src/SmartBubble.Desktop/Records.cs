using System.Windows;
using System.Windows.Controls;
using SmartBubble.Domain;
using Microsoft.Win32;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    const string TitleField = "Title|Titre|العنوان";
    const string Category = "Category|Catégorie|الفئة";
    const string Collection = "Collection|Collection|المجموعة";
    const string LanguageField = "Language|Langue|اللغة";
    const string NewProject = "New thesis|Nouvelle thèse|رسالة جديدة";
    UIElement Projects()
    {
        var projects = vm.Projects;
        var list = new ListBox();
        var form = new ContentControl();
        var search = Input("", Search);
        void Edit(Thesis? project)
        {
            var p = project ?? new Thesis(Guid.NewGuid(), "", Language: vm.Options.Language);
            var panel = Stack(H(project == null ? NewProject : "Edit metadata|Modifier les données|تعديل البيانات"));
            TextBox Field(string label, string value, bool file = false)
            {
                var field = Input(value, label);
                panel.Children.Add(Hint(label));
                var browse = Btn("…", () =>
                {
                    var dialog = new OpenFileDialog { Filter = label.Contains("Logo") ? "Images|*.png;*.jpg;*.jpeg" : "Templates|*.docx;*.dotx" };
                    if (dialog.ShowDialog(this) == true) field.Text = dialog.FileName;
                });
                panel.Children.Add(file ? Frame(field, right: browse) : field);
                return field;
            }
            var title = Field(TitleField, p.Title);
            var sub = Field("Subtitle|Sous-titre|العنوان الفرعي", p.Subtitle);
            var student = Field("Student|Étudiant|الطالب", p.Student);
            var degree = Field("Degree|Diplôme|الدرجة", p.Degree);
            var spec = Field("Specialization|Spécialité|التخصص", p.Specialization);
            var uni = Field("University|Université|الجامعة", p.University);
            var faculty = Field("Faculty|Faculté|الكلية", p.Faculty);
            var dept = Field("Department|Département|القسم", p.Department);
            var supervisor = Field("Supervisor|Directeur de thèse|المشرف", p.Supervisor);
            var year = Field("Academic year|Année universitaire|السنة الجامعية", p.Year);
            var lang = Field(LanguageField, p.Language);
            var logo = Field("University Logo|Logo universitaire|شعار الجامعة", p.Logo, true);
            var template = Field("Template reference|Modèle|القالب", p.Template, true);
            var save = Btn(Save, () => vm.Save(new(p.Id, title.Text.Trim(), sub.Text, student.Text, degree.Text, spec.Text,
                uni.Text, faculty.Text, dept.Text, supervisor.Text, year.Text, lang.Text, logo.Text, template.Text)), true);
            save.IsEnabled = !string.IsNullOrWhiteSpace(title.Text);
            title.TextChanged += (_, _) => save.IsEnabled = !string.IsNullOrWhiteSpace(title.Text);
            form.Content = Frame(Scroll(panel), bottom: save);
        }
        void Filter()
        {
            list.Items.Clear();
            foreach (var p in projects.Where(p => StudioViewModel.Matches(search.Text, p.Title, p.Student, p.University, p.Specialization, p.Year)))
            {
                var item = new ListBoxItem
                {
                    Tag = p,
                    Content = Stack(T(p.Title, 14, "Ink", true),
                    Hint(string.Join("  ·  ", new[] { p.Student, p.Degree, p.University, p.Year }.Where(s => s.Length > 0))))
                };
                list.Items.Add(item);
                if (p.Id == vm.Active?.Id) item.IsSelected = true;
            }
            if (list.SelectedIndex < 0) Edit(null);
        }
        Thesis? Selected() => (list.SelectedItem as ListBoxItem)?.Tag as Thesis;
        void Open()
        {
            if (Selected() is not Thesis p) return;
            vm.Active = p;
            vm.Navigate(Screen.Workspace);
        }
        var open = Btn(OpenLabel, Open, true);
        var remove = Btn("Delete|Supprimer|حذف", () =>
        {
            if (Selected() is Thesis p && MessageBox.Show(this, L("Delete project, conversations and memory?|Supprimer le projet, les discussions et la mémoire ?|حذف المشروع والمحادثات والذاكرة؟") + "\n" + p.Title,
                Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes) vm.Delete(p);
        });
        open.IsEnabled = remove.IsEnabled = false;
        list.SelectionChanged += (_, _) => { open.IsEnabled = remove.IsEnabled = Selected() != null; Edit(Selected()); };
        list.MouseDoubleClick += (_, _) => Open();
        search.TextChanged += (_, _) => Filter();
        Filter();
        var table = Frame(list, Stack(T(Names[2], 22, "Ink", true), Hint(Search), search,
            Hint("Title   /   Student · Degree · University · Year|Titre   /   Étudiant · Diplôme · Université · Année|العنوان   /   الطالب · الدرجة · الجامعة · السنة")),
            Row(Btn(NewProject, () => { list.SelectedIndex = -1; Edit(null); }), open, remove));
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new() { Width = new(3, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new() { Width = new(2, GridUnitType.Star), MinWidth = 240 });
        var splitter = new GridSplitter { Width = 4, Background = System.Windows.Media.Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch };
        var side = Card(form);
        Grid.SetColumn(splitter, 1); Grid.SetColumn(side, 2);
        return Add(grid, Card(table), splitter, side);
    }

    UIElement Library()
    {
        var sources = vm.Sources;
        var list = new ListBox();
        var details = new ContentControl();
        var search = Input(vm.Query, Search);
        var count = Hint("");
        string category = "", collection = "", format = "";
        void Filter()
        {
            list.Items.Clear();
            details.Content = Hint(Empty);
            foreach (var s in sources.Where(s => (category == "" || s.Category == category)
                && (collection == "" || s.Collection == collection) && (format == "" || s.Extension == format)
                && StudioViewModel.Matches(search.Text, s.Title, s.Author, s.Doi, s.Notes, s.Category, s.Collection)))
            {
                var item = new ListBoxItem
                {
                    Tag = s,
                    Content = Stack(T(s.Title, 14, "Ink", true),
                    Hint($"{s.Extension[1..].ToUpperInvariant()}    {s.Author}    {s.Category}    {s.Collection}"))
                };
                list.Items.Add(item);
                if (s.Hash == vm.Current?.Hash) item.IsSelected = true;
            }
            if (list.SelectedIndex < 0 && list.Items.Count > 0) list.SelectedIndex = 0;
            count.Text = $"{list.Items.Count} / {sources.Count}";
        }
        void Inspect(Source s)
        {
            vm.Current = s;
            var panel = Stack(H("Metadata|Métadonnées|البيانات الوصفية"), Hint($"{s.Extension}   ·   {s.Bytes:N0} B"));
            TextBox Field(string name, string value)
            {
                var field = Input(value, name);
                panel.Children.Add(Hint(name)); panel.Children.Add(field);
                return field;
            }
            var title = Field(TitleField, s.Title);
            var author = Field("Author|Auteur|المؤلف", s.Author);
            var cat = Field(Category, s.Category);
            var group = Field(Collection, s.Collection);
            var doi = Field("DOI", s.Doi);
            var notes = Field("Notes|Notes|ملاحظات", s.Notes);
            notes.AcceptsReturn = true; notes.MinHeight = 64; notes.TextWrapping = TextWrapping.Wrap; notes.MaxLength = 4000;
            panel.Children.Add(Row(Btn(Save, () => vm.Update(s with
            {
                Title = title.Text.Trim(),
                Author = author.Text,
                Category = cat.Text.Trim(),
                Collection = group.Text.Trim(),
                Doi = doi.Text,
                Notes = notes.Text
            }), true),
                Btn("Open copy|Ouvrir une copie|فتح نسخة", () => FileOperation(s))));
            panel.Children.Add(Hint("SHA-256\n" + s.Hash));
            details.Content = Scroll(panel);
        }
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is ListBoxItem { Tag: Source s }) Inspect(s); };
        search.TextChanged += (_, _) => { vm.Query = search.Text; Filter(); };
        var filters = Stack(H("Filters|Filtres|مرشحات"));
        void Choices(string label, IEnumerable<string> values, Action<string> set)
        {
            var items = values.Where(s => s.Length > 0).Distinct().Order().Prepend("").ToArray();
            filters.Children.Add(Hint(label));
            filters.Children.Add(Pick(items.Select(x => x == "" ? L("All|Tous|الكل") : x), 0, i => { set(items[i]); Filter(); }));
        }
        Choices(Collection, sources.Select(x => x.Collection), x => collection = x);
        Choices(Category, sources.Select(x => x.Category), x => category = x);
        Choices("Format|Format|الصيغة", sources.Select(x => x.Extension), x => format = x);
        Filter();
        return Panes(Card(Scroll(filters)), Card(Frame(list, Stack(Row(H(Names[4]), count), Hint(Search), search),
            Btn(ImportLabel, () => FileOperation(), true))), Card(details), 22, 31);
    }
    UIElement Settings()
    {
        if (showProviders) return ProviderPanel();
        var o = vm.Options;
        string[] langs = ["en", "fr", "ar"];
        var panel = Stack(T(Names[5], 22, "Ink", true), Btn(ProviderTitle, () => { showProviders = true; Render(); }, true),
            Card(Stack(H("Appearance|Apparence|المظهر"), Hint(LanguageField),
                Pick(["English", "Français", "العربية"], Array.IndexOf(langs, o.Language), i => vm.Configure(o with { Language = langs[i] })),
                Hint("Theme|Thème|السمة"), Pick([L("Dark|Sombre|داكن"), L("Light|Clair|فاتح")], o.Light ? 1 : 0, i => vm.Configure(o with { Light = i == 1 })))),
            Card(Stack(H("Academic preferences|Préférences académiques|التفضيلات الأكاديمية"), Hint("Citation style|Style bibliographique|نمط الاقتباس"),
                Pick(["APA", "MLA", "IEEE"], Array.IndexOf(new[] { "APA", "MLA", "IEEE" }, o.Citation), i => vm.Configure(o with { Citation = new[] { "APA", "MLA", "IEEE" }[i] })))),
            Card(Stack(H("Storage & privacy|Stockage et confidentialité|التخزين والخصوصية"),
                Hint(o.Imports.Length == 0 ? "Default import folder|Dossier d’import par défaut|مجلد الاستيراد الافتراضي" : o.Imports),
                Btn("Choose import folder|Choisir le dossier|اختر المجلد", () =>
                {
                    var dialog = new OpenFolderDialog();
                    if (dialog.ShowDialog(this) == true) vm.Configure(o with { Imports = dialog.FolderName });
                }),
                Pick([L("Local only|Local uniquement|محلي فقط"), L("Ask before cloud use|Demander avant tout envoi|السؤال قبل الإرسال")],
                    o.OfflineOnly ? 0 : 1, i => vm.Configure(o with { OfflineOnly = i == 0 })), Hint(o.OfflineOnly ? "Cloud disabled|Cloud désactivé|السحابة معطلة" : "Consent required|Accord requis|الموافقة مطلوبة"))),
            Card(Stack(H("Preferred provider type|Type de fournisseur préféré|نوع المزود المفضل"),
                Pick([L("Local|Local|محلي"), L("Cloud|Cloud|سحابي")], o.ProviderMode == "Local" ? 0 : 1, i => vm.Configure(o with { ProviderMode = i == 0 ? "Local" : "Cloud" })))),
            Card(Stack(H("Document intelligence|Analyse documentaire|تحليل المستندات"), Hint(IPC.IPythonDocumentIntelligence.Model),
                Pick(["CPU", "GPU"], o.Device == "CPU" ? 0 : 1, i => vm.Configure(o with { Device = i == 0 ? "CPU" : "GPU" })),
                Hint("Preferred hardware only. Runtime unverified.|Matériel préféré. Environnement non vérifié.|تفضيل العتاد فقط. بيئة التشغيل غير متحققة."), Hint(Later))));
        panel.MaxWidth = 820;
        return Scroll(panel);
    }
}
