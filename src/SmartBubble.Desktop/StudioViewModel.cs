using SmartBubble.Application;
using SmartBubble.Domain;
using System.ComponentModel;
using System.Windows.Input;

namespace SmartBubble.Desktop;

public enum Screen { Brain, Agent, Projects, Reformat, Library, Settings, Workspace }

public sealed class ActionCommand(Action action) : ICommand
{
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => action();
    public event EventHandler? CanExecuteChanged { add { } remove { } }
}
public sealed class StudioViewModel(IStore store, IProviderManager provider) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public Screen Page { get; private set; }
    public Preferences Options { get; private set; } = store.Preferences;
    public bool Rtl => Options.Language == "ar";
    public bool Available => provider.Available;
    public Thesis? Active { get; set; }
    public Source? Current { get; set; }
    public HashSet<string> Selected { get; } = [];
    public string Subject { get; set; } = "";
    public string Query { get; set; } = "";
    public string Draft { get; set; } = "";
    public string TaskDraft { get; set; } = "";
    public List<Thesis> Projects => store.Projects();
    public List<Source> Sources => store.Sources();
    public string L(string labels)
    {
        var parts = labels.Split('|');
        return parts.Length == 3 ? parts[Options.Language switch { "fr" => 1, "ar" => 2, _ => 0 }] : labels;
    }
    public void Navigate(Screen page)
    {
        Page = page;
        PropertyChanged?.Invoke(this, new(nameof(Page)));
    }
    public void Configure(Preferences preferences)
    {
        store.Preferences = preferences;
        Options = preferences;
        Navigate(Page);
    }
    public void Save(Thesis project)
    {
        store.Save(project);
        Active = project;
        Navigate(Screen.Projects);
    }
    public void Delete(Thesis project)
    {
        store.Delete(project.Id);
        if (Active?.Id == project.Id) Active = null;
        Navigate(Screen.Projects);
    }
    public void Update(Source source)
    {
        store.Update(source);
        Current = source;
        Query = "";
        Navigate(Page);
    }
    public async Task<bool> Import(string path, CancellationToken token)
    {
        var result = await Task.Run(() => store.ImportAsync(path, token), token);
        Current = result.Record;
        Query = "";
        Navigate(Page);
        return result.Added;
    }
    public Task<string> Copy(Source source, CancellationToken token) =>
        Task.Run(() => store.VerifiedCopyAsync(source, token), token);
    public static bool Matches(string query, params string[] fields) =>
        fields.Any(x => x.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase));
}
