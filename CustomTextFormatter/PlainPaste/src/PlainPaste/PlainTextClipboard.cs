using System.ComponentModel;
using System.Runtime.InteropServices;
using static PlainPaste.NativeMethods;

namespace PlainPaste;

internal enum ConvertResult
{
    Converted,

    /// <summary>The clipboard held nothing but plain text, so it was left as it was.</summary>
    AlreadyPlain,

    /// <summary>No text, for example an image or copied files. The clipboard was left as it was.</summary>
    NoText,

    /// <summary>Another app had the clipboard open, or didn't deliver its text. Trying again may work.</summary>
    Busy,
}

internal static class PlainTextClipboard
{
    /// <summary>
    /// Password managers add these to keep a copy out of clipboard history and cloud sync. They have to
    /// survive the conversion, or a password would end up in the history as ordinary text.
    /// </summary>
    private static readonly uint[] PrivacyMarkers =
    [
        RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"),
        RegisterClipboardFormatW("CanIncludeInClipboardHistory"),
        RegisterClipboardFormatW("CanUploadToCloudClipboard"),
        RegisterClipboardFormatW("Clipboard Viewer Ignore"),
    ];

    /// <summary>Replaces what is on the clipboard with just its text.</summary>
    /// <param name="owner">A window of this thread; Windows needs one to accept new clipboard data.</param>
    /// <exception cref="Win32Exception">Windows refused the plain text.</exception>
    public static ConvertResult TryConvert(nint owner)
    {
        if (!OpenClipboard(owner)) return ConvertResult.Busy;
        try
        {
            if (!IsClipboardFormatAvailable(CF_UNICODETEXT)) return ConvertResult.NoText;
            if (IsOnlyPlainText()) return ConvertResult.AlreadyPlain;

            if (ReadText() is not { } text) return ConvertResult.Busy;
            if (text.Length == 0) return ConvertResult.NoText;

            // Get all memory ready first: once the clipboard is emptied there is no way back.
            var items = new List<(uint Format, nint Memory)>();
            try
            {
                items.Add((CF_UNICODETEXT, Allocate(MemoryMarshal.AsBytes((text + '\0').AsSpan()))));
                foreach (var marker in PrivacyMarkers)
                {
                    if (IsClipboardFormatAvailable(marker)) items.Add((marker, Allocate(ReadBytes(marker))));
                }

                if (!EmptyClipboard()) return ConvertResult.Busy;
                while (items.Count > 0)
                {
                    if (SetClipboardData(items[0].Format, items[0].Memory) == 0) throw new Win32Exception();
                    items.RemoveAt(0); // Windows owns this memory now.
                }
                return ConvertResult.Converted;
            }
            finally
            {
                foreach (var (_, memory) in items) GlobalFree(memory);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private static bool IsOnlyPlainText()
    {
        for (var format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format))
        {
            if (format is not (CF_UNICODETEXT or CF_TEXT or CF_OEMTEXT or CF_LOCALE)
                && !PrivacyMarkers.Contains(format)) return false;
        }
        return true;
    }

    private static string? ReadText()
    {
        var memory = GetClipboardData(CF_UNICODETEXT);
        var data = memory == 0 ? 0 : GlobalLock(memory);
        if (data == 0) return null;
        try
        {
            // Don't trust the text to end with a null; never read past the block.
            var text = Marshal.PtrToStringUni(data, (int)(GlobalSize(memory) / sizeof(char)));
            var end = text.IndexOf('\0');
            return end < 0 ? text : text[..end];
        }
        finally
        {
            GlobalUnlock(memory);
        }
    }

    /// <summary>A marker without readable data becomes a zero, which means "no" for all of them.</summary>
    private static byte[] ReadBytes(uint format)
    {
        var memory = GetClipboardData(format);
        var data = memory == 0 ? 0 : GlobalLock(memory);
        if (data == 0) return new byte[sizeof(int)];
        try
        {
            var bytes = new byte[(int)GlobalSize(memory)];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            return bytes;
        }
        finally
        {
            GlobalUnlock(memory);
        }
    }

    private static nint Allocate(ReadOnlySpan<byte> bytes)
    {
        var memory = GlobalAlloc(GMEM_MOVEABLE, (nuint)Math.Max(bytes.Length, 1));
        if (memory == 0) throw new Win32Exception();
        var data = GlobalLock(memory);
        Marshal.Copy(bytes.ToArray(), 0, data, bytes.Length);
        GlobalUnlock(memory);
        return memory;
    }
}
