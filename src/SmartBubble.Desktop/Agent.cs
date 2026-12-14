using SmartBubble.Application;
using SmartBubble.Domain;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    bool historyOpen;
    const string Learn = "Learn|Apprendre|تعلم";
    const string Summary = "Summarize|Résumer|تلخيص";
    const string Writing = "Academic writing|Rédaction|الكتابة الأكاديمية";
    const string Quiz = "Quiz & exam|Quiz et examen|اختبار وامتحان";
    const string ResearchLabel = "Research|Recherche|بحث";
    const string MoreTools = "More tools|Autres outils|أدوات إضافية";
    const string Attach = "Attach|Joindre|إرفاق";
    const string VoiceLabel = "Voice input|Dictée|الإملاء";
    UIElement Agent()
    {
        if (research.Space is Workspace old)
        {
            var current = data.Spaces().Find(w => w.Id == old.Id);
            if (current == null) research.Bind(vm, null, null, "", []);
            else
            {
                research.Refresh(current);
                vm.Active = vm.Projects.Find(p => p.Id == current.ThesisId);
            }
        }
        else vm.Active = vm.Projects.Find(p => p.Id == research.Project);
        if (memoryOpen && research.Project != Guid.Empty) return Pad(MemoryEditor());
        var header = Frame(T(Names[1], 18, "Ink", true), left: IconButton("\uE81C", History, () => { historyOpen = !historyOpen; Render(); }),
            right: Row(More((Names[2], () =>
            {
                var options = Stack();
                foreach (var thesis in vm.Projects) options.Children.Add(Btn(thesis.Title, () =>
                {
                    Dismiss(); research.Bind(vm, null, thesis, "", data.Links(thesis.Id)); Render();
                }));
                if (options.Children.Count == 0) options.Children.Add(Hint(Empty)); Modal(Names[2], options);
            }
        ), (MemoryLabel, () =>
        {
            if (research.Project == Guid.Empty) SelectSpace(data.Spaces(), w => { OpenSpace(w); OpenMemory(w); });
            else { memoryOpen = true; Render(); }
        }
        )), Btn("＋  " + L(NewChatLabel), () => Choose(null))));
        return Frame(Drawer(HistoryDrawer(), Conversation(), historyOpen), Pad(header, 10));
    }
    const string NewChatLabel = "New chat|Nouvelle discussion|محادثة جديدة";
    UIElement HistoryDrawer()
    {
        var list = Stack(); var filter = Input("", Search);
        var chats = data.Conversations();
        void Refresh()
        {
            list.Children.Clear();
            foreach (var c in chats.Where(c => StudioViewModel.Matches(filter.Text, c.Title, c.Subject)))
            {
                var open = Btn(c.Title, () =>
                {
                    research.Bind(vm, data.Spaces().Find(w => w.Id == c.Project), vm.Projects.Find(p => p.Id == c.Project), c.Subject, data.Links(c.Id));
                    research.Select(c); historyOpen = false; Render();
                });
                open.Content = TLiteral(c.Title);
                list.Children.Add(Frame(open, right: More((Rename, () => AskName(Rename, c.Title, title =>
                {
                    if (research.Current?.Id == c.Id) research.Rename(title); else ((IResearchStore)data).Put(c with { Title = title });
                })), (DeleteLabel, () =>
                {
                    if (!Confirm("Delete conversation?|Supprimer la discussion ?|حذف المحادثة؟")) return;
                    ((IResearchStore)data).DeleteChat(c.Id); if (research.Current?.Id == c.Id) Choose(null); else Render();
                }
                ))));
            }
        }
        filter.TextChanged += (_, _) => Refresh(); Refresh();
        return Frame(Scroll(list), Stack(H(History), Field(Search, filter)));
    }
    UIElement Welcome()
    {
        var icon = Glyph("\uE7BE", 30); icon.HorizontalAlignment = HorizontalAlignment.Center;
        var greeting = T("How can I help you study?|Comment puis-je vous aider à étudier ?|كيف يمكنني مساعدتك في الدراسة؟", 27, "Ink", true);
        greeting.TextAlignment = TextAlignment.Center;
        var hint = Hint("Your personal academic assistant|Votre assistant académique personnel|مساعدك الأكاديمي الشخصي");
        hint.TextAlignment = TextAlignment.Center;
        Button Shortcut(string label, string glyph, Intent? action)
        {
            var b = Btn(label, () =>
            {
                if (action.HasValue) ActionForm(action.Value, label);
                else Modal(MoreTools, Stack(
                Btn("Literature review|Revue de littérature|مراجعة الأدبيات", () => ActionForm(Intent.Literature, "Literature review|Revue de littérature|مراجعة الأدبيات")),
                Btn("Research outline|Plan de recherche|مخطط بحث", () => ActionForm(Intent.Plan, ResearchLabel)),
                Btn("Compare studies|Comparer les études|مقارنة الدراسات", () => ActionForm(Intent.Compare, ResearchLabel)),
                Btn("Research gaps|Lacunes|فجوات البحث", () => ActionForm(Intent.Gap, ResearchLabel)),
                Btn("Mind map|Carte mentale|خريطة ذهنية", () => ActionForm(Intent.MindMap, "Mind map|Carte mentale|خريطة ذهنية")),
                Btn("Flashcards|Fiches|بطاقات", () => ActionForm(Intent.Flashcards, "Flashcards|Fiches|بطاقات")),
                Btn("Teaching materials|Supports de cours|مواد التعليم", () => ActionForm(Intent.Teach, Learn))), width: 380);
            });
            b.MinHeight = 56; b.Background = B("Surface"); b.Margin = new(5); b.Padding = new(10, 11, 10, 11); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            b.Content = Frame(T(label, 14), left: Glyph(glyph, 16)); return b;
        }
        var shortcuts = Columns(3, Shortcut(Learn, "\uE82D", Intent.Learn), Shortcut(Summary, "\uE8BC", Intent.Summary), Shortcut(ResearchLabel, "\uE721", Intent.Plan),
            Shortcut(Writing, "\uE70F", Intent.Writing), Shortcut(Quiz, "\uE9D5", Intent.Quiz), Shortcut(MoreTools, "\uE712", null));
        var crest = new Border { Background = B("Selected"), CornerRadius = new(32), Height = 64, Width = 64, HorizontalAlignment = HorizontalAlignment.Center, Child = icon, Margin = new(0, 0, 0, 10) };
        var panel = Stack(crest, greeting, hint, Pad(shortcuts, 14)); panel.MaxWidth = 710; panel.VerticalAlignment = VerticalAlignment.Center;
        return Scroll(new Grid { Children = { panel }, VerticalAlignment = VerticalAlignment.Center });
    }
    void ActionForm(Intent action, string label)
    {
        var spaces = data.Spaces().Where(w => !w.Archived).ToList();
        Workspace? selected = research.Space;
        var context = Pick(spaces.Select(w => w.Name).Prepend(L("General|Général|عام")), spaces.FindIndex(w => w.Id == selected?.Id) + 1, i => selected = i == 0 ? null : spaces[i - 1]);
        var subject = Input(vm.Draft);
        var files = Stack();
        var hashes = vm.Selected.ToHashSet();
        void Sources()
        {
            files.Children.Clear();
            foreach (var file in vm.Sources)
            {
                var check = Check(file.Title, hashes.Contains(file.Hash));
                check.Click += (_, _) => { if (check.IsChecked == true) hashes.Add(file.Hash); else hashes.Remove(file.Hash); };
                files.Children.Add(check);
            }
        }
        Sources();
        context.SelectionChanged += (_, _) => { hashes = selected == null ? [] : data.Links(selected.Id).ToHashSet(); Sources(); };
        var excerpt = Multi(research.Evidence, PasteLabel, 10000);
        string[] choices = action switch
        {
            Intent.Writing => ["Generate|Générer|إنشاء", "Continue|Continuer|متابعة", "Improve|Améliorer|تحسين", "Rewrite|Réécrire|إعادة صياغة", "Expand|Développer|توسيع", "Correct grammar|Corriger|تصحيح", "Translate|Traduire|ترجمة", "Structure|Structurer|هيكلة"],
            Intent.Summary => ["Short|Bref|قصير", "Detailed|Détaillé|مفصل", "Key points|Points clés|نقاط", "Structured|Structuré|منظم"],
            _ => ["Beginner|Débutant|مبتدئ", "Intermediate|Intermédiaire|متوسط", "Advanced|Avancé|متقدم"]
        };
        int selectedMode = 0;
        var form = Stack(context, Field("Topic or question|Sujet ou question|الموضوع أو السؤال", subject), Pick(choices.Select(L), 0, i => selectedMode = i), Field(PasteLabel, excerpt), Hint(EvidenceRequired));
        if (files.Children.Count > 0) form.Children.Add(new Expander { Header = H(SourcesLabel), Content = files });
        var count = Input("5"); var type = Input("");
        if (action == Intent.Quiz) form.Children.Add(Columns(2, Field("Questions|Questions|عدد الأسئلة", count), Field("Type|Type|النوع", type)));
        Form(label, form, () =>
        {
            if (action == Intent.Quiz && (!int.TryParse(count.Text, out int n) || n < 1 || n > 100)) return false;
            if (selected != research.Space) research.Bind(vm, selected, vm.Projects.Find(p => p.Id == selected?.ThesisId), "", selected == null ? [] : data.Links(selected.Id));
            vm.Selected.Clear(); vm.Selected.UnionWith(hashes);
            research.Action = action; research.Evidence = excerpt.Text;
            vm.Draft = $"{L(label)} · {L(choices[selectedMode])} " + (action == Intent.Quiz ? $"{count.Text} {type.Text} " : "") + subject.Text;
            return true;
        }, "Use in chat|Utiliser|استخدام");
    }
    void AttachmentMenu(Guid? owner = null)
    {
        var targetChat = research.Current; var targetProject = research.Project;
        void Add(Source source)
        {
            if (owner.HasValue) { data.Link(owner.Value, source.Hash, true); if (space?.Id == owner) chosen.Add(source.Hash); }
            else if (targetChat == research.Current && targetProject == research.Project) vm.Selected.Add(source.Hash);
            Render();
        }
        void Browse(bool images)
        {
            Dismiss();
            var dialog = new OpenFileDialog { InitialDirectory = vm.Options.Imports, Filter = images ? "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff;*.webp;*.gif" : "PDF, DOCX|*.pdf;*.docx", Multiselect = true };
            if (dialog.ShowDialog(this) == true) AttachFiles(dialog.FileNames, Add);
        }
        Modal(Attach, Stack(Btn("Add document|Ajouter un document|إضافة مستند", () => Browse(false)),
            Btn("Add image|Ajouter une image|إضافة صورة", () => Browse(true)), Btn("Select from Library|Depuis la bibliothèque|اختيار من المكتبة", () =>
            {
                var list = Stack(); foreach (var s in vm.Sources) list.Children.Add(Btn(s.Title + "  " + s.Extension, () => { Dismiss(); Add(s); if (owner == null && vm.Selected.Contains(s.Hash)) Review(s, data.Lookup(s.Hash), false); }));
                if (list.Children.Count == 0) list.Children.Add(Hint(Empty)); Modal(Names[4], list);
            }), Hint("Only metadata unless you include an excerpt.|Métadonnées sauf ajout explicite d’un extrait.|بيانات وصفية فقط ما لم تضف مقتطفًا.")), width: 390);
    }
    async void AttachFiles(string[] paths, Action<Source>? add = null)
    {
        if (busy || operation != null) return;
        var chat = research.Current;
        var context = research.Project;
        busy = true;
        try
        {
            foreach (var path in paths)
            {
                await vm.Import(path, shutdown.Token);
                if (add != null) add(vm.Current!); else if (chat == research.Current && context == research.Project) vm.Selected.Add(vm.Current!.Hash);
            }
            Render();
            if (vm.Page == Screen.Agent && paths.Length == 1 && vm.Current is Source attached && vm.Selected.Contains(attached.Hash)) SelectPages(attached);
        }
        catch (Exception ex) { if (!closing) Error(ex); }
        finally { busy = false; if (closing) Close(); }
    }
    void PreviewDialog(Source s)
    {
        var host = new ContentControl { Height = Math.Min(440, ActualHeight * .56), Content = Btn(OpenLabel, () => FileOperation(s)) };
        var thumbs = Stack(); thumbs.Width = 105;
        Modal(s.Title, Frame(host, left: Scroll(thumbs)), width: 760);
        Preview(s, host, thumbs);
    }
    async void Dictate(Button mic, TextBox draft)
    {
        if (voice.State == MicState.Listening) { voice.Stop(); mic.Content = L("Processing…|Traitement…|معالجة…"); return; }
        if (voice.State == MicState.Processing) return;
        var before = mic.Content;
        mic.Content = L("Listening · Stop|Écoute · Arrêter|استماع · إيقاف");
        try
        {
            string text = await voice.Listen(vm.Options.Language);
            if (draft.IsLoaded && text != "") { draft.SelectedText = text; draft.Focus(); }
        }
        catch { if (!closing) MessageBox.Show(this, L("Dictation failed. Check microphone access.|Vérifiez le microphone.|تحقق من الميكروفون.")); }
        finally { mic.Content = before; }
    }
}
