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
    UIElement Library()
    {
        var sources = vm.Sources;
        var list = new ListBox();
        var details = new ContentControl();
        var search = global = Input(vm.Query, Search);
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
            panel.Children.Add(Row(Btn("Preview|Aperçu|معاينة", () => PreviewDialog(s)), Btn("Link to…|Associer à…|ربط بـ…", () =>
            {
                var links = Stack();
                void AddLink(Guid id, string label)
                {
                    var box = Check(label, data.Links(id).Contains(s.Hash)); box.Click += (_, _) => Guard(() => data.Link(id, s.Hash, box.IsChecked == true)); links.Children.Add(box);
                }
                foreach (var w in data.Spaces()) AddLink(w.Id, w.Name);
                foreach (var p in vm.Projects) AddLink(p.Id, p.Title);
                foreach (var c in data.Conversations()) AddLink(c.Id, L(History) + " · " + c.Title);
                if (links.Children.Count == 0) links.Children.Add(Hint(Empty));
                Modal(SourcesLabel, links);
            })));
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
        var panel = Stack(T(Names[5], 24, "Ink", true), H("General|Général|عام"), Btn("Enter to send|Entrée pour envoyer|إرسال بمفتاح الإدخال", () => vm.Configure(o with { EnterSends = !o.EnterSends })), Hint(o.EnterSends ? "Enter" : "Ctrl+Enter"), Btn(ProviderTitle, () => { showProviders = true; Render(); }, true),
            Card(Stack(H("Appearance|Apparence|المظهر"), Hint(LanguageField),
                Pick(["English", "Français", "العربية"], Array.IndexOf(langs, o.Language), i => vm.Configure(o with { Language = langs[i] })),
                Hint("Theme|Thème|السمة"), Pick([L("Dark|Sombre|داكن"), L("Light|Clair|فاتح"), L("System|Système|النظام")], o.SystemTheme ? 2 : o.Light ? 1 : 0, i => vm.Configure(o with { Light = i == 1, SystemTheme = i == 2 })))),
            Card(Stack(H("Academic preferences|Préférences académiques|التفضيلات الأكاديمية"), Btn(Prefs, () => ProfileDialog(Guid.Empty)), Hint("Citation style|Style bibliographique|نمط الاقتباس"),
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
        panel.Children.Add(Card(Stack(H(VoiceLabel), Hint(string.Join("    ", langs.Select(l => l + "  " + (voice.Supports(l) ? "✓" : L(Later))))))));
        panel.Children.Add(Card(Stack(H("About|À propos|حول"), Hint(Title + "   ·   .NET 10"))));
        panel.MaxWidth = 820;
        return Scroll(Pad(panel));
    }
}
