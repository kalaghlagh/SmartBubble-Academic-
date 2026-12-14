namespace SmartBubble.Domain;

public record Typography(string Font = "Times New Roman", double Size = 16, bool Bold = false, bool Italic = false, bool Underline = false,
    bool Strike = false, string? Ink = null, string? Highlight = null, string Align = "Left", double Indent = 0, double Spacing = 8, double Line = 0, string Baseline = "Baseline");
public record Workspace(Guid Id, bool Subject, string Name, string Field = "", string Specialization = "", string Objective = "",
    string Questions = "", string Level = "", string Language = "", string Citation = "", Guid? ThesisId = null, bool Archived = false, DateTimeOffset Modified = default);
public record Knowledge(Guid Id, Guid Owner, string Category, string Title, string Text, Guid? TurnId = null, string[]? Sources = null);
public record AcademicProfile(Guid Owner, Dictionary<string, string> Fields);
public enum Completion { Pending, Started, Done }
public enum SectionType { Front, Generated, Chapter, Section, Back }
public record Part(Guid Id, Guid? Parent, SectionType Type, string Title, Completion Status, DateTimeOffset Modified);
public record Outline(Guid Id, List<Part> Items, Guid? Current, DateTimeOffset Modified)
{
    public static Outline Create(Guid id, IEnumerable<string>? titles = null)
    {
        string[] defaults = ["Cover page", "Dedication", "Acknowledgements", "Abstract", "Table of contents", "List of figures", "List of tables", "List of abbreviations", "General introduction", "Chapter I", "Chapter II", "General conclusion", "Recommendations", "Bibliography", "Appendices"];
        var now = DateTimeOffset.UtcNow;
        var items = (titles ?? defaults).Select((title, i) => new Part(Guid.NewGuid(), null, i switch { >= 4 and <= 7 => SectionType.Generated, 9 or 10 => SectionType.Chapter, > 10 => SectionType.Back, _ => SectionType.Front }, title, Completion.Pending, now)).ToList();
        return new(id, items, items.FirstOrDefault()?.Id, now);
    }
    public int Progress
    {
        get
        {
            var parents = Items.Select(p => p.Parent).ToHashSet();
            var leaves = Items.Where(p => p.Type != SectionType.Generated && !parents.Contains(p.Id)).ToArray();
            return leaves.Length == 0 ? 0 : (int)Math.Round(100d * leaves.Count(p => p.Status == Completion.Done) / leaves.Length);
        }
    }
    public List<(Part Item, int Depth)> Ordered()
    {
        var lookup = Items.ToLookup(x => x.Parent);
        List<(Part, int)> result = [];
        var pending = new Stack<(Part Item, int Depth)>(lookup[null].Reverse().Select(x => (x, 0)));
        HashSet<Guid> seen = [];
        while (pending.TryPop(out var pair))
        {
            var item = pair.Item;
            if (!seen.Add(item.Id) || item.Id == Guid.Empty || string.IsNullOrWhiteSpace(item.Title) ||
               (item.Parent != null) != (item.Type == SectionType.Section) ||
               lookup.Contains(item.Id) && item.Type is not (SectionType.Chapter or SectionType.Section)) throw new InvalidDataException();
            result.Add(pair);
            foreach (var child in lookup[item.Id].Reverse()) pending.Push((child, pair.Depth + 1));
        }
        if (result.Count != Items.Count || Current.HasValue && !seen.Contains(Current.Value)) throw new InvalidDataException();
        return result;
    }
    public Outline Insert(string title, SectionType kind, Guid? parent = null)
    {
        if (string.IsNullOrWhiteSpace(title) || parent.HasValue != (kind == SectionType.Section) ||
            parent.HasValue && !Items.Any(p => p.Id == parent && p.Type is SectionType.Chapter or SectionType.Section)) throw new ArgumentException();
        var now = DateTimeOffset.UtcNow;
        var item = new Part(Guid.NewGuid(), parent, kind, title.Trim(), Completion.Pending, now);
        return new(Id, [.. Items, item], item.Id, now);
    }
    public Outline Change(Guid id, string? title = null, Completion? state = null, int move = 0)
    {
        var items = Items.ToList();
        int index = items.FindIndex(p => p.Id == id);
        if (index < 0 || title != null && string.IsNullOrWhiteSpace(title) || Math.Abs(move) > 1) throw new ArgumentException();
        var p = items[index]; var now = DateTimeOffset.UtcNow;
        items[index] = p with { Title = title?.Trim() ?? p.Title, Status = state ?? p.Status, Modified = now };
        if (move != 0)
        {
            for (int i = index + move; i >= 0 && i < items.Count; i += move)
                if (items[i].Parent == p.Parent) { (items[index], items[i]) = (items[i], items[index]); break; }
        }
        return this with { Items = items, Modified = now };
    }
    public Outline Without(Guid id)
    {
        var removed = new HashSet<Guid> { id };
        foreach (var (p, _) in Ordered()) if (p.Parent is Guid g && removed.Contains(g)) removed.Add(p.Id);
        var items = Items.Where(x => !removed.Contains(x.Id)).ToList();
        return this with { Items = items, Current = Current is Guid c && removed.Contains(c) ? items.FirstOrDefault()?.Id : Current, Modified = DateTimeOffset.UtcNow };
    }
    public Document Assemble(Func<Guid, Document?> read)
    {
        List<Element> body = [];
        foreach (var (p, depth) in Ordered())
        {
            body.Add(new(p.Id, Kind.Heading, p.Title, Level: depth + 1));
            if (read(p.Id) is Document doc) body.AddRange(doc.Body);
        }
        return new(Id, new(), body.ToArray());
    }
}
