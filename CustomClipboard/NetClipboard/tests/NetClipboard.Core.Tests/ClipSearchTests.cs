using NetClipboard.Core;

namespace NetClipboard.Core.Tests;

public class ClipSearchTests
{
    private static readonly ClipSummary Invoice = new() { Kind = ClipKind.Text, Text = "Invoice 2026-001 for ACME Ltd" };
    private static readonly ClipSummary Noted = new() { Kind = ClipKind.Image, Description = "Team photo" };

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void BlankQuery_MatchesEverything(string? query)
    {
        Assert.That(ClipSearch.TryCreateMatcher(query, SearchMode.Regex, out var match, out _), Is.True);
        Assert.That(match(Invoice) && match(Noted), Is.True);
    }

    [Test]
    public void Simple_AllWordsMustAppearIgnoringCase()
    {
        ClipSearch.TryCreateMatcher("acme invoice", SearchMode.Simple, out var match, out _);
        Assert.That(match(Invoice), Is.True);

        ClipSearch.TryCreateMatcher("acme banana", SearchMode.Simple, out match, out _);
        Assert.That(match(Invoice), Is.False);
    }

    [Test]
    public void Simple_SearchesDescription()
    {
        ClipSearch.TryCreateMatcher("photo", SearchMode.Simple, out var match, out _);

        Assert.That(match(Noted), Is.True);
        Assert.That(match(Invoice), Is.False);
    }

    [Test]
    public void Simple_TreatsRegexCharactersLiterally()
    {
        ClipSearch.TryCreateMatcher("2026-001", SearchMode.Simple, out var match, out _);
        Assert.That(match(Invoice), Is.True);

        ClipSearch.TryCreateMatcher("20.6", SearchMode.Simple, out match, out _);
        Assert.That(match(Invoice), Is.False);
    }

    [Test]
    public void Regex_MatchesIgnoringCase()
    {
        Assert.That(ClipSearch.TryCreateMatcher(@"invoice \d{4}-\d+", SearchMode.Regex, out var match, out _), Is.True);
        Assert.That(match(Invoice), Is.True);
    }

    [Test]
    public void Regex_InvalidPatternReportsErrorAndMatchesNothing()
    {
        var ok = ClipSearch.TryCreateMatcher("([", SearchMode.Regex, out var match, out var error);

        Assert.That(ok, Is.False);
        Assert.That(error, Is.Not.Null.And.Not.Empty);
        Assert.That(match(Invoice), Is.False);
    }
}
