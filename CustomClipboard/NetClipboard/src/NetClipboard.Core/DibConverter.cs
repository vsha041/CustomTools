using System.Buffers.Binary;

namespace NetClipboard.Core;

/// <summary>Helpers for CF_DIB data (a BITMAPINFOHEADER followed by pixels, without a file header).</summary>
public static class DibConverter
{
    private const int FileHeaderSize = 14;
    private const uint BiBitFields = 3;

    public static bool TryGetSize(byte[] dib, out (int Width, int Height) size)
    {
        size = default;
        if (dib.Length < 40)
        {
            return false;
        }

        var width = BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(4));
        var height = BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(8));
        if (width <= 0 || height == 0 || height == int.MinValue)
        {
            return false;
        }

        size = (width, Math.Abs(height));
        return true;
    }

    /// <summary>
    /// Adds a BITMAPFILEHEADER so the DIB can be read by normal .bmp decoders.
    /// Returns null if the data doesn't look like a DIB.
    /// </summary>
    public static byte[]? ToBmpFile(byte[] dib)
    {
        if (dib.Length < 40)
        {
            return null;
        }

        var headerSize = BinaryPrimitives.ReadUInt32LittleEndian(dib);
        if (headerSize < 40 || headerSize > dib.Length)
        {
            return null;
        }

        var bitCount = BinaryPrimitives.ReadUInt16LittleEndian(dib.AsSpan(14));
        var compression = BinaryPrimitives.ReadUInt32LittleEndian(dib.AsSpan(16));
        var colorsUsed = BinaryPrimitives.ReadUInt32LittleEndian(dib.AsSpan(32));

        long colorTableSize = colorsUsed > 0 ? colorsUsed * 4L : bitCount <= 8 ? (1L << bitCount) * 4 : 0;
        long masksSize = compression == BiBitFields && headerSize == 40 ? 12 : 0;
        var pixelOffset = FileHeaderSize + headerSize + masksSize + colorTableSize;
        if (pixelOffset > FileHeaderSize + (long)dib.Length)
        {
            return null;
        }

        var bmp = new byte[FileHeaderSize + dib.Length];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(2), (uint)bmp.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(bmp.AsSpan(10), (uint)pixelOffset);
        dib.CopyTo(bmp, FileHeaderSize);
        return bmp;
    }
}
