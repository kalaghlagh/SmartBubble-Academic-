namespace SmartBubble.Domain;

public enum ExtractionState { NotExtracted, Queued, Processing, Extracted, Partial, Failed, Cancelled, Unsupported }
public enum InputKind { DigitalPdf, ScannedPdf, HybridPdf, Docx, Image, Unsupported }
public enum ReadMode { Automatic, Native, Ocr }
public record Bounds(double Left, double Bottom, double Right, double Top, string Units = "pt-bottom-left");
public record PageResult(int Number, InputKind Kind, Document Content, string[] Warnings, int Rotation = 0, int Columns = 1, int Images = 0, string? DiagnosticJson = null);
public record Extracted(string Hash, string Key, ExtractionState State, PageResult[] Pages, string[] Warnings);
public interface IExtractionStore
{
    Extracted? Lookup(string hash, string? key = null);
    ExtractionState Status(string hash);
    void Record(Extracted job);
    void ClearExtractions();
}
