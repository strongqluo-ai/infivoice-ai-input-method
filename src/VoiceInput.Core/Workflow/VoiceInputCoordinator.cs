using VoiceInput.Core.Audio;
using VoiceInput.Core.Contracts;
using VoiceInput.Core.History;
using VoiceInput.Core.Processing;

namespace VoiceInput.Core.Workflow;

public enum VoiceInputOperationStatus
{
    Injected,
    TooShort,
    NoSpeech,
    TargetChanged,
    InjectionFailed,
    InvalidState,
}

public sealed record VoiceInputOperationResult(
    VoiceInputOperationStatus Status,
    string? Text = null,
    string? ErrorCode = null);

public sealed class VoiceInputCoordinator
{
    private readonly VoiceInputStateMachine _stateMachine;
    private readonly IAudioCapture _capture;
    private readonly IRecognitionProvider _recognizer;
    private readonly ITextPostProcessor _postProcessor;
    private readonly ITextInjector _injector;
    private readonly IHistoryStore _history;
    private TextProcessingOptions _textOptions;
    private bool _historyEnabled;

    public VoiceInputCoordinator(
        VoiceInputStateMachine stateMachine,
        IAudioCapture capture,
        IRecognitionProvider recognizer,
        ITextPostProcessor postProcessor,
        ITextInjector injector,
        IHistoryStore history,
        TextProcessingOptions textOptions,
        bool historyEnabled)
    {
        _stateMachine = stateMachine;
        _capture = capture;
        _recognizer = recognizer;
        _postProcessor = postProcessor;
        _injector = injector;
        _history = history;
        _textOptions = textOptions;
        _historyEnabled = historyEnabled;
    }

    public VoiceInputState State => _stateMachine.State;

    public void UpdateOptions(TextProcessingOptions textOptions, bool historyEnabled)
    {
        ArgumentNullException.ThrowIfNull(textOptions);
        _textOptions = textOptions;
        _historyEnabled = historyEnabled;
    }

    public async Task<bool> BeginAsync(
        WindowTarget targetWindow,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (!_stateMachine.TryBeginRecording(now, targetWindow))
        {
            await _capture.CancelAsync();
            return false;
        }

        try
        {
            await _capture.StartAsync(cancellationToken);
            return true;
        }
        catch
        {
            _stateMachine.Cancel();
            throw;
        }
    }

    public async Task<VoiceInputOperationResult> StopAndProcessAsync(
        WindowTarget currentWindow,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var stopOutcome = _stateMachine.StopRecording(now);
        if (stopOutcome == StopRecordingOutcome.TooShort)
        {
            await _capture.CancelAsync();
            return new VoiceInputOperationResult(VoiceInputOperationStatus.TooShort);
        }

        if (stopOutcome != StopRecordingOutcome.Ready)
        {
            return new VoiceInputOperationResult(VoiceInputOperationStatus.InvalidState);
        }

        try
        {
            var audio = await _capture.StopAsync(cancellationToken);
            if (!AudioSignalAnalyzer.HasSpeech(audio))
            {
                _stateMachine.Cancel();
                return new VoiceInputOperationResult(VoiceInputOperationStatus.NoSpeech);
            }

            var recognition = await _recognizer.RecognizeAsync(
                audio,
                new RecognitionOptions(),
                cancellationToken);

            _stateMachine.MarkPostProcessing();
            var text = _postProcessor.Process(recognition, _textOptions);
            if (string.IsNullOrWhiteSpace(text))
            {
                _stateMachine.Cancel();
                return new VoiceInputOperationResult(VoiceInputOperationStatus.NoSpeech);
            }

            if (_historyEnabled)
            {
                await _history.AddAsync(new HistoryEntry(Guid.NewGuid(), text, now), cancellationToken);
            }

            if (!_stateMachine.CanInjectInto(currentWindow))
            {
                _stateMachine.Cancel();
                return new VoiceInputOperationResult(VoiceInputOperationStatus.TargetChanged, text);
            }

            _stateMachine.MarkInjecting();
            var injection = await _injector.InsertAsync(text, currentWindow, cancellationToken);
            if (!injection.Success)
            {
                _stateMachine.Cancel();
                return new VoiceInputOperationResult(VoiceInputOperationStatus.InjectionFailed, text, injection.ErrorCode);
            }

            _stateMachine.Complete();
            return new VoiceInputOperationResult(VoiceInputOperationStatus.Injected, text);
        }
        catch
        {
            _stateMachine.Cancel();
            throw;
        }
    }

    public async Task CancelAsync()
    {
        _stateMachine.Cancel();
        await _capture.CancelAsync();
    }
}
