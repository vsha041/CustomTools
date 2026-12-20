using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace NetClipboard.Core;

/// <summary>Reads meaning out of raw clipboard format bytes: text, file paths, image size, kind and hash.</summary>
public static class ClipContent
{
    private static readonly Encoding AnsiEncoding = CreateAnsiEncoding();

    public static ClipFormatData? Find(IReadOnlyList<ClipFormatData> formats, string format) =>
        formats.FirstOrDefault(f => string.Equals(f.Format, format, StringComparison.Ordinal));

    /// <summary>Text from CF_UNICODETEXT, or CF_TEXT if that is all there is. Null when the clip has no text.</summary>
    public static string? GetText(IReadOnlyList<ClipFormatData> formats)
    {
        var unicode = Find(formats, ClipFormatNames.UnicodeText);
        if (unicode is not null)
        {
            return DecodeUtf16(unicode.Data);
        }

        var ansi = Find(formats, ClipFormatNames.Text);
        return ansi is null ? null : DecodeAnsi(ansi.Data);
    }

    /// <summary>File paths stored in a CF_HDROP (DROPFILES) block.</summary>
    public static IReadOnlyList<string> GetFilePaths(byte[] dropFiles)
    {
        // DROPFILES: DWORD pFiles; POINT pt; BOOL fNC; BOOL fWide; then the list of
        // null-terminated paths, ending with an extra null.
        const int headerSize = 20;
        if (dropFiles.Length < headerSize)
        {
            return [];
        }

        var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(dropFiles);
        var wide = BinaryPrimitives.ReadInt32LittleEndian(dropFiles.AsSpan(16)) != 0;
        if (offset < headerSize || offset >= dropFiles.Length)
        {
            return [];
        }

        var list = dropFiles.AsSpan(offset);
        var text = wide ? Encoding.Unicode.GetString(list[..(list.Length & ~1)]) : AnsiEncoding.GetString(list);
        var end = text.IndexOf("\0\0", StringComparison.Ordinal);
        if (end >= 0)
        {
            text = text[..end];
        }

        return text.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>File paths of the clip, or an empty list when it has no CF_HDROP.</summary>
    public static IReadOnlyList<string> GetFilePaths(IReadOnlyList<ClipFormatData> formats)
    {
        var drop = Find(formats, ClipFormatNames.FileDrop);
        return drop is null ? [] : GetFilePaths(drop.Data);
    }

    /// <summary>Pixel size from the PNG, else the DIB. Null when the clip has no readable image.</summary>
    public static (int Width, int Height)? GetImageSize(IReadOnlyList<ClipFormatData> formats)
    {
        var png = Find(formats, ClipFormatNames.Png);
        if (png is not null && TryGetPngSize(png.Data, out var size))
        {
            return size;
        }

        var dib = Find(formats, ClipFormatNames.Dib);
        if (dib is not null && DibConverter.TryGetSize(dib.Data, out size))
        {
            return size;
        }

        return null;
    }

    public static ClipKind GetKind(IReadOnlyList<ClipFormatData> formats)
    {
        if (GetFilePaths(formats).Count > 0)
        {
            return ClipKind.Files;
        }

        if (!string.IsNullOrWhiteSpace(GetText(formats)))
        {
            return ClipKind.Text;
        }

        if (GetImageSize(formats) is not null)
        {
            return ClipKind.Image;
        }

        return ClipKind.Other;
    }

    /// <summary>
    /// The text pasted by "paste as plain text": the clip's text, or its file paths one per line.
    /// Null for clips without text (images).
    /// </summary>
    public static string? GetPlainText(IReadOnlyList<ClipFormatData> formats)
    {
        var paths = GetFilePaths(formats);
        if (paths.Count > 0)
        {
            return string.Join("\r\n", paths);
        }

        var text = GetText(formats);
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>A hash of all formats, used to spot a clip that is already in the history.</summary>
    public static string ComputeHash(IReadOnlyList<ClipFormatData> formats)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[8];
        foreach (var format in formats.OrderBy(f => f.Format, StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(format.Format));
            BinaryPrimitives.WriteInt64LittleEndian(length, format.Data.LongLength);
            hash.AppendData(length);
            hash.AppendData(format.Data);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    /// <summary>Collapses whitespace to single spaces and cuts the text to <paramref name="maxLength"/> characters.</summary>
    public static string MakePreview(string text, int maxLength)
    {
        var builder = new StringBuilder(Math.Min(text.Length, maxLength + 1));
        var pendingSpace = false;
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(c);
            if (builder.Length > maxLength)
            {
                return builder.ToString(0, maxLength) + "…";
            }
        }

        return builder.ToString();
    }

    public static string MakeTitle(ClipSummary clip)
    {
        if (!string.IsNullOrWhiteSpace(clip.Description))
        {
            return MakePreview(clip.Description, 300);
        }

        switch (clip.Kind)
        {
            case ClipKind.Files:
                var paths = (clip.Text ?? string.Empty).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
                var names = paths.Select(p => Path.GetFileName(p.TrimEnd('\\')) is { Length: > 0 } n ? n : p);
                return paths.Length == 1
                    ? names.First()
                    : $"{paths.Length} files: " + MakePreview(string.Join(", ", names), 280);
            case ClipKind.Text:
                return MakePreview(clip.Text ?? string.Empty, 300);
            case ClipKind.Image:
                return clip.ImageWidth is int w && clip.ImageHeight is int h ? $"Image {w} × {h}" : "Image";
            default:
                return "(formatted content without text)";
        }
    }

    private static string DecodeUtf16(byte[] data)
    {
        var text = Encoding.Unicode.GetString(data, 0, data.Length & ~1);
        var end = text.IndexOf('\0');
        return end >= 0 ? text[..end] : text;
    }

    private static string DecodeAnsi(byte[] data)
    {
        var end = Array.IndexOf(data, (byte)0);
        return AnsiEncoding.GetString(data, 0, end >= 0 ? end : data.Length);
    }

    private static Encoding CreateAnsiEncoding()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Encoding.Latin1;
        }
    }

    private static bool TryGetPngSize(byte[] png, out (int Width, int Height) size)
    {
        // 8-byte signature, then the IHDR chunk: length(4) "IHDR"(4) width(4) height(4), big-endian.
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (png.Length < 24 || !png.AsSpan(0, 8).SequenceEqual(signature))
        {
            size = default;
            return false;
        }

        size = ((int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(16)), (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(20)));
        return size.Width > 0 && size.Height > 0;
    }
}
