using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;

namespace TextSearchV2;

public enum FileAvailability { Local, OnlineOnly, Link }

public static class FileAccessPolicy
{
    // IO_REPARSE_TAG_CLOUD and CLOUD_1 through CLOUD_F. A reparse point
    // alone is not evidence that this is a sync folder or needs a download.
    private const uint CloudTag = 0x9000001A, CloudVariantMask = 0x0000F000;
    private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;
    private const uint Partial = 0x10, PartiallyOnDisk = 0x20;

    public static bool IsCloudTag(uint tag) => (tag & ~CloudVariantMask) == CloudTag;

    public static FileAvailability Classify(FileAttributes attributes, uint tag)
    {
        bool reparse = (attributes & FileAttributes.ReparsePoint) != 0;
        if (reparse && !IsCloudTag(tag)) return FileAvailability.Link;
        // Listing a cloud directory can fetch names and metadata. Never infer
        // the availability of a child file from the state of its parent.
        if ((attributes & FileAttributes.Directory) != 0) return FileAvailability.Local;
        if ((attributes & (FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess)) != 0)
            return FileAvailability.OnlineOnly;
        if (!reparse) return FileAvailability.Local;

        uint state;
        try { state = CfGetPlaceholderStateFromAttributeTag(attributes, tag); }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new IOException("Windows cloud file status is unavailable.", ex);
        }
        if (state == uint.MaxValue || (state & 1) == 0)
            throw new IOException("Windows could not confirm cloud file availability.");
        return (state & (Partial | PartiallyOnDisk)) != 0 ? FileAvailability.OnlineOnly : FileAvailability.Local;
    }

    public static FileAvailability Inspect(string path)
    {
        // FindFirstFile returns metadata about the entry itself, without opening
        // its data stream or following a final symbolic link.
        var full = Path.GetFullPath(path);
        if (Path.GetPathRoot(full) == full) return FileAvailability.Local;
        if (full.Length >= 260 && !full.StartsWith(@"\\?\") && !full.StartsWith(@"\\.\"))
            full = full.StartsWith(@"\\") ? @"\\?\UNC\" + full[2..] : @"\\?\" + full;
        var handle = FindFirstFileW(full, out var entry);
        if (handle == -1) throw MetadataError();
        FindClose(handle);
        return Classify(entry.Attributes, entry.Tag);
    }

    internal static FileAvailability Inspect(Microsoft.Win32.SafeHandles.SafeFileHandle handle)
    {
        // Check the actual handle as well, in case the path changed since enumeration.
        if (!GetFileInformationByHandleEx(handle, 9 /* FileAttributeTagInfo */, out var info, 8))
            throw MetadataError();
        // Outside directory enumeration RecallOnOpen shares a bit with FILE_ATTRIBUTE_EA.
        return Classify(info.Attributes & ~RecallOnOpen, info.Tag);
    }

    public static string Notice(FileAvailability state) => state switch
    {
        FileAvailability.OnlineOnly => "Online-only or partially downloaded. Make this file available locally, then select it again.",
        FileAvailability.Link => "This link cannot be opened here. Select the original local file instead.",
        _ => ""
    };

    private static IOException MetadataError()
    {
        var error = new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return new IOException("Cannot verify file availability. " + error.Message, error);
    }

    // Only the attributes and dwReserved0 (reparse tag) of WIN32_FIND_DATAW are used.
    [StructLayout(LayoutKind.Explicit, Size = 592)]
    private struct FindData
    {
        [FieldOffset(0)] public FileAttributes Attributes;
        [FieldOffset(36)] public uint Tag;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AttributeTag
    {
        public FileAttributes Attributes;
        public uint Tag;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint FindFirstFileW(string path, out FindData data);

    [DllImport("kernel32.dll")]
    private static extern bool FindClose(nint handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandleEx(Microsoft.Win32.SafeHandles.SafeFileHandle handle,
        int kind, out AttributeTag info, uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("CldApi.dll", ExactSpelling = true)]
    private static extern uint CfGetPlaceholderStateFromAttributeTag(FileAttributes attributes, uint tag);
}

public record Scan(bool Matches, long Count, bool Binary = false, FileAvailability Availability = FileAvailability.Local);
public record Preview(string Text, List<Hit> Hits, string Notice, FileAvailability Availability = FileAvailability.Local);

public static class TextSearch
{
    public const int HitLimit = 50_000;
    public const int PreviewBytes = 8 * 1024 * 1024;

    private static FileStream? OpenLocal(string path, out FileAvailability state)
    {
        state = FileAccessPolicy.Inspect(path);
        if (state != FileAvailability.Local) return null;
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
        try
        {
            state = FileAccessPolicy.Inspect(stream.SafeFileHandle);
            if (state == FileAvailability.Local) return stream;
        }
        catch { stream.Dispose(); throw; }
        stream.Dispose();
        return null;
    }

    // One buffer set per worker, never shared between concurrent reads.
    internal sealed class Buffers(int terms)
    {
        public readonly char[] Block = new char[8192];
        public readonly bool[] Flags = new bool[terms];
        public readonly bool[] Seen = new bool[terms];
        public ArrayBufferWriter<char>? Partial;
    }

    public static Scan File(string path, Expression expr, bool sameLine,
        ManualResetEventSlim gate, CancellationToken token) =>
        File(path, expr, sameLine, gate, token, new Buffers(expr.Count), false);

    internal static Scan File(string path, Expression expr, bool sameLine,
        ManualResetEventSlim gate, CancellationToken token, Buffers buffers, bool firstOnly)
    {
        token.ThrowIfCancellationRequested();
        using var stream = OpenLocal(path, out var state);
        if (stream is null) return new(false, 0, Availability: state);
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 4096);
        return Read(reader, expr, sameLine, null, gate, token, buffers, firstOnly);
    }

    public static Preview Load(string path, Expression? expr, bool sameLine, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var stream = OpenLocal(path, out var state);
        if (stream is null) return new("", [], FileAccessPolicy.Notice(state), state);
        if (stream.Length > PreviewBytes) return new("", [], "Over 8 MB. Open in your external editor to view this file.");
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 16 * 1024);
        var text = reader.ReadToEnd();
        token.ThrowIfCancellationRequested();
        var hits = new List<Hit>();
        using var source = new StringReader(text);
        var result = Read(source, expr, sameLine, hits, null, token, new Buffers(expr?.Count ?? 0), false);
        if (result.Binary) return new("", [], "Binary or unsupported encoding. No text preview.");
        if (!result.Matches) return new(text, [], "This file no longer matches the search.");
        hits.Sort((a, b) => a.Line == b.Line ? a.Column.CompareTo(b.Column) : a.Line.CompareTo(b.Line));
        return new(text, hits, result.Count > HitLimit ? $"Navigation limited to {HitLimit:N0} hits." : "");
    }

    private static Scan Read(TextReader reader, Expression? expr, bool sameLine, List<Hit>? hits,
        ManualResetEventSlim? gate, CancellationToken token, Buffers buffers, bool firstOnly)
    {
        var flags = buffers.Flags;
        var seen = buffers.Seen;
        Array.Clear(seen);
        bool anyLine = false;
        long count = 0;
        int lineNo = 0;
        const int maxLineChars = 16 * 1024 * 1024;
        var buffer = buffers.Block;
        // Keep small scratch space across files, but release unusually long lines.
        if (buffers.Partial is { Capacity: > 65536 }) buffers.Partial = null;
        var partial = buffers.Partial;
        partial?.ResetWrittenCount();
        bool previousCr = false;
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            gate?.Wait(token);
            var block = buffer.AsSpan(0, read);
            if (block.IndexOfAnyInRange('\0', '\b') >= 0 || block.Contains('\uFFFD'))
                return new(false, 0, true);
            if (expr is null) continue;
            if (previousCr && block[0] == '\n') block = block[1..];
            previousCr = buffer[read - 1] == '\r';
            while (!block.IsEmpty)
            {
                int end = block.IndexOfAny('\r', '\n');
                int length = end < 0 ? block.Length : end;
                if ((partial?.WrittenCount ?? 0) + length > maxLineChars)
                    throw new IOException("A text line exceeded the 16 million character limit.");

                // Complete lines are views into the worker buffer. Copy only split lines.
                ReadOnlySpan<char> line = block[..length];
                if (end < 0 || partial is { WrittenCount: > 0 })
                {
                    partial ??= buffers.Partial = new ArrayBufferWriter<char>(buffer.Length);
                    partial.Write(line);
                    if (end < 0) break;
                    line = partial.WrittenSpan;
                }
                if (Process(line)) return new(true, 1);
                partial?.ResetWrittenCount();
                bool crlf = block[end] == '\r' && end + 1 < block.Length && block[end + 1] == '\n';
                block = block[(end + (crlf ? 2 : 1))..];
            }
        }
        if (partial is { WrittenCount: > 0 } && Process(partial.WrittenSpan)) return new(true, 1);
        return new(expr is null || (sameLine ? anyLine : expr.Accepts(seen)), count);

        bool Process(ReadOnlySpan<char> line)
        {
            token.ThrowIfCancellationRequested();
            gate?.Wait(token);
            lineNo++;
            if (firstOnly) return expr!.IsMatch(line);

            int savedHits = hits?.Count ?? 0;
            long lineCount = expr!.Collect(line, lineNo, flags, hits, token);
            if (sameLine)
            {
                if (!expr.Accepts(flags))
                {
                    // Only accepted lines contribute to the Boolean preview.
                    if (hits is not null) hits.RemoveRange(savedHits, hits.Count - savedHits);
                    return false;
                }
                anyLine = true;
            }
            else
            {
                for (int i = 0; i < flags.Length; i++) seen[i] |= flags[i];
            }
            count += lineCount;
            return false;
        }
    }
}
