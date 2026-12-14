using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
namespace SmartBubble.Desktop;

internal static partial class DocumentSurface
{
    internal static TableCell Cell() => new(new Paragraph { Margin = new(0) }) { BorderBrush = Brushes.SlateGray, BorderThickness = new(.5), Padding = new(5) };
    internal static Table NewTable(int rows, int columns)
    {
        var table = new Table { CellSpacing = 0, Margin = new(0, 8, 0, 8) };
        var group = new TableRowGroup(); table.RowGroups.Add(group);
        for (int i = 0; i < rows; i++) group.Rows.Add(NewRow(columns));
        return table;
    }
    static TableRow NewRow(int count)
    {
        var row = new TableRow();
        for (int i = 0; i < count; i++) row.Cells.Add(Cell());
        return row;
    }
    internal static void Caption(Table table, string? text)
    {
        var rows = table.RowGroups[0].Rows;
        if (rows.FirstOrDefault(r => r.Tag is string) is TableRow existing) rows.Remove(existing);
        if (string.IsNullOrWhiteSpace(text)) return;
        var header = new TableRow { Tag = "caption" };
        header.Cells.Add(new TableCell(new Paragraph(new Run(text)) { TextAlignment = TextAlignment.Center, Margin = new(4), FontStyle = FontStyles.Italic }) { ColumnSpan = rows[0].Cells.Count });
        rows.Insert(0, header);
    }
    internal static TableCell? ActiveCell(RichTextBox box)
    {
        for (DependencyObject? p = box.CaretPosition.Parent; p is TextElement e; p = e.Parent) if (e is TableCell cell) return cell;
        return null;
    }
    internal static Table InsertTable(RichTextBox box, int rows, int columns)
    {
        if (rows is < 1 or > 100 || columns is < 1 or > 20 || ActiveCell(box) != null) throw new ArgumentException();
        var point = box.CaretPosition;
        var p = point.Paragraph ?? throw new InvalidOperationException();
        var table = NewTable(rows, columns); table.FlowDirection = p.FlowDirection;
        box.BeginChange();
        try
        {
            var after = point.InsertParagraphBreak().Paragraph!;
            after.SiblingBlocks.InsertBefore(after, table);
            box.CaretPosition = table.RowGroups[0].Rows[0].Cells[0].Blocks.FirstBlock!.ContentStart;
        }
        finally { box.EndChange(); }
        return table;
    }
    internal static bool ChangeTable(RichTextBox box, string action)
    {
        var cell = ActiveCell(box);
        if (cell?.Parent is not TableRow row || row.Parent is not TableRowGroup group || group.Parent is not Table table) return false;
        var rows = group.Rows;
        int i = rows.IndexOf(row), j = row.Cells.IndexOf(cell), n = row.Cells.Count, first = rows[0].Tag is string ? 1 : 0;
        if ((i < first || rows.Skip(first).Any(r => r.Cells.Count != n || r.Cells.Any(c => c.RowSpan != 1 || c.ColumnSpan != 1))) && action != "delete") return false;
        box.BeginChange();
        try
        {
            switch (action)
            {
                case "row+" when rows.Count - first < 100: rows.Insert(++i, NewRow(n)); break;
                case "row-" when rows.Count - first > 1: rows.Remove(row); i = Math.Min(i, rows.Count - 1); break;
                case "col+" when n < 20: j++; foreach (var r in rows.Skip(first)) r.Cells.Insert(j, Cell()); break;
                case "col-" when n > 1: foreach (var r in rows.Skip(first)) r.Cells.RemoveAt(j); j = Math.Min(n - 2, j); break;
                case "delete":
                    var pos = table.ElementStart;
                    table.SiblingBlocks.Remove(table);
                    box.CaretPosition = pos.GetInsertionPosition(LogicalDirection.Forward); return true;
                default: return false;
            }
            if (first == 1) rows[0].Cells[0].ColumnSpan = rows[first].Cells.Count;
            box.CaretPosition = rows[i].Cells[j].Blocks.FirstBlock!.ContentStart;
            return true;
        }
        finally { box.EndChange(); }
    }
}
