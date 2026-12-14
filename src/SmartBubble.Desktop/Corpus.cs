using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using UglyToad.PdfPig.Writer;
using UglyToad.PdfPig.Core;
using SmartBubble.Documents;
using SmartBubble.Domain;
using System.Diagnostics;
using System.Text.Json;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    static void Corpus()
    {
        // Synthetic rasters for the separate, opt-in CPU qualification command.
        var root = "artifacts/phase3/corpus"; Directory.CreateDirectory(root);
        Dictionary<string, string[]> samples = new()
        {
            ["english"] = ["Water quality in urban rivers", "Dissolved oxygen increased by 2 mg/L."],
            ["french"] = ["Étude de la qualité de l’eau", "La température mesurée était de 21 °C."],
            ["arabic"] = ["دراسة جودة المياه", "ارتفعت درجة الحرارة بمقدار درجتين."],
            ["mixed"] = ["درجة الحرارة عند المحطة A", "Température 21 °C · ٢١"],
            ["formula"] = ["E = mc²"],
            ["columns"] = ["Methods", "Rainfall was recorded.", "Results", "Flow increased."],
            ["table"] = ["Site", "pH", "Temp", "A", "7.1", "20", "B", "7.3", "21"],
            ["rotated"] = ["Field measurements", "River station 12"],
            ["perspective"] = ["Water samples", "Station 5 · 10 mg/L"]
        };
        foreach (var (name, lines) in samples)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 1160, 460));
                if (name == "perspective") dc.PushTransform(new SkewTransform(-8, 3));
                if (name == "rotated") dc.PushTransform(new RotateTransform(90, 580, 230));
                for (int i = 0; i < lines.Length; i++)
                {
                    bool rtl = Intelligence.DirectionOf(lines[i]) == Direction.Rtl;
                    var font = new Typeface(name == "formula" ? "Cambria Math" : "Arial");
                    var text = new FormattedText(lines[i], CultureInfo.InvariantCulture, rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, font, name == "formula" ? 68 : 36, Brushes.Black, 1);
                    double x = rtl ? 1070 : 100, y = 100 + i * 75;
                    if (name == "columns") { x = 45 + 580 * (i / 2); y = 90 + 90 * (i % 2); }
                    if (name == "rotated") x = 390;
                    if (name == "table") { x = 120 + i % 3 * 300; y = 65 + 90 * (i / 3); dc.DrawRectangle(null, new Pen(Brushes.Black, 2), new Rect(x - 24, y - 15, 300, 90)); }
                    dc.DrawText(text, new Point(x, y));
                }
                if (name is "perspective" or "rotated") dc.Pop();
            }
            var bitmap = new RenderTargetBitmap(1160, 460, 96, 96, PixelFormats.Pbgra32); bitmap.Render(visual);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using var file = File.Create(Path.Combine(root, name + ".png")); encoder.Save(file);
        }
        File.WriteAllText(Path.Combine(root, "truth.json"), JsonSerializer.Serialize(samples));
        var pdf = new PdfDocumentBuilder(); var fontFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
        var face = pdf.AddTrueTypeFont(File.ReadAllBytes(fontFile));
        foreach (string key in new[] { "english", "french", "columns" })
        {
            var page = pdf.AddPage(610, 800); int i = 0;
            foreach (var line in samples[key]) { page.AddText(line, 14, new PdfPoint(42 + 290 * (i / 2), 710 - 24 * (i % 2)), face); i++; }
        }
        pdf.AddPage(610, 800).AddPng(File.ReadAllBytes(Path.Combine(root, "arabic.png")), new PdfRectangle(20, 340, 590, 566));
        File.WriteAllBytes(Path.Combine(root, "hybrid.pdf"), pdf.Build());
    }
    async Task NativeCheck()
    {
        Corpus();
        string path = Path.GetFullPath("artifacts/phase3/corpus/hybrid.pdf");
        var source = (await imports.ImportAsync(path, default)).Record;
        var timer = Stopwatch.StartNew(); var process = Process.GetCurrentProcess(); var cpu = process.TotalProcessorTime;
        var timings = new List<double>();
        var job = await Engine.Run(path, source, [1, 2, 3, 4], new(), p => { if (p.Operation == "Reading") timer.Restart(); if (p.Operation == "Validated") timings.Add(timer.Elapsed.TotalMilliseconds); }, shutdown.Token);
        if (job.State != ExtractionState.Partial || Intelligence.Classify(job.Pages) != InputKind.HybridPdf) throw new InvalidDataException();
        File.WriteAllText("artifacts/phase3/native.json", JsonSerializer.Serialize(new { timings, process.PeakWorkingSet64, cpuMs = (process.TotalProcessorTime - cpu).TotalMilliseconds, pages = job.Pages.Select(p => new { p.Number, p.Columns, text = p.Content.Body.Select(Intelligence.Plain), p.Warnings }) }));
        await PagePicker(source, false, false); await Snapshot("03-selection"); Dismiss();
        data.RemoveSource(source, data.DependenciesOf(source));
    }
}
