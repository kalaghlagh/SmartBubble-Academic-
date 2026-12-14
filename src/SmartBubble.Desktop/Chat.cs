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
    const string EvidenceRequired = "Paste text or review an extraction and choose Use as evidence.|Collez du texte ou sélectionnez un extrait après vérification.|ألصق نصًا أو راجع الاستخراج واختر استخدام كنص مصدر.";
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
    UIElement MemoryEditor(SmartBubble.Domain.Workspace? owner = null)
    {
        var store = (IResearchStore)data;
        var m = owner == null ? research.Memory : store.Memory(owner.Id);
        var enabled = Check("Use memory|Utiliser la mémoire|استخدام الذاكرة", m.Enabled);
        var form = Stack(H(MemoryLabel), Hint(owner?.Name ?? research.Space?.Name ?? vm.Active?.Title ?? ""), enabled, Hint("Confirmed entries only · no secrets|Éléments confirmés uniquement · sans secrets|معلومات مؤكدة فقط دون أسرار"));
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
            store.Put(new Memory(m.Project, enabled.IsChecked == true, prefs.Text, obj.Text, facts.Text, decisions.Text, summary.Text));
            memoryOpen = false; Render();
        }, true), Btn("Clear all|Tout effacer|مسح الكل", () =>
        {
            if (Confirm("Clear memory?|Effacer la mémoire ?|مسح الذاكرة؟")) { store.Put(new Memory(m.Project, m.Enabled)); Render(); }
        }), Btn("Back|Retour|رجوع", () => { memoryOpen = false; Render(); })));
    }
    async void Send()
    {
        if (operation != null || busy || string.IsNullOrWhiteSpace(vm.Draft) || voice.State is MicState.Listening or MicState.Processing) return;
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
        var body = Stack();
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
                    Fault.NoProvider => "Choose Configure AI below to add a provider, then retry.|Configurez un fournisseur ci-dessous, puis réessayez.|اضبط مزودًا أدناه ثم أعد المحاولة.",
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
            var actions = new List<(string, Action)>();
            if (turn.Answer != "")
            {
                actions.Add(("Copy|Copier|نسخ", () => Clipboard.SetText(turn.Answer)));
                actions.Add(("Save to Research Brain|Enregistrer dans la recherche|حفظ في عقل البحث", () =>
                {
                    if (research.Space != null) Note(research.Space, turn: turn); else SelectSpace(data.Spaces(), w => Note(w, turn: turn));
                }
                ));
            }
            actions.Add((turn.State == State.Complete ? "Regenerate|Régénérer|إعادة التوليد" : "Retry|Réessayer|إعادة المحاولة", () =>
            {
                vm.Draft = turn.Question; research.Evidence = turn.Evidence; research.Action = turn.Intent; Send();
            }
            ));
            var more = More(actions.ToArray()); more.HorizontalAlignment = HorizontalAlignment.Right; body.Children.Add(more);
        }
        body.MaxWidth = 820;
        transcript = Scroll(body); transcript.Loaded += (_, _) => transcript?.ScrollToEnd();
        var draft = Multi(vm.Draft, SendLabel, 4000);
        draft.Background = Brushes.Transparent; draft.BorderThickness = new(0); draft.FontSize = 15; draft.MinHeight = 52; draft.MaxHeight = 108;
        draft.TextChanged += (_, _) => vm.Draft = draft.Text;
        draft.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers == ModifierKeys.Control || vm.Options.EnterSends && Keyboard.Modifiers == ModifierKeys.None))
            { e.Handled = true; if (!e.IsRepeat) Send(); }
        };
        draft.AllowDrop = true;
        draft.PreviewDragOver += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } };
        draft.PreviewDrop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) { e.Handled = true; AttachFiles(paths); } };
        var chips = Row();
        if (research.Space != null || vm.Active != null || vm.Subject != "") chips.Children.Add(Btn((research.Space?.Name ?? vm.Active?.Title ?? vm.Subject) + "  ×", () =>
        {
            var text = vm.Draft; research.Bind(vm, null, null, "", []); vm.Draft = text; Render();
        }));
        if (research.Action != null) chips.Children.Add(Btn(research.Action + " ×", () => { research.Action = null; Render(); }));
        foreach (var s in vm.Sources.Where(x => vm.Selected.Contains(x.Hash)))
        {
            var chip = Btn(s.Extension + " · " + s.Title + "  ×", () => { vm.Selected.Remove(s.Hash); research.Detach(s.Hash); if (research.Current != null) data.Link(research.Current.Id, s.Hash, false); Render(); });
            chip.Content = TLiteral(s.Extension + " · " + s.Title + "  ×"); chip.ToolTip = L(EvidenceRequired); chips.Children.Add(chip); chips.Children.Add(Btn(StatusOf(s) + " · " + L(ExtractLabel), () => Review(s, data.Lookup(s.Hash), false)));
        }
        var options = providers.Profiles.Where(p => p.Enabled).ToArray();
        int index = Array.FindIndex(options, p => p.Id == (research.ProviderId ?? providers.Routing.Default));
        var model = Btn(index < 0 ? ConfigureLabel : (research.Model ?? options[index].Model) + "  ⌄", () =>
        {
            if (options.Length == 0) { showProviders = true; vm.Navigate(Screen.Settings); return; }
            var field = Input(research.Model ?? (index < 0 ? "" : options[index].Model));
            int selected = index;
            var picker = Pick(options.Select(p => p.Name), index, i => { selected = i; field.Text = options[i].Model; });
            var detail = new[] { "Brief", "Standard", "Detailed" };
            Form(ModelLabel, Stack(picker, field, Pick([L("Brief|Bref|موجز"), L("Standard|Standard|عادي"), L("Detailed|Détaillé|مفصل")], Array.IndexOf(detail, research.Detail), i => research.Detail = detail[i])),
                () => { if (selected < 0 || field.Text.Trim() == "") return false; research.Model = field.Text.Trim(); research.ProviderId = options[selected].Id; return true; });
        });
        model.MaxWidth = 190;
        var mic = IconButton("\uE720", VoiceLabel, () => { });
        mic.Command = new ActionCommand(() => Dictate(mic, draft));
        mic.IsEnabled = voice.Supports(vm.Options.Language); if (!mic.IsEnabled) mic.ToolTip = L(Later);
        var send = IconButton("\uE74A", SendLabel, Send, true);
        var bar = Frame(new Border(), left: Row(IconButton("\uE710", Attach, () => AttachmentMenu()), model, IconButton("\uE8BA", PasteLabel, () =>
        {
            var text = Multi(research.Evidence, PasteLabel, 10000); Form(PasteLabel, Stack(text, Hint(EvidenceRequired)), () => { research.Evidence = text.Text; return true; });
        })), right: Row(mic, send));
        if (research.Evidence != "") chips.Children.Add(Btn(L(PasteLabel) + " ×", () => { research.Evidence = ""; Render(); }));
        var chipScroll = Scroll(chips); chipScroll.MaxHeight = 72;
        var placeholder = Hint("Ask anything about your studies…|Posez une question sur vos études…|اسأل عن دراستك…");
        placeholder.IsHitTestVisible = false; placeholder.FontSize = 15; placeholder.Margin = new(9, 6, 9, 0); placeholder.VerticalAlignment = VerticalAlignment.Top;
        void Placeholder() => placeholder.Visibility = draft.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        draft.TextChanged += (_, _) => Placeholder(); Placeholder();
        var composer = Card(Stack(chipScroll, Add(new Grid(), draft, placeholder), bar), 10); composer.CornerRadius = new(16);
        var footer = Stack(composer, Hint("Check academic claims and references. Attachments supply metadata only.|Vérifiez les sources. Métadonnées seules.|تحقق من المعلومات والمراجع. بيانات وصفية فقط."));
        footer.MaxWidth = 860;
        return Pad(Frame(turns.Count == 0 ? Welcome() : transcript, bottom: footer), 16);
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
