using System.Windows.Media;
using NetClipboard.Core;

namespace NetClipboard.Views;

/// <summary>One row of the history list.</summary>
public sealed class ClipItem(ClipSummary summary, Func<ClipSummary, ImageSource?> loadThumbnail)
{
    private const int ToolTipLength = 1500;
    private ImageSource? _thumbnail;
    private bool _thumbnailLoaded;

    public ClipSummary Summary => summary;
    public long Id => summary.Id;
    public string Title => summary.Title;
    public bool CanPastePlainText => summary.CanPastePlainText;
    public bool HasThumbnail => summary.Thumbnail is not null;

    /// <summary>A short label for clips that aren't plain text, e.g. "Files".</summary>
    public string KindLabel => summary.Kind switch
    {
        ClipKind.Files => "Files",
        ClipKind.Image when summary.Thumbnail is null => "Image",
        ClipKind.Other => "Rich",
        _ => string.Empty,
    };

    public bool HasKindLabel => KindLabel.Length > 0;

    public ImageSource? Thumbnail
    {
        get
        {
            if (!_thumbnailLoaded)
            {
                _thumbnail = loadThumbnail(summary);
                _thumbnailLoaded = true;
            }

            return _thumbnail;
        }
    }

    public string ToolTipText
    {
        get
        {
            var body = summary.Text ?? summary.Title;
            if (body.Length > ToolTipLength)
            {
                body = body[..ToolTipLength] + "…";
            }

            if (!string.IsNullOrWhiteSpace(summary.Description) && summary.Text is not null)
            {
                body = summary.Description + "\n\n" + body;
            }

            return $"{body}\n\nCopied {summary.CreatedUtc.LocalDateTime:g} · last used {summary.LastUsedUtc.LocalDateTime:g}";
        }
    }
}
