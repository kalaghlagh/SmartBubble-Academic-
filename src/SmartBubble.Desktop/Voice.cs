using System.Speech.Recognition;
namespace SmartBubble.Desktop;

public enum MicState { Idle, Listening, Processing, Failed }
public interface IVoiceInput : IDisposable
{
    bool Supports(string language);
    MicState State { get; }
    Task<string> Listen(string language);
    void Stop();
    void Cancel();
}
public sealed class WindowsVoice : IVoiceInput
{
    SpeechRecognitionEngine? engine;
    public MicState State { get; private set; }
    static RecognizerInfo? Find(string language) => SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x => x.Culture.TwoLetterISOLanguageName == language);
    public bool Supports(string language) { try { return Find(language) != null; } catch { return false; } }
    public async Task<string> Listen(string language)
    {
        if (engine != null) throw new InvalidOperationException();
        try
        {
            var info = Find(language) ?? throw new NotSupportedException();
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            engine = new SpeechRecognitionEngine(info);
            engine.LoadGrammar(new DictationGrammar());
            engine.SetInputToDefaultAudioDevice();
            engine.RecognizeCompleted += (_, args) =>
            {
                if (args.Error != null) tcs.TrySetException(args.Error);
                else tcs.TrySetResult(args.Cancelled ? "" : args.Result?.Text ?? "");
            };
            State = MicState.Listening;
            engine.RecognizeAsync(RecognizeMode.Single);
            var text = await tcs.Task.WaitAsync(TimeSpan.FromSeconds(45));
            State = MicState.Idle; return text;
        }
        catch { State = MicState.Failed; throw; }
        finally { engine?.Dispose(); engine = null; }
    }
    public void Stop() { if (State == MicState.Listening) { State = MicState.Processing; engine?.RecognizeAsyncStop(); } }
    public void Cancel() { if (engine != null) { engine.RecognizeAsyncCancel(); State = MicState.Idle; } }
    public void Dispose() => engine?.Dispose();
}
