using System.Buffers.Binary;
using System.Text;
using NetClipboard.Core;

namespace NetClipboard.Core.Tests;

/// <summary>Builds clipboard format bytes the way Windows would hand them to the app.</summary>
internal static class TestData
{
    public static ClipFormatData UnicodeText(string text) =>
        new(ClipFormatNames.UnicodeText, Encoding.Unicode.GetBytes(text + "\0"));

    public static ClipFormatData AnsiText(string text) =>
        new(ClipFormatNames.Text, Encoding.ASCII.GetBytes(text + "\0"));

    public static ClipFormatData Rtf(string rtf) =>
        new(ClipFormatNames.Rtf, Encoding.ASCII.GetBytes(rtf + "\0"));

    public static ClipFormatData FileDrop(params string[] paths)
    {
        var list = Encoding.Unicode.GetBytes(string.Concat(paths.Select(p => p + "\0")) + "\0");
        var data = new byte[20 + list.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(data, 20); // pFiles
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(16), 1); // fWide
        list.CopyTo(data, 20);
        return new ClipFormatData(ClipFormatNames.FileDrop, data);
    }

    public static ClipFormatData Png(int width, int height)
    {
        var data = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(data, 0);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(8), 13);
        Encoding.ASCII.GetBytes("IHDR").CopyTo(data, 12);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(16), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(20), (uint)height);
        return new ClipFormatData(ClipFormatNames.Png, data);
    }

    /// <summary>A 24-bit bottom-up DIB with a 40-byte BITMAPINFOHEADER.</summary>
    public static byte[] Dib(int width, int height, ushort bitCount = 24, uint colorsUsed = 0, uint compression = 0)
    {
        var stride = ((width * bitCount + 31) / 32) * 4;
        var colorTable = colorsUsed > 0 ? (int)colorsUsed * 4 : bitCount <= 8 ? (1 << bitCount) * 4 : 0;
        var masks = compression == 3 ? 12 : 0;
        var data = new byte[40 + masks + colorTable + stride * Math.Abs(height)]; // negative height = top-down DIB
        BinaryPrimitives.WriteUInt32LittleEndian(data, 40);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), height);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(14), bitCount);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(16), compression);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(32), colorsUsed);
        return data;
    }
}

/// <summary>A clock the tests can move forward.</summary>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = start;

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan by) => Now += by;
}
