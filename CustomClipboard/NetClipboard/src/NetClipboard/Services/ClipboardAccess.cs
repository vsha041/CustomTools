using System.Runtime.InteropServices;
using System.Text;
using NetClipboard.Core;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

internal enum ReadStatus
{
    Ok,
    Busy,
    Ignored,
    Empty,
}

/// <summary>
/// Reads and writes the raw bytes of the saved clipboard formats with the Win32 clipboard API,
/// so clips are restored exactly as they were copied.
/// </summary>
internal sealed class ClipboardAccess(IntPtr owner)
{
    private const int OpenAttempts = 10;

    private readonly Dictionary<string, uint> _formatIds = ClipFormatNames.Defaults.ToDictionary(
        name => name,
        name => name switch
        {
            ClipFormatNames.UnicodeText => CF_UNICODETEXT,
            ClipFormatNames.Text => CF_TEXT,
            ClipFormatNames.FileDrop => CF_HDROP,
            ClipFormatNames.Dib => CF_DIB,
            _ => RegisterClipboardFormat(name),
        });

    // Markers that apps (password managers, other clipboard tools) set to say "don't record this".
    private readonly uint _viewerIgnore = RegisterClipboardFormat("Clipboard Viewer Ignore");
    private readonly uint _excludeFromMonitor = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing");
    private readonly uint _canIncludeInHistory = RegisterClipboardFormat("CanIncludeInClipboardHistory");

    /// <summary>The clipboard sequence number right after this app last wrote to the clipboard.</summary>
    public uint LastWriteSequence { get; private set; }

    public static uint CurrentSequence => GetClipboardSequenceNumber();

    /// <summary>Reads the saved formats from the clipboard, in the order the copying app put them there.</summary>
    public ReadStatus TryRead(out List<ClipFormatData> formats)
    {
        formats = [];
        if (!Open())
        {
            return ReadStatus.Busy;
        }

        try
        {
            if (IsClipboardFormatAvailable(_viewerIgnore) || IsClipboardFormatAvailable(_excludeFromMonitor)
                || IsMarkedNotForHistory())
            {
                return ReadStatus.Ignored;
            }

            var wanted = _formatIds.ToDictionary(pair => pair.Value, pair => pair.Key);
            var order = new List<uint>();
            for (var id = EnumClipboardFormats(0); id != 0; id = EnumClipboardFormats(id))
            {
                if (wanted.ContainsKey(id) && !order.Contains(id))
                {
                    order.Add(id);
                }
            }

            order.AddRange(wanted.Keys.Where(id => !order.Contains(id) && IsClipboardFormatAvailable(id)));

            foreach (var id in order)
            {
                var data = ReadGlobal(GetClipboardData(id));
                if (data is { Length: > 0 })
                {
                    formats.Add(new ClipFormatData(wanted[id], data));
                }
            }

            return formats.Count > 0 ? ReadStatus.Ok : ReadStatus.Empty;
        }
        finally
        {
            CloseClipboard();
        }
    }

    /// <summary>Replaces the clipboard with the given formats. This app's own write is not captured again.</summary>
    public bool Write(IReadOnlyList<ClipFormatData> formats)
    {
        if (!Open())
        {
            Log.Error("Couldn't open the clipboard to paste.");
            return false;
        }

        try
        {
            EmptyClipboard();
            foreach (var format in formats)
            {
                var id = _formatIds.TryGetValue(format.Format, out var known) ? known : RegisterClipboardFormat(format.Format);
                var handle = WriteGlobal(format.Data);
                if (handle != IntPtr.Zero && SetClipboardData(id, handle) == IntPtr.Zero)
                {
                    GlobalFree(handle);
                }
            }
        }
        finally
        {
            CloseClipboard();
            LastWriteSequence = GetClipboardSequenceNumber();
        }

        return true;
    }

    public bool WriteText(string text) =>
        Write([new ClipFormatData(ClipFormatNames.UnicodeText, Encoding.Unicode.GetBytes(text + "\0"))]);

    private bool Open()
    {
        // Another app may have the clipboard open for a moment; try again briefly.
        for (var attempt = 0; attempt < OpenAttempts; attempt++)
        {
            if (OpenClipboard(owner))
            {
                return true;
            }

            Thread.Sleep(20);
        }

        return false;
    }

    private bool IsMarkedNotForHistory()
    {
        if (!IsClipboardFormatAvailable(_canIncludeInHistory))
        {
            return false;
        }

        var data = ReadGlobal(GetClipboardData(_canIncludeInHistory));
        return data is { Length: >= 4 } && BitConverter.ToInt32(data, 0) == 0;
    }

    private static byte[]? ReadGlobal(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        var size = (long)GlobalSize(handle).ToUInt64();
        if (size <= 0 || size > int.MaxValue)
        {
            return null;
        }

        var pointer = GlobalLock(handle);
        if (pointer == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var data = new byte[size];
            Marshal.Copy(pointer, data, 0, data.Length);
            return data;
        }
        finally
        {
            GlobalUnlock(handle);
        }
    }

    private static IntPtr WriteGlobal(byte[] data)
    {
        // Zero-filled: Windows may round the block up, and some apps read up to the block size
        // instead of stopping at the text's terminator, which would show leftover bytes as junk characters.
        var handle = GlobalAlloc(GMEM_MOVEABLE | GMEM_ZEROINIT, (UIntPtr)Math.Max(data.Length, 1));
        if (handle == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var pointer = GlobalLock(handle);
        if (pointer == IntPtr.Zero)
        {
            GlobalFree(handle);
            return IntPtr.Zero;
        }

        Marshal.Copy(data, 0, pointer, data.Length);
        GlobalUnlock(handle);
        return handle;
    }
}
