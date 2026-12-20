namespace PlainPaste;

internal static class AppIcon
{
    public static Icon Load(Size size)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream("app.ico")!;
        return new Icon(stream, size);
    }

    /// <summary>The icon turning once around its middle, shown after a conversion.</summary>
    public static Icon[] CreateSpin(Icon icon) =>
        [.. new[] { 0.7, 0.35, 0.1, 0.35, 0.7 }.Select(width => Squeeze(icon, width))];

    private static Icon Squeeze(Icon icon, double factor)
    {
        using var source = icon.ToBitmap();
        using var target = new Bitmap(icon.Width, icon.Height);
        using (var graphics = Graphics.FromImage(target))
        {
            var width = Math.Max(1, (int)Math.Round(icon.Width * factor));
            graphics.DrawImage(source, (icon.Width - width) / 2, 0, width, icon.Height);
        }

        // FromHandle doesn't own the handle. The copy does, so the original can be freed here.
        var handle = target.GetHicon();
        try
        {
            using var unowned = Icon.FromHandle(handle);
            return (Icon)unowned.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(handle);
        }
    }
}
