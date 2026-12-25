using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Threading;
using CustomJwt.Jwt;

namespace CustomJwt;

public partial class MainWindow : Window
{
    /// <summary>Far larger than any real token. Stops an accidental paste of a big file from freezing the window.</summary>
    private const int MaxTokenLength = 50_000;

    private const string Good = "StatusGoodBrush", Bad = "StatusBadBrush", Warning = "StatusWarningBrush", Neutral = "TextFillColorSecondaryBrush";

    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    private DecodedJwt? _token;
    private string _coloredText = "";
    private bool _isColoring;

    public MainWindow()
    {
        InitializeComponent();

        foreach (var algorithm in SignatureVerifier.Algorithms.Prepend("none"))
        {
            var item = new MenuItem { Header = algorithm };
            item.Click += (_, _) => ShowExample(algorithm);
            ExampleMenu.Items.Add(item);
        }

        ShowThemeName();
        ShowToken();

        // Keeps the expiry status right while the window stays open.
        _clock.Tick += (_, _) => ShowLifetime();
        _clock.Start();
        Closed += (_, _) => _clock.Stop();
        Loaded += (_, _) => TokenBox.Focus();
    }

    private string TokenText
    {
        get => new TextRange(TokenBox.Document.ContentStart, TokenBox.Document.ContentEnd).Text.TrimEnd('\r', '\n');
        set
        {
            ColorToken(value, value.Length);
            ShowToken();
        }
    }

    private void OnTokenChanged(object sender, TextChangedEventArgs e)
    {
        // WPF also raises this event when only colours change, such as on a theme switch. The text must not be
        // rebuilt then, because WPF is still walking through it.
        if (_isColoring || !IsInitialized || TokenText == _coloredText)
        {
            return;
        }

        var caret = new TextRange(TokenBox.Document.ContentStart, TokenBox.CaretPosition).Text.Length;
        ColorToken(TokenText, caret);
        ShowToken();
    }

    /// <summary>Pastes only the token itself: no formatting, line breaks or "Bearer" prefix.</summary>
    private void OnTokenPasting(object sender, DataObjectPastingEventArgs e)
    {
        var text = JwtDecoder.Normalize(e.DataObject.GetData(DataFormats.UnicodeText) as string ?? "");
        if (text.Length == 0)
        {
            e.CancelCommand();
        }
        else if (text.Length > MaxTokenLength)
        {
            e.CancelCommand();
            MessageBox.Show(this, $"That text is too long to be a token ({text.Length:N0} characters).", Title);
        }
        else
        {
            e.DataObject = new DataObject(DataFormats.UnicodeText, text);
            e.FormatToApply = DataFormats.UnicodeText;
        }
    }

    /// <summary>Rewrites the token with one colour per part and puts the caret back.</summary>
    private void ColorToken(string text, int caret)
    {
        var paragraph = new Paragraph();
        var parts = text.Split('.', 3);
        string[] brushes = ["TokenHeaderBrush", "TokenPayloadBrush", "TokenSignatureBrush"];
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0)
            {
                paragraph.Inlines.Add(new Run("."));
            }

            paragraph.Inlines.Add(JsonDocumentBuilder.Colored(parts[i], brushes[i]));
        }

        _coloredText = text;
        _isColoring = true;
        try
        {
            TokenBox.Document.Blocks.Clear();
            TokenBox.Document.Blocks.Add(paragraph);

            foreach (var run in paragraph.Inlines.OfType<Run>())
            {
                if (caret <= run.Text.Length)
                {
                    TokenBox.CaretPosition = run.ContentStart.GetPositionAtOffset(caret) ?? run.ContentEnd;
                    break;
                }

                caret -= run.Text.Length;
            }
        }
        finally
        {
            _isColoring = false;
        }
    }

    private void ShowToken()
    {
        var text = TokenText;
        _token = string.IsNullOrWhiteSpace(text) ? null : JwtDecoder.Decode(text);

        if (_token is null)
        {
            SetStatus(FormatStatus, Neutral, "Paste a JWT above to decode it.");
        }
        else if (_token.Error is not null)
        {
            SetStatus(FormatStatus, Bad, $"✗ {_token.Error}");
        }
        else
        {
            SetStatus(FormatStatus, Good, "✓ Decoded: the token is well formed.");
        }

        ShowJson(HeaderBox, _token?.Header);
        ShowJson(PayloadBox, _token?.Payload);
        HeaderClaims.ItemsSource = _token?.Header.Root is { } header ? Claims.DescribeHeader(header) : null;
        PayloadClaims.ItemsSource = _token?.Payload.Root is { } payload ? Claims.DescribePayload(payload, TimeZoneInfo.Local) : null;

        ShowLifetime();
        ShowSignature();
    }

    private static void ShowJson(RichTextBox box, JwtPart? part)
    {
        box.Document.Blocks.Clear();
        if (part?.Error is not null)
        {
            box.Document.Blocks.Add(new Paragraph(JsonDocumentBuilder.Colored(part.Error, Bad)));
        }
        else if (part is not null)
        {
            box.Document.Blocks.AddRange(JsonDocumentBuilder.Build(part.Json).ToList());
        }

        box.ScrollToHome();
    }

    private void ShowLifetime()
    {
        if (_token?.Payload.Root is not { } payload)
        {
            SetStatus(LifetimeText, Neutral, "");
            return;
        }

        var lifetime = TokenLifetime.Evaluate(payload, DateTimeOffset.UtcNow);
        var (brush, symbol) = lifetime.Status switch
        {
            LifetimeStatus.Active => (Good, "✓ "),
            LifetimeStatus.NoExpiry => (Neutral, ""),
            LifetimeStatus.NotYetValid => (Warning, "⚠ "),
            _ => (Bad, "✗ "),
        };
        SetStatus(LifetimeText, brush, symbol + lifetime.Message);
    }

    private void ShowSignature()
    {
        var algorithm = _token?.Algorithm;
        var usesSecret = SignatureVerifier.UsesSharedSecret(algorithm);
        KeyHeading.Text = usesSecret ? "Shared secret"
            : SignatureVerifier.Algorithms.Contains(algorithm) ? "Public key"
            : "Secret or public key";
        Base64Box.Visibility = usesSecret ? Visibility.Visible : Visibility.Collapsed;

        if (_token is null)
        {
            SetStatus(SignatureStatusText, Neutral, $"Used to check the signature. Accepts a shared secret, {KeyParser.AcceptedFormats}.");
            SetStatus(SignatureSummary, Neutral, "");
            SignatureNotes.Text = "";
            return;
        }

        var result = SignatureVerifier.Verify(_token, KeyBox.Text, Base64Box.IsChecked == true);
        var (brush, text, summary) = result.Status switch
        {
            SignatureStatus.Verified => (Good, $"✓ {result.Message}", "✓ Signature verified."),
            SignatureStatus.Invalid => (Bad, $"✗ {result.Message}", "✗ Invalid signature."),
            SignatureStatus.Unsigned => (Bad, $"✗ {result.Message}", "✗ Not signed."),
            SignatureStatus.KeyNeeded => (Neutral, result.Message, "Signature not checked: no key entered."),
            _ => (Warning, $"⚠ {result.Message}", "⚠ Signature could not be checked."),
        };
        SetStatus(SignatureStatusText, brush, text);
        SetStatus(SignatureSummary, brush, summary);
        SignatureNotes.Text = string.Join("\n", result.Notes);
    }

    private static void SetStatus(TextBlock block, string brushKey, string text)
    {
        block.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        block.Text = text;
    }

    private void OnKeyChanged(object sender, RoutedEventArgs e)
    {
        if (IsInitialized)
        {
            ShowSignature();
        }
    }

    private void OnExampleClick(object sender, RoutedEventArgs e)
    {
        ExampleMenu.PlacementTarget = ExampleButton;
        ExampleMenu.Placement = PlacementMode.Bottom;
        ExampleMenu.IsOpen = true;
    }

    private void ShowExample(string algorithm)
    {
        var sample = SampleToken.Create(algorithm, DateTimeOffset.UtcNow);
        Base64Box.IsChecked = false;
        KeyBox.Text = sample.Key;
        TokenText = sample.Token;
    }

    private void OnThemeClick(object sender, RoutedEventArgs e)
    {
        if (Application.Current is App app)
        {
            app.SetTheme(!app.IsDark);
            ShowThemeName();
        }
    }

    /// <summary>The button names the theme it switches to.</summary>
    private void ShowThemeName() => ThemeButton.Content = Application.Current is App { IsDark: true } ? "Light theme" : "Dark theme";

    private void OnClearTokenClick(object sender, RoutedEventArgs e)
    {
        TokenText = "";
        TokenBox.Focus();
    }

    private void OnClearKeyClick(object sender, RoutedEventArgs e)
    {
        KeyBox.Clear();
        KeyBox.Focus();
    }

    private void OnCopyTokenClick(object sender, RoutedEventArgs e) => Copy(TokenText);

    private void OnCopyHeaderClick(object sender, RoutedEventArgs e) => Copy(_token?.Header.Json);

    private void OnCopyPayloadClick(object sender, RoutedEventArgs e) => Copy(_token?.Payload.Json);

    private void OnCopyKeyClick(object sender, RoutedEventArgs e) => Copy(KeyBox.Text);

    private void Copy(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        try
        {
            Clipboard.SetDataObject(text, copy: true);
        }
        catch (ExternalException)
        {
            MessageBox.Show(this, "The clipboard is being used by another app. Try again.", Title);
        }
    }
}
