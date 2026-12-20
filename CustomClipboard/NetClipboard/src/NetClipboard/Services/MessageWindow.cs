using System.Windows.Interop;
using NetClipboard.Core;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

/// <summary>
/// A hidden message-only window that receives clipboard-change notifications and the global hotkey.
/// </summary>
internal sealed class MessageWindow : IDisposable
{
    private const int HotkeyId = 1;
    private readonly HwndSource _source;
    private bool _hotkeyRegistered;

    public MessageWindow()
    {
        _source = new HwndSource(new HwndSourceParameters("NetClipboardMessages")
        {
            ParentWindow = HWND_MESSAGE,
            WindowStyle = 0,
        });
        _source.AddHook(WndProc);
        if (!AddClipboardFormatListener(Handle))
        {
            throw new InvalidOperationException("Couldn't start listening to the clipboard.");
        }
    }

    public IntPtr Handle => _source.Handle;

    public event Action? ClipboardUpdated;
    public event Action? HotkeyPressed;

    /// <summary>Registers the global hotkey, replacing any previous one. False if another app already uses it.</summary>
    public bool RegisterHotkey(HotkeyBinding hotkey)
    {
        UnregisterHotkey();
        _hotkeyRegistered = RegisterHotKey(Handle, HotkeyId, (uint)hotkey.Modifiers | MOD_NOREPEAT, (uint)hotkey.VirtualKey);
        return _hotkeyRegistered;
    }

    public void UnregisterHotkey()
    {
        if (_hotkeyRegistered)
        {
            UnregisterHotKey(Handle, HotkeyId);
            _hotkeyRegistered = false;
        }
    }

    public void Dispose()
    {
        UnregisterHotkey();
        RemoveClipboardFormatListener(Handle);
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WM_CLIPBOARDUPDATE:
                ClipboardUpdated?.Invoke();
                handled = true;
                break;
            case WM_HOTKEY when wParam.ToInt32() == HotkeyId:
                HotkeyPressed?.Invoke();
                handled = true;
                break;
        }

        return IntPtr.Zero;
    }
}
