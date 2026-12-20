using System.Text.Json;
using System.Text.Json.Serialization;

namespace PlainPaste;

internal enum PasteTiming
{
    /// <summary>Wait for the Windows key to be let go when it is part of the hotkey, otherwise paste at once.</summary>
    Reliable,

    /// <summary>Always paste at once, even while the Windows key is still held.</summary>
    Immediate,
}

internal sealed record Settings
{
    [JsonConverter(typeof(HotkeyConverter))]
    public Hotkey Hotkey { get; init; } = Hotkey.Default;
    public bool Paste { get; init; } = true;
    public bool Sound { get; init; } = true;
    public PasteTiming PasteTiming { get; init; } = PasteTiming.Reliable;
    public bool ResetHook { get; init; }
    public bool WelcomeShown { get; init; }

    private sealed class HotkeyConverter : JsonConverter<Hotkey>
    {
        public override Hotkey Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
            Hotkey.TryParse(reader.GetString(), out var hotkey) && HotkeyRules.BlockReason(hotkey) is null
                ? hotkey
                : Hotkey.Default;

        public override void Write(Utf8JsonWriter writer, Hotkey value, JsonSerializerOptions options) =>
            writer.WriteStringValue(value.ToString());
    }
}

/// <summary>Keeps the settings in one JSON file inside the user's own profile.</summary>
internal sealed class SettingsStore(string folder)
{
    /// <summary>Set this environment variable to keep the settings somewhere else.</summary>
    public const string FolderVariable = "PLAINPASTE_DATA";

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        // Write "+" as itself, so the hotkey stays readable in the file.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string FilePath { get; } = Path.Combine(folder, "settings.json");

    public static SettingsStore ForCurrentUser()
    {
        var custom = Environment.GetEnvironmentVariable(FolderVariable);
        return new SettingsStore(string.IsNullOrWhiteSpace(custom)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PlainPaste")
            : custom);
    }

    /// <summary>A missing or damaged file gives the defaults, so the app always starts.</summary>
    public Settings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) ?? new Settings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException
            or InvalidOperationException)
        {
            return new Settings();
        }
    }

    public void Save(Settings settings)
    {
        Directory.CreateDirectory(folder);
        // Write beside the file and swap, so a crash halfway can't leave a damaged file.
        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Json));
        File.Move(temp, FilePath, overwrite: true);
    }

    public void Delete()
    {
        if (!Directory.Exists(folder)) return;
        File.Delete(FilePath);
        File.Delete(FilePath + ".tmp");
        if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
    }
}
