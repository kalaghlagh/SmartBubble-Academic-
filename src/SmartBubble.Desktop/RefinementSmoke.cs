using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using SmartBubble.Domain;
using System.IO;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    void VerifyStructures()
    {
        var saved = DocumentSurface.Capture(writer!, document!);
        var table = saved.Body.Single(x => x.Kind == Kind.Table);
        if (table.Caption != "Water samples" || table.Children!.Length != 3 || table.Children[0].Children!.Length != 3 || !TextContent().Contains("Turbidity")) throw new InvalidDataException();
        var elements = saved.Body.SelectMany(x => x.Children ?? []).ToList();
        var image = elements.Single(x => x.Kind == Kind.Image);
        if (image.Width != 258 || image.Caption != "Sampling sites" || data.Picture(image.ResourceId!).Length < 100) throw new InvalidDataException();
        if (!elements.Any(x => x.Kind == Kind.Equation && x.Text == "σ^2 = Σ(x_i − μ)^2 / N")) throw new InvalidOperationException();
        if (!TextContent().Contains("α")) throw new InvalidDataException();
        if (!elements.Any(x => x.Kind == Kind.Hyperlink && x.ResourceId == "https://example.org/") || !elements.Any(x => x.Kind == Kind.Footnote && x.Text == "Field observation")) throw new InvalidDataException();
        if (!elements.Any(x => x.Kind == Kind.PageBreak) || !elements.Any(x => x.Kind == Kind.SectionBreak) || saved.Settings?.Header != "Methods") throw new InvalidDataException();
        if (writer!.FlowDirection != FlowDirection.LeftToRight) throw new InvalidDataException();
    }
    async Task CheckRefinement(Source source)
    {
        const string folder = "artifacts/phase21";
        Directory.CreateDirectory(folder);
        Task Shot(string name, ContextMenu? menu = null) => Capture("../phase21/" + name, menu);
        Button FindButton(object tag) { UpdateLayout(); return Controls<Button>(this).Single(b => Equals(b.Tag, tag)); }
        void Invoke(object tag) { var b = FindButton(tag); if (!b.IsEnabled) throw new InvalidDataException(); b.Command.Execute(null); UpdateLayout(); }
        FrameworkElement Body() { UpdateLayout(); return (FrameworkElement)dialog!.Children[^1]; }
        TextBox FieldAt(int index) => Controls<TextBox>(Body()).ElementAt(index);
        void Submit(string name = Save) { Controls<Button>(Body()).Single(x => Equals(x.Content, L(name))).Command.Execute(null); UpdateLayout(); }
        async Task<ContextMenu> OpenMenu(object tag, string name)
        {
            var b = FindButton(tag); b.BringIntoView(); UpdateLayout(); b.Command.Execute(null);
            await Task.Delay(200);
            if (!b.ContextMenu.IsOpen) throw new InvalidOperationException();
            await Shot(name, b.ContextMenu);
            b.ContextMenu.IsOpen = false; return b.ContextMenu;
        }
        var project = vm.Projects.Single() with { Language = "fr" };
        UpdateProject(project); OpenBook(project);
        var chapter = session!.Book.Current!.Value;
        await Shot("01-home"); Invoke(InsertTab); await Shot("02-insert");
        var box = writer!;
        box.CaretPosition = box.Document.Blocks.FirstBlock!.ContentEnd;
        Invoke(TableLabel); await Shot("03-table-dialog");
        FieldAt(0).Text = "0"; Submit(InsertTab);
        if (dialog == null) throw new InvalidOperationException();
        FieldAt(0).Text = "3"; Submit(InsertTab);
        var table = box.Document.Blocks.OfType<Table>().Single();
        if (table.PreviousBlock != box.Document.Blocks.FirstBlock) throw new InvalidDataException();
        string[] text = ["Site", "Turbidity", "Date", "Upstream", "8 NTU", "12 May", "Downstream", "11 NTU", "13 May"];
        int i = 0;
        foreach (var row in table.RowGroups[0].Rows)
            foreach (var cell in row.Cells) ((Paragraph)cell.Blocks.FirstBlock!).Inlines.Add(new Run(text[i++]));
        box.CaretPosition = table.RowGroups[0].Rows[0].Cells[0].Blocks.FirstBlock!.ContentStart;
        foreach (string op in new[] { "row+", "row-", "col+", "col-" }) if (!DocumentSurface.ChangeTable(box, op)) throw new InvalidOperationException();
        Invoke(CaptionLabel); FieldAt(0).Text = "Water samples"; Submit();
        await Shot("04-table");
        box.CaretPosition = table.NextBlock!.ContentStart;
        string path = Path.GetFullPath("artifacts/redesign/01-brain.png");
        InsertPicture(path); UpdateLayout();
        ObjectDialog(Kind.Image, activeObject); FieldAt(0).Text = "258"; FieldAt(1).Text = "Sampling sites"; Submit();
        await Shot("05-picture");
        box.CaretPosition = box.Document.Blocks.LastBlock!.ContentEnd;
        Invoke(EquationLabel); FieldAt(0).Text = "σ^2 = Σ(x_i − μ)^2 / N"; await Shot("06-equation"); Submit();
        Invoke(SymbolLabel); Submit("α");
        Invoke(LinkLabel); FieldAt(0).Text = "Source"; FieldAt(1).Text = "https://example.org/"; Submit();
        Invoke(FootnoteLabel); FieldAt(0).Text = "Field observation"; Submit();
        Invoke(PageBreakLabel); Invoke(SectionBreakLabel);
        Invoke(NumberLabel); FieldAt(0).Text = "Methods"; Submit();
        await Task.Delay(1250);
        if (session.Dirty) throw new InvalidDataException();
        VerifyStructures();
        var child = session.Book.Items.Single(x => x.Parent == chapter);
        Switch(o => o.Insert("Measurement protocol", SectionType.Section, child.Id));
        if (TextContent().Contains("Turbidity")) throw new InvalidDataException();
        Switch(o => o with { Current = chapter });
        VerifyStructures();
        structureOpen = true; ribbonTab = 0; Render(); await Shot("07-structure");
        treeOffset = 175; Render(); await Shot("08-alignment");
        await OpenMenu(chapter, "09-menu");
        Invoke(InsertTab); await Shot("10-nested");
        vm.Query = ""; vm.Navigate(Screen.Library);
        var menu = await OpenMenu(source.Hash, "11-library-menu");
        if (menu.Items.OfType<MenuItem>().Count() != 9) throw new InvalidOperationException();
        Invoke(DeleteDoc); await Shot("12-delete"); Dismiss();
        if (vm.Sources.Count != 1) throw new InvalidDataException();
        Invoke(DeleteDoc); Invoke(ConfirmDelete);
        if (vm.Sources.Count != 0 || !File.Exists(Path.GetFullPath("artifacts/redesign/11-chapter.png")) || data.Links(research.Current!.Id).Length != 0) throw new InvalidDataException();
        OpenBook(project); structureOpen = true; ribbonTab = 1;
        vm.Configure(vm.Options with { Language = "ar" }); VerifyStructures(); await Shot("13-arabic");
        vm.Configure(vm.Options with { Language = "fr" }); await Shot("14-dark");
        vm.Configure(vm.Options with { Language = "en", Light = true }); await Shot("15-light");
    }
}
