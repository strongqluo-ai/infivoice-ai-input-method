namespace VoiceInput.Core.Workflow;

public enum VoiceInputState
{
    Idle,
    Recording,
    Recognizing,
    PostProcessing,
    Injecting,
}

public enum StopRecordingOutcome
{
    Ready,
    TooShort,
    InvalidState,
}

public readonly record struct WindowTarget(nint Handle, int ProcessId)
{
    public bool IsValid => Handle != nint.Zero && ProcessId > 0;
}

public sealed class VoiceInputStateMachine
{
    private readonly TimeSpan _minimumDuration;
    private readonly TimeSpan _maximumDuration;
    private DateTimeOffset? _recordingStartedAt;

    public VoiceInputStateMachine(TimeSpan minimumDuration, TimeSpan maximumDuration)
    {
        if (minimumDuration < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(minimumDuration));
        if (maximumDuration <= minimumDuration) throw new ArgumentOutOfRangeException(nameof(maximumDuration));

        _minimumDuration = minimumDuration;
        _maximumDuration = maximumDuration;
    }

    public VoiceInputState State { get; private set; } = VoiceInputState.Idle;

    public WindowTarget? TargetWindow { get; private set; }

    public bool TryBeginRecording(DateTimeOffset now, WindowTarget targetWindow)
    {
        if (State != VoiceInputState.Idle)
        {
            Cancel();
            return false;
        }

        if (!targetWindow.IsValid) return false;

        State = VoiceInputState.Recording;
        TargetWindow = targetWindow;
        _recordingStartedAt = now;
        return true;
    }

    public StopRecordingOutcome StopRecording(DateTimeOffset now)
    {
        if (State != VoiceInputState.Recording || _recordingStartedAt is null)
        {
            return StopRecordingOutcome.InvalidState;
        }

        var duration = now - _recordingStartedAt.Value;
        if (duration < _minimumDuration)
        {
            Reset();
            return StopRecordingOutcome.TooShort;
        }

        State = VoiceInputState.Recognizing;
        return StopRecordingOutcome.Ready;
    }

    public bool HasReachedMaximumDuration(DateTimeOffset now) =>
        State == VoiceInputState.Recording &&
        _recordingStartedAt is not null &&
        now - _recordingStartedAt.Value >= _maximumDuration;

    public void MarkPostProcessing()
    {
        EnsureState(VoiceInputState.Recognizing);
        State = VoiceInputState.PostProcessing;
    }

    public bool CanInjectInto(WindowTarget currentWindow) =>
        State == VoiceInputState.PostProcessing && TargetWindow == currentWindow;

    public void MarkInjecting()
    {
        EnsureState(VoiceInputState.PostProcessing);
        State = VoiceInputState.Injecting;
    }

    public void Complete()
    {
        EnsureState(VoiceInputState.Injecting);
        Reset();
    }

    public void Cancel() => Reset();

    private void EnsureState(VoiceInputState expected)
    {
        if (State != expected)
        {
            throw new InvalidOperationException($"Expected state {expected}, current state is {State}.");
        }
    }

    private void Reset()
    {
        State = VoiceInputState.Idle;
        TargetWindow = null;
        _recordingStartedAt = null;
    }
}
