using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using SmartBubble.Documents;
using SmartBubble.Domain;
using UglyToad.PdfPig.Rendering.Skia;

using Microsoft.Win32;
using System.Diagnostics;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    const string ExtractLabel = "Extract content|Extraire le contenu|استخراج المحتوى";
    const string PagesLabel = "Pages|Pages|الصفحات";
    const string ReviewContent = "Review extraction|Vérifier l’extraction|مراجعة الاستخراج";
    const string AllPages = "Select all|Tout sélectionner|تحديد الكل";
    const string ChooseRange = "Page range (1, 3-5) · max 100|Pages (1, 3-5) · max 100|نطاق الصفحات (1, 3-5) · حتى 100";
    const string AsEvidence = "Use as evidence|Utiliser comme extrait|استخدام كنص مصدر";
    const string InsertHere = "Insert at cursor|Insérer au curseur|إدراج عند المؤشر";
    const string AppendHere = "Append to section|Ajouter à la section|إلحاق بالقسم";
    const string ExtractAgain = "Re-extract|Extraire à nouveau|إعادة الاستخراج";
    const string WarningsLabel = "Warnings|Avertissements|التحذيرات";
    static readonly string[] States = ["Not extracted|Non extrait|لم يُستخرج", "Queued|En attente|قيد الانتظار", "Processing|Traitement|قيد المعالجة", "Extracted|Extrait|مستخرج", "Partial|Partiel|جزئي", "Failed|Échec|فشل", "Cancelled|Annulé|ملغى", "Unsupported|Non pris en charge|غير مدعوم"];
    string StatusOf(Source s) => L(States[(int)data.Status(s.Hash)]);
    bool extracting;
    Intelligence? engine;
    Intelligence Engine => engine ??= new(data, SavePicture, Runtime, vm.Options.NativeWorkers);
    string SavePicture(byte[] bytes)
    {
        using var input = new MemoryStream(bytes);
        var frame = BitmapDecoder.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        if ((long)frame.PixelWidth * frame.PixelHeight > 16000000 || frame.PixelWidth < 1 || frame.PixelHeight < 1) throw new InvalidDataException();
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(frame));
        using var output = new MemoryStream(); encoder.Save(output); return data.StorePicture(output.ToArray());
    }
    void PickSource()
    {
        if (draftMode && vm.Current != null) { SelectPages(vm.Current, true); return; }
        var items = Stack(Btn(ImportLabel, async () =>
        {
            var file = new OpenFileDialog { Filter = "PDF, Word, images|*.pdf;*.docx;*.png;*.jpg;*.jpeg;*.tiff;*.bmp" };
            if (file.ShowDialog(this) != true) return;
            try { var result = await Task.Run(() => imports.ImportAsync(file.FileName, shutdown.Token)); if (dialog != null) SelectPages(result.Record, true); }
            catch (Exception ex) { Error(ex); }
        }, true));
        foreach (var s in vm.Sources) items.Children.Add(Btn(s.Title + "   ·   " + StatusOf(s), () => SelectPages(s, true)));
        Modal(ExtractLabel, items);
    }
    static Task<BitmapSource> RenderPdf(string path, int n, int width, CancellationToken ct) => Task.Run<BitmapSource>(() =>
    {
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(path, SkiaRenderingParsingOptions.Instance);
        pdf.AddSkiaPageFactory();
        var page = pdf.GetPage(n);
        double scale = Math.Min(width / page.Width, 2800 / page.Height);
        if (!double.IsFinite(scale) || scale <= 0 || scale > 20 || page.NumberOfImages > 256) throw new InvalidDataException();
        long pixels = 0;
        foreach (var image in page.GetImages())
        {
            ct.ThrowIfCancellationRequested();
            if ((pixels += checked((long)image.WidthInSamples * image.HeightInSamples)) > 48000000) throw new InvalidDataException();
        }
        ct.ThrowIfCancellationRequested();
        using var stream = pdf.GetPageAsPng(n, (float)scale, 100);
        stream.Position = 0;
        var bmp = new BitmapImage(); bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = stream; bmp.EndInit(); bmp.Freeze(); return bmp;
    }, ct);
    async Task<UIElement> Original(Source s, int n, int width, CancellationToken ct)
    {
        var path = await vm.Copy(s, ct);
        try
        {
            if (s.Extension == ".docx") return TLiteral(await Task.Run(() => TextPreview.Read(path), ct));
            BitmapSource b;
            if (s.Extension == ".pdf") b = await RenderPdf(path, n, width, ct);
            else { using var stream = File.OpenRead(path); b = Decode(stream); }
            return new Image { Source = b, MaxHeight = width };
        }
        finally { File.Delete(path); }
    }
    async void SelectPages(Source s, bool insert = false, bool force = false)
    {
        try { await PagePicker(s, insert, force); } catch (OperationCanceledException) { } catch (Exception ex) { Error(ex); }
    }
    async Task PagePicker(Source s, bool insert, bool force)
    {
        var list = Row(); var range = Input("1", ChooseRange); range.FlowDirection = FlowDirection.LeftToRight;
        var error = Hint(""); int count = 1, mode = 0, rotation = 0;
        var contrast = Check("Contrast|Contraste|التباين", false); var noise = Check("Denoise|Débruitage|تقليل الضوضاء", false);
        var diagnostics = Check("Keep raw OCR in local cache (includes content)|Conserver l’OCR brut en cache local (contenu inclus)|حفظ نتائج التعرف الخام محليًا بما فيها المحتوى", false);
        var skew = Input("0", "± 10°"); skew.Width = 60;
        var pages = new SortedSet<int> { 1 };
        var select = Hint(PagesLabel);
        int first = 1;
        var thumbs = new ScrollViewer { Content = list, MaxHeight = 250, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        async Task Display()
        {
            var parent = dialog; list.Children.Clear(); int start = first;
            for (int n = start; n <= Math.Min(count, start + 7); n++)
            {
                int index = n; var check = Check(index.ToString(), pages.Contains(n));
                check.Click += (_, _) => { if (check.IsChecked == true) pages.Add(index); else pages.Remove(index); range.Text = string.Join(",", pages); };
                var item = Stack(check); item.Width = 104; item.Height = 146; list.Children.Add(item);
                try { var original = await Original(s, n, 96, shutdown.Token); if (parent != dialog || start != first) return; item.Children.Add(original); }
                catch { item.Children.Add(Hint(Later)); }
            }
        }
        async void Refresh() { try { await Display(); } catch (Exception ex) { Error(ex); } }
        range.TextChanged += (_, _) =>
        {
            try { pages = new(Intelligence.Range(range.Text, count)); error.Text = ""; } catch (FormatException) { pages.Clear(); error.Text = L(ChooseRange); }
            foreach (var check in list.Children.OfType<StackPanel>().Select(x => x.Children[0]).OfType<CheckBox>().Select((x, i) => (x, i))) check.x.IsChecked = pages.Contains(first + check.i);
        };
        var start = Btn(ExtractLabel, async () =>
        {
            try
            {
                if (!double.TryParse(skew.Text, out var angle) || !double.IsFinite(angle) || Math.Abs(angle) > 10) { error.Text = "± 10°"; return; }
                await ProcessPages(s, Intelligence.Range(range.Text, count), new((ReadMode)mode, rotation, contrast.IsChecked == true, angle, noise.IsChecked == true, diagnostics.IsChecked == true), insert, force);
            }
            catch (FormatException) { error.Text = L(ChooseRange); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Error(ex); }
        }, true);
        start.IsEnabled = false;
        var options = Row(Pick(new[] { "Automatic|Automatique|تلقائي", "Native|Natif|أصلي", "OCR" }.Select(L), 0, i => mode = i), Pick(["0°", "90°", "180°", "270°"], 0, i => rotation = 90 * i), skew, contrast, noise);
        Modal(ExtractLabel, Stack(TLiteral(s.Title), select, thumbs, Row(Btn("‹", () => { first = Math.Max(1, first - 8); Refresh(); }), Btn("›", () => { if (first + 8 <= count) first += 8; Refresh(); }), Btn(AllPages, () => range.Text = $"1-{count}"), Btn("Clear|Effacer|مسح", () => range.Clear())), Field(ChooseRange, range), options, diagnostics, Hint(OcrStatus()), error), Row(Btn(Cancel, Dismiss), start), 950);
        var current = dialog;
        if (s.Extension == ".pdf")
        {
            var path = await vm.Copy(s, shutdown.Token);
            try { count = await Task.Run(() => { using var doc = UglyToad.PdfPig.PdfDocument.Open(path); return doc.NumberOfPages; }); } finally { File.Delete(path); }
        }
        if (dialog != current) return;
        select.Text = L(PagesLabel) + " · " + count; start.IsEnabled = true; await Display();
    }
    async Task ProcessPages(Source s, int[] pages, ReadOptions options, bool insert, bool force = false)
    {
        var stage = H(States[1]); var bar = new ProgressBar { Maximum = pages.Length, Height = 6 };
        var elapsed = Hint(""); var watch = Stopwatch.StartNew();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(shutdown.Token);
        Modal(ExtractLabel, Stack(TLiteral(s.Title), stage, bar, elapsed), Btn(Cancel, () => { cancel.Cancel(); stage.Text = L(States[6]); }), 720);
        var parent = dialog; operation = cancel; extracting = true;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        timer.Tick += (_, _) => elapsed.Text = watch.Elapsed.ToString(@"mm\:ss"); timer.Start();
        try
        {
            if (App.IsSmoke && !insert && Runtime == null) await Snapshot("04-progress");
            var path = await vm.Copy(s, cancel.Token);
            Extracted job;
            try { job = await Engine.Run(path, s, pages, options, p => Dispatcher.InvokeAsync(() => { if (!cancel.IsCancellationRequested) { stage.Text = $"{p.Operation}  ·  {L(PagesLabel)} {p.Page}    {p.Done} / {p.Total}"; bar.Value = p.Done; } }), cancel.Token, force); }
            finally { File.Delete(path); }
            if (dialog == parent && !closing) { operation = null; Dismiss(); if (!insert) Render(); Review(s, job, insert); }
        }
        catch (OperationCanceledException) { operation = null; if (dialog == parent) Dismiss(); }
        finally { timer.Stop(); extracting = false; operation = null; if (closing) Close(); }
    }
    void Review(Source s, Extracted? job, bool insert)
    {
        if (job == null) { SelectPages(s, insert); return; }
        var panel = Stack(H(States[(int)job.State]));
        foreach (var msg in job.Warnings) panel.Children.Add(Hint(msg));
        var commands = Row(Btn(ExtractAgain, () => SelectPages(s, insert, true)), Btn(Cancel, Dismiss));
        var preview = new ContentControl(); var result = new ContentControl();
        var include = Check("Include this page|Inclure cette page|تضمين هذه الصفحة", true);
        var excluded = new HashSet<int>();
        var selected = job.Pages.Where(x => x.Content.Body.Length > 0).ToDictionary(x => x.Number, x => x.Content);
        RichTextBox? edit = null; int current = 0;
        include.Click += (_, _) => { if (include.IsChecked == true) excluded.Remove(current); else excluded.Add(current); };
        void Keep() { if (edit != null) selected[current] = DocumentSurface.Capture(edit, selected[current]); }
        async void Show(PageResult page)
        {
            try
            {
                Keep(); current = page.Number; edit = null; include.IsChecked = !excluded.Contains(current); include.IsEnabled = selected.ContainsKey(current);
                var details = Stack(Hint($"{page.Kind} · {page.Columns} col · {page.Rotation}°"));
                foreach (var msg in page.Warnings) details.Children.Add(Hint(msg));
                if (page.DiagnosticJson is string raw) details.Children.Add(Btn("Copy raw OCR JSON|Copier le JSON OCR brut|نسخ بيانات التعرف الخام", () => Clipboard.SetText(raw)));
                if (selected.TryGetValue(current, out var doc))
                {
                    edit = DocumentSurface.Load(doc, RenderObject); edit.Height = Math.Clamp(ActualHeight * .45, 150, 460); edit.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; edit.Padding = new Thickness(12);
                    details.Children.Add(edit);
                }
                result.Content = details; preview.Content = null;
                var original = await Original(s, page.Number, 600, shutdown.Token);
                if (current == page.Number) preview.Content = original;
            }
            catch { preview.Content = Hint(Later); }
        }
        if (job.Pages.Length > 0)
        {
            panel.Children.Add(Pick(job.Pages.Select(p => L(PagesLabel) + " " + p.Number), 0, i => Show(job.Pages[i])));
            panel.Children.Add(include); panel.Children.Add(Columns(2, Stack(H(UiOriginal), new ScrollViewer { Content = preview, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }), Stack(H(ReviewContent), result)));
        }
        if (selected.Count > 0)
        {
            int filter = 0;
            Element[] Chosen()
            {
                Keep();
                var all = selected.Where(x => !excluded.Contains(x.Key)).SelectMany(x => x.Value.Body);
                return filter switch
                {
                    1 => all.Where(x => x.Kind == Kind.Paragraph).ToArray(),
                    2 => all.Where(x => x.Kind is Kind.Paragraph or Kind.Heading).ToArray(),
                    3 => all.Where(x => x.Kind == Kind.Table).ToArray(),
                    4 => Intelligence.Walk(all).Where(x => x.Kind == Kind.Image).Select(x => new Element(Guid.NewGuid(), Kind.Paragraph, Children: [x])).ToArray(),
                    _ => all.ToArray()
                };
            }
            string Text() => string.Join("\n", Chosen().Select(x => $"[{s.Hash[..10]} · {x.Source?.Page ?? x.Children?.FirstOrDefault()?.Source?.Page}] " + Intelligence.Plain(x)));
            panel.Children.Add(Pick(new[] { "All included content|Tout le contenu inclus|كل المحتوى المحدد", "Paragraphs|Paragraphes|فقرات", "Headings + paragraphs|Titres et paragraphes|عناوين وفقرات", TableLabel, PictureLabel }.Select(L), 0, i => filter = i));
            commands.Children.Add(Btn("Copy text|Copier le texte|نسخ النص", () => Clipboard.SetText(Text())));
            if (insert)
            {
                var target = writer; var anchor = target!.CaretPosition;
                void Put(bool append)
                {
                    if (writer != target) return;
                    if (!append && anchor.Paragraph?.Parent != target.Document)
                    {
                        MessageBox.Show(this, L("Choose a body paragraph or append to section.|Choisissez un paragraphe ou ajoutez à la section.|اختر فقرة عادية أو أضف إلى القسم."));
                        return;
                    }
                    var blocks = Chosen();
                    if (blocks.Length == 0) { MessageBox.Show(this, L(Empty)); return; }
                    target.CaretPosition = anchor; DocumentSurface.Insert(target, blocks, RenderObject, append); Changed(); Dismiss(); target.Focus();
                }
                commands.Children.Add(Btn(InsertHere, () => Put(false), true)); commands.Children.Add(Btn(AppendHere, () => Put(true)));
            }
            if (vm.Page == Screen.Agent && vm.Selected.Contains(s.Hash)) commands.Children.Add(Btn(AsEvidence, () =>
            {
                var text = Text(); if (text.Length + research.Evidence.Length > 9998) { MessageBox.Show(this, L(ChooseRange) + " · 10 000"); return; }
                research.AddExcerpt(s.Hash, text); Dismiss(); Render();
            }, true));
        }
        Modal(ReviewContent, panel, commands, 1130);
        if (job.Pages.Length > 0) Show(job.Pages[0]);
    }
}
