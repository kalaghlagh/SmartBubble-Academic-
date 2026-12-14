using System.Diagnostics;
using System.Text;
using System.Text.Json;
namespace SmartBubble.IPC;

// No user-controlled arguments. The worker receives bytes, never a document path.
public sealed class PageWorker(string root, string models) : IDisposable
{
    readonly SemaphoreSlim mutex = new(1);
    Process? process;
    string? scratch;
    CancellationTokenSource? idle;
    public async Task<JsonElement> Request(byte[]? image, object options, CancellationToken ct)
    {
        if (image?.Length > 34000000) throw new InvalidDataException();
        await mutex.WaitAsync(ct);
        try
        {
            idle?.Cancel(); idle?.Dispose(); idle = null;
            if (process == null || process.HasExited)
            {
                Stop();
                var info = new ProcessStartInfo(Path.Combine(root, "venv", "Scripts", "python.exe"))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = root,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = new UTF8Encoding(false),
                    StandardInputEncoding = new UTF8Encoding(false)
                };
                info.ArgumentList.Add("-I"); info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "worker.py"));
                info.Environment["STUDIO_MODELS"] = models;
                scratch = Directory.CreateTempSubdirectory("studio-crop-").FullName;
                info.Environment["STUDIO_CROP"] = scratch;
                process = Process.Start(info) ?? throw new InvalidOperationException();
                process.BeginErrorReadLine();
            }
            var active = process;
            using var abort = ct.Register(() =>
            {
                try { if (!active.HasExited) active.Kill(true); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            });
            string line = image == null ? "{\"op\":\"health\"}" : JsonSerializer.Serialize(new { op = "page", data = image, options });
            await process.StandardInput.WriteLineAsync(line.AsMemory(), ct);
            var output = new StringBuilder();
            var buffer = new char[8192];
            while (true)
            {
                int n = await process.StandardOutput.ReadAsync(buffer.AsMemory(), ct);
                if (n == 0 || output.Length + n > 16000000) throw new InvalidDataException();
                output.Append(buffer, 0, n);
                if (buffer[n - 1] == '\n') break;
            }
            using var doc = JsonDocument.Parse(output.ToString(), new() { MaxDepth = 10 });
            if (doc.RootElement.TryGetProperty("error", out _)) throw new InvalidDataException();
            idle = new(); _ = ReleaseLater(idle.Token);
            return doc.RootElement.Clone();
        }
        catch { Stop(); ct.ThrowIfCancellationRequested(); throw; }
        finally { mutex.Release(); }
    }
    async Task ReleaseLater(CancellationToken ct)
    {
        try
        {
            await Task.Delay(60000, ct); await mutex.WaitAsync(ct);
            try { if (!ct.IsCancellationRequested) Stop(); } finally { mutex.Release(); }
        }
        catch (OperationCanceledException) { }
    }
    void Stop()
    {
        var p = process; process = null;
        try { if (p == null) return; if (!p.HasExited) { p.StandardInput.Close(); if (!p.WaitForExit(300)) p.Kill(true); } }
        catch (Exception e) when (e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception) { if (p != null && !p.HasExited) p.Kill(true); }
        finally
        {
            p?.Dispose();
            if (scratch != null)
            {
                try { File.Delete(Path.Combine(scratch, "crop.png")); Directory.Delete(scratch); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                scratch = null;
            }
        }
    }
    public void Dispose() { idle?.Cancel(); Stop(); }
}
