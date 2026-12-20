using System.Text.RegularExpressions;

namespace NetClipboard.Core;

public enum SearchMode
{
    /// <summary>Every word typed must appear somewhere in the clip, ignoring case.</summary>
    Simple = 0,

    /// <summary>The search box is a .NET regular expression, ignoring case.</summary>
    Regex = 1,
}

/// <summary>Filters the history list by the text typed in the search box.</summary>
public static class ClipSearch
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Builds a test for the query. Returns false with an error message when a regex doesn't parse.
    /// A blank query matches everything.
    /// </summary>
    public static bool TryCreateMatcher(string? query, SearchMode mode, out Func<ClipSummary, bool> matcher, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(query))
        {
            matcher = _ => true;
            return true;
        }

        if (mode == SearchMode.Simple)
        {
            var words = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            matcher = clip => words.All(word => Contains(clip.Text, word) || Contains(clip.Description, word));
            return true;
        }

        Regex regex;
        try
        {
            regex = new Regex(query, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
        }
        catch (ArgumentException ex)
        {
            matcher = _ => false;
            error = ex.Message;
            return false;
        }

        matcher = clip => IsMatch(regex, clip.Text) || IsMatch(regex, clip.Description);
        return true;
    }

    private static bool Contains(string? text, string word) =>
        text is not null && text.Contains(word, StringComparison.CurrentCultureIgnoreCase);

    private static bool IsMatch(Regex regex, string? text)
    {
        if (text is null)
        {
            return false;
        }

        try
        {
            return regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }
}
