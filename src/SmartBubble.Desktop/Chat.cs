using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SmartBubble.Application;
using System.Text.RegularExpressions;
using System.Windows.Documents;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    TextBlock? live;
    ScrollViewer? transcript;
    bool memoryOpen;
    const string PasteLabel = "Paste source text|Coller un extrait|ألصق النص المصدر";
    const string MemoryLabel = "Project memory|Mémoire du projet|ذاكرة المشروع";
    const string ChatTitle = "Conversation title|Titre de discussion|عنوان المحادثة";
    const string NewChat = "New conversation|Nouvelle discussion|محادثة جديدة";
    const string SendLabel = "Send|Envoyer|إرسال";
    const string EvidenceRequired = "Paste source text first. Imported files supply metadata only.|Collez un extrait. Seules les métadonnées sont accessibles.|ألصق النص أولاً. تتوفر بيانات الملف الوصفية فقط.";
    const string Limited = "No retrieval or scientific verification|Sans recherche ni validation scientifique|دون استرجاع أو تحقق علمي";
    static readonly Intent[] Actions = [Intent.Learn, Intent.Summary, Intent.Literature, Intent.Plan, Intent.Compare, Intent.Gap, Intent.MindMap, Intent.Flashcards, Intent.Quiz, Intent.Teach];
    void Choose(Chat? chat)
    {
        research.Select(chat);
        vm.Draft = "";
        vm.Selected.Clear();
        memoryOpen = false;
        Render();
    }
    UIElement ChatList()
    {
        var chats = research.Chats;
        var pick = Pick(chats.Select(c => c.Title), chats.FindIndex(x => x.Id == research.Current?.Id), i => Choose(chats[i]));
        var panel = Stack(H(History), Btn(NewChat, () => Choose(null)));
        if (chats.Count > 0) panel.Children.Add(pick);
        else panel.Children.Add(Hint(Empty));
        if (research.Current is Chat current)
        {
            var title = Input(current.Title, ChatTitle);
            panel.Children.Add(title);
            panel.Children.Add(Row(Btn("Rename|Renommer|إعادة تسمية", () => { research.Rename(title.Text); Render(); }),
                Btn(RemoveLabel, () => { if (Confirm("Delete conversation?|Supprimer la discussion ?|حذف المحادثة؟")) { research.Delete(); Choose(null); } })));
        }
        if (vm.Active != null) panel.Children.Add(Btn(MemoryLabel, () => { memoryOpen = !memoryOpen; Render(); }));
        return panel;
    }
    UIElement MemoryEditor()
    {
        var m = research.Memory;
        var enabled = Check("Use memory|Utiliser la mémoire|استخدام الذاكرة", m.Enabled);
        var form = Stack(H(MemoryLabel), Hint(vm.Active!.Title), enabled, Hint("Confirmed entries only · no secrets|Éléments confirmés uniquement · sans secrets|معلومات مؤكدة فقط دون أسرار"));
        TextBox Field(string label, string content)
        {
            var field = Input(content, label); field.MaxLength = 600; field.TextWrapping = TextWrapping.Wrap; field.AcceptsReturn = true; field.MinHeight = 54;
            form.Children.Add(Hint(label)); form.Children.Add(field); return field;
        }
        var prefs = Field("Preferences|Préférences|التفضيلات", m.Preferences);
        var obj = Field("Objectives|Objectifs|الأهداف", m.Objectives);
        var facts = Field("Facts|Faits|الحقائق", m.Facts);
        var decisions = Field("Decisions|Décisions|القرارات", m.Decisions);
        var summary = Field("Summary|Résumé|ملخص", m.Summary);
        return Frame(Scroll(form), bottom: Row(Btn(Save, () =>
        {
            research.Remember(new(m.Project, enabled.IsChecked == true, prefs.Text, obj.Text, facts.Text, decisions.Text, summary.Text));
            memoryOpen = false; Render();
        }, true), Btn("Clear all|Tout effacer|مسح الكل", () =>
        {
            if (Confirm("Clear memory?|Effacer la mémoire ?|مسح الذاكرة؟")) { research.Remember(new(m.Project, m.Enabled)); Render(); }
        }), Btn("Back|Retour|رجوع", () => { memoryOpen = false; Render(); })));
    }
    async void Send()
    {
        if (operation != null || busy) return;
        operation = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        try
        {
            var task = research.Send(vm, Consent, text => Dispatcher.InvokeAsync(() =>
            {
                if (live == null) return;
                live.Text = text;
                transcript?.ScrollToEnd();
            }), operation.Token);
            vm.Draft = ""; research.Action = null; research.Evidence = "";
            Render();
            await task;
        }
        catch (System.IO.InvalidDataException) { MessageBox.Show(this, L(EvidenceRequired)); }
        catch (ArgumentException) { MessageBox.Show(this, L("Check prompt length and remove secrets.|Vérifiez la longueur et retirez les secrets.|تحقق من الطول وأزل الأسرار.")); }
        catch (Exception ex) { if (!closing) Error(ex); }
        finally { live = null; FinishOperation(); }
    }
    UIElement Conversation()
    {
        if (memoryOpen && vm.Active != null) return MemoryEditor();
        var options = providers.Profiles.Where(p => p.Enabled).ToArray();
        int index = Array.FindIndex(options, p => p.Id == (research.ProviderId ?? providers.Routing.Default));
        var header = Stack(H(Names[0]));
        if (index < 0) header.Children.Add(Btn(ConfigureLabel, () => { showProviders = true; vm.Navigate(Screen.Settings); }, true));
        var model = Input(research.Model ?? (index < 0 ? "" : options[index].Model), ModelLabel);
        model.TextChanged += (_, _) => research.Model = model.Text.Trim();
        if (options.Length > 0)
        {
            var profiles = Pick(options.Select(p => p.Name), index, i => { research.ProviderId = options[i].Id; research.Model = null; Render(); });
            profiles.MaxWidth = 155;
            header.Children.Add(Frame(model, left: profiles));
        }
        var body = Stack();
        if (research.Current == null)
        {
            body.Children.Add(Hint("Ask an academic question or choose a Studio action. Ctrl+Enter to send.|Posez une question ou choisissez une activité. Ctrl+Entrée pour envoyer.|اطرح سؤالاً أو اختر نشاطًا. Ctrl+Enter للإرسال."));
            body.Children.Add(Hint("Selected files provide metadata only. Paste an excerpt for evidence.|Les fichiers fournissent les métadonnées. Collez un extrait comme source.|الملفات توفر بيانات وصفية فقط. ألصق مقتطفًا للاستشهاد به."));
        }
        var turns = research.History;
        foreach (var turn in turns)
        {
            var question = TLiteral(turn.Question); question.Foreground = B("Sky"); question.FontWeight = FontWeights.SemiBold;
            body.Children.Add(question);
            if (turn.Evidence != "") body.Children.Add(new Expander { Header = L(PasteLabel), Foreground = B("Muted"), Content = TLiteral(turn.Evidence) });
            if (research.Busy && turn == turns.Last())
            {
                live = T("…"); body.Children.Add(live); continue;
            }
            if (turn.Artifact is Artifact artifact)
                body.Children.Add(Markdown("# " + artifact.Title + "\n" + string.Join("\n", artifact.Items.Select(i => "• " + i))));
            else if (turn.Answer != "") body.Children.Add(Markdown(turn.Answer));
            var r = turn.Result;
            string stats = r?.Usage is Usage u && (u.Input != null || u.Output != null) ? $" · {u.Input} → {u.Output} tokens" : "";
            body.Children.Add(Hint($"{turn.Created.LocalDateTime:g} · {turn.Intent} · {r?.Provider} {r?.Model}{stats}"));
            if (r?.Error != Fault.None)
            {
                string reason = r?.Error switch
                {
                    Fault.Offline => "Remote requests blocked by local policy|Accès distant bloqué|الطلبات البعيدة محظورة",
                    Fault.Authentication => "Check the saved API key|Vérifiez la clé API|تحقق من المفتاح",
                    Fault.Cancelled => "Stopped|Arrêté|متوقف",
                    Fault.Timeout => "Request timed out|Délai dépassé|انتهت المهلة",
                    Fault.Invalid => "Check the model and parameters|Vérifiez le modèle et les paramètres|تحقق من النموذج والمعلمات",
                    Fault.Network => "Cannot reach provider|Fournisseur inaccessible|تعذر الاتصال بالمزود",
                    _ => r?.Error.ToString() ?? ""
                };
                body.Children.Add(T("⚠ " + L(reason), 13, "AI", true));
            }
            foreach (string warning in turn.Warnings ?? []) body.Children.Add(Hint("⚠ " + warning));
            var actions = Row();
            if (turn.Answer != "") actions.Children.Add(Btn("Copy|Copier|نسخ", () => Clipboard.SetText(turn.Answer)));
            actions.Children.Add(Btn(turn.State == State.Complete ? "Regenerate|Régénérer|إعادة التوليد" : "Retry|Réessayer|إعادة المحاولة", () =>
            {
                vm.Draft = turn.Question; research.Evidence = turn.Evidence; research.Action = turn.Intent; Send();
            }));
            body.Children.Add(actions);
        }
        transcript = Scroll(body);
        transcript.Loaded += (_, _) => transcript?.ScrollToEnd();
        var draft = Input(vm.Draft, SendLabel);
        draft.AcceptsReturn = true; draft.MaxLength = 4000; draft.MinHeight = 50; draft.MaxHeight = 100;
        draft.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; draft.TextWrapping = TextWrapping.Wrap;
        draft.TextChanged += (_, _) => vm.Draft = draft.Text;
        var evidence = Input(research.Evidence, PasteLabel);
        evidence.AcceptsReturn = true; evidence.TextWrapping = TextWrapping.Wrap; evidence.MaxLength = 10000; evidence.Height = 75;
        evidence.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        evidence.TextChanged += (_, _) => research.Evidence = evidence.Text;
        var paste = new Expander { Header = L(PasteLabel), Foreground = B("Muted"), Content = evidence, IsExpanded = research.Evidence != "" || research.Action is Intent.Quiz or Intent.Summary or Intent.Flashcards };
        var send = Btn(SendLabel, Send, true);
        send.IsEnabled = index >= 0;
        draft.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control && send.IsEnabled) { e.Handled = true; Send(); } };
        var detail = new[] { "Brief", "Standard", "Detailed" };
        var tools = Row(Pick([L("Brief|Bref|موجز"), L("Standard|Standard|عادي"), L("Detailed|Détaillé|مفصل")], Array.IndexOf(detail, research.Detail), i => research.Detail = detail[i]));
        if (research.Action != null) tools.Children.Add(Btn(research.Action + " ×", () => { research.Action = null; Render(); }));
        return Frame(transcript, header, research.Busy ? Hint("Streaming…|Génération…|جار التوليد…") : Stack(paste, draft, Frame(tools, right: send)));
    }
    UIElement ArtifactList()
    {
        var items = Stack();
        foreach (var turn in research.History.Where(x => x.Artifact != null))
        {
            var artifact = turn.Artifact!;
            var content = Stack();
            foreach (var item in artifact.Items) content.Children.Add(Card(TLiteral(item), 5, "Tile"));
            items.Children.Add(new Expander { Header = TLiteral(artifact.Title), Content = content });
        }
        if (items.Children.Count == 0) items.Children.Add(Hint(Empty));
        return items;
    }
    UIElement Markdown(string source)
    {
        var panel = Stack();
        bool code = false;
        var lines = source.Replace("\r", "").Split('\n');
        if (lines.Length > 400 || source.Length > 40000) return TLiteral(source);
        foreach (var raw in lines)
        {
            if (raw.StartsWith(new string((char)96, 3))) { code = !code; continue; }
            var line = raw.TrimEnd();
            if (!code && line.StartsWith('|') && line.EndsWith('|') && line.Length > 1)
            {
                if (line.All(c => "| -:".Contains(c))) continue;
                var cells = line.Trim('|').Split('|').Take(10).ToArray();
                var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = cells.Length };
                foreach (var cell in cells) row.Children.Add(Card(TLiteral(cell.Trim()), 2, "Tile"));
                panel.Children.Add(row);
                continue;
            }
            bool title = !code && line.StartsWith('#');
            var block = TLiteral(title ? line.TrimStart('#', ' ') : line);
            if (code || line.StartsWith("$$")) { block.FontFamily = new(code ? "Consolas" : "Cambria Math"); block.FlowDirection = FlowDirection.LeftToRight; }
            else if (title) { block.FontSize = 16; block.FontWeight = FontWeights.SemiBold; }
            else
            {
                block.Inlines.Clear();
                foreach (var (i, part) in line.Split("**").Index())
                    block.Inlines.Add(new Run(part) { FontWeight = i % 2 == 1 ? FontWeights.Bold : FontWeights.Normal });
            }
            panel.Children.Add(block);
        }
        return panel;
    }
    TextBlock TLiteral(string text)
    {
        var block = T(""); block.Text = text;
        if (Regex.IsMatch(text, @"^[a-zA-Z0-9]")) block.FlowDirection = FlowDirection.LeftToRight;
        return block;
    }
}
