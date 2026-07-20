using System.ComponentModel;
using System.Runtime.InteropServices;

namespace VoiceInput.Windows.Platform;

public sealed class GlobalKeyboardHook : IDisposable
{
    private readonly NativeMethods.LowLevelKeyboardProc _callback;
    private readonly int _triggerVirtualKey;
    private readonly bool _suppressTrigger;
    private nint _hook;

    public GlobalKeyboardHook(int triggerVirtualKey, bool suppressTrigger)
    {
        _triggerVirtualKey = triggerVirtualKey;
        _suppressTrigger = suppressTrigger;
        _callback = HookCallback;
    }

    public event EventHandler<GlobalKeyEventArgs>? KeyChanged;

    public void Start()
    {
        if (_hook != nint.Zero) return;
        _hook = NativeMethods.SetWindowsHookEx(
            NativeMethods.WhKeyboardLl, _callback, NativeMethods.GetModuleHandle(null), 0);
        if (_hook == nint.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "无法安装全局键盘钩子。");
    }

    private nint HookCallback(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var data = Marshal.PtrToStructure<NativeMethods.KeyboardHookData>(lParam);
            var message = unchecked((int)wParam);
            var isDown = message is NativeMethods.WmKeyDown or NativeMethods.WmSysKeyDown;
            var isUp = message is NativeMethods.WmKeyUp or NativeMethods.WmSysKeyUp;
            if (isDown || isUp)
            {
                KeyChanged?.Invoke(this, new GlobalKeyEventArgs((int)data.VirtualKey, isDown));
                if (_suppressTrigger && data.VirtualKey == _triggerVirtualKey) return 1;
            }
        }

        return NativeMethods.CallNextHookEx(_hook, code, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hook != nint.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = nint.Zero;
        }
        GC.SuppressFinalize(this);
    }
}

public sealed record GlobalKeyEventArgs(int VirtualKey, bool IsKeyDown);
