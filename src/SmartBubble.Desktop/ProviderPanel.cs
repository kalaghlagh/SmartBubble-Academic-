using SmartBubble.AI;
using SmartBubble.Application;
using System.Windows;
using System.Windows.Controls;
using System.Globalization;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    CancellationTokenSource? operation;
    Guid? editing;
    bool showProviders;
    Outcome? probe;
    const string ProviderTitle = "AI providers|Fournisseurs IA|مزودو الذكاء الاصطناعي";
    const string ConfigureLabel = "Configure AI|Configurer l’IA|إعداد الذكاء الاصطناعي";
    const string RemoveLabel = "Remove|Supprimer|حذف";
    const string ModelLabel = "Model ID|Identifiant du modèle|معرّف النموذج";
    const string Inference = "Test inference · may incur charges|Tester l’inférence · frais possibles|اختبار الاستدلال · قد تفرض رسوم";
    bool Confirm(string text) => MessageBox.Show(this, L(text), Title, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
    Task<CloudConsent?> Consent(Challenge c, CancellationToken token) => Dispatcher.InvokeAsync<CloudConsent?>(() =>
    {
        if (closing || token.IsCancellationRequested) return null;
        var dialog = new Window
        {
            Owner = this,
            Title = L("Allow remote request?|Autoriser l’envoi ?|السماح بالإرسال؟"),
            Width = Math.Min(680, ActualWidth),
            Height = Math.Min(500, ActualHeight),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = B("Surface"),
            FlowDirection = FlowDirection
        };
        var payload = Input(c.Payload);
        payload.MaxLength = 0;
        payload.IsReadOnly = true;
        payload.TextWrapping = TextWrapping.Wrap;
        payload.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        payload.FlowDirection = FlowDirection.LeftToRight;
        var allow = Btn("Send once|Envoyer une fois|إرسال مرة واحدة", () => dialog.DialogResult = true, true);
        var deny = Btn("Decline|Refuser|رفض", () => dialog.DialogResult = false);
        deny.IsCancel = true;
        dialog.Content = Card(Frame(payload, Stack(H(c.Operation), T(c.Consent.Destination, 14, "Sky"), T(c.Model),
            Hint("Review data before sending. Inference may cost money.|Vérifiez les données. Des frais sont possibles.|راجع البيانات. قد تفرض رسوم.")), Row(deny, allow)));
        return dialog.ShowDialog() == true ? c.Consent : null;
    }).Task;
    void FinishOperation()
    {
        operation?.Dispose(); operation = null;
        if (closing) { if (!busy) Close(); return; }
        Render();
    }
    async void Probe(Guid id, bool inference)
    {
        if (operation != null || busy || inference && !Confirm(Inference)) return;
        operation = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        try
        {
            Render();
            probe = await providers.Probe(id, inference, Consent, operation.Token);
        }
        catch (Exception e) { Error(e); }
        finally { FinishOperation(); }
    }
    CheckBox Check(string label, bool value) => new() { Content = T(label), IsChecked = value, VerticalContentAlignment = VerticalAlignment.Center, Margin = new(4) };
    UIElement ProviderPanel()
    {
        var profiles = providers.Profiles;
        var p = profiles.FirstOrDefault(x => x.Id == editing);
        var kind = p?.Kind ?? (vm.Options.ProviderMode == "Local" ? Vendor.Ollama : Vendor.OpenAI);
        var name = Input(p?.Name ?? kind.ToString());
        var endpoint = Input(p?.Endpoint ?? Endpoints.Default(kind));
        var model = Input(p?.Model ?? "", ModelLabel);
        var secret = new PasswordBox { Background = B("Ground"), Foreground = B("Ink"), BorderBrush = B("Line"), MaxLength = 4096, Padding = new(6), Margin = new(2) };
        var forget = Check("Remove saved key|Effacer la clé|حذف المفتاح", false);
        var enabled = Check("Enabled|Actif|مفعّل", p?.Enabled ?? true);
        var primary = Check("Default|Par défaut|افتراضي", p == null ? profiles.Length == 0 : p.Id == providers.Routing.Default);
        var fallback = Check("Automatic fallback|Bascule automatique|تبديل تلقائي", providers.Routing.Automatic);
        var priority = Input((p?.Priority ?? 0).ToString());
        var timeout = Input((p?.TimeoutSeconds ?? 90).ToString());
        var tokens = Input((p?.OutputTokens ?? 1024).ToString());
        var temp = Input(p?.Temperature?.ToString(CultureInfo.InvariantCulture) ?? "");
        void Refresh()
        {
            endpoint.IsReadOnly = kind is not (Vendor.Compatible or Vendor.Ollama or Vendor.LMStudio);
            temp.IsEnabled = kind != Vendor.Anthropic;
        }
        Refresh();
        var type = Pick(Enum.GetNames<Vendor>(), (int)kind, i =>
        {
            kind = (Vendor)i; endpoint.Text = Endpoints.Default(kind); model.Clear(); name.Text = kind.ToString(); secret.Clear(); Refresh();
        });
        void SaveProfile()
        {
            var config = new Provider(p?.Id ?? Guid.NewGuid(), kind, name.Text.Trim(), endpoint.Text.Trim(), model.Text.Trim(),
                enabled.IsChecked == true, int.Parse(timeout.Text), int.Parse(tokens.Text),
                temp.IsEnabled && temp.Text != "" ? double.Parse(temp.Text, CultureInfo.InvariantCulture) : null, int.Parse(priority.Text));
            if (!Endpoints.Valid(config with { Endpoint = config.Endpoint.TrimEnd('/') }))
            {
                MessageBox.Show(this, L("Check URL, name, model and limits. Use loopback for local endpoints.|Vérifiez URL, nom, modèle et limites.|تحقق من الرابط والاسم والنموذج والحدود.")); return;
            }
            var saved = providers.Save(config, secret.Password, forget.IsChecked == true, primary.IsChecked == true, fallback.IsChecked == true);
            secret.Clear(); editing = saved.Id; probe = null; research.ProviderId = null; research.Model = null; Render();
        }
        void Select(Guid? id) { editing = id; probe = null; Render(); }
        var nav = Stack(Btn("＋  Add provider|＋  Ajouter|＋  إضافة", () => Select(null), true));
        foreach (var item in profiles)
        {
            var select = Btn((providers.Routing.Default == item.Id ? "★  " : "") + item.Name + (item.Enabled ? "" : "  ○"), () => Select(item.Id));
            nav.Children.Add(select);
            nav.Children.Add(Hint(item.Model + "   ·   " + item.Kind + "   #" + item.Priority));
        }
        var result = Stack();
        if (p != null)
        {
            result.Children.Add(Row(Btn("Test & refresh models|Tester et actualiser|اختبار وتحديث النماذج", () => Probe(p.Id, false)),
                Btn(Inference, () => Probe(p.Id, true))));
            result.Children.Add(Hint("Tests use saved settings|Tests sur la configuration enregistrée|الاختبار بالإعدادات المحفوظة"));
            if (probe != null)
            {
                string auth = probe.Authenticated switch { true => "✓", false => "×", _ => "?" };
                string statusText = probe.Error != Fault.None ? probe.Error.ToString() : probe.Models != null ?
                    L("Discovery|Découverte|النماذج") + " ✓ " + probe.Models.Length : L("Inference|Inférence|الاستدلال") + " ✓";
                result.Children.Add(T($"HTTP {(probe.Reached ? "✓" : "?")}    Auth {auth}    {statusText}", 14, "Sky"));
                if (probe.Models is { Length: > 0 } models)
                    result.Children.Add(Pick(models.Select(m => m.Id + (m.Context == null ? "" : " · " + m.Context) + " · JSON " + (m.Structured?.ToString() ?? "?") + " · Tools " + (m.Tools?.ToString() ?? "?")),
                        -1, i => model.Text = models[i].Id));
            }
        }
        var form = Stack(Row(enabled, primary, fallback), result, Hint("Protocol|Protocole|البروتوكول"), type,
            Hint("Name|Nom|الاسم"), name, Hint("Base URL"), endpoint, Hint(ModelLabel), model,
            Hint(p?.Key != null ? "DPAPI ✓ · Replace key|DPAPI ✓ · Remplacer la clé|DPAPI ✓ · استبدال المفتاح" : "API key · DPAPI|Clé API · DPAPI|مفتاح API · DPAPI"), secret,
            forget, Hint("Trust only local servers with cloud forwarding disabled.|Désactivez les relais cloud du serveur local.|عطّل التحويل السحابي في الخادم المحلي."),
            Hint("Changing endpoint clears the saved key.|Changer l’URL efface la clé.|تغيير الرابط يحذف المفتاح."),
            Hint("Fallback order · 0 off|Ordre de secours · 0 désactivé|ترتيب البدائل · 0 تعطيل"), priority,
            Hint("Timeout · 1–600 s|Délai · 1–600 s|المهلة · 1–600 ث"), timeout,
            Hint("Output tokens · 1–65536|Jetons de sortie · 1–65536|رموز الإخراج · 1–65536"), tokens,
            Hint("Temperature · 0–2|Température · 0–2|الحرارة · 0–2"), temp);
        var actions = Row(Btn(Save, SaveProfile, true));
        if (p != null) actions.Children.Add(Btn(RemoveLabel, () =>
        {
            if (Confirm("Remove provider and key?|Supprimer le fournisseur et la clé ?|حذف المزود والمفتاح؟"))
            { providers.Delete(p.Id); research.ProviderId = null; research.Model = null; Select(null); }
        }));
        nav.Width = 180;
        return Frame(Card(Frame(Scroll(form), bottom: actions)), Row(Btn("‹  " + L(Names[5]), () => { showProviders = false; Render(); }),
            H(ProviderTitle), Hint(vm.Options.OfflineOnly ? "Local only|Local uniquement|محلي فقط" : "Consent required|Accord requis|الموافقة مطلوبة")), left: Card(Scroll(nav)));
    }
}
