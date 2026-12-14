using System.Windows;
using System.Windows.Controls;
using SmartBubble.Domain;
using Microsoft.Win32;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    const string TitleField = UiTitle;
    const string Category = UiCategory;
    const string Collection = UiCollection;
    const string LanguageField = UiLanguage;
    const string NewProject = UiNewThesis;
    void AssociateSource(Source s)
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

    }
    void ConfirmSource(Source source)
    {
        var refs = data.DependenciesOf(source);
        var body = Stack(H(source.Title), Hint(L(FileType) + " · " + source.Extension.ToUpperInvariant()), T(DeleteHint), H(AffectedLinks));
        var owners = refs.Owners.ToHashSet();
        foreach (var w in data.Spaces().Where(w => owners.Remove(w.Id))) body.Children.Add(TLiteral(L(w.Subject ? SubjectGroup : ProjectGroup) + " · " + w.Name));
        foreach (var p in vm.Projects.Where(p => owners.Remove(p.Id))) body.Children.Add(TLiteral(L(Names[2]) + " · " + p.Title));
        foreach (var chat in data.Conversations().Where(c => owners.Remove(c.Id))) body.Children.Add(TLiteral(L(History) + " · " + chat.Title));
        foreach (var id in owners) body.Children.Add(TLiteral(id.ToString()));
        if (refs.Owners.Length == 0) body.Children.Add(Hint(NoneLabel));
        if (refs.HasDraft) body.Children.Add(Hint(DraftHint));
        if (refs.HistoricalReferences > 0) body.Children.Add(Hint(L(HistoryLabel) + " · " + refs.HistoricalReferences));
        Modal(DeleteDoc, body, Row(Btn(Cancel, Dismiss), Tool(ConfirmDelete, "\uE74D", () =>
        {
            bool clean = data.RemoveSource(source, refs);
            chosen.Remove(source.Hash); vm.Selected.Remove(source.Hash); research.Detach(source.Hash);
            if (vm.Current?.Hash == source.Hash) vm.Current = null;
            Dismiss(); Render();
            if (!clean) Modal(DeleteDoc, Hint(RetryCleanup));
        }, true, "Danger")));
    }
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
                var item = new ListBoxItem { Tag = s, HorizontalContentAlignment = HorizontalAlignment.Stretch };
                var more = Options(MoreLabel, "\uE712", false,
                    new(PreviewLabel, "\uE890", () => PreviewDialog(s)),
                    new(ExtractLabel, "\uE8E5", () => SelectPages(s)),
                    new(ReviewContent, "\uE890", () => Review(s, data.Lookup(s.Hash), false)),
                    new(ExtractAgain, "\uE777", () => SelectPages(s, false, true)),
                    new(WarningsLabel, "\uE7BA", () => Review(s, data.Lookup(s.Hash), false)),
                    new(OpenCopy, "\uE8A7", () => FileOperation(s)),
                    new(EditDetails, "\uE70F", () => { item.IsSelected = true; Inspect(s, true); }),
                    new(Associate, "\uE71B", () => AssociateSource(s)),
                    new(DeleteDoc, "\uE74D", () => ConfirmSource(s), true, "Danger"));
                more.Tag = s.Hash;
                var icon = CommandGlyph(s.Extension switch { ".pdf" => "\uEA90", ".docx" => "\uE8A5", _ => "\uEB9F" }, "Sky");
                var line = Frame(Stack(TLiteral(s.Title), Hint($"{s.Extension[1..].ToUpperInvariant()}    {StatusOf(s)}   {s.Author}    {s.Category}    {s.Collection}")), left: icon, right: more);
                line.ContextMenu = more.ContextMenu; item.Content = line;
                list.Items.Add(item);
                if (s.Hash == vm.Current?.Hash) item.IsSelected = true;
            }
            if (list.SelectedIndex < 0 && list.Items.Count > 0) list.SelectedIndex = 0;
            count.Text = $"{list.Items.Count} / {sources.Count}";
        }
        void Inspect(Source s, bool modal = false)
        {
            vm.Current = s;
            var panel = Stack(H(UiMetadata), Hint($"{s.Extension}   ·   {s.Bytes:N0} B"));
            TextBox Field(string name, string value)
            {
                var field = Input(value, name);
                panel.Children.Add(Hint(name)); panel.Children.Add(field);
                return field;
            }
            var title = Field(TitleField, s.Title);
            var author = Field(UiAuthor, s.Author);
            var cat = Field(Category, s.Category);
            var group = Field(Collection, s.Collection);
            var doi = Field("DOI", s.Doi);
            var notes = Field(UiNotes, s.Notes);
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
                Btn(OpenCopy, () => FileOperation(s))));
            panel.Children.Add(Row(Tool(PreviewLabel, "\uE890", () => PreviewDialog(s), true), Tool(Associate, "\uE71B", () => AssociateSource(s), true)));
            panel.Children.Add(new Expander { Header = Hint(Advanced), Content = TLiteral("SHA-256\n" + s.Hash) });
            var delete = Tool(DeleteDoc, "\uE74D", () => ConfirmSource(s), true, "Danger"); delete.Margin = new(2, 18, 2, 6); panel.Children.Add(delete);
            if (modal) Modal(EditDetails, panel); else details.Content = Scroll(panel);
        }
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is ListBoxItem { Tag: Source s }) Inspect(s); };
        search.TextChanged += (_, _) => { vm.Query = search.Text; Filter(); };
        var filters = Stack(H(UiFilters));
        void Choices(string label, IEnumerable<string> values, Action<string> set)
        {
            var items = values.Where(s => s.Length > 0).Distinct().Order().Prepend("").ToArray();
            filters.Children.Add(Hint(label));
            filters.Children.Add(Pick(items.Select(x => x == "" ? L(UiAll) : x), 0, i => { set(items[i]); Filter(); }));
        }
        Choices(Collection, sources.Select(x => x.Collection), x => collection = x);
        Choices(Category, sources.Select(x => x.Category), x => category = x);
        Choices(UiFormat, sources.Select(x => x.Extension), x => format = x);
        foreach (var pending in data.PendingCleanup()) filters.Children.Add(Btn(RetryCleanup, () => { data.RetryCleanup(pending); Render(); }));
        Filter();
        return Panes(Card(Scroll(filters)), Card(Frame(list, Stack(Row(H(Names[4]), count), Hint(Search), search),
            Btn(ImportLabel, () => FileOperation(), true))), Card(details), 22, 31);
    }
    UIElement Settings()
    {
        if (showProviders) return ProviderPanel();
        var o = vm.Options;
        string[] langs = ["en", "fr", "ar"];
        var panel = Stack(T(Names[5], 24, "Ink", true), H(UiGeneral), Btn(UiEnterToSend, () => vm.Configure(o with { EnterSends = !o.EnterSends })), Hint(o.EnterSends ? "Enter" : "Ctrl+Enter"), Btn(ProviderTitle, () => { showProviders = true; Render(); }, true),
            Card(Stack(H(UiAppearance), Hint(LanguageField),
                Pick(["English", "Français", "العربية"], Array.IndexOf(langs, o.Language), i => vm.Configure(o with { Language = langs[i] })),
                Hint(UiTheme), Pick([L(UiDark), L(UiLight), L(UiSystem)], o.SystemTheme ? 2 : o.Light ? 1 : 0, i => vm.Configure(o with { Light = i == 1, SystemTheme = i == 2 })))),
            Card(Stack(H(UiAcademicPreferences), Btn(Prefs, () => ProfileDialog(Guid.Empty)), Hint(UiCitationStyle),
                Pick(["APA", "MLA", "IEEE"], Array.IndexOf(new[] { "APA", "MLA", "IEEE" }, o.Citation), i => vm.Configure(o with { Citation = new[] { "APA", "MLA", "IEEE" }[i] })))),
            Card(Stack(H(UiStoragePrivacy),
                Hint(o.Imports.Length == 0 ? UiDefaultImportFolder : o.Imports),
                Btn(UiChooseImportFolder, () =>
                {
                    var dialog = new OpenFolderDialog();
                    if (dialog.ShowDialog(this) == true) vm.Configure(o with { Imports = dialog.FolderName });
                }),
                Pick([L(UiLocalOnly), L(UiAskBeforeCloudUse)],
                    o.OfflineOnly ? 0 : 1, i => vm.Configure(o with { OfflineOnly = i == 0 })), Hint(o.OfflineOnly ? UiCloudDisabled : UiConsentRequired))),
            Card(Stack(H(UiPreferredProviderType),
                Pick([L(UiLocal), L(UiCloud)], o.ProviderMode == "Local" ? 0 : 1, i => vm.Configure(o with { ProviderMode = i == 0 ? "Local" : "Cloud" })))),
            RuntimePanel());
        panel.Children.Add(Card(Stack(H(VoiceLabel), Hint(string.Join("    ", langs.Select(l => l + "  " + (voice.Supports(l) ? "✓" : L(Later))))))));
        panel.Children.Add(Card(Stack(H(UiAbout), Hint(Title + "   ·   .NET 10"))));
        panel.MaxWidth = 820;
        return Scroll(Pad(panel));
    }
}
