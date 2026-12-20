using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using NetClipboard.Core;

namespace NetClipboard.Services;

/// <summary>Makes the small PNG preview stored with image clips, and turns stored previews back into images.</summary>
internal static class ThumbnailFactory
{
    private const double MaxWidth = 240;
    private const double MaxHeight = 120;

    public static byte[]? Create(IReadOnlyList<ClipFormatData> formats)
    {
        var source = ClipContent.Find(formats, ClipFormatNames.Png)?.Data;
        if (source is null && ClipContent.Find(formats, ClipFormatNames.Dib) is { } dib)
        {
            source = DibConverter.ToBmpFile(dib.Data);
        }

        if (source is null)
        {
            return null;
        }

        try
        {
            using var input = new MemoryStream(source);
            var frame = BitmapDecoder.Create(input, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            var scale = Math.Min(1.0, Math.Min(MaxWidth / frame.PixelWidth, MaxHeight / frame.PixelHeight));
            BitmapSource scaled = scale < 1.0 ? new TransformedBitmap(frame, new ScaleTransform(scale, scale)) : frame;

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(scaled));
            using var output = new MemoryStream();
            encoder.Save(output);
            return output.ToArray();
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException or OverflowException)
        {
            Log.Error("Couldn't make an image preview", ex);
            return null;
        }
    }

    public static ImageSource? Load(byte[]? png)
    {
        if (png is null)
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(png);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex) when (ex is NotSupportedException or FileFormatException)
        {
            return null;
        }
    }
}
