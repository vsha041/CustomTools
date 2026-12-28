using System.ComponentModel;
using static PlainPaste.NativeMethods;

namespace PlainPaste;

/// <summary>Listens for one system-wide hotkey, which Windows gives to one app at a time.</summary>
/// <param name="window">Receives WM_HOTKEY.</param>
internal sealed class HotkeyListener(nint window) : IDisposable
{
    private const int Id = 1;
    private const int ProbeId = 2;

    public Hotkey? Current { get; private set; }

    /// <summary>Replaces the current hotkey.</summary>
    /// <exception cref="Win32Exception">Windows or another app has the hotkey; none is active now.</exception>
    public void Start(Hotkey hotkey)
    {
        Stop();
        if (!RegisterHotKey(window, Id, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.Key))
            throw new Win32Exception();
        Current = hotkey;
    }

    public void Stop()
    {
        if (Current is null) return;
        UnregisterHotKey(window, Id);
        Current = null;
    }

    /// <summary>Whether Windows would register the hotkey.</summary>
    public bool IsFree(Hotkey hotkey)
    {
        if (hotkey == Current) return true;
        if (!RegisterHotKey(window, ProbeId, (uint)hotkey.Modifiers, (uint)hotkey.Key)) return false;
        UnregisterHotKey(window, ProbeId);
        return true;
    }

    public void Dispose() => Stop();
}
