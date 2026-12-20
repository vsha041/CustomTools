using System.Runtime.InteropServices;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

/// <summary>Brings the target app back to the front and presses Ctrl+V in it.</summary>
internal static class PasteSender
{
    private static readonly ushort[] KeysToRelease = [VK_SHIFT, VK_CONTROL, VK_MENU, VK_LWIN, VK_RWIN, VK_RETURN];

    /// <summary>
    /// Returns false, leaving the clip only on the clipboard, if there is no target, or it was closed or
    /// minimized meanwhile (minimized windows are never restored), or it wouldn't come to the front.
    /// </summary>
    public static async Task<bool> PasteIntoAsync(IntPtr target)
    {
        if (!PasteTarget.IsPasteTarget(target))
        {
            Log.Info("No window to paste into; the clip is on the clipboard only.");
            return false;
        }

        ForceForeground(target);
        var deadline = Environment.TickCount64 + 500;
        while (GetForegroundWindow() != target && Environment.TickCount64 < deadline)
        {
            await Task.Delay(10);
        }

        if (GetForegroundWindow() != target)
        {
            Log.Info("Paste skipped: the target window didn't come to the front.");
            return false;
        }

        // Wait for the user to let go of Shift/Enter etc., or the target would see Ctrl+Shift+V.
        deadline = Environment.TickCount64 + 1000;
        while (KeysToRelease.Any(IsDown) && Environment.TickCount64 < deadline)
        {
            await Task.Delay(10);
        }

        await Task.Delay(30); // let the target finish activating

        var inputs = new List<INPUT>();
        foreach (var key in KeysToRelease.Where(IsDown))
        {
            inputs.Add(KeyInput(key, up: true)); // still held: release it so it doesn't combine with Ctrl+V
        }

        inputs.Add(KeyInput(VK_CONTROL, up: false));
        inputs.Add(KeyInput(VK_V, up: false));
        inputs.Add(KeyInput(VK_V, up: true));
        inputs.Add(KeyInput(VK_CONTROL, up: true));
        var sent = SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
        if (sent != inputs.Count)
        {
            Log.Error($"SendInput sent {sent} of {inputs.Count} key events (error {Marshal.GetLastWin32Error()}).");
            return false;
        }

        return true;
    }

    private static bool IsDown(ushort key) => (GetAsyncKeyState(key) & 0x8000) != 0;
}
