namespace SmartBubble.Domain;

public enum Direction { Ltr, Rtl }
public enum Kind { Paragraph, Heading, Run, Table, Row, Cell, Image, Equation, Footnote, Citation, PageBreak, SectionBreak, Hyperlink, Caption, List, ListItem }
public record Origin(string DocumentHash, int? Page, double? Confidence, Bounds? Box = null, int Order = 0, string? Method = null, string? Backend = null, string? Revision = null, string? SourceId = null);
public record Geometry(double WidthMm = 210, double HeightMm = 297, double MarginMm = 25);
public record Element(Guid Id, Kind Kind, string? Text = null, Element[]? Children = null,
    Direction Direction = Direction.Ltr, Origin? Source = null, string? ResourceId = null, int? Level = null, Typography? Style = null, double? Width = null, string? Caption = null, int Columns = 1, int Rows = 1);
public record Document(Guid Id, Geometry Page, Element[] Body, Direction Direction = Direction.Ltr, int Schema = 1, PageSettings? Settings = null)
{
    public IEnumerable<(Guid Target, Kind Type, int Number, string Text)> Captions()
    {
        int tables = 0, figures = 0;
        IEnumerable<Element> Walk(Element[] items)
        {
            foreach (var item in items)
            {
                yield return item;
                foreach (var child in Walk(item.Children ?? [])) yield return child;
            }
        }
        foreach (var item in Walk(Body))
            if (item.Caption is string caption && caption.Length > 0 && item.Kind is Kind.Image or Kind.Table)
                yield return (item.Id, item.Kind, item.Kind == Kind.Table ? ++tables : ++figures, caption);
    }
}
public record PageSettings(string Header = "", string Footer = "", int Position = 0, int FrontFormat = 1, int MainFormat = 0);
public record Dependencies(Guid[] Owners, int HistoricalReferences, bool HasDraft);

public record Thesis(Guid Id, string Title, string Subtitle = "", string Student = "", string Degree = "",
    string Specialization = "", string University = "", string Faculty = "", string Department = "",
    string Supervisor = "", string Year = "", string Language = "", string Logo = "", string Template = "");
public record Source(string Hash, string Title, string Extension, long Bytes, string Category = "",
    string Collection = "", string Author = "", string Doi = "", string Notes = "");
public record Preferences(string Language = "en", bool Light = false, string Citation = "APA",
    string Imports = "", bool OfflineOnly = true, string ProviderMode = "Local", string Device = "CPU", bool SystemTheme = false, bool EnterSends = true, string ModelFolder = "", int NativeWorkers = 1);
