# NetClipboardV2

A small clipboard history tool for Windows, written in C# / WPF on .NET 10. It is a basic take on the
features of [Ditto](https://github.com/sabrogden/Ditto): it saves what you copy and lets you paste
any earlier item again, with or without its formatting.

**V2 is the same app as [NetClipboard](../NetClipboard) (V1), with all its C# in one file:**
[`src/NetClipboardV2/NetClipboardV2.cs`](src/NetClipboardV2/NetClipboardV2.cs). Only the window layouts
are separate (`App.xaml`, `PopupWindow.xaml`, `SettingsWindow.xaml`, `DescriptionWindow.xaml`), because
XAML can't live in a .cs file. The single file keeps V1's namespaces as sections, in this order:
Core (formats, storage, search, settings) → Interop (Win32) → Services → Views → App.

V2 has its own name inside Windows, so it never touches V1's history or settings: its own data folder,
startup entry and single-instance lock. It also doesn't include V1's one-time move from the old
DittoByClaude name.

It runs as a normal user. Nothing in it needs admin rights.

## What it does

- **Saves everything you copy** in Ditto's 7 default formats: Unicode text, ANSI text, Rich Text (RTF),
  HTML, copied files, bitmap images (DIB) and PNG. Clips are restored exactly as they were copied.
- **Skips private copies**: anything a password manager marks as "don't record" is ignored.
- **No duplicates**: copying something that's already saved moves it to the top instead.
- **History limit**: keeps the newest 1000 clips by default (changeable). Optionally deletes clips not
  used for a number of days (off by default).
- **Encrypted history**: what you copied is saved encrypted, tied to your Windows account
  (see [Encryption](#encryption)).
- **Popup on Ctrl + `**: opens next to the text cursor (or the mouse pointer when the app doesn't show
  its cursor), with text previews, image thumbnails and search as you type (simple words or regex).
- **Paste as plain text (the default)**: Enter or double-click. Copied files paste as their full paths,
  one per line. Clips without text, such as images, paste their original content.
- **Paste the actual text, with formatting**: Shift+Enter, Shift+double-click, or the **Actual Text** button
  on the row under the mouse or the selected row. The button only appears when it makes a difference: on
  clips that have text plus formatting, copied files or an image.
- **Tray icon** with Show history, Settings and Exit; optional **start when you sign in**.

### Keys in the popup

| Key | Does |
|---|---|
| Type | Search |
| ↑ ↓ PgUp PgDn | Move through the list |
| Enter / double-click | Paste as plain text (images paste as images) |
| Shift+Enter / Shift+double-click / **Actual Text** button | Paste the actual text, with formatting |
| Del | Delete the clip |
| F2 | Give the clip a description (shown instead of its text) |
| Esc | Clear the search, then close |

Right-click a clip for the same actions. After a paste, the pasted content stays on the clipboard and
the clip moves to the top of the history. Clicking anywhere outside the popup closes it.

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
dotnet run --project src/NetClipboardV2
```

### Install for everyday use

Publish into a folder in your own profile (no admin needed), then start it from there:

```powershell
dotnet publish src/NetClipboardV2 -c Release -o "$env:LOCALAPPDATA\Programs\NetClipboardV2"
```

```powershell
& "$env:LOCALAPPDATA\Programs\NetClipboardV2\NetClipboardV2.exe"
```

To make it start when you sign in: right-click the tray icon > **Settings…** > tick **Start
NetClipboardV2 when I sign in to Windows**. This adds a "NetClipboardV2" value under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run` (your account only). It also shows up in Windows
**Settings > Apps > Startup**, where you can turn it off. If you publish to a different folder later,
the startup entry updates itself the next time you run the new copy.

The app needs the .NET 10 Desktop Runtime (`Microsoft.WindowsDesktop.App 10.x` in
`dotnet --list-runtimes`), which the .NET 10 SDK includes.

## Where data is kept

`%LOCALAPPDATA%\NetClipboardV2\`:

- `clips.db`: the SQLite history (tables `Clips`, `ClipFormats` and `ClipKey`), with its contents encrypted
- `settings.json`: settings (the startup option lives in the registry instead)
- `log.txt`: what happened and errors. It never contains clip contents.

To use another folder (for example for testing), set the environment variable
`NETCLIPBOARDV2_DATA_DIR` before starting the app.

## Encryption

Clip text, descriptions, thumbnails and all saved clipboard data are encrypted with AES-256-GCM. The key is
random, made on first start, and saved inside `clips.db`, itself encrypted by Windows (DPAPI) for your Windows
account. There is no password to type, and no admin rights are needed.

- **Still readable in the file:** dates, the type of each clip, image sizes and format names such as `HTML Format`.
  The length of each clip can also be worked out from its encrypted size, but not what it says.
- **Protects against:** other standard users on the PC, and anyone who gets a copy of the file (a backup, a synced
  folder, another PC) without your Windows sign-in details.
- **Doesn't protect against:** programs running as you, someone using your unlocked PC, or a determined
  administrator of this PC or of its domain.
- **Updating from a version without encryption:** the first start **deletes the old, unencrypted history** and
  starts an empty one. Like any deleted file, traces may stay on the disk until Windows reuses the space. Don't
  run an older build on the same data folder afterwards: it can't read the clips and would save new ones unencrypted.
- **If Windows can't unlock the key** (for example after an administrator resets your password, or when the file
  comes from another PC), the app asks whether to start a new history or exit. A new history keeps the old file as
  `clips.locked-<date>-<time>.db`.

## Project layout

| Project | Contains |
|---|---|
| `src/NetClipboardV2` | The whole WPF app: all C# in `NetClipboardV2.cs`, plus the 4 XAML layouts and `app.manifest` |
| `tests/NetClipboardV2.Tests` | NUnit tests (V1's tests plus newer ones, such as encryption), in several files. Windows-only, since they reference the app project |

## Known limits

- V1 and V2 both default to Ctrl + `. Only one program can hold a hotkey, so if both run, the second
  one shows a tray message; pick a different hotkey for it in Settings.
- Pasting into apps that run as administrator doesn't work (Windows blocks input from a normal app
  into an elevated one).
- Browsers and Electron apps often don't report their text cursor, so the popup opens at the mouse
  pointer instead.
- On a managed PC, IT policies can block running programs from your profile or the startup entry.
- The hotkey is registered system-wide. If another program already uses it (the original Ditto uses
  Ctrl + ` by default), a tray message says so; pick another one in Settings.
