using System.Runtime.InteropServices;
using System.Windows.Threading;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

/// <summary>
/// Reports mouse clicks that land outside this app's windows, using a low-level mouse hook
/// (per-user, no admin needed). It works even when the popup doesn't have focus, so a click
/// elsewhere always closes it. The hook only runs between <see cref="Start"/> and <see cref="Stop"/>,
/// and clicks are passed on to the app that was clicked as normal.
/// </summary>
internal sealed class OutsideClickWatcher(Dispatcher dispatcher, Action onOutsideClick) : IDisposable
{
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;
    private LowLevelMouseProc? _callback; // kept in a field so the GC doesn't collect it while hooked
    private IntPtr _hook;

    public void Start()
    {
        if (_hook != IntPtr.Zero)
        {
            return;
        }

        _callback ??= HookProc;
        _hook = SetWindowsHookEx(WH_MOUSE_LL, _callback, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
        {
            Log.Error($"Couldn't watch for clicks outside the popup (error {Marshal.GetLastWin32Error()}).");
        }
    }

    public void Stop()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    public void Dispose() => Stop();

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // Keep this quick: Windows waits for it before delivering the click.
        if (nCode >= 0 && (int)wParam is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN)
        {
            var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            var root = GetAncestor(WindowFromPoint(info.pt), GA_ROOT);
            GetWindowThreadProcessId(root, out var processId);
            if (processId != _ownProcessId)
            {
                // Clicks on the popup, its right-click menu or its dialogs belong to this app and are ignored.
                dispatcher.BeginInvoke(onOutsideClick);
            }
        }

        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }
}
