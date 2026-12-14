using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using SmartBubble.IPC;
namespace SmartBubble.Desktop;

internal sealed class OcrModule(string home, string modelRoot) : IDisposable
{
    internal const string Vision = "160d75aebaf1c56c6bd3b8b195e14d2a2b9b52a2", Layout = "70eac53301e3c064b848e7c9ec89b30a6f8d65ff";
    const string Hub = "https://huggingface.co/PaddlePaddle/";
    internal const string Id = "PaddleOCR-VL-1.8-GGUF";
    static readonly (string Name, long Size, string Sha, string Url)[] Assets = [
        ("inference.onnx",136864450,"88729081d05408c7435a0c8766dc62f03d655767cca220bae00742e7a0cdf49a",Hub+"PP-DocLayoutV4_onnx/resolve/"+Layout+"/"),
        (Id+".gguf",935768736,"01583c92c074f87c87b6b79f40097848fdc79c752eb312dd77dfed4af61414ac",Hub+Id+"/resolve/"+Vision+"/"),
        (Id+"-mmproj.gguf",881770560,"7562bdda11508e21e988791409a01b2e65a7e7dd97d8ecd5baec475ec76ab567",Hub+Id+"/resolve/"+Vision+"/"),
        ("llama-b13269-bin-win-cpu-x64.zip",27236400,"a3e2427a5b3ad338328836e5a1567b3b93a0ac03a80551a3dc129255c45e5a8a","https://github.com/ggml-org/llama.cpp/releases/download/b13269/")];
    static readonly HttpClient client = new(new HttpClientHandler { UseCookies = false }) { Timeout = TimeSpan.FromMinutes(90) };
    internal readonly PageWorker Worker = new(home, modelRoot);
    public string Models => modelRoot;
    public string Home => home;
    public bool Ready { get; private set; }
    string FilePath(string name) => Path.Combine(name.EndsWith(".zip") ? home : modelRoot, name);
    string Python => Path.Combine(home, "venv", "Scripts", "python.exe");
    public bool Present => Assets.All(a => File.Exists(FilePath(a.Name))) && File.Exists(Python);
    public long Bytes => Assets.Select(a => new FileInfo(FilePath(a.Name))).Where(f => f.Exists).Sum(f => f.Length);
    public long InstalledBytes()
    {
        var scan = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        return Bytes + new[] { "venv", "bin" }.Select(name => new DirectoryInfo(Path.Combine(home, name)))
            .Where(d => d.Exists && d.LinkTarget == null).Sum(d => d.EnumerateFiles("*", scan).Sum(f => f.Length));
    }
    public string Stamp => Path.Combine(home, "release.txt");
    public const string Release = Vision + " " + Layout + " b13269 1.32.0";
    public bool Older
    {
        get
        {
            try { return File.Exists(Stamp) && (new FileInfo(Stamp).Length > 256 || File.ReadAllText(Stamp) != Release); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
        }
    }
    void CheckFolders()
    {
        foreach (var folder in new[] { home, modelRoot, Path.Combine(home, "bin"), Path.Combine(home, "venv") })
        {
            var d = new DirectoryInfo(folder);
            if (d.FullName.StartsWith(@"\\") || d.LinkTarget != null) throw new InvalidDataException();
        }
    }
    public void Dispose() { Ready = false; Worker.Dispose(); }
    static async Task Check(string file, string hash, CancellationToken ct)
    {
        using var stream = File.OpenRead(file);
        if (!Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).Equals(hash, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
    }
    async Task Verify(CancellationToken ct)
    {
        foreach (var a in Assets) await Check(FilePath(a.Name), a.Sha, ct);
        using var archive = ZipFile.OpenRead(FilePath(Assets[^1].Name));
        foreach (var item in archive.Entries.Where(e => e.Name.EndsWith(".dll") || e.Name == "llama-mtmd-cli.exe"))
        {
            using var input = item.Open();
            await Check(Path.Combine(home, "bin", item.Name), Convert.ToHexString(await SHA256.HashDataAsync(input, ct)), ct);
        }
    }
    public async Task Probe(CancellationToken ct)
    {
        CheckFolders(); Ready = false; await Verify(ct);
        var result = await Worker.Request(null, new { }, ct);
        if (!result.GetProperty("ready").GetBoolean() || result.GetProperty("ort").GetString() != "1.32.0") throw new NotSupportedException();
        Ready = true;
    }
    static async Task Execute(string executable, string[] args, CancellationToken ct)
    {
        var info = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var p = Process.Start(info) ?? throw new InvalidOperationException();
        try { await p.WaitForExitAsync(ct); } finally { if (!p.HasExited) p.Kill(true); }
        if (p.ExitCode != 0) throw new InvalidOperationException();
    }
    public async Task Install(IProgress<string> progress, CancellationToken ct)
    {
        var python = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Python", "pythoncore-3.14-64", "python.exe");
        CheckFolders(); Dispose();
        if (!File.Exists(python)) throw new FileNotFoundException();
        Directory.CreateDirectory(home); Directory.CreateDirectory(modelRoot);
        if (!File.Exists(Python)) await Execute(python, ["-I", "-m", "venv", Path.Combine(home, "venv")], ct);
        progress.Report("Python 3.14 · ONNX Runtime 1.32.0");
        await Execute(Python, ["-I", "-m", "pip", "--isolated", "install", "--disable-pip-version-check", "--only-binary=:all:", "--require-hashes", "-r", Path.Combine(AppContext.BaseDirectory, "requirements.txt")], ct);
        foreach (var a in Assets)
        {
            ct.ThrowIfCancellationRequested();
            var path = FilePath(a.Name);
            if (File.Exists(path)) { await Check(path, a.Sha, ct); continue; }
            string temp = path + "." + Guid.NewGuid() + ".part";
            try
            {
                using var response = await client.GetAsync(a.Url + a.Name, HttpCompletionOption.ResponseHeadersRead, ct);
                response.EnsureSuccessStatusCode();
                using var input = await response.Content.ReadAsStreamAsync(ct);
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
                {
                    byte[] buffer = new byte[131072]; long length = 0, reported = -1;
                    while (true)
                    {
                        int n = await input.ReadAsync(buffer, ct); if (n == 0) break;
                        if ((length += n) > a.Size) throw new InvalidDataException();
                        await output.WriteAsync(buffer.AsMemory(0, n), ct);
                        if (length / 1000000 != reported) { reported = length / 1000000; progress.Report($"{a.Name} · {length:N0} / {a.Size:N0} B"); }
                    }
                }
                await Check(temp, a.Sha, ct); File.Move(temp, path);
            }
            finally { File.Delete(temp); }
        }
        ZipFile.ExtractToDirectory(FilePath(Assets[^1].Name), Path.Combine(home, "bin"), true);
        await Probe(ct);
        await File.WriteAllTextAsync(Stamp, Release, ct);
        Dispose();
    }
    public async Task Remove(CancellationToken ct)
    {
        CheckFolders(); Dispose();
        foreach (var a in Assets)
        {
            var file = FilePath(a.Name); if (!File.Exists(file)) continue;
            await Check(file, a.Sha, ct); File.Delete(file);
        }
        File.Delete(Stamp);
        // Only the dedicated, fixed local runtime directories belong to Studio.
        foreach (string name in new[] { "bin", "venv" })
        {
            var folder = new DirectoryInfo(Path.Combine(home, name));
            if (folder.Exists && folder.LinkTarget == null) folder.Delete(true);
        }
    }
}
