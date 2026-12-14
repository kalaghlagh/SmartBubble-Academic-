using SmartBubble.Application;
namespace SmartBubble.AI;

public sealed class ProviderManager : IProviderManager
{
    public bool Available => false;
    public Task<string> RequestAsync(string prompt, CloudConsent? consent, CancellationToken token)
        => Task.FromException<string>(new NotSupportedException("Provider routing is disabled."));
}
