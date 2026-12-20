namespace NetClipboard.Core;

/// <summary>The raw bytes of one clipboard format, exactly as Windows returned them.</summary>
public sealed record ClipFormatData(string Format, byte[] Data);

/// <summary>What a clip mainly contains; decides its preview and whether plain-text paste is possible.</summary>
public enum ClipKind
{
    Text = 0,
    Files = 1,
    Image = 2,
    Other = 3,
}

/// <summary>Result of adding a clip: the clip's id, and whether it was new or an existing duplicate moved to the top.</summary>
public readonly record struct AddResult(long Id, bool IsNew);

/// <summary>A clip as shown in the history list (without its format data).</summary>
public sealed class ClipSummary
{
    public long Id { get; init; }
    public ClipKind Kind { get; init; }

    /// <summary>The clip's plain text: its text, or its file paths one per line. Null for images.</summary>
    public string? Text { get; init; }

    /// <summary>A description the user typed. When set, it is shown instead of the text.</summary>
    public string? Description { get; init; }

    public int? ImageWidth { get; init; }
    public int? ImageHeight { get; init; }

    /// <summary>A small PNG preview for image clips, made by the app when the clip was captured.</summary>
    public byte[]? Thumbnail { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset LastUsedUtc { get; init; }

    /// <summary>True when the clip can be pasted as unformatted text (it has text or file paths).</summary>
    public bool CanPastePlainText => !string.IsNullOrEmpty(Text);

    /// <summary>The one-line title shown in the list.</summary>
    public string Title => ClipContent.MakeTitle(this);
}
