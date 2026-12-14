using SmartBubble.Domain;
using System.Runtime.InteropServices;
namespace SmartBubble.IPC;

public enum Installation { Missing, Installing, Installed, Validated, Faulted }
public record Capability(bool Windows, Architecture Cpu, int Threads, long MemoryBytes, bool RuntimeVerified)
{
    public static Capability Detect() => new(OperatingSystem.IsWindows(), RuntimeInformation.ProcessArchitecture,
        Environment.ProcessorCount, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes, false);
}
public record Extraction(Guid RequestId, string SourceHash, int[] Pages, string Language);
public record PageProgress(Guid RequestId, int Completed, int Total);
public record Failure(string Code, string Message, bool Retryable);
public abstract record Result
{
    public sealed record Success(Document Document) : Result;
    public sealed record Error(Failure Reason) : Result;
}
public interface IPythonDocumentIntelligence : IAsyncDisposable
{
    const string Model = "PaddlePaddle/PaddleOCR-VL-1.8";
    Installation Status { get; }
    Task<Capability> ProbeAsync(CancellationToken token);
    Task InstallAsync(CancellationToken token);
    Task LoadAsync(CancellationToken token);
    Task<Result> ExtractAsync(Extraction request, IProgress<PageProgress> progress, CancellationToken token);
    Task UnloadAsync(CancellationToken token);
    Task RemoveAsync(CancellationToken token);
}
