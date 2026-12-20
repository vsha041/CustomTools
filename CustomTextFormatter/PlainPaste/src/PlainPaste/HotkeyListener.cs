using System.ComponentModel;
using static PlainPaste.NativeMethods;

namespace PlainPaste;

/// <summary>Listens for one system-wide hotkey.</summary>
/// <param name="window">Receives WM_HOTKEY, both from Windows and from the hook.</param>
internal sealed class HotkeyListener(nint window) : IDisposable
{
    private const int Id = 1;
    private const int ProbeId = 2;
    private bool _registered;
    private KeyboardHook? _hook;

    public Hotkey? Current { get; private set; }

    /// <summary>True when the hotkey belongs to Windows or another app and is being taken over.</summary>
    public bool UsesHook => _hook is not null;

    /// <summary>Replaces the current hotkey.</summary>
    /// <exception cref="Win32Exception">The hotkey couldn't be set; none is active now.</exception>
    public void Start(Hotkey hotkey)
    {
        Stop();
        _registered = RegisterHotKey(window, Id, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.Key);
        if (!_registered)
        {
            _hook = new KeyboardHook(pressed =>
            {
                if (pressed != hotkey) return false;
                PostMessageW(window, WM_HOTKEY, Id, 0);
                return true;
            });
        }
        Current = hotkey;
    }

    public void Stop()
    {
        if (_registered) UnregisterHotKey(window, Id);
        _registered = false;
        _hook?.Dispose();
        _hook = null;
        Current = null;
    }

    public void ResetHook() => _hook?.Reset();

    /// <summary>Whether Windows would register the hotkey, so that nothing has to be taken over.</summary>
    public bool IsFree(Hotkey hotkey)
    {
        if (hotkey == Current) return !UsesHook;
        if (!RegisterHotKey(window, ProbeId, (uint)hotkey.Modifiers, (uint)hotkey.Key)) return false;
        UnregisterHotKey(window, ProbeId);
        return true;
    }

    public void Dispose() => Stop();
}
