using SherpaOnnx;
using VoiceInput.Core.Contracts;
using VoiceInput.Core.Processing;

namespace VoiceInput.Windows.Recognition;

public sealed class SenseVoiceRecognitionProvider : IRecognitionProvider
{
    private readonly string _modelPath;
    private readonly string _tokensPath;
    private readonly string _language;
    private readonly SemaphoreSlim _initializeGate = new(1, 1);
    private readonly SemaphoreSlim _recognizeGate = new(1, 1);
    private OfflineRecognizer? _recognizer;

    public SenseVoiceRecognitionProvider(string modelPath, string tokensPath, string language = "auto")
    {
        _modelPath = modelPath;
        _tokensPath = tokensPath;
        _language = language;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_recognizer is not null) return;
        await _initializeGate.WaitAsync(cancellationToken);
        try
        {
            if (_recognizer is not null) return;
            var config = new OfflineRecognizerConfig();
            config.FeatConfig.SampleRate = 16_000;
            config.FeatConfig.FeatureDim = 80;
            config.ModelConfig.Tokens = _tokensPath;
            config.ModelConfig.NumThreads = Math.Max(1, Environment.ProcessorCount / 2);
            config.ModelConfig.Provider = "cpu";
            config.ModelConfig.SenseVoice.Model = _modelPath;
            config.ModelConfig.SenseVoice.Language = _language;
            config.ModelConfig.SenseVoice.UseInverseTextNormalization = 1;
            _recognizer = await Task.Run(() => new OfflineRecognizer(config), cancellationToken);
        }
        finally { _initializeGate.Release(); }
    }

    public async Task<RecognitionResult> RecognizeAsync(
        AudioBuffer audio,
        RecognitionOptions options,
        CancellationToken cancellationToken = default)
    {
        await InitializeAsync(cancellationToken);
        await _recognizeGate.WaitAsync(cancellationToken);
        try
        {
            var recognizer = _recognizer!;
            var text = await Task.Run(() =>
            {
                using var stream = recognizer.CreateStream();
                var samples = Array.ConvertAll(audio.Samples, sample => sample / 32768f);
                stream.AcceptWaveform(audio.SampleRate, samples);
                recognizer.Decode(stream);
                return stream.Result.Text;
            }, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return new RecognitionResult(text);
        }
        finally { _recognizeGate.Release(); }
    }

    public async ValueTask DisposeAsync()
    {
        await _recognizeGate.WaitAsync();
        try
        {
            _recognizer?.Dispose();
            _recognizer = null;
        }
        finally { _recognizeGate.Release(); }
        _recognizeGate.Dispose();
        _initializeGate.Dispose();
    }
}
