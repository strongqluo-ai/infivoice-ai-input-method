using VoiceInput.Core.Workflow;

namespace VoiceInput.Windows.Platform;

public sealed class ForegroundWindowService
{
    public WindowTarget GetCurrent()
    {
        var handle = NativeMethods.GetForegroundWindow();
        NativeMethods.GetWindowThreadProcessId(handle, out var processId);
        return new WindowTarget(handle, checked((int)processId));
    }
}
