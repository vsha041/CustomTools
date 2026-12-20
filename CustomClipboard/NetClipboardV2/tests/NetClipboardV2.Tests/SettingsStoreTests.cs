using NetClipboardV2.Core;

namespace NetClipboardV2.Tests;

public class SettingsStoreTests
{
    private string _path = null!;

    [SetUp]
    public void SetUp() =>
        _path = Path.Combine(Path.GetTempPath(), "NetClipboardV2Tests", Guid.NewGuid().ToString("N"), "settings.json");

    [TearDown]
    public void TearDown()
    {
        var directory = Path.GetDirectoryName(_path)!;
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Test]
    public void Load_MissingFileGivesDefaults()
    {
        var settings = SettingsStore.Load(_path);

        Assert.Multiple(() =>
        {
            Assert.That(settings.MaxEntries, Is.EqualTo(1000));
            Assert.That(settings.ExpireEnabled, Is.False);
            Assert.That(settings.EffectiveExpireDays, Is.Null);
            Assert.That(settings.Hotkey, Is.EqualTo(new HotkeyBinding(HotkeyModifiers.Control, 0xC0)));
            Assert.That(settings.SearchMode, Is.EqualTo(SearchMode.Simple));
        });
    }

    [Test]
    public void SaveThenLoad_RoundTrips()
    {
        var saved = new AppSettings
        {
            Hotkey = new HotkeyBinding(HotkeyModifiers.Control | HotkeyModifiers.Shift, 0x56),
            MaxEntries = 250,
            ExpireEnabled = true,
            ExpireAfterDays = 14,
            SearchMode = SearchMode.Regex,
        };

        SettingsStore.Save(_path, saved);
        var loaded = SettingsStore.Load(_path);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Hotkey, Is.EqualTo(saved.Hotkey));
            Assert.That(loaded.MaxEntries, Is.EqualTo(250));
            Assert.That(loaded.EffectiveExpireDays, Is.EqualTo(14));
            Assert.That(loaded.SearchMode, Is.EqualTo(SearchMode.Regex));
        });
    }

    [Test]
    public void Load_CorruptFileGivesDefaults()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, "{ not json");

        Assert.That(SettingsStore.Load(_path).MaxEntries, Is.EqualTo(1000));
    }

    [Test]
    public void Load_ClampsOutOfRangeValues()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, """{ "MaxEntries": 5, "ExpireAfterDays": 0, "Hotkey": { "Modifiers": "Alt", "VirtualKey": 0 } }""");

        var settings = SettingsStore.Load(_path);

        Assert.Multiple(() =>
        {
            Assert.That(settings.MaxEntries, Is.EqualTo(AppSettings.MinMaxEntries));
            Assert.That(settings.ExpireAfterDays, Is.EqualTo(AppSettings.MinExpireDays));
            Assert.That(settings.Hotkey, Is.EqualTo(HotkeyBinding.Default));
        });
    }
}
