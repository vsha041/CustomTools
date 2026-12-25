using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace CustomJwt.Tests;

/// <summary>Drives the real window without showing it.</summary>
[Apartment(ApartmentState.STA)]
public class WindowTests
{
    private App _app = null!;
    private MainWindow _window = null!;

    // WPF allows one Application per process.
    [OneTimeSetUp]
    public void StartApp()
    {
        _app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        _app.InitializeComponent();
        _app.SetTheme(dark: false);
    }

    [OneTimeTearDown]
    public void StopApp() => _app.Shutdown();

    [SetUp]
    public void Open() => _window = new MainWindow();

    [TearDown]
    public void Close() => _window.Close();

    private T Find<T>(string name) => (T)_window.FindName(name);

    private string Status(string name) => Find<TextBlock>(name).Text;

    private static string Text(RichTextBox box) => new TextRange(box.Document.ContentStart, box.Document.ContentEnd).Text.Trim();

    private void EnterToken(string token)
    {
        var box = Find<RichTextBox>("TokenBox");
        box.SelectAll();
        box.Selection.Text = token;
    }

    [Test]
    public void Decodes_and_verifies()
    {
        EnterToken(TestTokens.JwtIo);
        Assert.That(Status("SignatureSummary"), Does.Contain("not checked"));

        Find<TextBox>("KeyBox").Text = TestTokens.JwtIoSecret;

        Assert.Multiple(() =>
        {
            Assert.That(Text(Find<RichTextBox>("TokenBox")), Is.EqualTo(TestTokens.JwtIo));
            Assert.That(Text(Find<RichTextBox>("PayloadBox")), Does.Contain("John Doe"));
            Assert.That(Status("SignatureSummary"), Does.StartWith("✓"));
            Assert.That(Status("SignatureStatusText"), Does.Contain("HS256"));
            Assert.That(Find<ItemsControl>("PayloadClaims").Items, Has.Count.EqualTo(4));
        });

        Find<TextBox>("KeyBox").Text = "wrong";
        Assert.That(Status("SignatureSummary"), Does.StartWith("✗"));
    }

    [Test]
    public void Clearing_the_token_clears_the_results()
    {
        EnterToken(TestTokens.JwtIo);
        EnterToken("");

        Assert.Multiple(() =>
        {
            Assert.That(Text(Find<RichTextBox>("PayloadBox")), Is.Empty);
            Assert.That(Status("SignatureSummary"), Is.Empty);
            Assert.That(Find<ItemsControl>("PayloadClaims").Items, Is.Empty);
        });
    }

    [Test]
    public void Editing_keeps_the_caret_in_place()
    {
        EnterToken("aaa.bbb.ccc");
        var box = Find<RichTextBox>("TokenBox");
        box.CaretPosition = ((Paragraph)box.Document.Blocks.FirstBlock).Inlines.ElementAt(2).ContentStart;
        box.CaretPosition.InsertTextInRun("X");

        Assert.Multiple(() =>
        {
            Assert.That(Text(box), Is.EqualTo("aaa.Xbbb.ccc"));
            Assert.That(new TextRange(box.Document.ContentStart, box.CaretPosition).Text, Has.Length.InRange(4, 5));
        });
    }

    [Test]
    public void Switching_theme_keeps_the_token()
    {
        EnterToken(TestTokens.JwtIo);

        var button = Find<Button>("ThemeButton");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.That(button.Content, Is.EqualTo("Light theme"));
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.That(button.Content, Is.EqualTo("Dark theme"));

        Assert.That(Text(Find<RichTextBox>("TokenBox")), Is.EqualTo(TestTokens.JwtIo));
    }

    [Test]
    public void Pasting_keeps_only_the_token()
    {
        var data = new DataObject();
        data.SetText($"Authorization: Bearer {TestTokens.JwtIo.Insert(60, "\r\n")}\r\n", TextDataFormat.UnicodeText);
        data.SetText("<b>formatted</b>", TextDataFormat.Html);
        var paste = new DataObjectPastingEventArgs(data, false, DataFormats.Html);

        Find<RichTextBox>("TokenBox").RaiseEvent(paste);

        Assert.Multiple(() =>
        {
            Assert.That(paste.FormatToApply, Is.EqualTo(DataFormats.UnicodeText));
            Assert.That(paste.DataObject.GetData(DataFormats.UnicodeText), Is.EqualTo(TestTokens.JwtIo));
        });
    }
}
