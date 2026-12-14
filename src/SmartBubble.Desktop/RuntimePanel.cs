using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using Microsoft.Win32;
using SmartBubble.Documents;
using SmartBubble.Domain;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    OcrModule? module;
    OcrModule Module => module ??= new(Path.Combine(App.DataRoot, "ocr18"), Path.Combine(string.IsNullOrEmpty(vm.Options.ModelFolder) ? App.DataRoot : vm.Options.ModelFolder, "SmartBubble-Models-18"));
    IPageReader? Runtime => Module.Ready ? new OcrAdapter(Module.Worker, SavePicture) : null;
    const string TestOcr = "Test OCR|Tester l’OCR|اختبار التعرف";
    const string Diagnostics = "Diagnostics|Diagnostic|التشخيص";
    const string InstallOcr = "Install OCR module|Installer l’OCR|تثبيت وحدة التعرف";
    const string RemoveOcr = "Uninstall OCR module|Désinstaller l’OCR|إزالة وحدة التعرف";
    string? runtimeFailure;
    string OcrStatus() => L(runtimeFailure ?? (Module.Older ? "Update available · uninstall old release first|Mise à jour disponible|يتوفر تحديث" : Module.Ready ? "CPU · Enabled for testing|CPU · Activé pour essais|CPU · متاح للاختبار" : Module.Present ? "CPU · Installed · run Test OCR|CPU · Installé · tester l’OCR|CPU · مثبت · شغّل الاختبار" : "CPU · OCR not installed|CPU · OCR non installé|CPU · وحدة التعرف غير مثبتة"));
    async void Manage(string action)
    {
        if (operation != null) return;
        if (action == InstallOcr && (vm.Options.OfflineOnly || !Confirm("Download 1.95 GB of weights plus CPU dependencies from Hugging Face, GitHub and PyPI?|Télécharger 1,95 Go de modèles et les dépendances CPU depuis Hugging Face, GitHub et PyPI ?|تنزيل 1.95 غيغابايت مع متطلبات المعالج من Hugging Face وGitHub وPyPI؟"))) return;
        if (action == RemoveOcr && !Confirm(RemoveOcr)) return;
        runtimeFailure = null;
        var status = Hint(action == InstallOcr ? "Installing…|Installation…|جارٍ التثبيت…" : action);
        using var c = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        c.CancelAfter(action == TestOcr ? TimeSpan.FromMinutes(5) : TimeSpan.FromHours(3));
        Modal(action, status, Btn(Cancel, () => c.Cancel()), 760); operation = c; extracting = true;
        var owner = dialog; var progress = new Progress<string>(s => status.Text = s);
        string message = "";
        try
        {
            if (action == InstallOcr) await Task.Run(() => Module.Install(progress, c.Token), c.Token);
            else if (action == RemoveOcr) await Task.Run(() => Module.Remove(c.Token), c.Token);
            else
            {
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 600, 100));
                    dc.DrawText(new FormattedText("Water quality 2026", System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Arial"), 44, Brushes.Black, 1), new Point(28, 20));
                }
                var bmp = new RenderTargetBitmap(600, 100, 96, 96, PixelFormats.Pbgra32); bmp.Render(visual);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bmp)); using var stream = new MemoryStream(); encoder.Save(stream);
                await Task.Run(() => Module.Probe(c.Token), c.Token);
                var answer = await Module.Worker.Request(stream.ToArray(), new ReadOptions(), c.Token);
                message = string.Join(" ", answer.GetProperty("blocks").EnumerateArray().Select(b => b.TryGetProperty("text", out var value) ? value.GetString() : ""));
                if (!message.Contains("Water quality 2026", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            }
        }
        catch (Exception e) { Module.Dispose(); runtimeFailure = e switch { OperationCanceledException => null, FileNotFoundException or NotSupportedException => "Incompatible|Incompatible|غير متوافق", _ => Failed }; message = L(e is OperationCanceledException ? States[6] : Failed) + " · " + e.GetType().Name; }
        finally { engine = null; extracting = false; operation = null; if (closing) Close(); else if (owner == dialog) { Dismiss(); Render(); Modal(action, Stack(Hint(OcrStatus()), TLiteral(message))); } }
    }
    UIElement RuntimePanel()
    {
        var usage = Hint("…");
        var runtime = Module;
        usage.Loaded += async (_, _) =>
        {
            try { usage.Text = $"{await Task.Run(runtime.InstalledBytes):N0} B · {runtime.Models}"; }
            catch (IOException) { usage.Text = L(Failed); }
            catch (UnauthorizedAccessException) { usage.Text = L(Failed); }
        };
        var details = Stack(H(UiDocumentIntelligence), Hint(IPC.IPythonDocumentIntelligence.Model + " · BF16 · PP-DocLayoutV4"), Hint(OcrStatus()),
            Hint($"PdfPig 0.1.16   ·   Open XML 3.3   ·   ONNX 1.32.0   ·   llama.cpp b13269"), usage,
            Row(Btn(InstallOcr, vm.Options.OfflineOnly ? null : () => Manage(InstallOcr)), Btn(TestOcr, Module.Present ? () => Manage(TestOcr) : null),
            Btn(Diagnostics, () => Modal(Diagnostics, Stack(TLiteral(Module.Home), TLiteral(Module.Models), Hint("Python 3.14 x64 · " + OcrStatus()), Hint(OcrModule.Vision), Hint(OcrModule.Layout), Hint($"RAM · {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes:N0} B")))),
            Btn(RemoveOcr, Module.Bytes > 0 ? () => Manage(RemoveOcr) : null)),
            Row(Btn("Model folder|Dossier des modèles|مجلد النماذج", Module.Bytes > 0 ? null : () =>
            {
                var pick = new OpenFolderDialog(); if (pick.ShowDialog(this) != true || pick.FolderName.StartsWith(@"\\") || Directory.Exists(Path.Combine(pick.FolderName, "SmartBubble-Models-18"))) return;
                runtimeFailure = null; module?.Dispose(); module = null; engine = null; vm.Configure(vm.Options with { ModelFolder = pick.FolderName });
            }), Btn("Clear extraction cache|Vider le cache d’extraction|مسح ذاكرة الاستخراج", () => { if (Confirm(ConfirmRemoval)) data.ClearExtractions(); })),
            Row(Hint("Native PDF workers|Lecteurs PDF natifs|مهام قراءة PDF الأصلية"), Pick(["1", "2"], vm.Options.NativeWorkers == 2 ? 1 : 0, i => { engine = null; vm.Configure(vm.Options with { NativeWorkers = i + 1 }); })),
            Hint(vm.Options.OfflineOnly ? "Offline · installation disabled|Hors ligne · installation désactivée|دون اتصال · التثبيت معطل" : "Python 3.14 x64 · CPU"));
        return Card(details);
    }
}
