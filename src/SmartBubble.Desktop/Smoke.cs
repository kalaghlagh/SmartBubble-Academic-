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
        vm.Navigate(Screen.Projects);
        UpdateLayout();
        Controls<TextBox>(this).Single(x => x.ToolTip?.ToString() == "Title").Text = "Smoke";
        var save = Controls<Button>(this).Single(x => x.Content?.ToString() == "Save");
        if (!save.IsEnabled) throw new InvalidOperationException();
        save.Command.Execute(null);
        UpdateLayout();
        Controls<Button>(this).Single(x => x.Content?.ToString() == "Open").Command.Execute(null);
        if (vm.Page != Screen.Workspace || vm.Projects.Single().Title != "Smoke") throw new InvalidOperationException();
        foreach (string lang in new[] { "en", "fr", "ar" })
            foreach (bool light in new[] { false, true })
            {
                Width = lang == "fr" ? 900 : 1300;
                Height = lang == "fr" ? 500 : 720;
                compact = Width < 1000;
                vm.Configure(vm.Options with { Language = lang, Light = light });
                foreach (var page in Enum.GetValues<Screen>())
                {
                    var previous = Content;
                    vm.Navigate(page);
                    await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                    if (lang == "en" && !light && page == Screen.Brain || lang == "ar" && light && page == Screen.Brain)
                    {
                        var target = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                        target.Render(this);
                        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(target));
                        System.IO.Directory.CreateDirectory("artifacts");
                        using var file = System.IO.File.Create($"artifacts/{lang}.png");
                        png.Save(file);
                    }
                    if (previous == Content || !IsVisible || !IsArrangeValid || vm.Page != page ||
                        (FlowDirection == FlowDirection.RightToLeft) != (lang == "ar") ||
                        Background.ToString() != (light ? "#FFF8FAFC" : "#FF0F172A"))
                        throw new InvalidOperationException("View check failed");
                }
            }
        vm.Navigate(Screen.Library);
        if (!await vm.Import(System.IO.Path.GetFullPath("artifacts/en.png"), default)) throw new InvalidOperationException();
        UpdateLayout();
        var search = Controls<TextBox>(this).Single(x => x.ToolTip?.ToString() == L(Search) && x != global);
        search.Text = "missing";
        if (Controls<ListBox>(this).Single().Items.Count != 0) throw new InvalidOperationException();
        search.Text = "en";
        if (Controls<ListBox>(this).Single().Items.Count != 1) throw new InvalidOperationException();
        vm.Navigate(Screen.Reformat);
        for (int i = 0; i < 50 && !Controls<Image>(this).Any(); i++) await Task.Delay(50);
        if (!Controls<Image>(this).Any(x => x.Source != null)) throw new InvalidOperationException();
    }
    static IEnumerable<T> Controls<T>(DependencyObject root)
    {
        if (root is T item) yield return item;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in Controls<T>(VisualTreeHelper.GetChild(root, i))) yield return child;
    }
}
