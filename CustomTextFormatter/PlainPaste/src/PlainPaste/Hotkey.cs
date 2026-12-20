using System.Diagnostics.CodeAnalysis;

namespace PlainPaste;

/// <summary>Values match the MOD_* flags of RegisterHotKey.</summary>
[Flags]
internal enum Modifiers
{
    None = 0,
    Alt = 1,
    Ctrl = 2,
    Shift = 4,
    Win = 8,
}

/// <summary>A key plus the modifiers held with it. Written as text such as "Ctrl+Shift+V".</summary>
internal readonly record struct Hotkey(Modifiers Modifiers, Keys Key)
{
    public static readonly Hotkey Default = new(Modifiers.Win, Keys.V);

    public override string ToString()
    {
        var parts = new List<string>(5);
        if (Modifiers.HasFlag(Modifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(Modifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(Modifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(Modifiers.Win)) parts.Add("Win");
        parts.Add(KeyNames.NameOf(Key) ?? $"0x{(int)Key:X2}");
        return string.Join('+', parts);
    }

    public static bool TryParse([NotNullWhen(true)] string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        var modifiers = Modifiers.None;
        foreach (var part in parts[..^1])
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl": modifiers |= Modifiers.Ctrl; break;
                case "alt": modifiers |= Modifiers.Alt; break;
                case "shift": modifiers |= Modifiers.Shift; break;
                case "win": modifiers |= Modifiers.Win; break;
                default: return false;
            }
        }

        if (KeyNames.KeyOf(parts[^1]) is not { } key) return false;
        hotkey = new Hotkey(modifiers, key);
        return true;
    }
}

/// <summary>The keys that can be part of a hotkey, in the order the options window lists them.</summary>
internal static class KeyNames
{
    public static IReadOnlyList<(Keys Key, string Name)> All { get; } = Build();

    private static readonly Dictionary<Keys, string> Names = All.ToDictionary(k => k.Key, k => k.Name);

    private static readonly Dictionary<string, Keys> ByName =
        All.ToDictionary(k => k.Name, k => k.Key, StringComparer.OrdinalIgnoreCase);

    public static string? NameOf(Keys key) => Names.GetValueOrDefault(key);

    public static Keys? KeyOf(string name) => ByName.TryGetValue(name, out var key) ? key : null;

    // No name may contain '+', because that separates the parts of a written hotkey.
    private static List<(Keys, string)> Build()
    {
        var keys = new List<(Keys, string)>();
        for (var k = Keys.A; k <= Keys.Z; k++) keys.Add((k, k.ToString()));
        for (var k = Keys.D0; k <= Keys.D9; k++) keys.Add((k, ((char)k).ToString()));
        for (var k = Keys.F1; k <= Keys.F24; k++) keys.Add((k, k.ToString()));
        keys.AddRange(
        [
            (Keys.Space, "Space"), (Keys.Enter, "Enter"), (Keys.Tab, "Tab"), (Keys.Back, "Backspace"),
            (Keys.Escape, "Esc"), (Keys.Insert, "Insert"), (Keys.Delete, "Delete"), (Keys.Home, "Home"),
            (Keys.End, "End"), (Keys.PageUp, "Page Up"), (Keys.PageDown, "Page Down"), (Keys.Up, "Up"),
            (Keys.Down, "Down"), (Keys.Left, "Left"), (Keys.Right, "Right"), (Keys.Pause, "Pause"),
            (Keys.Scroll, "Scroll Lock"),
            // US-layout names; other layouts print different symbols on these keys.
            (Keys.Oemtilde, "`"), (Keys.OemMinus, "-"), (Keys.Oemplus, "="), (Keys.OemOpenBrackets, "["),
            (Keys.OemCloseBrackets, "]"), (Keys.OemPipe, "\\"), (Keys.OemSemicolon, ";"), (Keys.OemQuotes, "'"),
            (Keys.Oemcomma, ","), (Keys.OemPeriod, "."), (Keys.OemQuestion, "/"), (Keys.OemBackslash, "OEM 102"),
        ]);
        for (var k = Keys.NumPad0; k <= Keys.NumPad9; k++) keys.Add((k, $"Num {k - Keys.NumPad0}"));
        keys.AddRange(
        [
            (Keys.Multiply, "Num Multiply"), (Keys.Add, "Num Add"), (Keys.Subtract, "Num Subtract"),
            (Keys.Decimal, "Num Decimal"), (Keys.Divide, "Num Divide"),
            (Keys.BrowserBack, "Browser Back"), (Keys.BrowserForward, "Browser Forward"),
            (Keys.BrowserRefresh, "Browser Refresh"), (Keys.BrowserStop, "Browser Stop"),
            (Keys.BrowserSearch, "Browser Search"), (Keys.BrowserFavorites, "Browser Favorites"),
            (Keys.BrowserHome, "Browser Home"), (Keys.VolumeMute, "Volume Mute"),
            (Keys.VolumeDown, "Volume Down"), (Keys.VolumeUp, "Volume Up"),
            (Keys.MediaNextTrack, "Next Track"), (Keys.MediaPreviousTrack, "Previous Track"),
            (Keys.MediaStop, "Stop Media"), (Keys.MediaPlayPause, "Play/Pause"),
            (Keys.LaunchMail, "Launch Mail"), (Keys.SelectMedia, "Select Media"),
            (Keys.LaunchApplication1, "Launch App 1"), (Keys.LaunchApplication2, "Launch App 2"),
        ]);
        return keys;
    }
}
