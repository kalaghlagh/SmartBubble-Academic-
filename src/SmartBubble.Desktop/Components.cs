using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    Grid? dialog;
    FrameworkElement? page;
    const string Cancel = "Cancel|Annuler|إلغاء";
    const string Create = "Create|Créer|إنشاء";
    const string Edit = "Edit|Modifier|تعديل";
    const string DeleteLabel = "Delete|Supprimer|حذف";
    const string Rename = "Rename|Renommer|إعادة تسمية";
    const string Back = "‹  Back|‹  Retour|‹  رجوع";
    const string Required = "Enter a name or title.|Indiquez un nom ou un titre.|أدخل اسمًا أو عنوانًا.";
    TextBlock Glyph(string glyph, double size = 18, string color = "Sky")
    {
        var icon = T(glyph, size, color); icon.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"); icon.FlowDirection = FlowDirection.LeftToRight; return icon;
    }
    Button IconButton(string symbol, string label, Action? action, bool primary = false)
    {
        var b = Btn(label, action, primary);
        b.Content = Glyph(symbol, 16, primary ? "OnSky" : "Ink"); b.Padding = new(6, 3, 6, 3);
        System.Windows.Automation.AutomationProperties.SetName(b, L(label)); return b;
    }
    Button More(params (string Name, Action Run)[] actions)
    {
        var btn = IconButton("\uE712", "More|Plus|المزيد", () => { });
        btn.Background = Brushes.Transparent;
        var menu = new ContextMenu { Background = B("Surface"), Foreground = B("Ink"), FlowDirection = FlowDirection };
        foreach (var pair in actions)
        {
            var item = new MenuItem { Header = L(pair.Name), Background = B("Surface"), Foreground = B("Ink") };
            item.Click += (_, _) => Guard(pair.Run);
            menu.Items.Add(item);
        }
        btn.Command = new ActionCommand(() => { menu.PlacementTarget = btn; menu.Placement = PlacementMode.Bottom; menu.IsOpen = true; });
        btn.ContextMenu = menu;
        return btn;
    }
    Border Pad(UIElement child, int size = 24) => new() { Padding = new(size), Child = child };
    UIElement Header(string title, string hint, FrameworkElement? right = null)
    {
        if (right != null) { right.VerticalAlignment = VerticalAlignment.Center; if (right is Button b) b.Padding = new(18, 11, 18, 11); }
        return Frame(Stack(T(title, 27, "Ink", true), Hint(hint)), right: right);
    }
    UIElement Columns(int count, params UIElement[] children) => Add(new UniformGrid { Columns = count }, children);
    void Dismiss()
    {
        if (dialog == null) return;
        if (extracting && operation != null) { operation.Cancel(); return; }
        operation?.Cancel(); dialog.Children.Clear(); dialog = null; Content = page; page!.IsEnabled = true; page = null;
    }
    void Modal(string title, UIElement body, UIElement? footer = null, double width = 570)
    {
        Dismiss();
        page = (FrameworkElement)Content; Content = null; page.IsEnabled = false;
        var close = IconButton("\uE711", Cancel, Dismiss);
        var card = Card(Frame(Scroll(body), Frame(T(title, 21, "Ink", true), right: close), footer), 20);
        card.MaxWidth = width; card.Margin = new(22, 18, 22, 18);
        card.MaxHeight = Math.Max(220, ActualHeight - 80);
        card.VerticalAlignment = VerticalAlignment.Center;
        KeyboardNavigation.SetTabNavigation(card, KeyboardNavigationMode.Cycle);
        dialog = Add(new Grid(), page, new Border { Background = B("Shade") }, card);
        Content = dialog;
        dialog.SizeChanged += (_, e) => card.MaxHeight = Math.Max(220, e.NewSize.Height - 44);
        card.Loaded += (_, _) => card.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }
    void Form(string title, UIElement body, Func<bool> apply, string submit = Save, double width = 590, Action? after = null, string validation = Required)
    {
        var error = T("", 12, "Sky");
        body.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => error.Text = ""));
        var save = Btn(submit, () =>
        {
            if (!apply()) { error.Text = L(validation); return; }
            Dismiss(); if (after == null) Render(); else after();
        }, true);
        save.MinWidth = 104;
        Modal(title, body, Frame(error, right: Row(Btn(Cancel, Dismiss), save)), width);
    }
    void AskName(string title, string initial, Action<string> save)
    {
        var box = Input(initial, title);
        Form(title, box, () => { if (string.IsNullOrWhiteSpace(box.Text)) return false; save(box.Text.Trim()); return true; }, width: 420);
        box.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
    }
    TextBox Multi(string initial, string name, int max = 2000)
    {
        var field = Input(initial, name); field.AcceptsReturn = true; field.TextWrapping = TextWrapping.Wrap;
        field.MaxLength = max; field.MinHeight = 60; field.MaxHeight = 150; field.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; return field;
    }
    StackPanel Field(string label, UIElement input) => Stack(Hint(label), input);
    UIElement Drawer(UIElement side, UIElement body, bool open, double width = 255)
    {
        if (!open) return body;
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new() { Width = new(Math.Min(width, ActualWidth > 0 ? ActualWidth * .33 : width)), MinWidth = 140, MaxWidth = 420 });
        grid.ColumnDefinitions.Add(new() { Width = new(5) });
        grid.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        var split = new GridSplitter { HorizontalAlignment = HorizontalAlignment.Stretch, Background = B("Ground"), ResizeDirection = GridResizeDirection.Columns, ResizeBehavior = GridResizeBehavior.PreviousAndNext };
        Grid.SetColumn(split, 1); Grid.SetColumn(body, 2);
        return Add(grid, Card(side, 10), split, body);
    }
}
