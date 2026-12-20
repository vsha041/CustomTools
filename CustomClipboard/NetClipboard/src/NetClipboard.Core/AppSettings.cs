using System.Text.Json;
using System.Text.Json.Serialization;

namespace NetClipboard.Core;

/// <summary>Modifier keys for the global hotkey. Values match the Win32 MOD_ flags used by RegisterHotKey.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}

/// <summary>A global hotkey: modifier keys plus a Win32 virtual-key code.</summary>
public sealed record HotkeyBinding(HotkeyModifiers Modifiers, int VirtualKey)
{
    /// <summary>VK_OEM_3: the ` / ~ key on a US keyboard.</summary>
    public const int VirtualKeyBacktick = 0xC0;

    /// <summary>Ctrl+`, Ditto's default.</summary>
    public static HotkeyBinding Default { get; } = new(HotkeyModifiers.Control, VirtualKeyBacktick);
}

/// <summary>User settings, saved as JSON. "Run at startup" is not stored here: the Windows registry is its source of truth.</summary>
public sealed class AppSettings
{
    public const int DefaultMaxEntries = 1000;
    public const int MinMaxEntries = 10;
    public const int MaxMaxEntries = 100_000;
    public const int MinExpireDays = 1;
    public const int MaxExpireDays = 3650;

    public HotkeyBinding Hotkey { get; set; } = HotkeyBinding.Default;
    public int MaxEntries { get; set; } = DefaultMaxEntries;
    public bool ExpireEnabled { get; set; }
    public int ExpireAfterDays { get; set; } = 30;
    public SearchMode SearchMode { get; set; } = SearchMode.Simple;

    /// <summary>Days after which unused clips are deleted, or null when expiry is off.</summary>
    [JsonIgnore]
    public int? EffectiveExpireDays => ExpireEnabled ? ExpireAfterDays : null;

    /// <summary>Clamps values into their allowed ranges (for hand-edited or old settings files).</summary>
    public AppSettings Normalize()
    {
        MaxEntries = Math.Clamp(MaxEntries, MinMaxEntries, MaxMaxEntries);
        ExpireAfterDays = Math.Clamp(ExpireAfterDays, MinExpireDays, MaxExpireDays);
        if (Hotkey is null || Hotkey.VirtualKey <= 0 || Hotkey.VirtualKey > 0xFE)
        {
            Hotkey = HotkeyBinding.Default;
        }

        if (!Enum.IsDefined(SearchMode))
        {
            SearchMode = SearchMode.Simple;
        }

        return this;
    }

    public AppSettings Clone() => new()
    {
        Hotkey = Hotkey,
        MaxEntries = MaxEntries,
        ExpireEnabled = ExpireEnabled,
        ExpireAfterDays = ExpireAfterDays,
        SearchMode = SearchMode,
    };
}

/// <summary>Loads and saves <see cref="AppSettings"/> as a JSON file.</summary>
public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Reads the settings file. A missing or unreadable file gives the defaults.</summary>
    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options);
                if (settings is not null)
                {
                    return settings.Normalize();
                }
            }
        }
        catch (JsonException)
        {
            // Fall back to defaults; the next save rewrites the file.
        }

        return new AppSettings();
    }

    /// <summary>Writes the settings to a temporary file first, then replaces the old file.</summary>
    public static void Save(string path, AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, path, overwrite: true);
    }
}
