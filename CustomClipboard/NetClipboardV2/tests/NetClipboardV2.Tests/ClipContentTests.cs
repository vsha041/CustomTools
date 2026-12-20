using NetClipboardV2.Core;

namespace NetClipboardV2.Tests;

public class ClipContentTests
{
    [Test]
    public void GetText_PrefersUnicodeAndStopsAtNull()
    {
        var formats = new[] { TestData.AnsiText("ansi"), TestData.UnicodeText("héllo wörld") };

        Assert.That(ClipContent.GetText(formats), Is.EqualTo("héllo wörld"));
    }

    [Test]
    public void GetText_FallsBackToAnsi()
    {
        Assert.That(ClipContent.GetText([TestData.AnsiText("plain ansi")]), Is.EqualTo("plain ansi"));
    }

    [Test]
    public void GetText_ReturnsNullWithoutText()
    {
        Assert.That(ClipContent.GetText([TestData.Png(10, 10)]), Is.Null);
    }

    [Test]
    public void GetFilePaths_ReadsWideDropFiles()
    {
        var drop = TestData.FileDrop(@"C:\a\one.txt", @"D:\two folder\two.png");

        Assert.That(ClipContent.GetFilePaths(drop.Data), Is.EqualTo(new[] { @"C:\a\one.txt", @"D:\two folder\two.png" }));
    }

    [Test]
    public void GetFilePaths_ToleratesGarbage()
    {
        Assert.That(ClipContent.GetFilePaths(new byte[] { 1, 2, 3 }), Is.Empty);
        Assert.That(ClipContent.GetFilePaths(new byte[40]), Is.Empty);
    }

    [Test]
    public void GetImageSize_ReadsPngThenDib()
    {
        Assert.That(ClipContent.GetImageSize([TestData.Png(640, 480)]), Is.EqualTo((640, 480)));
        Assert.That(ClipContent.GetImageSize([new ClipFormatData(ClipFormatNames.Dib, TestData.Dib(3, -5))]), Is.EqualTo((3, 5)));
        Assert.That(ClipContent.GetImageSize([TestData.UnicodeText("x")]), Is.Null);
    }

    [Test]
    public void GetKind_FilesBeatTextAndTextBeatsImage()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ClipContent.GetKind([TestData.FileDrop(@"C:\x.txt"), TestData.UnicodeText("x")]), Is.EqualTo(ClipKind.Files));
            Assert.That(ClipContent.GetKind([TestData.UnicodeText("cell"), TestData.Png(5, 5)]), Is.EqualTo(ClipKind.Text));
            Assert.That(ClipContent.GetKind([TestData.Png(5, 5)]), Is.EqualTo(ClipKind.Image));
            Assert.That(ClipContent.GetKind([TestData.UnicodeText("  "), TestData.Rtf("{\\rtf1}")]), Is.EqualTo(ClipKind.Other));
        });
    }

    [Test]
    public void GetPlainText_UsesTextForFormattedClips()
    {
        var formats = new[] { TestData.Rtf(@"{\rtf1 \b bold\b0}"), TestData.UnicodeText("bold") };

        Assert.That(ClipContent.GetPlainText(formats), Is.EqualTo("bold"));
    }

    [Test]
    public void GetPlainText_UsesFilePathsOnePerLine()
    {
        var formats = new[] { TestData.FileDrop(@"C:\a.txt", @"C:\b.txt") };

        Assert.That(ClipContent.GetPlainText(formats), Is.EqualTo("C:\\a.txt\r\nC:\\b.txt"));
    }

    [Test]
    public void GetPlainText_IsNullForImages()
    {
        Assert.That(ClipContent.GetPlainText([TestData.Png(5, 5)]), Is.Null);
    }

    [Test]
    public void ComputeHash_IgnoresFormatOrderButNotContent()
    {
        var a = new[] { TestData.UnicodeText("x"), TestData.Rtf("r") };
        var b = new[] { TestData.Rtf("r"), TestData.UnicodeText("x") };
        var c = new[] { TestData.UnicodeText("y"), TestData.Rtf("r") };

        Assert.That(ClipContent.ComputeHash(a), Is.EqualTo(ClipContent.ComputeHash(b)));
        Assert.That(ClipContent.ComputeHash(a), Is.Not.EqualTo(ClipContent.ComputeHash(c)));
    }

    [TestCase("  hello \r\n\t world  ", 50, "hello world")]
    [TestCase("abcdef", 3, "abc…")]
    [TestCase("abc", 3, "abc")]
    [TestCase("", 3, "")]
    public void MakePreview_CollapsesWhitespaceAndTruncates(string input, int max, string expected)
    {
        Assert.That(ClipContent.MakePreview(input, max), Is.EqualTo(expected));
    }

    [Test]
    public void MakeTitle_UsesDescriptionThenKind()
    {
        Assert.Multiple(() =>
        {
            Assert.That(new ClipSummary { Kind = ClipKind.Text, Text = "text", Description = "my note" }.Title, Is.EqualTo("my note"));
            Assert.That(new ClipSummary { Kind = ClipKind.Image, ImageWidth = 20, ImageHeight = 10 }.Title, Is.EqualTo("Image 20 × 10"));
            Assert.That(new ClipSummary { Kind = ClipKind.Files, Text = @"C:\dir\one.txt" }.Title, Is.EqualTo("one.txt"));
            Assert.That(new ClipSummary { Kind = ClipKind.Files, Text = "C:\\a.txt\r\nC:\\b.txt" }.Title, Is.EqualTo("2 files: a.txt, b.txt"));
        });
    }

    [Test]
    public void CanPastePlainText_FalseForImages()
    {
        Assert.That(new ClipSummary { Kind = ClipKind.Image }.CanPastePlainText, Is.False);
        Assert.That(new ClipSummary { Kind = ClipKind.Text, Text = "x" }.CanPastePlainText, Is.True);
    }

    [Test]
    public void OfferActualText_OnlyForTextWithOtherFormats()
    {
        Assert.Multiple(() =>
        {
            // Text plus formatting, files or an image: "Actual Text" pastes something different.
            Assert.That(new ClipSummary { Kind = ClipKind.Text, Text = "x", HasOtherFormats = true }.OfferActualText, Is.True);
            // Plain text only: the default paste is already the original.
            Assert.That(new ClipSummary { Kind = ClipKind.Text, Text = "x", HasOtherFormats = false }.OfferActualText, Is.False);
            // No text (an image): the default paste already pastes the original.
            Assert.That(new ClipSummary { Kind = ClipKind.Image, HasOtherFormats = true }.OfferActualText, Is.False);
        });
    }
}
