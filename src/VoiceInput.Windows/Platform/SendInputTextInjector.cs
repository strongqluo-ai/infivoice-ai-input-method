using System.ComponentModel;
using System.Runtime.InteropServices;
using VoiceInput.Core.Contracts;
using VoiceInput.Core.Workflow;

namespace VoiceInput.Windows.Platform;

public sealed class SendInputTextInjector : ITextInjector
{
    public Task<TextInjectionResult> InsertAsync(
        string text,
        WindowTarget targetWindow,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var foreground = new ForegroundWindowService().GetCurrent();
        if (!targetWindow.IsValid || foreground != targetWindow || !NativeMethods.IsWindow(targetWindow.Handle))
        {
            return Task.FromResult(new TextInjectionResult(false, "TARGET_UNAVAILABLE"));
        }

        var encoded = UnicodeInputEncoder.Encode(text);
        var inputs = encoded.Select(item => new NativeMethods.Input
        {
            Type = NativeMethods.InputKeyboard,
            Union = new NativeMethods.InputUnion
            {
                Keyboard = new NativeMethods.KeyboardInput
                {
                    VirtualKey = item.VirtualKey,
                    ScanCode = item.VirtualKey == 0 ? item.Utf16CodeUnit : (ushort)0,
                    Flags = (item.VirtualKey == 0 ? NativeMethods.KeyeventfUnicode : 0) |
                        (item.IsKeyUp ? NativeMethods.KeyeventfKeyup : 0),
                },
            },
        }).ToArray();

        var inserted = NativeMethods.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<NativeMethods.Input>());
        return Task.FromResult(inserted == inputs.Length
            ? TextInjectionResult.Succeeded
            : new TextInjectionResult(false, $"SEND_INPUT_{new Win32Exception(Marshal.GetLastWin32Error()).NativeErrorCode}"));
    }
}
