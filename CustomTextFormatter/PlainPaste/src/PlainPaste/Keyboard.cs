using System.Runtime.InteropServices;
using static PlainPaste.NativeMethods;

namespace PlainPaste;

internal readonly record struct KeyStroke(Keys Key, bool Up);

/// <summary>Reads which modifiers are held, and types Ctrl+V.</summary>
internal static class Keyboard
{
    /// <summary>
    /// A key code that means nothing to any app. Typed while Windows or Alt is held, it stops Windows from
    /// opening Start, or an app from opening its menu, when that key is let go.
    /// </summary>
    internal const Keys MaskKey = (Keys)0xE8;

    private static readonly (Keys Key, Modifiers Modifier)[] ModifierKeys =
    [
        (Keys.LControlKey, Modifiers.Ctrl), (Keys.RControlKey, Modifiers.Ctrl),
        (Keys.LShiftKey, Modifiers.Shift), (Keys.RShiftKey, Modifiers.Shift),
        (Keys.LMenu, Modifiers.Alt), (Keys.RMenu, Modifiers.Alt),
        (Keys.LWin, Modifiers.Win), (Keys.RWin, Modifiers.Win),
    ];

    public static bool IsModifier(Keys key) =>
        key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu || Array.Exists(ModifierKeys, m => m.Key == key);

    public static List<Keys> HeldModifierKeys() =>
        [.. ModifierKeys.Where(m => GetAsyncKeyState((int)m.Key) < 0).Select(m => m.Key)];

    public static Modifiers HeldModifiers() => ToModifiers(HeldModifierKeys());

    private static Modifiers ToModifiers(IEnumerable<Keys> held) =>
        held.Aggregate(Modifiers.None, (all, key) => all | Array.Find(ModifierKeys, m => m.Key == key).Modifier);

    /// <summary>
    /// The keys to type so that the app sees exactly Ctrl+V while <paramref name="held"/> are physically
    /// down, and afterwards sees those keys as held again.
    /// </summary>
    internal static List<KeyStroke> PasteStrokes(IReadOnlyCollection<Keys> held)
    {
        var inTheWay = held.Where(k => k is not (Keys.LControlKey or Keys.RControlKey)).ToList();
        var ctrlHeld = inTheWay.Count < held.Count;
        var needsMask = (ToModifiers(held) & (Modifiers.Alt | Modifiers.Win)) != 0;

        var strokes = new List<KeyStroke>();
        if (needsMask) Tap(MaskKey);
        strokes.AddRange(inTheWay.Select(k => new KeyStroke(k, Up: true)));
        if (!ctrlHeld) strokes.Add(new(Keys.LControlKey, Up: false));
        Tap(Keys.V);
        if (!ctrlHeld) strokes.Add(new(Keys.LControlKey, Up: true));
        strokes.AddRange(inTheWay.Select(k => new KeyStroke(k, Up: false)));
        if (needsMask) Tap(MaskKey);
        return strokes;

        void Tap(Keys key)
        {
            strokes.Add(new(key, Up: false));
            strokes.Add(new(key, Up: true));
        }
    }

    public static bool SendPaste()
    {
        var size = Marshal.SizeOf<INPUT>();
        // .NET prepares each method when it is first used, which takes a few milliseconds. Sending nothing,
        // and going through the loop twice, gets that done before the moment that counts.
        SendInput(0, [], size);
        for (var pass = 1; ; pass++)
        {
            var held = HeldModifierKeys();
            var inputs = ToInputs(PasteStrokes(held));
            var changed = !held.SequenceEqual(HeldModifierKeys());
            // If a key was let go or pressed in the meantime, V alone would type a letter. So start again.
            if (pass == 1 || changed) continue;
            // One call, so no real key press can land in the middle.
            return SendInput((uint)inputs.Length, inputs, size) == inputs.Length;
        }
    }

    private static INPUT[] ToInputs(List<KeyStroke> strokes) =>
        [.. strokes.Select(stroke => new INPUT
        {
            type = INPUT_KEYBOARD,
            u = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = (ushort)stroke.Key,
                    wScan = (ushort)MapVirtualKeyW((uint)stroke.Key, 0),
                    dwFlags = (stroke.Up ? KEYEVENTF_KEYUP : 0)
                        | (stroke.Key is Keys.RControlKey or Keys.RMenu or Keys.LWin or Keys.RWin
                            ? KEYEVENTF_EXTENDEDKEY : 0),
                },
            },
        })];
}
