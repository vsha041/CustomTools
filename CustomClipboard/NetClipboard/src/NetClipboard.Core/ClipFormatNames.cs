namespace NetClipboard.Core;

/// <summary>
/// Names used to store clipboard formats. Standard Win32 formats use their CF_ constant name;
/// registered formats use the name they are registered under.
/// </summary>
public static class ClipFormatNames
{
    public const string UnicodeText = "CF_UNICODETEXT";
    public const string Text = "CF_TEXT";
    public const string Rtf = "Rich Text Format";
    public const string Html = "HTML Format";
    public const string FileDrop = "CF_HDROP";
    public const string Dib = "CF_DIB";
    public const string Png = "PNG";

    /// <summary>The 7 formats Ditto saves by default.</summary>
    public static IReadOnlyList<string> Defaults { get; } =
        [UnicodeText, Text, Rtf, Html, FileDrop, Dib, Png];
}
