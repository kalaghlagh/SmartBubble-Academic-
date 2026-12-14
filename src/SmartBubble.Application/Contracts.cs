using SmartBubble.Domain;
namespace SmartBubble.Application;

public interface IStore
{
    Preferences Preferences { get; set; }
    List<Thesis> Projects();
    List<Source> Sources();
    void Save(Thesis project);
    void Delete(Guid id);
    Task<(Source Record, bool Added)> ImportAsync(string path, CancellationToken token);
    void Update(Source source);
    Task<string> VerifiedCopyAsync(Source source, CancellationToken token);
}

public interface IProviderManager : IModelCatalog
{
    Provider Save(Provider profile, string? replaceKey = null, bool forget = false);
    void Remove(Guid id);
    Task<Outcome> Generate(Generation request, Action<string> append, Approve approve, CancellationToken token);
    bool Available { get; }
    Task<string> RequestAsync(string prompt, CloudConsent? consent, CancellationToken token);
}
public record CloudConsent(Guid Request, string Destination, string PayloadHash, DateTimeOffset Expires);
public interface ICredentialVault
{
    void Save(Guid provider, byte[] secret);
    byte[] Read(Guid provider);
    void Remove(Guid provider);
}
