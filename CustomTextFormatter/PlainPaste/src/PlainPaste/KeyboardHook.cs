using System.ComponentModel;
using System.Runtime.InteropServices;
using static PlainPaste.NativeMethods;

namespace PlainPaste;

/// <summary>
/// Sees every key press before other apps do. Used only when Windows won't register the hotkey (such as
/// Win+V, which Windows keeps for its clipboard history) and while the user picks a new hotkey.
/// It runs on a thread of its own: Windows drops a hook that answers slowly, and the main thread can be
/// held up by a slow app on the other side of the clipboard.
/// </summary>
internal sealed class KeyboardHook : IDisposable
{
    private const uint ResetMessage = WM_APP + 1;

    private readonly Func<Hotkey, bool> _onKeyDown;
    private readonly HookProc _proc;
    private readonly HashSet<Keys> _swallowed = [];
    private readonly Thread _thread;
    private readonly ManualResetEventSlim _started = new();
    private uint _threadId;
    private nint _hook;
    private int _error;

    /// <param name="onKeyDown">
    /// Called on the hook thread for each key press that isn't a modifier or a repeat. Must return quickly;
    /// true keeps the key from reaching any other app.
    /// </param>
    /// <exception cref="Win32Exception">Windows refused the hook.</exception>
    public KeyboardHook(Func<Hotkey, bool> onKeyDown)
    {
        _onKeyDown = onKeyDown;
        _proc = OnKey; // Keeps the delegate alive for as long as Windows can call it.
        _thread = new Thread(Run) { IsBackground = true, Name = "Keyboard hook", Priority = ThreadPriority.Highest };
        _thread.Start();
        _started.Wait();
        if (_error != 0) throw new Win32Exception(_error);
    }

    /// <summary>Installs the hook again, in case Windows silently dropped it.</summary>
    public void Reset() => PostThreadMessageW(_threadId, ResetMessage, 0, 0);

    public void Dispose()
    {
        PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
    }

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        PeekMessageW(out _, 0, 0, 0, 0); // Creates the message queue, so Dispose and Reset can post to it.
        Install();
        _error = _hook == 0 ? Marshal.GetLastWin32Error() : 0;
        _started.Set();
        if (_hook == 0) return;

        while (GetMessageW(out var message, 0, 0, 0) > 0)
        {
            if (message.message != ResetMessage) continue;
            UnhookWindowsHookEx(_hook);
            Install();
        }
        UnhookWindowsHookEx(_hook);
    }

    private void Install() => _hook = SetWindowsHookExW(WH_KEYBOARD_LL, _proc, GetModuleHandleW(null), 0);

    private nint OnKey(int code, nint wParam, nint lParam)
    {
        if (code == 0)
        {
            var data = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if (data.dwExtraInfo != Keyboard.OwnInput && Swallow((Keys)data.vkCode, (int)wParam)) return 1;
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    private bool Swallow(Keys key, int message)
    {
        if (message is not (WM_KEYDOWN or WM_SYSKEYDOWN)) return _swallowed.Remove(key);
        if (_swallowed.Contains(key)) return true; // Repeats while the key is held.
        if (Keyboard.IsModifier(key)) return false;

        var modifiers = Keyboard.HeldModifiers();
        if (!_onKeyDown(new Hotkey(modifiers, key))) return false;

        _swallowed.Add(key);
        // Nothing else sees the swallowed key, so Windows would think Win or Alt was tapped on its own.
        if ((modifiers & (Modifiers.Win | Modifiers.Alt)) != 0) Keyboard.SendMask();
        return true;
    }
}
