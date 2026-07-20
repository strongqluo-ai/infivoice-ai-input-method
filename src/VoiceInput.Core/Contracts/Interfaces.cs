using VoiceInput.Core.History;
using VoiceInput.Core.Models;
using VoiceInput.Core.Processing;
using VoiceInput.Core.Workflow;

namespace VoiceInput.Core.Contracts;

public interface IRecognitionProvider : IAsyncDisposable
{
    Task InitializeAsync(CancellationToken cancellationToken = default);

    Task<RecognitionResult> RecognizeAsync(
        AudioBuffer audio,
        RecognitionOptions options,
        CancellationToken cancellationToken = default);
}

public interface IAudioCapture
{
    Task StartAsync(CancellationToken cancellationToken = default);

    Task<AudioBuffer> StopAsync(CancellationToken cancellationToken = default);

    Task CancelAsync();
}

public interface ITextPostProcessor
{
    string Process(RecognitionResult result, TextProcessingOptions options);
}

public interface ITextInjector
{
    Task<TextInjectionResult> InsertAsync(
        string text,
        WindowTarget targetWindow,
        CancellationToken cancellationToken = default);
}

public interface IHistoryStore
{
    Task AddAsync(HistoryEntry entry, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<HistoryEntry>> GetRecentAsync(CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);
}

public interface IModelProvider
{
    Task<ModelValidationResult> ValidateAsync(CancellationToken cancellationToken = default);

    ModelInfo GetInstalledModelInfo();
}

public sealed record AudioBuffer(short[] Samples, int SampleRate = 16_000, int Channels = 1)
{
    public TimeSpan Duration => Samples.Length == 0
        ? TimeSpan.Zero
        : TimeSpan.FromSeconds((double)Samples.Length / SampleRate / Channels);
}

public sealed record RecognitionOptions(string Language = "auto", bool UseInverseTextNormalization = true);

public sealed record TextInjectionResult(bool Success, string? ErrorCode = null)
{
    public static TextInjectionResult Succeeded { get; } = new(true);
}
