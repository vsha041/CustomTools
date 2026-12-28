namespace PlainPaste.Tests;

[Apartment(ApartmentState.STA)]
public class OptionsFormTests
{
    private static OptionsForm Create(Settings settings, bool free = true, Action<bool>? suspend = null) =>
        new(settings, _ => free, suspend ?? (_ => { }), _ => { });

    [Test]
    public void ShowsTheSettingsItWasGiven()
    {
        var changed = new Settings
        {
            Hotkey = new Hotkey(Modifiers.Alt | Modifiers.Win, Keys.F9),
            Paste = false, PasteTiming = PasteTiming.Immediate, WelcomeShown = true,
        };
        foreach (var settings in new[] { new Settings(), changed })
        {
            using var form = Create(settings);
            Assert.That(form.SelectedSettings, Is.EqualTo(settings));
        }
    }

    [TestCase(true, "Win+Y is available.")]
    [TestCase(false, "already uses Win+Y")]
    public void SaysWhetherTheHotkeyIsAvailable(bool free, string expected)
    {
        using var form = Create(new Settings(), free);
        Assert.That(form.InfoText, Does.Contain(expected));
    }

    [Test]
    public void CapturesThePressedHotkey()
    {
        var suspended = new List<bool>();
        using var form = Create(new Settings(), suspend: suspended.Add);
        Assert.That(form.CaptureKey(Keys.Control | Keys.F9), Is.False, "not capturing yet");

        form.ToggleCapture();
        Assert.That(form.CaptureKey(Keys.Control | Keys.ControlKey), Is.True);
        Assert.That(form.IsCapturing, Is.True, "a modifier alone is not a hotkey");
        Assert.That(form.CaptureKey(Keys.Control | Keys.Alt | Keys.F9), Is.True);

        Assert.That(form.IsCapturing, Is.False);
        Assert.That(form.SelectedSettings.Hotkey, Is.EqualTo(new Hotkey(Modifiers.Ctrl | Modifiers.Alt, Keys.F9)));
        Assert.That(suspended, Is.EqualTo(new[] { true, false }));
    }

    [TestCase(Keys.Escape, "available")]
    [TestCase(Keys.Apps, "can't be used")]
    public void EscAndUnsupportedKeysKeepTheOldHotkey(Keys pressed, string expected)
    {
        using var form = Create(new Settings());
        form.ToggleCapture();
        Assert.That(form.CaptureKey(pressed), Is.True);
        Assert.That(form.IsCapturing, Is.False);
        Assert.That(form.SelectedSettings.Hotkey, Is.EqualTo(Hotkey.Default));
        Assert.That(form.InfoText, Does.Contain(expected));
    }
}
