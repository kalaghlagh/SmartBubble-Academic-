using SmartBubble.Domain;
using SmartBubble.Application;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    Workspace? space;
    HashSet<string> chosen = [];
    bool sourcesOpen = true;
    const string NewSpace = "＋  New workspace|＋  Nouvel espace|＋  مساحة جديدة";
    const string ProjectGroup = "Research projects|Projets de recherche|مشاريع البحث";
    const string SubjectGroup = "Academic subjects|Matières|المواد الأكاديمية";
    const string NameField = "Name|Nom|الاسم";
    const string FieldLabel = "Academic field|Domaine|المجال";
    const string Level = "Academic level|Niveau|المستوى الأكاديمي";
    const string Specialty = "Specialization|Spécialité|التخصص";
    const string Objectives = "Objectives|Objectifs|الأهداف";
    const string Prefs = "Academic preferences|Préférences académiques|التفضيلات الأكاديمية";
    const string Notes = "Saved knowledge|Savoirs enregistrés|المعرفة المحفوظة";
    const string SourcesLabel = "Sources|Sources|المصادر";
    const string ToAgent = "Ask Academic Agent|Demander à l’agent|اسأل الوكيل";
    const string AddSource = "＋  Add source|＋  Ajouter une source|＋  إضافة مصدر";
    const string Archive = "Archive|Archiver|أرشفة";
    const string Restore = "Restore|Restaurer|استعادة";
    void OpenSpace(Workspace w)
    {
        space = w; chosen.Clear(); sourcesOpen = ActualWidth >= 920; memoryOpen = false;
        vm.Navigate(Screen.Brain);
    }
    UIElement Brain()
    {
        if (space != null) return Inside(space);
        var spaces = data.Spaces();
        var search = Input("", Search); search.Width = 190;
        var counts = data.SourceCounts();
        var list = Stack();
        void Refresh()
        {
            list.Children.Clear();
            foreach (bool subject in new[] { false, true })
            {
                var group = spaces.Where(w => !w.Archived && w.Subject == subject && StudioViewModel.Matches(search.Text, w.Name, w.Field, w.Objective)).ToArray();
                list.Children.Add(Pad(H(subject ? SubjectGroup : ProjectGroup), 6));
                var cards = new WrapPanel();
                foreach (var w in group)
                {
                    var menu = More((OpenLabel, () => OpenSpace(w)), (Edit, () => WorkspaceForm(w)), (Rename, () => AskName(Rename, w.Name, s => data.SaveSpace(w with { Name = s }))),
                        (Archive, () => { data.SaveSpace(w with { Archived = true }); Render(); }
                    ), (DeleteLabel, () => DeleteSpace(w)));
                    var btn = Btn(OpenLabel, () => OpenSpace(w)); btn.Background = Brushes.Transparent; btn.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    btn.Content = Stack(T(w.Name, 16, "Ink", true), Hint(string.Join("  ·  ", new[] { w.Field, w.Level, w.Specialization }.Where(x => x != ""))),
                        Hint($"{L(SourcesLabel)}  {counts.GetValueOrDefault(w.Id)}   ·   {w.Modified.LocalDateTime:d}"));
                    var card = Card(Stack(Frame(Glyph(subject ? "\uE82D" : "\uE8B7", 22), right: menu), btn), 10);
                    card.Width = 292; card.Margin = new(6); cards.Children.Add(card);
                }
                if (group.Length == 0) cards.Children.Add(Card(Stack(Glyph(subject ? "\uE82D" : "\uE8B7", 24),
                    Hint(subject ? "Add a subject to organize learning materials.|Créez une matière pour classer vos cours.|أضف مادة لتنظيم موارد التعلم." : "Start a project to organize your sources and findings.|Créez un projet pour organiser vos sources.|أنشئ مشروعًا لتنظيم المصادر والنتائج.")), 16));
                list.Children.Add(cards);
            }
            var archived = spaces.Where(w => w.Archived).ToList();
            if (archived.Count > 0) list.Children.Add(Btn(Archive + "", () => SelectSpace(archived, w => { data.SaveSpace(w with { Archived = false }); Render(); }, Restore)));
            list.Children.Add(Pad(H("Academic intelligence|Intelligence académique|الذكاء الأكاديمي"), 7));
            list.Children.Add(Columns(3, Btn(MemoryLabel, () => SelectSpace(spaces, w => { OpenSpace(w); OpenMemory(w); })),
                Btn(Prefs, () => ProfileDialog(Guid.Empty)), Btn(Notes, () => SelectSpace(spaces, OpenSpace))));
        }
        search.TextChanged += (_, _) => Refresh(); Refresh();
        return Pad(Scroll(Stack(Header(Names[0], "Your academic knowledge workspace|Votre espace de connaissances|مساحتك المعرفية الأكاديمية",
            Btn(NewSpace, () => WorkspaceForm(), true)), Row(Hint(Search), search), list)));
    }
    void DeleteSpace(Workspace w)
    {
        if (!Confirm("Delete workspace, conversations, notes and memory? Library files remain.|Supprimer l’espace, les discussions, notes et mémoire ? Les fichiers restent.|حذف المساحة والمحادثات والملاحظات والذاكرة؟ ستبقى ملفات المكتبة.")) return;
        data.DeleteSpace(w.Id);
        if (research.Project == w.Id) research.Bind(vm, null, null, "", []);
        space = null; Render();
    }
    void SelectSpace(IEnumerable<Workspace> spaces, Action<Workspace> pick, string label = OpenLabel)
    {
        var panel = Stack();
        foreach (var w in spaces) panel.Children.Add(Btn(w.Name, () => { Dismiss(); pick(w); }));
        if (panel.Children.Count == 0) panel.Children.Add(Hint(Empty));
        Modal(label, panel);
    }
    void WorkspaceForm(Workspace? existing = null)
    {
        var w = existing ?? new Workspace(Guid.NewGuid(), false, "");
        var subject = w.Subject;
        var name = Input(w.Name, NameField); var field = Input(w.Field); var spec = Input(w.Specialization);
        var level = Input(w.Level); var goal = Multi(w.Objective, Objectives); var questions = Multi(w.Questions, "");
        var language = Input(w.Language); var citation = Input(w.Citation);
        var books = vm.Projects; var link = w.ThesisId;
        var thesis = Pick(books.Select(p => p.Title).Prepend(L("No linked thesis|Aucune thèse|دون رسالة")), books.FindIndex(p => p.Id == link) + 1, i => link = i == 0 ? null : books[i - 1].Id);
        var extra = Stack(Field("Citation style|Style bibliographique|نمط الاقتباس", citation), thesis);
        var desc = Hint("");
        void Update() { extra.Visibility = subject ? Visibility.Collapsed : Visibility.Visible; desc.Text = L(subject ? "Description|Description|الوصف" : "Research questions|Questions de recherche|أسئلة البحث"); }
        var kind = Pick([L("Research project|Projet de recherche|مشروع بحث"), L("Academic subject|Matière|مادة أكاديمية")], subject ? 1 : 0, i => { subject = i == 1; Update(); });
        kind.IsEnabled = existing == null; Update();
        Form(existing == null ? NewSpace : Edit, Stack(kind, Field(NameField, name), Columns(2, Field(FieldLabel, field), Field(Level, level)), Field(Objectives, goal),
            new Expander { Header = L("Details|Détails|التفاصيل"), Foreground = B("Ink"), Content = Stack(desc, questions, Columns(2, Field(Specialty, spec), Field(LanguageField, language)), extra) }),
            () =>
            {
                if (name.Text.Trim() == "") return false;
                w = w with
                {
                    Name = name.Text.Trim(),
                    Subject = subject,
                    Field = field.Text,
                    Specialization = spec.Text,
                    Level = level.Text,
                    Objective = goal.Text,
                    Questions = questions.Text,
                    Language = language.Text,
                    Citation = citation.Text,
                    ThesisId = subject ? null : link
                };
                data.SaveSpace(w); return true;
            }, existing == null ? Create : Save, after: () => OpenSpace(w));
    }
    void OpenMemory(Workspace w)
    {
        memoryOpen = true; Render();
    }
    UIElement Inside(Workspace w)
    {
        var links = data.Links(w.Id); var records = vm.Sources.Where(x => links.Contains(x.Hash)).ToList();
        var filter = Input("", Search); var items = Stack();
        void Refresh()
        {
            items.Children.Clear();
            foreach (var s in records.Where(x => StudioViewModel.Matches(filter.Text, x.Title, x.Author)))
            {
                var check = Check(s.Title, chosen.Contains(s.Hash));
                check.Click += (_, _) => { if (check.IsChecked == true) chosen.Add(s.Hash); else chosen.Remove(s.Hash); };
                items.Children.Add(Frame(check, right: More((ReviewContent, () => Review(s, data.Lookup(s.Hash), false)), (OpenLabel, () => PreviewDialog(s)), (RemoveLabel, () => { data.Link(w.Id, s.Hash, false); chosen.Remove(s.Hash); Render(); }))));
                items.Children.Add(Hint(StatusOf(s)));
            }
            if (items.Children.Count == 0) items.Children.Add(Hint(Empty));
        }
        filter.TextChanged += (_, _) => Refresh(); Refresh();
        var left = Frame(Scroll(items), Stack(H(SourcesLabel), Btn(AddSource, () => AttachmentMenu(w.Id)), Field(Search, filter)));
        var knowledge = Stack();
        foreach (var k in data.Materials(w.Id))
        {
            var info = k.TurnId == null ? "Personal note|Note personnelle|ملاحظة شخصية" : "AI · unverified|IA · non vérifié|ذكاء اصطناعي · غير موثق";
            knowledge.Children.Add(Card(Frame(new Expander { Header = TLiteral(k.Title), Foreground = B("Ink"), Content = Stack(Hint(info), TLiteral(k.Text)) },
                top: Hint(k.Category), right: More((Edit, () => Note(w, k)), (DeleteLabel, () => { if (Confirm(DeleteLabel)) { data.RemoveMaterial(k.Id); Render(); } }
            )))));
        }
        if (knowledge.Children.Count == 0) knowledge.Children.Add(Hint(Empty));
        var body = Stack(T(w.Name, 23, "Ink", true), Hint(string.Join(" · ", new[]{w.Field,w.Level,w.Specialization,w.Language,w.Citation,
            vm.Projects.Find(p=>p.Id==w.ThesisId)?.Title}.Where(x => !string.IsNullOrEmpty(x)))),
            H(Objectives), TLiteral(w.Objective), TLiteral(w.Questions), Row(Btn(MemoryLabel, () => OpenMemory(w)), Btn(Prefs, () => ProfileDialog(w.Id))),
            H(w.Subject ? "Learning materials|Supports pédagogiques|مواد التعلم" : Notes), Row(Btn("＋  Note|＋  Note|＋  ملاحظة", () => Note(w)), Btn("Generate|Générer|توليد", () => Ask(w))), knowledge);
        var top = Row(Btn("‹  " + L(Names[0]), () => { space = null; memoryOpen = false; Render(); }), Btn(SourcesLabel, () => { sourcesOpen = !sourcesOpen; Render(); }), IconButton("\uE713", Edit, () => WorkspaceForm(w)), Btn(ToAgent, () => Ask(w), true));
        return Frame(Drawer(left, memoryOpen ? Pad(MemoryEditor(w)) : Scroll(Pad(body)), sourcesOpen), Pad(top, 8));
    }
    void Ask(Workspace w)
    {
        research.Bind(vm, w, vm.Projects.Find(p => p.Id == w.ThesisId), "", chosen);
        memoryOpen = false; vm.Navigate(Screen.Agent);
    }
    void Note(Workspace w, Knowledge? old = null, Turn? turn = null)
    {
        var name = Input(old?.Title ?? turn?.Question[..Math.Min(120, turn.Question.Length)] ?? "");
        string[] options = w.Subject ?
            ["Study note|Note de cours|ملاحظة", "Lecture|Cours|محاضرة", Summary, "Flashcards|Fiches|بطاقات", Quiz, "Mind map|Carte mentale|خريطة ذهنية", "Teaching materials|Supports|مواد تعليمية"] :
            ["Note|Note|ملاحظة", Summary, "Literature review|Revue de littérature|مراجعة الأدبيات", "Study comparison|Comparaison|مقارنة", "Research gap|Lacune|فجوة", "Outline|Plan|مخطط", "Knowledge map|Carte|خريطة", "Reference|Référence|مرجع", "Finding|Résultat|نتيجة", "Open issue|Question ouverte|مسألة مفتوحة"];
        string category = old?.Category ?? turn?.Intent.ToString() ?? L(options[0]);
        var categories = options.Select(L).Prepend(category).Distinct().ToArray();
        var type = Pick(categories, 0, i => category = categories[i]);
        var text = Multi(old?.Text ?? turn?.Answer ?? "", Notes, 256000);
        Form(Notes, Stack(Field(TitleField, name), Field(Category, type), text), () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(text.Text)) return false;
            data.SaveMaterial(new(old?.Id ?? Guid.NewGuid(), w.Id, category, name.Text, text.Text, old?.TurnId ?? turn?.Id, old?.Sources ?? turn?.SourceHashes ?? (turn == null ? chosen.ToArray() : []))); return true;
        });
    }
    void ProfileDialog(Guid owner)
    {
        var profile = data.Profile(owner); var panel = Stack();
        var inputs = new Dictionary<string, TextBox>();
        void Group(string title, params string[] labels)
        {
            var fields = Stack();
            foreach (var label in labels)
            {
                var key = label.Split('|')[0]; var box = Input(profile.Fields.GetValueOrDefault(key, ""));
                inputs[key] = box; fields.Children.Add(Field(label, box));
            }
            panel.Children.Add(new Expander { Header = H(title), Content = fields, IsExpanded = panel.Children.Count == 0 });
        }
        Group("Profile|Profil|الملف", Level, FieldLabel, Specialty, LanguageField);
        Group("Writing|Rédaction|الكتابة", "Style|Style|الأسلوب", "Detail|Détail|التفصيل", "Terminology|Terminologie|المصطلحات");
        Group("Learning|Apprentissage|التعلم", "Explanation level|Niveau d’explication|مستوى الشرح", "Concepts, examples or exercises|Concepts, exemples ou exercices|مفاهيم أو أمثلة أو تمارين", "Revision|Révision|المراجعة");
        Group("Research|Recherche|البحث", "Source types|Types de sources|أنواع المصادر", "Methodology|Méthodologie|المنهج", "Citation requirements|Exigences de citation|متطلبات الاستشهاد", "Evidence requirements|Preuves requises|متطلبات الأدلة");
        Form(Prefs, panel, () => { data.SaveProfile(new(owner, inputs.Where(x => x.Value.Text.Trim() != "").ToDictionary(x => x.Key, x => x.Value.Text.Trim()))); return true; });
    }
}
