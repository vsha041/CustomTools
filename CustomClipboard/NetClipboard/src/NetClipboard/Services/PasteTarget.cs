using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

/// <summary>
/// Decides which window a paste goes to: only the app window that was in front when the hotkey was
/// pressed (like Win+V). The desktop, the taskbar, this app and minimized windows don't count; in those
/// cases a clip is only put on the clipboard.
/// </summary>
internal static class PasteTarget
{
    private static readonly HashSet<string> NotPasteTargets = new(StringComparer.Ordinal)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow",
        "TopLevelWindowForOverflowXamlIsland",
        "Progman",
        "WorkerW",
    };

    /// <summary>The window in front right now if a clip can be pasted into it, otherwise <see cref="IntPtr.Zero"/>.</summary>
    public static IntPtr FromForegroundWindow()
    {
        var hwnd = GetForegroundWindow();
        return IsPasteTarget(hwnd) ? hwnd : IntPtr.Zero;
    }

    /// <summary>True if the window still exists, belongs to another app and isn't minimized, the desktop or the taskbar.</summary>
    public static bool IsPasteTarget(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd) || IsIconic(hwnd))
        {
            return false;
        }

        GetWindowThreadProcessId(hwnd, out var processId);
        return processId != (uint)Environment.ProcessId && !NotPasteTargets.Contains(GetClassNameOf(hwnd));
    }
}
