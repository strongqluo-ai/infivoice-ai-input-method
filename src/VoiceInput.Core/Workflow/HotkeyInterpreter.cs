namespace VoiceInput.Core.Workflow;

public enum HotkeyAction
{
    None,
    BeginRecording,
    StopRecording,
    Cancel,
}

public sealed class HotkeyInterpreter
{
    private const int EscapeVirtualKey = 0x1B;
    private readonly int _triggerVirtualKey;
    private bool _triggerIsDown;

    public HotkeyInterpreter(int triggerVirtualKey) => _triggerVirtualKey = triggerVirtualKey;

    public HotkeyAction Handle(int virtualKey, bool isKeyDown, VoiceInputState state)
    {
        if (virtualKey == EscapeVirtualKey)
        {
            return isKeyDown && state != VoiceInputState.Idle ? HotkeyAction.Cancel : HotkeyAction.None;
        }

        if (virtualKey != _triggerVirtualKey) return HotkeyAction.None;

        if (isKeyDown)
        {
            if (_triggerIsDown && state != VoiceInputState.Idle) return HotkeyAction.None;
            // If the workflow is already idle, a previous key-up was lost (for
            // example after the maximum-duration timeout). Treat this as a new press.
            _triggerIsDown = true;
            return state == VoiceInputState.Idle ? HotkeyAction.BeginRecording : HotkeyAction.Cancel;
        }

        if (!_triggerIsDown) return HotkeyAction.None;
        _triggerIsDown = false;
        return state == VoiceInputState.Recording ? HotkeyAction.StopRecording : HotkeyAction.None;
    }
}
