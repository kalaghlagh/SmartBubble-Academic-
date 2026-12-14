using System.Windows.Controls;
using System.Windows.Media;
using System.Windows;
using System.Windows.Threading;
using SmartBubble.Domain;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    internal async Task CheckViews()
    {
        Width = 1300; Height = 720;
        vm.Navigate(Screen.Settings);
        UpdateLayout();
        showProviders = true;
        Render();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var capture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
        capture.Render(this);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(capture));
        System.IO.Directory.CreateDirectory("artifacts");
        using (var file = System.IO.File.Create("artifacts/providers.png")) encoder.Save(file);
        if (!Controls<PasswordBox>(this).Any()) throw new InvalidOperationException();
        var providerTypes = Controls<ComboBox>(this).Single(x => x.Items.Contains("Ollama"));
        providerTypes.SelectedItem = "Ollama";
        var model = Controls<TextBox>(this).Single(x => x.ToolTip?.ToString() == L(ModelLabel));
        model.Text = "smoke-only";
        Controls<Button>(this).Single(x => x.Content?.ToString() == L(Save)).Command.Execute(null);
        if (!vm.Available || providers.Profiles.Single().Model != "smoke-only") throw new InvalidOperationException();
        providers.Delete(providers.Profiles.Single().Id);
        editing = null;
        showProviders = false;
        Render();
        UpdateLayout();
        var languages = Controls<ComboBox>(this).Single(x => x.Items.Contains("Français"));
        languages.SelectedIndex = 1;
        UpdateLayout();
        Controls<ComboBox>(this).Single(x => x.Items.Contains("Clair")).SelectedIndex = 1;
        UpdateLayout();
        if (!vm.Options.Light || vm.Options.Language != "fr") throw new InvalidOperationException();
        vm.Configure(new());
        compact = false;
        vm.Navigate(Screen.Projects);
        ProjectForm();
        UpdateLayout();
        var create = Controls<Button>(this).Single(x => Equals(x.Content, L(Create)));
        create.Command.Execute(null);
        if (dialog == null || vm.Projects.Count != 0) throw new InvalidOperationException();
        Controls<TextBox>(this).Single(x => Equals(x.ToolTip, L(TitleField))).Text = "Water quality in urban catchments";
        if (Controls<TextBlock>(this).Any(t => t.Text == L(Required))) throw new InvalidOperationException();
        await Capture("08-create");
        create.Command.Execute(null);
        if (vm.Page != Screen.Workspace || structureOpen || session == null) throw new InvalidOperationException();
        var thesis = vm.Projects.Single();
        UpdateProject(thesis with { University = "Example University", Year = "2026–2027", Specialization = "Hydrology" });
        var chapter = session.Book.Items.First(x => x.Type == SectionType.Chapter);
        Switch(o => o.Change(o.Items[0].Id, state: Completion.Done).Change(chapter.Id, "Chapter I   ·   Study design", Completion.Started).Insert("Sampling strategy", SectionType.Section, chapter.Id));
        writer!.AppendText("Site selection");
        Switch(o => o with { Current = chapter.Id });
        writer!.AppendText("How does rainfall affect water quality upstream and downstream of the city?\n\nThe study will compare paired sampling sites along the river. At each site, we plan to measure turbidity before and after rainfall.\n\nThe sampling plan must account for seasonal differences and the time between rainfall and collection.");
        var question = writer.Document.Blocks.FirstBlock!;
        writer.Selection.Select(question.ContentStart, question.ContentEnd);
        UpdateLayout();
        Controls<Button>(this).Single(x => Equals(x.Tag, BoldLabel)).Command.Execute(null);
        writer.CaretPosition = writer.Document.ContentStart;
        await Task.Delay(1350);
        if (session.Dirty || data.Content(chapter.Id) == null) throw new InvalidOperationException();
        await Capture("09-focused");
        structureOpen = true; Render(); await Capture("10-structure");
        Switch(o => o with { Current = o.Items.Last().Id });
        if (TextContent().Trim() != "Site selection") throw new InvalidOperationException();
        Switch(o => o with { Current = chapter.Id });
        if (!TextContent().StartsWith("How does rainfall")) throw new InvalidOperationException();
        if (data.Content(chapter.Id)!.Body[0].Children?.First().Style?.Bold != true) throw new InvalidOperationException();
        UpdateLayout();
        Controls<Button>(this).Single(x => Equals(x.Tag, LayoutTab)).Command.Execute(null);
        if (ribbonTab != 2) throw new InvalidOperationException();
        await Capture("11-chapter");
        ribbonTab = 0; structureOpen = false;
        vm.Navigate(Screen.Projects); await Capture("07-projects");
        if (!await vm.Import(System.IO.Path.GetFullPath("artifacts/redesign/11-chapter.png"), default)) throw new InvalidOperationException();
        var source = vm.Sources.Single(); vm.Current = source;
        var w = new Workspace(Guid.NewGuid(), false, "River monitoring", "Hydrology", "Water quality", "Compare upstream and downstream samples.", "How does rainfall affect turbidity?", ThesisId: thesis.Id);
        var subject = new Workspace(Guid.NewGuid(), true, "Environmental statistics", "Statistics", Objective: "Learn to interpret paired measurements.", Level: "Master");
        data.SaveSpace(new(Guid.NewGuid(), false, "Groundwater recharge", "Hydrogeology"));
        data.SaveSpace(new(Guid.NewGuid(), false, "Flood risk mapping", "Spatial analysis"));
        data.SaveSpace(new(Guid.NewGuid(), true, "Field methods", "Hydrology", Level: "Master"));
        data.SaveSpace(new(Guid.NewGuid(), true, "Remote sensing", "Geography", Level: "Master"));
        data.SaveSpace(w); data.SaveSpace(subject);
        w = data.Spaces().Single(x => x.Id == w.Id);
        data.Link(w.Id, source.Hash, true);
        data.SaveMaterial(new(Guid.NewGuid(), w.Id, "Note", "Sampling schedule", "Compare the same sites during both seasons."));
        vm.Navigate(Screen.Brain); await Capture("01-brain");
        OpenSpace(subject); await Capture("03-subject");
        OpenSpace(w); chosen.Add(source.Hash); Render(); await Capture("02-project");
        space = null;
        research.Bind(vm, null, null, "", []);
        vm.Navigate(Screen.Agent); await Capture("04-agent");
        AttachmentMenu(); await Capture("06-attach");
        Controls<Button>(this).Single(x => Equals(x.Content, "Select from Library")).Command.Execute(null);
        UpdateLayout();
        Controls<Button>(this).Single(x => Equals(x.Content, source.Title + "  " + source.Extension)).Command.Execute(null);
        UpdateLayout();
        if (!vm.Selected.Contains(source.Hash)) throw new InvalidOperationException();
        var composer = Controls<TextBox>(this).Single(x => Equals(x.ToolTip, L(SendLabel)));
        composer.Text = "Draft to keep";
        Controls<Button>(this).Single(x => x.Content is TextBlock t && t.Text.Contains(source.Title)).Command.Execute(null);
        if (vm.Selected.Count != 0 || vm.Draft != "Draft to keep") throw new InvalidOperationException();
        ActionForm(SmartBubble.Application.Intent.Learn, Learn); UpdateLayout();
        Controls<Button>(this).Single(x => Equals(x.Content, "Use in chat")).Command.Execute(null);
        if (research.Action != SmartBubble.Application.Intent.Learn || !vm.Draft.Contains("Draft to keep")) throw new InvalidOperationException();
        Ask(w);
        if (research.Project != w.Id || vm.Active?.Id != thesis.Id || !vm.Selected.Contains(source.Hash)) throw new InvalidOperationException();
        vm.Draft = "Explain turbidity and its relationship to rainfall.";
        await research.Send(vm, Consent, _ => { }, default); vm.Draft = "";
        historyOpen = true; Render(); await Capture("05-conversation");
        if (research.History.Count != 1 || data.Conversations().Count != 1) throw new InvalidOperationException();
        historyOpen = false;
        vm.Navigate(Screen.Reformat);
        for (int i = 0; i < 60 && !Controls<Image>(this).Any(x => x.Source != null); i++) await Task.Delay(50);
        if (!Controls<Image>(this).Any(x => x.Source != null)) throw new InvalidOperationException();
        await Capture("12-reformat");
        vm.Navigate(Screen.Library); await Capture("13-library");
        global.Text = "missing";
        if (Controls<ListBox>(this).Single().Items.Count != 0) throw new InvalidOperationException();
        global.Text = "chapter";
        if (Controls<ListBox>(this).Single().Items.Count != 1) throw new InvalidOperationException();
        await CheckRefinement(source); await CheckExtraction(); vm.Configure(new(Light: true));
        vm.Navigate(Screen.Settings); await Capture("14-settings");
        foreach (var (width, height) in new[] { (1366, 768), (1093, 614), (910, 512), (683, 384), (1920, 1080) })
        {
            Width = width; Height = height;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            vm.Navigate(Screen.Projects); ProjectForm(); UpdateLayout();
            if (!Controls<Button>(this).Any(b => Equals(b.Content, L(Create)) && b.IsVisible)) throw new InvalidOperationException();
            Dismiss();
        }
        foreach (string lang in new[] { "en", "fr", "ar" })
            foreach (bool light in new[] { false, true })
            {
                Width = lang == "fr" ? (light ? 683 : 910) : 1300;
                Height = lang == "fr" ? (light ? 384 : 512) : 720;
                compact = Width < 1000;
                vm.Configure(vm.Options with { Language = lang, Light = light });
                foreach (var target in Enum.GetValues<Screen>())
                {
                    if (target == Screen.Workspace) OpenBook(vm.Projects.Single()); else vm.Navigate(target);
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    UpdateLayout();
                    if (!IsVisible || !IsArrangeValid || vm.Page != target || (FlowDirection == FlowDirection.RightToLeft) != (lang == "ar") || Background.ToString() != (light ? "#FFF8FAFC" : "#FF121419")) throw new InvalidOperationException("View check failed");
                    if (target == Screen.Brain && lang == "ar" && !light) await Capture("15-arabic");
                    if (target == Screen.Brain && lang == "en" && light) await Capture("16-light");
                }
            }
    }
    internal void CheckReopened()
    {
        if (!vm.Rtl || !vm.Options.Light || data.Spaces().Count != 6 || data.ActiveBook != vm.Projects.Single().Id || data.Conversations().Count != 1) throw new InvalidOperationException();
        OpenBook(vm.Projects.Single());
        VerifyStructures(); VerifyExtracted();
        if (vm.Sources.Count != 0 || !TextContent().StartsWith("How does rainfall") || TextContent().Contains("Site selection")) throw new InvalidOperationException();
    }
    async Task Capture(string name, ContextMenu? menu = null)
    {
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        UpdateLayout();
        var view = (FrameworkElement)Content;
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)view.ActualWidth, (int)view.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(this);
        if (menu != null)
        {
            var point = PointFromScreen(menu.PointToScreen(new Point()));
            var overlay = new DrawingVisual();
            using (var dc = overlay.RenderOpen()) dc.DrawRectangle(new VisualBrush(menu), null, new Rect(point, menu.RenderSize));
            bmp.Render(overlay);
        }
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var file = System.IO.File.Create($"artifacts/redesign/{name}.png");
        png.Save(file);
    }
    static IEnumerable<T> Controls<T>(DependencyObject root)
    {
        if (root is T item) yield return item;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Controls<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
    }
}
