namespace PlainPaste;

/// <summary>Says which hotkeys can't work, and which ones are likely to annoy.</summary>
internal static class HotkeyRules
{
    /// <summary>Why the hotkey can't be used at all, or null when it can.</summary>
    public static string? BlockReason(Hotkey hotkey)
    {
        if (KeyNames.NameOf(hotkey.Key) is null) return "Choose a key.";
        return hotkey.ToString() switch
        {
            "Ctrl+V" => "Ctrl+V can't be used: it is the normal paste, which PlainPaste itself sends.",
            "Ctrl+Win+V" => "Ctrl+Win+V can't be used: it clashes with the paste that PlainPaste sends.",
            "Win+L" or "Ctrl+Alt+Delete" => $"{hotkey} can't be used: Windows always keeps it for itself.",
            _ => null,
        };
    }

    /// <summary>Things worth knowing before choosing the hotkey. Empty when there is nothing to say.</summary>
    public static IReadOnlyList<string> Warnings(Hotkey hotkey, bool paste)
    {
        var warnings = new List<string>();
        if (CommonUses.TryGetValue(hotkey.ToString(), out var use)) warnings.Add($"Normally used to: {use}.");

        // Shift alone still types a character, so it doesn't make a typing key safe.
        if ((hotkey.Modifiers & ~Modifiers.Shift) == 0 && IsTypingKey(hotkey.Key))
            warnings.Add("This key is used in everyday typing and would stop working for that.");

        if (paste && hotkey.Modifiers == Modifiers.Alt)
            warnings.Add("Alt on its own can clash with the menus of some apps.");
        return warnings;
    }

    private static bool IsTypingKey(Keys key) => key
        is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9
        or >= Keys.NumPad0 and <= Keys.Divide
        or >= Keys.Oem1 and <= Keys.OemBackslash
        or Keys.Space or Keys.Enter or Keys.Tab or Keys.Back or Keys.Escape or Keys.Delete
        or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
        or Keys.Up or Keys.Down or Keys.Left or Keys.Right;

    private static readonly Dictionary<string, string> CommonUses = new()
    {
        ["Win+V"] = "open the Windows clipboard history",
        ["Ctrl+Shift+V"] = "paste without formatting in many browsers and editors",
        ["Ctrl+C"] = "copy",
        ["Ctrl+X"] = "cut",
        ["Ctrl+Z"] = "undo",
        ["Ctrl+Y"] = "redo",
        ["Ctrl+A"] = "select everything",
        ["Ctrl+S"] = "save",
        ["Ctrl+O"] = "open a file",
        ["Ctrl+N"] = "create something new",
        ["Ctrl+P"] = "print",
        ["Ctrl+F"] = "find",
        ["Ctrl+W"] = "close a tab or document",
        ["Ctrl+T"] = "open a new tab",
        ["Ctrl+Tab"] = "switch tabs",
        ["Ctrl+Shift+Tab"] = "switch tabs backwards",
        ["Ctrl+Insert"] = "copy",
        ["Shift+Insert"] = "paste",
        ["Shift+Delete"] = "cut or delete permanently",
        ["Ctrl+Esc"] = "open Start",
        ["Ctrl+Shift+Esc"] = "open Task Manager",
        ["Alt+Tab"] = "switch windows",
        ["Alt+Shift+Tab"] = "switch windows backwards",
        ["Alt+F4"] = "close the window",
        ["Alt+Space"] = "open the window menu",
        ["Alt+Left"] = "go back",
        ["Alt+Right"] = "go forward",
        ["F1"] = "open help",
        ["F2"] = "rename",
        ["F3"] = "find the next match",
        ["F5"] = "refresh",
        ["F11"] = "switch to full screen",
        ["Win+A"] = "open quick settings",
        ["Win+D"] = "show the desktop",
        ["Win+E"] = "open File Explorer",
        ["Win+G"] = "open the Game Bar",
        ["Win+H"] = "start voice typing",
        ["Win+I"] = "open Settings",
        ["Win+K"] = "connect to a wireless display",
        ["Win+M"] = "minimize all windows",
        ["Win+N"] = "open notifications and the calendar",
        ["Win+P"] = "choose how to use a second screen",
        ["Win+R"] = "open Run",
        ["Win+S"] = "open search",
        ["Win+W"] = "open widgets",
        ["Win+X"] = "open the Start button menu",
        ["Win+Z"] = "open snap layouts",
        ["Win+."] = "open the emoji panel",
        ["Win+;"] = "open the emoji panel",
        ["Win+Space"] = "switch the keyboard layout",
        ["Win+Tab"] = "open Task View",
        ["Win+Up"] = "maximize or snap the window",
        ["Win+Down"] = "restore or minimize the window",
        ["Win+Left"] = "snap the window to the left",
        ["Win+Right"] = "snap the window to the right",
        ["Shift+Win+S"] = "take a screenshot",
    };
}
