# NetClipboard

A small clipboard history tool for Windows, written in C# / WPF on .NET 10. It is a basic take on the
features of [Ditto](https://github.com/sabrogden/Ditto): it saves what you copy and lets you paste
any earlier item again, with or without its formatting.

It runs as a normal user. Nothing in it needs admin rights.

## What it does

- **Saves everything you copy** in Ditto's 7 default formats: Unicode text, ANSI text, Rich Text (RTF),
  HTML, copied files, bitmap images (DIB) and PNG. Clips are restored exactly as they were copied.
- **Skips private copies**: anything a password manager marks as "don't record" is ignored.
- **No duplicates**: copying something that's already saved moves it to the top instead.
- **History limit**: keeps the newest 1000 clips by default (changeable). Optionally deletes clips not
  used for a number of days (off by default).
- **Popup on Ctrl + `**: opens next to the text cursor (or the mouse pointer when the app doesn't show
  its cursor), with text previews, image thumbnails and search as you type (simple words or regex).
- **Paste with formatting**: Enter or double-click.
- **Paste as plain text**: Shift+Enter, or the **Plain text** button on the row under the mouse or
  the selected row. Copied files paste as their full paths, one per line. Images have no plain-text option.
- **Tray icon** with Show history, Settings and Exit; optional **start when you sign in**.

### Keys in the popup

| Key | Does |
|---|---|
| Type | Search |
| ↑ ↓ PgUp PgDn | Move through the list |
| Enter / double-click | Paste with formatting |
| Shift+Enter / **Plain text** button | Paste as plain text |
| Del | Delete the clip |
| F2 | Give the clip a description (shown instead of its text) |
| Esc | Clear the search, then close |

Right-click a clip for the same actions. After a paste, the pasted content stays on the clipboard and
the clip moves to the top of the history.

**Where a clip is pasted:** only into the window that was in front when you pressed the hotkey
(like Win+V). If that was the desktop or taskbar, if you opened the history from the tray icon, or if
the window was minimized or closed meanwhile, the clip is only put on the clipboard; press Ctrl+V
yourself. Minimized windows are never restored.

## Build and run

You need the **.NET 10 SDK** or newer (check with `dotnet --list-sdks`) and access to NuGet
(nuget.org or your company's feed) for `Microsoft.Data.Sqlite` and NUnit.

```powershell
dotnet build
dotnet test
dotnet run --project src/NetClipboard
```

### Install for everyday use

Publish into a folder in your own profile (no admin needed), then start it from there:

```powershell
dotnet publish src/NetClipboard -c Release -o "$env:LOCALAPPDATA\Programs\NetClipboard"
```

```powershell
& "$env:LOCALAPPDATA\Programs\NetClipboard\NetClipboard.exe"
```

To make it start when you sign in: right-click the tray icon > **Settings…** > tick **Start
NetClipboard when I sign in to Windows**. This adds a value under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (your account only). It also shows up in Windows
**Settings > Apps > Startup**, where you can turn it off. If you publish to a different folder later,
the startup entry updates itself the next time you run the new copy.

The app needs the .NET 10 Desktop Runtime (`Microsoft.WindowsDesktop.App 10.x` in
`dotnet --list-runtimes`), which the .NET 10 SDK includes.

## Where data is kept

`%LOCALAPPDATA%\NetClipboard\`:

- `clips.db`: the SQLite history (tables `Clips` and `ClipFormats`)
- `settings.json`: settings (the startup option lives in the registry instead)
- `log.txt`: what happened and errors. It never contains clip contents.

To use another folder (for example for testing), set the environment variable
`NETCLIPBOARD_DATA_DIR` before starting the app.

**Upgrading from DittoByClaude** (the app's earlier name): on its first start, NetClipboard moves
`%LOCALAPPDATA%\DittoByClaude\` to `%LOCALAPPDATA%\NetClipboard\` (only if the new folder doesn't
exist yet) and replaces a "DittoByClaude" startup entry with a "NetClipboard" one. Exit DittoByClaude
first, or the folder can't be moved; the log says what happened.

## Project layout

| Project | Contains |
|---|---|
| `src/NetClipboard.Core` | No UI: clipboard format parsing, SQLite storage, history rules, search, settings |
| `src/NetClipboard` | WPF app: Win32 clipboard access, hotkey, tray icon, popup, settings window, pasting |
| `tests/NetClipboard.Core.Tests` | NUnit tests for the Core project |

## Known limits

- Pasting into apps that run as administrator doesn't work (Windows blocks input from a normal app
  into an elevated one).
- Browsers and Electron apps often don't report their text cursor, so the popup opens at the mouse
  pointer instead.
- On a managed PC, IT policies can block running programs from your profile or the startup entry.
- The hotkey is registered system-wide. If another program already uses it (the original Ditto uses
  Ctrl + ` by default), a tray message says so; pick another one in Settings.
