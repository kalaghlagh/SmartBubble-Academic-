using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Automation;
namespace SmartBubble.Desktop;

public sealed partial class Shell
{
    TextBlock CommandGlyph(string icon, string color = "Ink")
    {
        var glyph = Glyph(icon, 16, color); glyph.Margin = new(2); glyph.TextAlignment = TextAlignment.Center;
        if (icon[0] < 0xE000) { glyph.FontFamily = new("Segoe UI Symbol, Cambria Math"); glyph.FontWeight = FontWeights.SemiBold; }
        return glyph;
    }
    Button Tool(string name, string icon, Action? run, bool label = false, string color = "Ink")
    {
        var b = Btn(name, run);
        b.Height = 33; b.Padding = new(5, 1, 5, 1); b.Margin = new(1); b.Background = Brushes.Transparent;
        FrameworkElement mark = CommandGlyph(icon, color);
        string? geometry = name switch
        {
            HeaderLabel => "M2,1 H16 V17 H2 Z M5,5 H13 M5,7 H13",
            FooterLabel => "M2,1 H16 V17 H2 Z M5,12 H13 M5,14 H13",
            PageBreakLabel => "M2,6 V1 H16 V6 M2,12 V17 H16 V12 M0,9 H4 M7,9 H11 M14,9 H18",
            SectionBreakLabel => "M1,2 H16 M1,5 H12 M1,9 H17 M1,13 H12 M1,16 H16",
            TableLabel => "M1,2 H17 V16 H1 Z M1,7 H17 M1,11 H17 M6,2 V16 M12,2 V16",
            JustifyLabel => "M1,2 H17 M1,7 H17 M1,12 H17 M1,17 H17",
            _ => null
        };
        if (geometry != null) mark = new System.Windows.Shapes.Path { Data = Geometry.Parse(geometry), Stroke = B(color), StrokeThickness = 1.4, Width = 18, Height = 18, Margin = new(1), VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };
        if (label) b.Content = Row(mark, T(name, 12, color)); else { b.Width = 33; b.Content = mark; }
        b.ToolTip = run == null ? L(name) + " · " + L(Later) : L(name);
        AutomationProperties.SetName(b, L(name)); b.Tag = name;
        if (run == null) b.Opacity = .58;
        return b;
    }
    record Option(string Name, string Icon, Action? Run, bool Divide = false, string Color = "Ink");
    Button Options(string name, string icon, bool label, params Option[] actions)
    {
        var b = Tool(name, icon, () => { }, label);
        var menu = new ContextMenu { Template = (ControlTemplate)FindResource("ActionPopup"), HasDropShadow = false, MinWidth = 205, Background = B("Surface"), Foreground = B("Ink"), BorderBrush = B("Line"), Padding = new(4), FlowDirection = FlowDirection };
        foreach (var action in actions)
        {
            if (action.Divide) menu.Items.Add(new Separator { Height = 1, Margin = new(7, 4, 7, 4), Background = B("Line") });
            var item = new MenuItem { Header = L(action.Name), Icon = CommandGlyph(action.Icon, action.Color), IsEnabled = action.Run != null, Foreground = B(action.Color), Height = 32, Style = (Style)FindResource("ActionItem") };
            item.Resources["Selected"] = B("Selected"); item.Resources["Sky"] = B("Sky");
            if (action.Run != null) item.Click += (_, _) => Guard(action.Run);
            menu.Items.Add(item);
        }
        b.ContextMenu = menu;
        b.Command = new ActionCommand(() => { menu.PlacementTarget = b; menu.Placement = PlacementMode.Bottom; menu.IsOpen = true; });
        return b;
    }
}
