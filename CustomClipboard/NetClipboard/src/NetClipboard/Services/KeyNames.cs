using System.Windows.Input;
using NetClipboard.Core;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

/// <summary>Turns a hotkey into readable text such as "Ctrl + `".</summary>
internal static class KeyNames
{
    public static string Describe(HotkeyBinding hotkey)
    {
        var parts = new List<string>();
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (hotkey.Modifiers.HasFlag(HotkeyModifiers.Windows)) parts.Add("Win");
        parts.Add(KeyName(hotkey.VirtualKey));
        return string.Join(" + ", parts);
    }

    private static string KeyName(int virtualKey)
    {
        var key = KeyInterop.KeyFromVirtualKey(virtualKey);
        if (key is >= Key.F1 and <= Key.F24 or >= Key.A and <= Key.Z)
        {
            return key.ToString();
        }

        // Punctuation and digits: show the character this keyboard layout produces.
        var character = (char)(MapVirtualKey((uint)virtualKey, MAPVK_VK_TO_CHAR) & 0xFFFF);
        return character > ' ' ? char.ToUpperInvariant(character).ToString() : key.ToString();
    }
}
