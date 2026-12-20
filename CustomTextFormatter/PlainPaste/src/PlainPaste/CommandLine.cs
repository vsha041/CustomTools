namespace PlainPaste;

internal sealed record CommandLine
{
    public bool Convert { get; private init; }
    public bool Paste { get; private init; }
    public bool Sound { get; private init; }
    public bool NoIcon { get; private init; }
    public bool Exit { get; private init; }
    public bool Uninstall { get; private init; }
    public bool Help { get; private init; }
    public string? Unknown { get; private init; }

    public const string Usage = """
        PlainPaste.exe [/C] [/P] [/S] [/N] [/X] [/U]

        /C  Convert the clipboard to plain text, then quit.
        /P  Also paste it into the active window (implies /C).
        /S  Also play a sound (implies /C).
        /N  Run without a tray icon.
        /X  Close the PlainPaste that is already running.
        /U  Remove the settings and the startup entry.

        Without options, PlainPaste runs in the system tray. Starting it a second time opens the options of the one that is running.
        """;

    /// <summary>Accepts /c, -c and --c, in upper or lower case.</summary>
    public static CommandLine Parse(IEnumerable<string> args)
    {
        var result = new CommandLine();
        foreach (var arg in args)
        {
            var isSwitch = arg.StartsWith('/') || arg.StartsWith('-');
            result = (isSwitch ? arg.TrimStart('/', '-').ToLowerInvariant() : "") switch
            {
                "c" => result with { Convert = true },
                "p" => result with { Convert = true, Paste = true },
                "s" => result with { Convert = true, Sound = true },
                "n" => result with { NoIcon = true },
                "x" => result with { Exit = true },
                "u" => result with { Uninstall = true },
                "?" or "h" or "help" => result with { Help = true },
                _ => result with { Unknown = result.Unknown ?? arg },
            };
        }
        return result;
    }
}
