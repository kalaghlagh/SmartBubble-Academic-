using Microsoft.Extensions.DependencyInjection;
using SmartBubble.AI;
using SmartBubble.Application;
using SmartBubble.Infrastructure;
using System.IO;
using System.Windows;

namespace SmartBubble.Desktop;

public partial class App : System.Windows.Application
{
    internal static string DataRoot => root;
    static string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmartBubbleAcademic");
    ServiceProvider? services;
    internal static bool IsSmoke { get; private set; }
    public static void Log(Exception error)
    {
        try { File.AppendAllText(Path.Combine(root, "studio.log"), $"{DateTime.UtcNow:O} {error.GetType().Name} {error.HResult} {error.StackTrace}\n"); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool reopen = e.Args.Contains("--smoke-reopen");
        bool smoke = IsSmoke = reopen || e.Args.Contains("--smoke");
        if (smoke)
        {
            Directory.CreateDirectory("artifacts/redesign");
            const string marker = "artifacts/redesign/run.txt";
            Guid id = reopen ? Guid.Parse(File.ReadAllText(marker)) : Guid.NewGuid();
            root = Path.Combine(Path.GetTempPath(), "Studio-" + id);
            if (!reopen) File.WriteAllText(marker, id.ToString());
        }
        DispatcherUnhandledException += (_, args) =>
        {
            Log(args.Exception);
            args.Handled = true;
            if (!smoke) MessageBox.Show("Smart Bubble could not continue. Check studio.log in LocalAppData.");
            Shutdown(1);
        };
        services = new ServiceCollection().AddSingleton(_ => new Store(root))
            .AddSingleton<IStore>(s => s.GetRequiredService<Store>())
            .AddSingleton<IAcademicStore>(s => s.GetRequiredService<Store>()).AddSingleton<IVoiceInput, WindowsVoice>()
            .AddSingleton<IResearchStore>(s => s.GetRequiredService<Store>())
            .AddSingleton(_ => ProviderManager.Transport()).AddSingleton<IProvider, Protocol>().AddSingleton<IProviderRouter, Router>()
            .AddSingleton<IRequestBuilder, Academic>().AddSingleton<IResponseProcessor, Academic>().AddSingleton<ToolRegistry>()
            .AddSingleton<ResearchViewModel>().AddSingleton<ProviderViewModel>()
            .AddSingleton<ICredentialVault>(_ => new Vault(root)).AddSingleton<IProviderManager, ProviderManager>()
            .AddSingleton<StudioViewModel>().AddSingleton<Shell>().BuildServiceProvider();
        var shell = services.GetRequiredService<Shell>();
        if (smoke) shell.ContentRendered += RunChecks;
        shell.Show();
        async void RunChecks(object? sender, EventArgs args)
        {
            shell.ContentRendered -= RunChecks;
            if (reopen) shell.CheckReopened();
#if DEBUG
            else if (e.Args.Contains("--qualify-ocr")) await shell.CheckOcr();
#endif
            else await shell.CheckViews();
            Shutdown(0);
        }
    }
    protected override void OnExit(ExitEventArgs e)
    {
        services?.Dispose();
        base.OnExit(e);
    }
}
