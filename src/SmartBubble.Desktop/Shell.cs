using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using SmartBubble.Domain;
using Microsoft.Win32;
using System.Diagnostics;

namespace SmartBubble.Desktop;

public sealed partial class Shell : Window
{
    readonly StudioViewModel vm;
    bool compact, busy, closing;
    readonly CancellationTokenSource shutdown = new();
    TextBox global = null!;
    TextBlock status = null!;
    static readonly string[] Names = [
        "Research Brain|Cerveau de recherche|عقل البحث", "Academic Agent|Agent académique|الوكيل الأكاديمي",
        "Thesis Builder|Rédaction de thèse|منشئ الرسائل", "Reformatting|Remise en forme|إعادة التنسيق",
        "Library|Bibliothèque|المكتبة", "Settings|Paramètres|الإعدادات", "Thesis workspace|Éditeur de thèse|محرر الرسالة"];
    static readonly string[] Icons = ["\uE721", "\uE945", "\uE8A5", "\uE8A9", "\uE8F1", "\uE713"];
    const string ImportLabel = "Import document|Importer un document|استيراد مستند";
    const string Later = "Unavailable|Indisponible|غير متاح";
    const string Empty = "Nothing here yet|Aucun élément|لا توجد عناصر";
    const string Save = "Save|Enregistrer|حفظ";
    const string Search = "Search|Rechercher|بحث";
    const string Artifacts = "Generated artifacts|Productions générées|المخرجات";
    const string History = "Conversation history|Historique des échanges|سجل المحادثات";
    const string OpenLabel = "Open|Ouvrir|فتح";
    string L(string s) => vm.L(s);
    Brush B(string name) => (Brush)Resources[name];
    readonly ResearchViewModel research;
    readonly ProviderViewModel providers;
    public Shell(StudioViewModel model, ResearchViewModel research, ProviderViewModel providers)
    {
        vm = model;
        this.research = research;
        this.providers = providers;
        DataContext = vm;
        Title = "Smart Bubble Academic Studio";
        FontFamily = new("Inter, Segoe UI");
        FontSize = 13;
        UseLayoutRounding = true;
        MinWidth = 720;
        MinHeight = 400;
        Width = Math.Min(1480, SystemParameters.WorkArea.Width);
        Height = Math.Min(920, SystemParameters.WorkArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        compact = Width < 1180;
        vm.PropertyChanged += (_, _) => Render();
        PreviewKeyDown += (_, e) =>
        {
            if (operation != null) { if (e.Key == Key.Escape) operation.Cancel(); return; }
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            if (e.Key == Key.K) { global.Focus(); global.SelectAll(); }
            else if (e.Key >= Key.D1 && e.Key <= Key.D6) vm.Navigate((Screen)(e.Key - Key.D1));
            else return;
            e.Handled = true;
        };
        Closing += (_, e) =>
        {
            closing = true;
            shutdown.Cancel();
            e.Cancel = busy || operation != null;
            IsEnabled = false;
        };
        Closed += (_, _) => { NetworkChange.NetworkAvailabilityChanged -= NetworkChanged; shutdown.Dispose(); };
        NetworkChange.NetworkAvailabilityChanged += NetworkChanged;
        Render();
    }
    void NetworkChanged(object? sender, NetworkAvailabilityEventArgs args) => Dispatcher.InvokeAsync(UpdateStatus);
    void UpdateStatus()
    {
        string network = NetworkInterface.GetIsNetworkAvailable() ? "Online|En ligne|متصل" : "Offline|Hors ligne|غير متصل";
        status.Text = L(network) + "     ·     " + L(busy || operation != null ? "Working…|En cours…|قيد العمل…" : "No background tasks|Aucune tâche|لا مهام") +
            "     ·     " + L("Local storage|Stockage local|تخزين محلي");
    }
    void Palette()
    {
        void ColorOf(string key, string dark, string light) =>
            Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(vm.Options.Light ? light : dark));
        ColorOf("Ground", "#0F172A", "#F8FAFC"); ColorOf("Surface", "#1E293B", "#FFFFFF");
        ColorOf("Tile", "#283044", "#F1F5F9"); ColorOf("Line", "#3F465C", "#CBD5E1");
        ColorOf("Ink", "#F1F5F9", "#0F172A"); ColorOf("Muted", "#AFBAD0", "#475569");
        ColorOf("Sky", "#38BDF8", "#00668A"); ColorOf("OnSky", "#001E2C", "#FFFFFF");
        ColorOf("Selected", "#163B55", "#E0F2FE"); ColorOf("AI", "#BB9BFF", "#6D3BD7");
        Background = B("Ground"); Foreground = B("Ink");
    }
    TextBlock T(string text, double size = 13, string color = "Ink", bool bold = false) => new()
    {
        Text = L(text),
        Foreground = B(color),
        FontSize = size,
        TextWrapping = TextWrapping.Wrap,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Margin = new(4, 5, 4, 5),
        VerticalAlignment = VerticalAlignment.Center
    };
    TextBlock H(string title) => T(title, 16, "Ink", true);
    TextBlock Hint(string text) => T(text, 12, "Muted");
    Button Btn(string label, Action? action = null, bool primary = false)
    {
        var b = new Button { Content = L(label), IsEnabled = action != null, ToolTip = L(action == null ? Later : label) };
        ToolTipService.SetShowOnDisabled(b, true);
        if (action != null) b.Command = new ActionCommand(() => Guard(action));
        if (primary) { b.Background = B("Sky"); b.Foreground = B("OnSky"); b.FontWeight = FontWeights.SemiBold; }
        return b;
    }
    void Error(Exception ex)
    {
        App.Log(ex);
        MessageBox.Show(this, L("Operation failed. Check the file, title and storage permissions.|Échec. Vérifiez le fichier, le titre et les droits.|تعذر التنفيذ. تحقق من الملف والعنوان والأذونات."), Title);
    }
    void Guard(Action action) { try { action(); } catch (Exception ex) { Error(ex); } }
    static TPanel Add<TPanel>(TPanel p, params UIElement[] children) where TPanel : Panel
    {
        foreach (var child in children) p.Children.Add(child);
        return p;
    }
    static StackPanel Stack(params UIElement[] children) => Add(new StackPanel(), children);
    static WrapPanel Row(params UIElement[] children) => Add(new WrapPanel(), children);
    static ScrollViewer Scroll(UIElement child) => new() { Content = child, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    static DockPanel Frame(UIElement center, UIElement? top = null, UIElement? bottom = null, UIElement? left = null, UIElement? right = null)
    {
        var panel = new DockPanel();
        void Place(UIElement? child, Dock dock)
        {
            if (child == null) return;
            DockPanel.SetDock(child, dock);
            panel.Children.Add(child);
        }
        Place(top, Dock.Top); Place(bottom, Dock.Bottom); Place(left, Dock.Left); Place(right, Dock.Right);
        panel.Children.Add(center);
        return panel;
    }
    Border Card(UIElement child, int pad = 12, string color = "Surface") => new()
    {
        Background = B(color),
        BorderBrush = B("Line"),
        BorderThickness = new(1),
        CornerRadius = new(6),
        Padding = new(pad),
        Child = child,
        Margin = new(2)
    };
    TextBox Input(string value = "", string label = "")
    {
        var field = new TextBox { Text = value, MaxLength = 300, ToolTip = L(label) };
        System.Windows.Automation.AutomationProperties.SetName(field, L(label));
        return field;
    }
    ComboBox Pick(IEnumerable<string> items, int index, Action<int> change)
    {
        var box = new ComboBox
        {
            ItemsSource = items.ToArray(),
            SelectedIndex = index,
            MinWidth = 90,
            Margin = new(2),
            Padding = new(7, 5, 7, 5),
            VerticalAlignment = VerticalAlignment.Center
        };
        box.SelectionChanged += (_, _) => { if (box.SelectedIndex >= 0) Guard(() => change(box.SelectedIndex)); };
        return box;
    }
    UIElement Panes(UIElement left, UIElement center, UIElement right, double l = 24, double r = 27)
    {
        var grid = new Grid();
        foreach (double width in new[] { l, 0, 100 - l - r, 0, r })
            grid.ColumnDefinitions.Add(new() { Width = width == 0 ? GridLength.Auto : new(width, GridUnitType.Star) });
        void Put(UIElement item, int column)
        {
            Grid.SetColumn(item, column);
            grid.Children.Add(item);
        }
        void Side(UIElement item, int col)
        {
            var splitter = new GridSplitter
            {
                Width = 4,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = Brushes.Transparent,
                ResizeBehavior = GridResizeBehavior.PreviousAndNext,
                ResizeDirection = GridResizeDirection.Columns
            };
            var toggle = Btn(col == 0 ? "‹" : "›");
            toggle.IsEnabled = true;
            toggle.Padding = new(3, 5, 3, 5);
            toggle.VerticalAlignment = VerticalAlignment.Top;
            toggle.ToolTip = L("Toggle panel|Basculer le panneau|تبديل اللوحة");
            var host = Frame(item, left: col == 0 ? toggle : null, right: col == 4 ? toggle : null);
            var def = grid.ColumnDefinitions[col];
            var saved = def.Width;
            def.MinWidth = 120;
            void Collapse(bool hide)
            {
                if (hide) saved = def.Width;
                def.MinWidth = hide ? 24 : 120;
                def.Width = hide ? new(24) : saved;
                splitter.Visibility = item.Visibility = hide ? Visibility.Collapsed : Visibility.Visible;
                toggle.Content = (col == 0) == hide ? "›" : "‹";
            }
            toggle.Command = new ActionCommand(() => Collapse(item.Visibility == Visibility.Visible));
            Put(host, col); Put(splitter, col == 0 ? 1 : 3);
            if (col == 4 && (ActualWidth > 0 ? ActualWidth : Width) < 980) Collapse(true);
        }
        Side(left, 0); Side(right, 4); Put(center, 2);
        grid.ColumnDefinitions[2].MinWidth = 230;
        return grid;
    }
    void Render()
    {
        Palette();
        FlowDirection = vm.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Language = XmlLanguage.GetLanguage(vm.Options.Language);
        var nav = Stack();
        nav.Width = compact ? 50 : 210;
        var menu = Btn("☰", () => { compact = !compact; Render(); });
        menu.Padding = new(5);
        menu.Content = compact ? "☰" : "☰     Smart Bubble";
        menu.FontSize = 16; menu.FontWeight = FontWeights.SemiBold; menu.Foreground = B("Sky");
        menu.Height = 44;
        nav.Children.Add(menu);
        for (int i = 0; i < 6; i++)
        {
            int index = i;
            var b = Btn(Names[i], () => vm.Navigate((Screen)index));
            bool active = i == (vm.Page == Screen.Workspace ? 2 : (int)vm.Page);
            b.Background = B(active ? "Selected" : "Surface");
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            var icon = T(Icons[i], 16, active ? "Sky" : "Muted");
            icon.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets");
            icon.FlowDirection = FlowDirection.LeftToRight;
            if (compact) b.Padding = new(5, 7, 5, 7);
            b.Content = compact ? icon : Row(icon, T(Names[i], 13, active ? "Sky" : "Ink", active));
            b.ToolTip = $"{L(Names[i])}   Ctrl+{i + 1}";
            nav.Children.Add(b);
        }
        global = Input("", Search);
        global.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            vm.Query = global.Text;
            vm.Navigate(Screen.Library);
        };
        var top = Frame(global, left: Hint("⌕  " + L(Search) + "   Ctrl+K"), right: ProjectPicker(true));
        var work = vm.Page switch
        {
            Screen.Brain => Brain(),
            Screen.Agent => Agent(),
            Screen.Projects => Projects(),
            Screen.Library => Library(),
            Screen.Settings => Settings(),
            Screen.Workspace => Editor(false),
            _ => Editor(true)
        };
        status = Hint("");
        UpdateStatus();
        var bar = Frame(status, right: T(vm.Available ? "AI" : "AI unavailable|IA indisponible|الذكاء الاصطناعي غير متاح", 12, "AI"));
        var root = Frame(Frame(work, Card(top, 3)), bottom: bar, left: Card(Scroll(nav), 2));
        root.Background = B("Ground");
        if (operation != null)
        {
            root.IsEnabled = false;
            Content = Frame(root, bottom: Btn("Stop   Esc|Arrêter   Esc|إيقاف   Esc", () => operation?.Cancel(), true));
        }
        else Content = root;
    }
    ComboBox ProjectPicker(bool fixedWidth = false)
    {
        var projects = vm.Projects;
        var picker = Pick(new[] { L("No project|Aucun projet|بلا مشروع") }.Concat(projects.Select(x => x.Title)),
            projects.FindIndex(x => x.Id == vm.Active?.Id) + 1, i =>
            {
                vm.Active = i == 0 ? null : projects[i - 1];
                vm.Navigate(vm.Page == Screen.Workspace && i == 0 ? Screen.Projects : vm.Page);
            });
        if (fixedWidth) picker.Width = 185;
        return picker;
    }
    async void FileOperation(Source? open = null)
    {
        if (busy || closing) return;
        busy = true;
        UpdateStatus();
        try
        {
            if (open != null)
            {
                var copy = await vm.Copy(open, shutdown.Token);
                if (!closing) Process.Start(new ProcessStartInfo(copy) { UseShellExecute = true });
                return;
            }
            var dialog = new OpenFileDialog
            {
                InitialDirectory = vm.Options.Imports,
                Filter = "PDF, DOCX, Images|*.pdf;*.docx;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp"
            };
            if (dialog.ShowDialog(this) == true && !await vm.Import(dialog.FileName, shutdown.Token) && !closing)
                MessageBox.Show(this, L("Already in Library|Déjà dans la bibliothèque|موجود في المكتبة"), Title);
        }
        catch (OperationCanceledException) when (closing) { }
        catch (Exception ex) { if (!closing) Error(ex); }
        finally { busy = false; UpdateStatus(); if (closing && operation == null) Close(); }
    }
}
