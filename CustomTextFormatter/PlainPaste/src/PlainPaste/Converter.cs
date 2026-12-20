namespace PlainPaste;

/// <summary>The app's one job: make the clipboard plain text and, if asked, paste it.</summary>
internal static class Converter
{
    private const int Attempts = 20;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(25);
    private static readonly TimeSpan KeyPollDelay = TimeSpan.FromMilliseconds(10);
    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Other apps often hold the clipboard for a moment right after a copy, so try for a while.</summary>
    public static async Task<ConvertResult> ConvertAsync(nint owner)
    {
        for (var attempt = 1; ; attempt++)
        {
            var result = PlainTextClipboard.TryConvert(owner);
            if (result != ConvertResult.Busy || attempt == Attempts) return result;
            await Task.Delay(RetryDelay);
        }
    }

    /// <summary>
    /// Types Ctrl+V into <paramref name="target"/>. Returns false, without pasting, when the user moved to
    /// another window in the meantime or kept the Windows key down.
    /// </summary>
    public static async Task<bool> PasteAsync(nint target, PasteTiming timing)
    {
        if (timing == PasteTiming.Reliable && Keyboard.HeldModifiers().HasFlag(Modifiers.Win))
        {
            var deadline = Environment.TickCount64 + (long)ReleaseTimeout.TotalMilliseconds;
            while (Keyboard.HeldModifiers() != Modifiers.None)
            {
                if (Environment.TickCount64 > deadline) return false;
                await Task.Delay(KeyPollDelay);
            }
        }

        if (target == 0 || NativeMethods.GetForegroundWindow() != target) return false;
        return Keyboard.SendPaste();
    }
}
