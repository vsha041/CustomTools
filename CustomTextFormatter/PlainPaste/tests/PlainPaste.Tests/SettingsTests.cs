using Microsoft.Win32;

namespace PlainPaste.Tests;

public class SettingsTests
{
    private string _folder = "";
    private SettingsStore _store = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "PlainPaste.Tests." + Guid.NewGuid().ToString("N"));
        _store = new SettingsStore(_folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public void SettingsSurviveSavingAndLoading()
    {
        var settings = new Settings
        {
            Hotkey = new Hotkey(Modifiers.Ctrl | Modifiers.Alt, Keys.OemPipe),
            Paste = false,
            Sound = false,
            PasteTiming = PasteTiming.Immediate,
            ResetHook = true,
            WelcomeShown = true,
        };
        _store.Save(settings);
        Assert.That(_store.Load(), Is.EqualTo(settings));
    }

    [Test]
    public void AMissingFileGivesTheDefaults() => Assert.That(_store.Load(), Is.EqualTo(new Settings()));

    [TestCase("")]
    [TestCase("null")]
    [TestCase("{ not json")]
    [TestCase("""{ "Hotkey": 5 }""")]
    [TestCase("""{ "Hotkey": "Ctrl+Banana" }""")]
    [TestCase("""{ "Hotkey": "Ctrl+V" }""")]
    public void ADamagedFileGivesTheDefaults(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_store.FilePath, content);
        Assert.That(_store.Load(), Is.EqualTo(new Settings()));
    }

    [Test]
    public void DeletingKeepsFilesThatAreNotOurs()
    {
        _store.Save(new Settings());
        var other = Path.Combine(_folder, "other.txt");
        File.WriteAllText(other, "keep");
        _store.Delete();
        Assert.That(File.Exists(_store.FilePath), Is.False);
        Assert.That(File.Exists(other), Is.True);

        File.Delete(other);
        _store.Delete();
        Assert.That(Directory.Exists(_folder), Is.False);
    }
}

public class StartupEntryTests
{
    private const string Root = @"Software\PlainPaste.Tests";
    private readonly StartupEntry _entry = new("\"C:\\Apps\\PlainPaste.exe\"", Root);

    [TearDown]
    public void TearDown() => Registry.CurrentUser.DeleteSubKeyTree(Root, throwOnMissingSubKey: false);

    [Test]
    public void CanBeSwitchedOnAndOff()
    {
        Assert.That(_entry.IsEnabled, Is.False);
        _entry.Disable(); // Nothing there yet, which is fine.
        _entry.Enable();
        Assert.That(_entry.IsEnabled, Is.True);
        _entry.Disable();
        Assert.That(_entry.IsEnabled, Is.False);
    }

    [Test]
    public void AnEntryForAnotherCopyDoesNotCount()
    {
        new StartupEntry("\"C:\\Old\\PlainPaste.exe\"", Root).Enable();
        Assert.That(_entry.IsEnabled, Is.False);
    }

    [TestCase(3, false)]
    [TestCase(2, true)]
    public void RespectsTheSwitchInTaskManager(byte state, bool enabled)
    {
        _entry.Enable();
        using (var key = Registry.CurrentUser.CreateSubKey(Root + @"\Explorer\StartupApproved\Run"))
        {
            key.SetValue("PlainPaste", new byte[] { state, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
        }
        Assert.That(_entry.IsEnabled, Is.EqualTo(enabled));
        Assert.That(_entry.IsTurnedOffInWindows, Is.EqualTo(!enabled));
    }
}

public class CommandLineTests
{
    [TestCase("/c", true, false, false)]
    [TestCase("-P", true, true, false)]
    [TestCase("--s", true, false, true)]
    public void PasteAndSoundImplyConvert(string arg, bool convert, bool paste, bool sound)
    {
        var command = CommandLine.Parse([arg]);
        Assert.That((command.Convert, command.Paste, command.Sound), Is.EqualTo((convert, paste, sound)));
    }

    [Test]
    public void NoOptionsStartsTheTrayApp() => Assert.That(CommandLine.Parse([]), Is.EqualTo(new CommandLine()));

    [TestCase("/z")]
    [TestCase("c")]
    public void UnknownOptionsAreReported(string arg) =>
        Assert.That(CommandLine.Parse(["/n", arg]).Unknown, Is.EqualTo(arg));
}
