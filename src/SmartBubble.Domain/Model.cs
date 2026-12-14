namespace SmartBubble.Domain;

public enum Direction { Ltr, Rtl }
public enum Kind { Paragraph, Heading, Run, Table, Row, Cell, Image, Equation, Footnote, Citation, PageBreak }
public record Origin(string DocumentHash, int? Page, double? Confidence);
public record Geometry(double WidthMm = 210, double HeightMm = 297, double MarginMm = 25);
public record Element(Guid Id, Kind Kind, string? Text = null, Element[]? Children = null,
    Direction Direction = Direction.Ltr, Origin? Source = null, string? ResourceId = null, int? Level = null, Typography? Style = null);
public record Document(Guid Id, Geometry Page, Element[] Body, Direction Direction = Direction.Ltr, int Schema = 1);

public record Thesis(Guid Id, string Title, string Subtitle = "", string Student = "", string Degree = "",
    string Specialization = "", string University = "", string Faculty = "", string Department = "",
    string Supervisor = "", string Year = "", string Language = "", string Logo = "", string Template = "");
public record Source(string Hash, string Title, string Extension, long Bytes, string Category = "",
    string Collection = "", string Author = "", string Doi = "", string Notes = "");
public record Preferences(string Language = "en", bool Light = false, string Citation = "APA",
    string Imports = "", bool OfflineOnly = true, string ProviderMode = "Local", string Device = "CPU", bool SystemTheme = false, bool EnterSends = true);
