# PlainPaste

A small Windows tray app that turns whatever you copied into plain text and pastes it, with one hotkey.
Written in C# / WinForms on .NET 10. It does the same job as
[PureText](http://stevemiller.net/puretext/) by Steve Miller, with its own code, icon and sound.

It runs as a normal user. Nothing in it needs admin rights.

## What it does

- **One hotkey, Win+V by default**: removes the formatting from the clipboard and pastes the text into the
  active window.
- **Tray icon**: click it to convert without pasting; right-click for the menu.
- **Takes over hotkeys that are already in use**, such as Win+V, which Windows uses for its clipboard
  history. The hotkey goes back to its owner when PlainPaste closes.
- **Options**: choose the hotkey from a list or by pressing it, with warnings about hotkeys that clash;
  pasting on or off; a sound; when to paste; start when you sign in.
- **Leaves other content alone**: images and copied files stay as they are, and the hotkey then pastes them
  as usual.
- **Keeps password managers' privacy marks**, so a converted password still stays out of the clipboard history.

## Build, test and run

You need the .NET 10 SDK or newer.

```powershell
dotnet test
dotnet run --project src/PlainPaste
```

For everyday use, make a single exe and put it anywhere you like, for example in `Documents`:

```powershell
.\Publish.ps1
```

That exe needs the .NET 10 Desktop Runtime. `.\Publish.ps1 -SelfContained` makes a larger one that doesn't
need anything installed.

## Command line

| Option | Does |
|---|---|
| `/C` | Convert the clipboard, then quit |
| `/P` | Also paste into the active window (implies `/C`) |
| `/S` | Also play a sound (implies `/C`) |
| `/N` | Run without a tray icon |
| `/X` | Close the PlainPaste that is already running |
| `/U` | Remove the settings and the startup entry |
| `/?` | Show the options |

Starting PlainPaste while it is running opens the options of the running one. With `/C`, the exit code is 0
when it worked and 1 when it didn't.

## Good to know

- **Windows opened as administrator**: Windows doesn't let a normal app type into them. The clipboard can
  still be converted (click the tray icon), but you press Ctrl+V yourself. A hotkey that had to be taken
  over, such as Win+V, isn't seen at all while such a window is active.
- **PureText at the same time**: if both use the same hotkey, the one started last gets it. Close one of them.
- **Settings** are in `%LOCALAPPDATA%\PlainPaste\settings.json`. Set the environment variable
  `PLAINPASTE_DATA` to a folder to keep them somewhere else.
- **Start when you sign in** writes one value under
  `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`. If you move the exe, switch the option
  on again.

## How it works

| File | Job |
|---|---|
| `Program.cs`, `CommandLine.cs` | Start-up, command line, single instance |
| `TrayApp.cs` | Tray icon, and what happens when the hotkey is pressed |
| `PlainTextClipboard.cs` | Reads the Unicode text, empties the clipboard, puts only the text back |
| `HotkeyListener.cs` | Asks Windows for the hotkey; falls back to `KeyboardHook.cs` when it is taken |
| `KeyboardHook.cs` | Low-level keyboard hook on its own thread |
| `Keyboard.cs`, `Converter.cs` | Types Ctrl+V, working around the keys you are still holding |
| `HotkeyRules.cs` | Which hotkeys are blocked, and which get a warning |
| `OptionsForm.cs`, `AboutForm.cs` | Windows |
| `Settings.cs`, `StartupEntry.cs` | Settings file and the sign-in entry |
