using System.Runtime.InteropServices;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

/// <summary>Finds where to open the history window and keeps it fully on screen. Works in physical pixels.</summary>
internal static class WindowPlacement
{
    /// <summary>
    /// The bottom-left of the text caret in <paramref name="foreground"/>, in screen pixels,
    /// or the mouse position when the app doesn't expose its caret (many browsers and Electron apps don't).
    /// </summary>
    public static POINT GetAnchor(IntPtr foreground)
    {
        if (foreground != IntPtr.Zero)
        {
            var thread = GetWindowThreadProcessId(foreground, out _);
            var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
            if (GetGUIThreadInfo(thread, ref info) && info.hwndCaret != IntPtr.Zero && !IsEmpty(info.rcCaret))
            {
                var point = new POINT { X = info.rcCaret.Left, Y = info.rcCaret.Bottom };
                if (ClientToScreen(info.hwndCaret, ref point))
                {
                    return point;
                }
            }
        }

        GetCursorPos(out var cursor);
        return cursor;
    }

    /// <summary>Moves the window so its top-left is just below the anchor, then pulls it back inside the monitor's work area.</summary>
    public static void PlaceNear(IntPtr window, POINT anchor)
    {
        GetWindowRect(window, out var rect);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;

        var monitor = MonitorFromPoint(anchor, MONITOR_DEFAULTTONEAREST);
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            return;
        }

        var work = info.rcWork;
        var x = Math.Clamp(anchor.X, work.Left, Math.Max(work.Left, work.Right - width));
        var y = anchor.Y + 4;
        if (y + height > work.Bottom)
        {
            y = Math.Max(work.Top, anchor.Y - height - 24); // not enough room below: open above the caret
        }

        SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>Pulls the window back inside the work area of the monitor it's on (after a DPI change resized it).</summary>
    public static void KeepOnScreen(IntPtr window)
    {
        GetWindowRect(window, out var rect);
        var center = new POINT { X = (rect.Left + rect.Right) / 2, Y = (rect.Top + rect.Bottom) / 2 };
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromPoint(center, MONITOR_DEFAULTTONEAREST), ref info))
        {
            return;
        }

        var work = info.rcWork;
        var x = Math.Clamp(rect.Left, work.Left, Math.Max(work.Left, work.Right - (rect.Right - rect.Left)));
        var y = Math.Clamp(rect.Top, work.Top, Math.Max(work.Top, work.Bottom - (rect.Bottom - rect.Top)));
        if (x != rect.Left || y != rect.Top)
        {
            SetWindowPos(window, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }
    }

    private static bool IsEmpty(RECT r) => r.Left == 0 && r.Top == 0 && r.Right == 0 && r.Bottom == 0;
}
