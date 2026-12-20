# NetClipboardV2 rebuild specification

**Assignment for the implementing LLM** — Start in an empty directory. Build a Windows clipboard history application and its NUnit suite using this document alone. Write the implementation yourself. You need no Ditto checkout, previous NetClipboard project, native project binaries, images, existing database, or private package. Use the Windows APIs and public .NET packages specified below.

**Target** — Reproduce NetClipboardV2 version 0.1.0 with encrypted history (SQLite schema 2), plain-text paste by default and the session shutdown behavior below. The 17 December 2026 reference includes the working-tree changes on top of `b0b93d6`, including `NetClipboardV2.cs` (Git blob `6cb53cb8bf8870284923d5ef369ef3d94a35a60e`) and the two encryption test fixtures. These identifiers are for auditing only. Match the project boundaries, public contracts, stored data, interactions and failure behavior described below.

**Reference verification** — On Windows with SDK 11.0.101 and Windows Desktop runtime 10.0.16, `dotnet test NetClipboardV2.sln --no-restore` built the updated Debug solution with zero warnings or errors and passed all 63 NUnit cases, including the Windows DPAPI and encrypted SQLite tests. The desktop checks in section 13 are for the user to perform separately.

**Upgrade warning** — On first opening an unencrypted version-1 database without a `ClipKey` table, the app deletes that history and starts empty. This happens before any tray UI appears. Use only temporary test data during reconstruction. An encrypted history with an unavailable key follows a separate recovery flow in section 2.

## Contents

1. [Deliverables and build](#1-deliverables-and-build)
2. [Application lifecycle](#2-application-lifecycle)
3. [Core contracts and clipboard bytes](#3-core-contracts-and-clipboard-bytes)
4. [Encrypted SQLite history](#4-encrypted-sqlite-history)
5. [Settings and search](#5-settings-and-search)
6. [Windows interop](#6-windows-interop)
7. [Capture and restore](#7-capture-and-restore)
8. [Focus, placement and paste](#8-focus-placement-and-paste)
9. [History window](#9-history-window)
10. [Settings, description and tray](#10-settings-description-and-tray)
11. [Diagnostics and known limits](#11-diagnostics-and-known-limits)
12. [Recreate the 63 NUnit cases](#12-recreate-the-63-nunit-cases)
13. [Manual acceptance and delivery](#13-manual-acceptance-and-delivery)

## 1. Deliverables and build

### File tree

Produce this tree. Generated `bin`, `obj` and IDE state stay out of source control.

```text
NetClipboardV2/
  .gitignore
  NetClipboardV2.sln
  README.md
  src/NetClipboardV2/
    NetClipboardV2.csproj
    NetClipboardV2.cs
    App.xaml
    PopupWindow.xaml
    SettingsWindow.xaml
    DescriptionWindow.xaml
    app.manifest
  tests/NetClipboardV2.Tests/
    NetClipboardV2.Tests.csproj
    ClipCipherTests.cs
    ClipContentTests.cs
    ClipSearchTests.cs
    ClipStoreEncryptionTests.cs
    ClipStoreTests.cs
    DibConverterTests.cs
    SettingsStoreTests.cs
    TestData.cs
```

Use a standard Visual Studio/.NET ignore file including `.env`, IDE state, builds, logs, test results and coverage. Write the README with the purpose, seven formats, exclusions, keyboard table, tray and target behavior, build/run/publish steps, data locations, startup option and limitations from this spec. A sibling project must never be a build or runtime dependency.

Include an Encryption section in the README. Explain account-bound key protection without a password prompt, which metadata remains visible, the limits in section 11, the automatic deletion of legacy plaintext history, the risk of opening the data folder with an older build and the choices when Windows cannot unlock a key.

Use a classic Visual Studio 17 solution, format 12.00, VS version 17.0.31903.59, minimum 10.0.40219.1. Create solution folders `src` and `tests` and nest the respective C# projects. Debug and Release each expose Any CPU, x64 and x86. Map all three to the corresponding project configuration Any CPU, with build enabled. Show the solution node. For matching solution metadata use these IDs.

| Entry | GUID |
|---|---|
| src folder | `827E0CD3-B72D-47B6-A68D-7590B98EB39B` |
| app | `1DD6D1ED-5509-4530-8C30-1403C8ACCB0C` |
| tests folder | `0AB3BF05-4346-4AA6-1389-037BE0695223` |
| tests project | `52589E18-0BBB-43EA-9616-A54FBC309107` |

### Build settings

Both projects use `Microsoft.NET.Sdk`, `net10.0-windows`, nullable enabled and implicit usings enabled. Retain the default assembly names and root namespaces from the project names.

| Project | Requirements |
|---|---|
| App | `OutputType=WinExe`, `UseWPF=true`, `UseWindowsForms=true`, `ApplicationManifest=app.manifest`, `Version=0.1.0`, `Product=NetClipboardV2`. Append `WFO0003` to NoWarn. Remove implicit `System.Windows.Forms` and `System.Drawing` imports to avoid WPF name collisions. Use these locally for the tray. |
| App package | `Microsoft.Data.Sqlite` 10.0.16. Use the full package with its SQLite runtime dependencies. |
| Tests | `LangVersion=latest`, `IsPackable=false`. Add global using `NUnit.Framework` and project reference `..\..\src\NetClipboardV2\NetClipboardV2.csproj`. |
| Test packages | `coverlet.collector` 6.0.4, `Microsoft.NET.Test.Sdk` 17.14.0, `NUnit` 4.3.2, `NUnit.Analyzers` 4.7.0, `NUnit3TestAdapter` 5.0.0. |

The manifest identity is `NetClipboardV2.app` version 1.0.0.0, manifest version 1.0. Request `asInvoker` and `uiAccess=false`. Declare Windows 10/11 supported OS `{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}`. Under asm.v3 application/windowsSettings set the 2005 WindowsSettings `dpiAware` to `true/PM` and the 2016 `dpiAwareness` to `PerMonitorV2, PerMonitor`. Use physical pixels for Win32 positioning and WPF device-independent units for layouts.

Keep **all authored application C# in one file**, including all window code-behind. Use block-scoped namespaces with local imports. Put assembly-level WPF ThemeInfo outside them, with theme dictionaries None and generic resources SourceAssembly. Use these sections in order.

| Namespace | Types in order |
|---|---|
| `NetClipboardV2.Core` | ClipFormatNames, ClipFormatData, ClipKind, AddResult, ClipSummary, ClipContent, DibConverter, IKeyProtector, DpapiKeyProtector, KeyUnavailableException, ClipCipher, ClipStore, SearchMode, ClipSearch, HotkeyModifiers, HotkeyBinding, AppSettings, SettingsStore |
| `NetClipboardV2.Interop` | NativeMethods |
| `NetClipboardV2.Services` | Log, MessageWindow, ReadStatus, ClipboardAccess, PasteTarget, PasteSender, WindowPlacement, OutsideClickWatcher, ThumbnailFactory, StartupRegistration, KeyNames, TrayIcon |
| `NetClipboardV2.Views` | ClipItem, PopupWindow, SettingsWindow, DescriptionWindow |
| `NetClipboardV2` | App |

Core types are public. Keep interop and services internal. Use public partial WPF window/application classes whose fully qualified names match `x:Class`. Use the project's normal XAML compilation and generated STA entry point. `App.xaml` has explicit shutdown (`OnExplicitShutdown`), no StartupUri and one application resource, a BooleanToVisibilityConverter keyed `BoolToVisibility`. Run WPF event handlers and dispatcher timers on the UI thread. The process-wide exception handlers in section 11 can log from other threads. No background service, web server, account, networking, synchronization, V1 import, Ditto database migration, plugin host or custom dependency injection framework is involved.

Use `System.Security.Cryptography` for the cipher, DPAPI, store and application error handling. The Windows Desktop target supplies ProtectedData. Keep the package list unchanged. Import `System.Text` for the UTF-8 conversions and `System.IO` explicitly in the ClipStore namespace block for file operations.

### XAML event wiring

Keep these handler names in the corresponding partial classes inside `NetClipboardV2.cs`. The following map distinguishes preview events, row events, and actions that use the clicked item's data context.

| Source | Event → handler |
|---|---|
| PopupWindow | PreviewKeyDown → OnPreviewKeyDown, Deactivated → OnDeactivated, Closing → OnClosing |
| SearchBox | TextChanged → OnSearchChanged |
| ClipList | PreviewTextInput → OnListTextInput |
| ListBoxItem style | MouseDoubleClick → OnItemDoubleClick via EventSetter |
| ActualTextButton | Click → OnActualTextClick |
| ItemMenu actions in order | Click → OnMenuPastePlain, OnMenuPasteActual, OnMenuDescribe, OnMenuDelete |
| HotkeyBox | PreviewKeyDown → OnHotkeyKeyDown, GotKeyboardFocus → OnHotkeyFocus, LostKeyboardFocus → OnHotkeyBlur |
| Data folder hyperlink and Save | Click → OnOpenDataFolder and OnSave respectively |
| Description OK | Click → OnOk |

### Build and run from the solution root

Use Windows, a .NET 10-capable SDK, Windows Desktop 10.x runtime and access to a NuGet source or populated cache for the versions above. These are operational commands for the completed rebuild.

```powershell
dotnet --list-sdks
dotnet --list-runtimes
dotnet restore NetClipboardV2.sln
dotnet build NetClipboardV2.sln --no-restore
dotnet test NetClipboardV2.sln --no-build
```

The commands above cover automated verification. Leave desktop checks to the user. For a manual launch after reviewing the upgrade warning, the user can run `dotnet run --project src/NetClipboardV2`. For a framework-dependent per-user install, publish to a stable directory and launch the executable there.

```powershell
dotnet publish src/NetClipboardV2 -c Release -o "$env:LOCALAPPDATA\Programs\NetClipboardV2"
& "$env:LOCALAPPDATA\Programs\NetClipboardV2\NetClipboardV2.exe"
```

## 2. Application lifecycle

The app lives in the notification area. Copy in another application, wait briefly for capture, then open history with Ctrl + grave accent. **Enter or double-click pastes plain text by default**, including one full path per line for copied files. For clips without text, these actions paste the original content. **Shift+Enter, Shift+double-click or the Actual Text button** restores all saved formats. The app writes the result to the clipboard and sends Ctrl+V when it has a suitable target. History is local and persists across restarts. The paste default is fixed and adds no setting.

1. Call base startup, then subscribe to `DispatcherUnhandledException`, `AppDomain.CurrentDomain.UnhandledException` and `TaskScheduler.UnobservedTaskException` in that order (section 11). Acquire an initially owned named mutex `Local\NetClipboardV2-SingleInstance`. If it already exists, show an informational OK message titled `NetClipboardV2` saying “NetClipboardV2 is already running. Look for its icon in the notification area.” Dispose the unowned handle, clear it and call `Shutdown()` directly. This second instance exits before logging starts and leaves the first copy alone.
2. Resolve the data directory from `NETCLIPBOARDV2_DATA_DIR` when its length is positive, otherwise use the current user's LocalApplicationData plus `NetClipboardV2`. No trimming. The override changes files only. The mutex, global hotkey, live clipboard and registry value are shared with an ordinary launch. Create the directory, initialize `log.txt` and log `Starting NetClipboardV2 {assembly version} from {process path}`. Before loading settings, call `SetProcessShutdownParameters(ShutdownLevelDefault, SHUTDOWN_NORETRY)` once to request that Windows end this process without a retry prompt. If it returns false, read `Marshal.GetLastWin32Error()` immediately, log `Couldn't set shutdown parameters (error {code}).` at ERROR level and continue startup.
3. Determine first run solely by absence of `settings.json`. Load settings, save defaults immediately only on first run. Construct ClipStore for `clips.db` and call `OpenHistory()` as described below. If it returns false, call `ExitApp` with reason `the history's key couldn't be unlocked` and return. Run retention only after successful initialization and before creating the message window. Replacing a history does not reset settings or change the first-run decision.
4. Create a message-only HWND, attach clipboard and hotkey callbacks, then construct ClipboardAccess with that HWND. Create one reusable PopupWindow taking App. Prewarm it by loading all rows, setting Left and Top to −32000, disabling ShowActivated, showing and hiding once, then restoring ShowActivated. Create the tray with delegates for tray-origin history, settings and exit.
5. Wire a 100 ms capture DispatcherTimer, initially stopped, and a repeating one-hour retention DispatcherTimer, started immediately. Startup does not proactively capture whatever was on the clipboard.
6. Refresh an existing Windows startup path if enabled. Log and continue on UnauthorizedAccessException, IOException or SecurityException here.
7. Register the current hotkey last. Failure logs a conflict, shows the warning in section 10 and leaves tray access and capture running. Success logs the binding. Only first run with successful registration gets a welcome balloon.
8. Startup catches IOException, UnauthorizedAccessException, SqliteException, InvalidOperationException and CryptographicException from initialization. Log `Startup failed` with the exception, show an error OK dialog titled `NetClipboardV2` with “NetClipboardV2 couldn't start:” followed by a blank line and the exception message, then call `ExitApp` with reason `startup failed`. The startup error dialog precedes the exit flag.

App owns read-only-to-callers `Store`, `Settings`, `DataDirectory` and `IsExiting`, the settings path, message window, clipboard, tray, reusable history window, optional settings window, timers and retry counter. The app coordinates `ShowHistory(fromHotkey)`, `PasteAsync(clip, plainText, target)`, `ApplySettings(newSettings, runAtStartup)`, `SuspendHotkey` and `ResumeHotkey`. The UI reads summaries through the store. Retrieve full formats only when necessary.

### Opening history and recovering a locked database

`App.OpenHistory()` returns true whenever the store opens successfully. Call `Store.Initialize()` first. Its own Boolean reports whether it deleted legacy history, so **either return value means initialization succeeded**. Only on true log `Deleted the old, unencrypted history and started a new, encrypted one.`

Catch `KeyUnavailableException` from that initial call. Log `Couldn't unlock the clipboard history` with the exception. Show a warning MessageBox titled `NetClipboardV2` with Yes and No buttons, **No selected by default**. Use the following text, substituting the exception message from section 4 and preserving the paragraph breaks.

```text
Your saved clipboard history can't be read. {ex.Message}

This can happen after an administrator resets your password, or if the history came from another PC or Windows account. On a work PC it can be temporary: try connecting to your company network and signing in again.

Start a new history? The old one is renamed and kept.

Yes: start a new history
No: exit and change nothing
```

- **No or any response other than Yes** — Return false. Leave the history in place. The caller logs `Exiting (the history's key couldn't be unlocked).` and exits without retention, listeners, tray or hotkey registration.
- **Yes** — Call `Store.SetAsideDatabase()` first. Log `Kept the locked history as {file name}; starting a new one.` with the returned path's filename only. Call `Store.Initialize()` again at the original path to create an empty history with a new key, then return true. Do not retry the dialog in a loop.

### Tray exit and failed startup

Closing the popup normally just hides it. Choosing **Exit** from the tray calls `ExitApp(string reason)` with `Exit chosen from the tray menu`. A failed start and a declined history reset use the same method with their own reasons.

1. Write the INFO line `Exiting ({reason}).` before setting `IsExiting` true.
2. Run `Cleanup()`. Stop the capture and retention timers, dispose and clear the tray, then dispose and clear the message window to release the hotkey and clipboard listener. If the app owns the mutex, release it, dispose it and clear the reference. Allow partially initialized state.
3. Call WPF `Shutdown()`. The `OnExit` override runs cleanup again before calling base exit. Cleanup must tolerate repeated calls without double disposal, a second mutex release or an extra exit log line.

### Windows restart, shutdown and sign-out

Override `Application.OnSessionEnding(SessionEndingCancelEventArgs e)` in App. Handle the session query immediately without cancelling, calling the base handler or displaying a dialog.

1. Log `Windows is ending the session ({e.ReasonSessionEnding}); exiting now.` at INFO level. Use the WPF reason verbatim, `Shutdown` for restart or shutdown and `Logoff` for sign-out.
2. Set `IsExiting` true. Stop both timers, dispose and clear the message window, then release, dispose and clear the owned mutex if present.
3. Call `Environment.Exit(0)` immediately. Skip `ExitApp`, full `Cleanup` and WPF `Shutdown()`. Do not wait for `OnExit` or dispose the tray icon here. Removing the icon can block on Explorer while it too is exiting. Windows clears the icon after process termination. Captured clips are already committed to SQLite. There is no final read of a clipboard update still waiting on the capture timer.

**Why the paths differ** — In the reported restart incident, updating .NET to 10.0.16 removed the 10.0.15 folder while the app was still using that runtime. During WPF shutdown, loading `System.Diagnostics.Tracing.dll` failed with `FileNotFoundException`. The application's modal error dialog then held up Windows. While the UI thread was still alive, text-input helper windows (`CiceroUIWndFrame` and `MSCTFIME UI`) could also respond “no” to `WM_QUERYENDSESSION`.

In `PresentationFramework.dll` from Windows Desktop 10.0.16, WPF's `WmQueryEndSession` calls `OnSessionEnding` before proceeding to `Shutdown` and `CriticalShutdown`, where `ControlsTraceLogger.LogUsedControlsDetails` runs. Exiting inside the override bypasses that work. Keep the process shutdown setting in startup step 2 and the dialog guard in section 11 as well. The guard also protects tray exit, which still uses WPF shutdown.

## 3. Core contracts and clipboard bytes

### Model and format identifiers

Use positional sealed record `ClipFormatData(string Format, byte[] Data)` for a single raw block, public enum `ClipKind` with persisted values Text=0, Files=1, Image=2, Other=3, and readonly record struct `AddResult(long Id, bool IsNew)`. A sealed `ClipSummary` has init-only Id (long), Kind (ClipKind), Text and Description (nullable strings), ImageWidth and ImageHeight (nullable ints), Thumbnail (nullable byte array), CreatedUtc and LastUsedUtc (DateTimeOffset) and HasOtherFormats (bool). Its computed Title uses MakeTitle.

| Summary flag | Meaning |
|---|---|
| `CanPastePlainText` | Computed true when Text is non-null and nonempty. File paths and whitespace count. A description alone does not. |
| `HasOtherFormats` | True when at least one saved format name differs from both `CF_UNICODETEXT` and `CF_TEXT`. Derive this in the summary query in section 4. |
| `OfferActualText` | Computed true only when both flags above are true. This controls the row button. It never restricts the Shift shortcuts or the Actual Text menu action. |

Use the flags independently of Kind. For example, an image alone has other formats but no text. Text accompanied by a PNG can offer the button even when Kind is Text. A valid file drop qualifies because the summary contains paths and the saved formats include `CF_HDROP`.

`ClipFormatNames.Defaults` is an ordered read-only list of the following string constants. Match names ordinally, including case and spaces. Persist the names exactly, never a session-specific registered number.

| Constant | Stored name | Windows ID |
|---|---|---|
| UnicodeText | `CF_UNICODETEXT` | 13 |
| Text | `CF_TEXT` | 1 |
| Rtf | `Rich Text Format` | RegisterClipboardFormat |
| Html | `HTML Format` | RegisterClipboardFormat |
| FileDrop | `CF_HDROP` | 15 |
| Dib | `CF_DIB` | 8 |
| Png | `PNG` | RegisterClipboardFormat |

### ClipContent

These public static operations take an `IReadOnlyList<ClipFormatData>` unless specified. Keep the original bytes untouched. Parsed metadata is derived separately.

| Operation | Definition |
|---|---|
| `Find(formats, format)` | First exact match or null. |
| `GetText(formats)` | If Unicode exists, decode UTF-16LE, dropping any odd trailing byte, and stop at the first decoded NUL. Even empty Unicode wins. Otherwise decode ANSI bytes before the first zero. If neither exists return null. Register CodePagesEncodingProvider and cache the current culture TextInfo.ANSICodePage encoding. Fall back to Latin-1 on ArgumentException or NotSupportedException. |
| `GetFilePaths(formats)`, `GetFilePaths(byte[] dropFiles)` | Return an ordered read-only string list. Missing or shorter than 20 bytes gives an empty list. Read the little-endian DWORD offset at 0 as an int, require 20 ≤ offset < length. A nonzero little-endian signed 32-bit fWide at 16 means UTF-16LE, discarding an odd final byte. Otherwise use the ANSI encoding. Decode from the offset, cut at the first pair of consecutive NUL characters if present, split on NUL and remove empty entries. Ignore point and fNC. Never access the paths on disk. |
| `GetImageSize(formats)` | Nullable (int Width, int Height). First try PNG with ≥24 bytes, signature `89 50 4E 47 0D 0A 1A 0A` and positive 32-bit dimensions read big-endian at offsets 16 and 20 and cast to signed ints. No IHDR/CRC verification. If absent or invalid try DIB. |
| `GetKind(formats)` | First applicable result wins. At least one parsed file → Files. Non-whitespace text → Text. Readable dimensions → Image. Otherwise Other. |
| `GetPlainText(formats)` | Full paths joined with CRLF and no trailing newline take priority. Otherwise return decoded text, mapping null or empty to null. Keep whitespace. Never strip RTF or HTML to obtain text. |
| `ComputeHash(formats)` | Sort by Format using StringComparer.Ordinal. Feed one incremental SHA-256 in this order for each entry — UTF-8 format name without BOM or terminator, eight-byte little-endian signed data length, then the entire raw byte array including padding and terminators. Return uppercase hex without separators. No count, name length or metadata in the digest. |

**Independent hash checks** — A single `CF_UNICODETEXT` block `78 00 00 00` hashes to `49BB1D3CCC4E043370371DCCE18AE15F2684F99FFBA643BA8BAC82C3B84A02CF`. Adding `Rich Text Format` with `72 00` gives `2C3B5C8E3C67A45F654D9B69D95D66AD895CACD3C19CE8CD09300F8FDA81558B` in either order. Changing padding or adding an otherwise equivalent format changes identity.

### Display text

`MakePreview(string text, int maxLength)` scans UTF-16 characters, treating char.IsWhiteSpace or char.IsControl as a pending single space only after output has begun. Emit that space only before another visible character. After appending each visible character, if the length exceeds the limit, return the first maxLength characters plus `…`. Exactly at the limit has no ellipsis. Empty or entirely discarded input yields an empty string.

`MakeTitle(ClipSummary clip)` uses a nonblank description first with preview limit 300. Otherwise use the following rules.

- Text uses a 300-character preview of Text or empty.
- Files splits Text on CRLF, removes empty entries, trims trailing backslashes for Path.GetFileName and falls back to the original path when the name is empty. One file displays just its name without truncation. Multiple files display `2 files: a.txt, b.txt` in that pattern with the joined names previewed at 280 characters. Use the actual count, including zero.
- Image uses `Image 20 × 10` with the actual dimensions, or `Image` if either is missing.
- Other uses `(formatted content without text)`.

### DIB conversion and image preview

`DibConverter.TryGetSize(byte[] dib, out (int Width, int Height) size)` returns false and default size for fewer than 40 bytes, width ≤0, height 0 or Int32.MinValue. Read signed little-endian width at 4 and height at 8. Report absolute height for top-down bitmaps. This size check does not validate the header size or pixel data.

`DibConverter.ToBmpFile(byte[] dib)` returns nullable bytes. Require ≥40 bytes and a little-endian unsigned header size at offset 0 between 40 and the buffer length inclusive. Read bit count (u16 at 14), compression (u32 at 16) and colorsUsed (u32 at 32). Calculate in 64 bits.

- Palette bytes equal 4 × colorsUsed when positive. Otherwise use 4 × (2 raised to bitCount) for depths ≤8, zero for larger depths.
- Add 12 bytes of masks only for compression 3 and header size 40.
- Pixel start equals 14 + header size + mask bytes + palette bytes. Reject if greater than 14 + input length. Equality is allowed.
- Return a zeroed 14-byte BMP file header followed by all original DIB bytes. Set bytes 0–1 to ASCII BM, file length as u32 LE at 2 and pixel start as u32 LE at 10. Bad inputs return null.

Only create a preview on capture for Kind Image. `ThumbnailFactory.Create` uses PNG bytes if present, otherwise a converted DIB. A present but undecodable PNG prevents a DIB preview retry even though dimension detection can fall back. With no usable source return null. Decode WPF frame 0 from memory with None/OnLoad. Apply uniform scale min(1, 240/pixelWidth, 120/pixelHeight) via TransformedBitmap only if shrinking, and encode one PNG frame to bytes. Log and return null for NotSupportedException, FileFormatException, ArgumentException, InvalidOperationException or OverflowException. Saving raw data is still possible. `Load` returns null on missing preview, NotSupportedException or FileFormatException, otherwise loads a BitmapImage from memory with OnLoad and freezes it.

## 4. Encrypted SQLite history

Use a sealed `ClipStore(string databasePath, TimeProvider? time = null, IKeyProtector? keyProtector = null)`. Retain the path. Default to TimeProvider.System and a new DpapiKeyProtector. Build a Microsoft.Data.Sqlite connection string with DataSource set to that path, ForeignKeys true and Pooling true. Open and dispose connections per operation. Parameterize values, translating null to DBNull. Persist timestamps as **UTC Unix milliseconds** in signed 64-bit integers. Convert back with DateTimeOffset.FromUnixTimeMilliseconds.

### Key protection and ClipCipher

Use one random master key per history. Only its Windows-protected form goes into SQLite. The application encrypts each sensitive value before passing it to SQLite, including values destined for the write-ahead log (WAL).

- Public `IKeyProtector` exposes `Protect(byte[] key)` and `Unprotect(byte[] protectedKey)`, both returning byte arrays. Sealed `DpapiKeyProtector` delegates to Windows `ProtectedData.Protect` and `ProtectedData.Unprotect` with null optional entropy and [`DataProtectionScope.CurrentUser`](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope?view=windowsdesktop-10.0). There is no separate key file, application password, administrator requirement or encryption toggle.
- Sealed `KeyUnavailableException(string message, Exception? innerException = null)` derives directly from Exception. It signals a problem opening the history key. Section 2 handles it separately from damage to an individual value.
- Sealed `ClipCipher(byte[] key)` exposes public constant `KeySize = 32`. A different length throws ArgumentException for parameter `key` with “The key must be 32 bytes.” Static `CreateKey()` uses RandomNumberGenerator.GetBytes to return 32 random bytes.
- Derive two independent 32-byte outputs from the master key using HKDF with SHA-256, no supplied salt and the following exact UTF-8 info strings. Use `NetClipboardV2 clip encryption` for AES and `NetClipboardV2 duplicate check` for HMAC.
- `Encrypt(byte[] data, string context)` uses AES-256-GCM with a fresh 12-byte nonce from RandomNumberGenerator.Fill for **every value**, including each description edit. Follow the [AesGcm nonce requirement](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aesgcm.encrypt?view=net-10.0) and never reuse a nonce with the same key. Pass UTF-8 context bytes as associated data. The returned byte array contains the nonce at offsets 0–11, a 16-byte authentication tag at 12–27, then the ciphertext from offset 28. There is no extra header or padding. Dispose the AesGcm instance after use.
- `Decrypt(byte[] encrypted, string context)` reverses that layout with the same key and context. Fewer than 28 bytes throws CryptographicException with “The encrypted value is too short.” Exactly 28 bytes can represent authenticated empty input. Reject altered data, nonce, tag, key or context on authentication failure with CryptographicException or a subtype.
- `KeyedHash(string hash)` returns uppercase hex without separators of HMAC-SHA256 using the duplicate-check key over the **UTF-8 bytes of the uppercase hex string** from `ClipContent.ComputeHash` in section 3. The intermediate SHA-256 examples remain valid in memory. Persist only the keyed result in `Clips.Hash` so the database alone cannot be used to compare guessed clips against plain digests.

| Value | Input before encryption | Exact associated data |
|---|---|---|
| Clips.Text | UTF-8 of GetPlainText, including full file paths | `Text:{clipId}` |
| Clips.Description | UTF-8 of the trimmed annotation | `Description:{clipId}` |
| Clips.Thumbnail | PNG bytes supplied to Add | `Thumbnail:{clipId}` |
| ClipFormats.Data | Entire raw format block, including padding and terminators | `Format:{clipId}:{format name}` |

Substitute the decimal Clips.Id and exact stored format name, preserving spaces and case. For example, a rich-text block on clip 12 uses `Format:12:Rich Text Format`. Use the parent clip ID even when the format row has a different ID. Preserve SQL NULL for absent values. A copied ciphertext fails authentication under a different clip ID, column or format name.

**Compatibility checks with synthetic data** — Use a test-only master key consisting of the 32 bytes `00 01 02 … 1F` in ascending order. These examples supplement the NUnit suite.

- Applying KeyedHash to the first 64-character digest in section 3 (Unicode “x” alone) must produce `2B82686ECB93BA2F517B366CD4FDE50CDD1F3097F19C6BCA00DEDBCDC654AFBD`.
- Decode `B622CA99B96A1444A50CE1B5B2BE6C74E11407FC6F86D771114A3544FE916A5EE4967CC1A8C75C8301` from hex and decrypt under `Text:12`. Its UTF-8 plaintext is `héllo 世界`. This is a decryption check. Fresh encryption generates a different nonce.

### Initialization and version checks

`Initialize()` returns a bool. Check the existing file **before** creating any table. If present, read `PRAGMA user_version` first and, for supported versions, check sqlite_master for a table named `ClipKey`. Close this inspection connection before file operations.

| State | Required behavior |
|---|---|
| No file | Create a new history. Return false after success. |
| Version greater than 2 | Throw InvalidOperationException with “The clipboard history was saved by a newer version of this app.” Leave the database in place. |
| Version 1 and no ClipKey **table** | Clear this database's connection pool, then delete the files with suffixes `-wal` and `-shm` followed by the main database. Create an empty encrypted history. Return true after success. No import, archive or confirmation on this path. |
| Version 1 with a ClipKey table | Preserve the file and follow normal key loading. An older build can reset the version number. Table presence is sufficient to prevent legacy deletion even if the key row is missing. |
| Other supported states, including version 0 and version 2 | Skip deletion and proceed to initialization. Return false after success, as for a preserved version-1 file. |

Open a connection, request `PRAGMA auto_vacuum = FULL` before table creation (effective on a new empty database), then `PRAGMA journal_mode = WAL`. In **one transaction** create the tables and indexes below if missing, load or create the key, cache a ClipCipher for this store, set `PRAGMA user_version = 2` and commit. A failure rolls back the transaction. The earlier legacy file deletion is outside it. Reinitializing an encrypted database preserves its rows and key. Accessing the cipher before initialization throws InvalidOperationException with “Call Initialize first.”

1. Look up ProtectedKey for Id 1. When present, call Unprotect. Wrap a CryptographicException as KeyUnavailableException with “Windows couldn't unlock the clipboard history's key.” and retain the inner exception. A returned key of any length other than 32 bytes raises KeyUnavailableException with “The clipboard history's key is damaged.”
2. When the key row is missing and any Clips row exists, throw KeyUnavailableException with “The clipboard history's key is missing.” Never generate a replacement for those clips.
3. Only when both key and clips are absent, create a fresh key, call Protect and insert the protected bytes at Id 1. A CryptographicException during protection follows the ordinary startup failure path.

`SetAsideDatabase()` returns the new path and is called only after the user chooses Yes in section 2. For both deletion and renaming, clear the matching pool with `SqliteConnection.ClearPool` using a connection with the store's connection string. Build the sibling path `{base name}.locked-{yyyyMMdd-HHmmss}.db` using the filename without extension and the injected time provider's local time. For example, `clips.locked-20261217-080110.db`. First move any remaining WAL to the new path plus `-wal`. Delete the original `-shm`, then move the main file without overwriting an existing destination. Keep the store pointed at its original path for the subsequent Initialize call.

### Schema version 2

| ClipKey column | SQLite definition and meaning |
|---|---|
| Id | INTEGER PRIMARY KEY CHECK (Id = 1) |
| ProtectedKey | BLOB NOT NULL, DPAPI-protected master key |

| Clips column | SQLite definition and meaning |
|---|---|
| Id | INTEGER PRIMARY KEY AUTOINCREMENT |
| SortOrder | INTEGER NOT NULL, largest is first |
| CreatedUtc | INTEGER NOT NULL |
| LastUsedUtc | INTEGER NOT NULL |
| Kind | INTEGER NOT NULL, ClipKind value |
| Text | BLOB NULL, encrypted derived text or paths |
| Description | BLOB NULL, encrypted user annotation |
| ImageWidth | INTEGER NULL |
| ImageHeight | INTEGER NULL |
| Hash | TEXT NOT NULL, uppercase keyed hash |
| Thumbnail | BLOB NULL, encrypted PNG preview |

| ClipFormats column | SQLite definition and meaning |
|---|---|
| Id | INTEGER PRIMARY KEY AUTOINCREMENT, also gives format order |
| ClipId | INTEGER NOT NULL REFERENCES Clips(Id) ON DELETE CASCADE |
| Format | TEXT NOT NULL |
| Data | BLOB NOT NULL, encrypted clipboard block |

Create three nonunique indexes named `IX_Clips_SortOrder` on Clips(SortOrder DESC), `IX_Clips_Hash` on Clips(Hash) and `IX_ClipFormats_ClipId` on ClipFormats(ClipId). There is no uniqueness constraint on hash or format.

Both `GetAll()` and `Get(id)` use the same summary query. Select Id, Kind, Text, Description, ImageWidth, ImageHeight, Thumbnail, CreatedUtc and LastUsedUtc from Clips, then append a tenth result using a correlated `EXISTS` check. Match ClipFormats.ClipId to the current Clips.Id and require Format to be outside the pair `CF_UNICODETEXT` and `CF_TEXT`. Read the result at zero-based index 9 as an Int64 and set `HasOtherFormats` when nonzero. Check names only, without fetching ClipFormats.Data or issuing a separate query per row. Both text formats together still count as plain text only.

Read the ID first. Decrypt Text, Description and Thumbnail in order, skipping SQL NULLs. Decode text and description as UTF-8 for in-memory display and search. If any of these three fields raises CryptographicException, return that row with null Text and Thumbnail and set Description to the public constant `ClipStore.UnreadableClipDescription`, exactly `(This clip is damaged and can't be read)`. Keep its ID, metadata and HasOtherFormats, continue reading other rows and allow deletion. This fallback affects the returned summary only. Format data is authenticated separately during paste.

### Public operations

- `Add(IReadOnlyList<ClipFormatData> formats, byte[]? thumbnail = null)` returns AddResult. Empty input throws ArgumentException for formats with “A clip needs at least one format.” Compute `Cipher.KeyedHash(ClipContent.ComputeHash(formats))` and current time. In a single transaction select one matching Id by keyed hash with limit 1. A hit updates only SortOrder and LastUsedUtc, commits and returns the same Id with IsNew false. Preserve creation time, annotation, thumbnail, ciphertext and format ordering.
- On a miss insert one Clips row with both timestamps set to now, derived Kind, dimensions whenever available regardless of Kind, keyed Hash and SQL NULL for Text, Description and Thumbnail. Obtain `last_insert_rowid()` on the same connection. With that ID, update Text and Thumbnail with their encrypted values and insert each format name and encrypted Data in **caller order**. Commit together and return the new Id with IsNew true. Use `COALESCE(MAX(SortOrder), 0) + 1` over all Clips inside each insert or promotion, even when promoting the current first row. Wall-clock ties cannot control ordering.
- `GetAll()` returns IReadOnlyList of ClipSummary ordered only by SortOrder descending. `Get(long id)` returns one summary or null. `GetFormats(long id)` decrypts each block using its exact format name and parent clip ID. Return IReadOnlyList of ClipFormatData ordered by ClipFormats.Id ascending, empty for missing clips. Propagate CryptographicException on any damaged block without returning partial data. `Count()` returns an int.
- `MoveToTop(long id)` updates order and LastUsedUtc to now. `Delete(long id)` returns true only when a row was removed and cascades to its formats. `SetDescription(long id, string? description)` saves SQL NULL for null/blank, otherwise trims and encrypts the new value with a fresh nonce. Editing does not promote or reset expiry. Missing IDs for updates are harmless.
- `ApplyRetention(int maxEntries, int? expireAfterDays)` rejects negative maxEntries with ArgumentOutOfRangeException, permits zero, and returns the total number of deleted **clips**. Within a transaction delete all outside the first maxEntries in descending order, then, if days is supplied, delete survivors with LastUsedUtc **strictly less than** UTC now minus that many days. Keep exact-cutoff rows. Store-level limits are independent of the settings UI minimum. Commit both passes together.
- App applies retention at startup, every hour, immediately after a new insertion and after settings successfully pass hotkey registration and save. Duplicate captures and pastes update last use without an immediate retention pass. Log positive deletion counts. Log SqliteException and continue on retention failure. Hourly cleanup alone does not refresh an open list, so a deleted item may remain visible until reload.

## 5. Settings and search

### File format and defaults

Use sealed record `HotkeyBinding(HotkeyModifiers Modifiers, int VirtualKey)` with static Default equal to Control plus `VirtualKeyBacktick` (VK_OEM_3, 0xC0, decimal 192). The flags enum HotkeyModifiers has None=0, Alt=1, Control=2, Shift=4 and Windows=8. SearchMode is Simple=0 or Regex=1. The canonical first-run `settings.json` data is shown below.

```json
{
  "Hotkey": {
    "Modifiers": "Control",
    "VirtualKey": 192
  },
  "MaxEntries": 1000,
  "ExpireEnabled": false,
  "ExpireAfterDays": 30,
  "SearchMode": "Simple"
}
```

`AppSettings` is a mutable sealed class with these five properties and defaults. `EffectiveExpireDays` returns nullable int, the day count when enabled and null otherwise. Exclude this property from JSON. `Clone()` copies all five into a new instance and can share the immutable hotkey. `Normalize()` modifies and returns the same instance.

| Input | Normalization |
|---|---|
| MaxEntries | Clamp to 10…100000. Constants DefaultMaxEntries=1000, MinMaxEntries=10, MaxMaxEntries=100000. |
| ExpireAfterDays | Clamp to 1…3650 regardless of enabled state. Constants MinExpireDays=1, MaxExpireDays=3650. |
| Hotkey | Replace null or VirtualKey outside 1…254 with Default. Leave other modifier values alone. |
| SearchMode | Undefined enum value becomes Simple. |

`SettingsStore.Load(string path)` uses System.Text.Json default property matching, WriteIndented true and JsonStringEnumConverter, so combinations may appear as `Control, Shift`. Normalize a successfully deserialized non-null object. Return fresh defaults for a missing file, JSON null or JsonException. A corrupt existing file stays as-is until the next save. The loader only catches JsonException. Ordinary I/O errors can reach startup handling. `Save(string path, AppSettings settings)` creates the full parent path, writes the serialized object to the same path with `.tmp` appended and moves it over the destination with overwrite. Windows sign-in startup is maintained separately.

### Filtering contract

`ClipSearch.TryCreateMatcher(string? query, SearchMode mode, out Func<ClipSummary, bool> matcher, out string? error)` returns bool. Success gives a predicate and null error. A null, empty or whitespace-only query matches everything in either mode.

- Simple splits on whitespace, removing empty tokens. Every token must be a literal substring of Text **or** Description using CurrentCultureIgnoreCase. Different tokens can be found in different fields and in any order. There is no quoting or pattern syntax.
- Regex builds a .NET Regex for the whole original query with IgnoreCase and CultureInvariant and a 250 ms timeout per match. Test each non-null field independently, Text first, then Description if necessary. A RegexMatchTimeoutException counts as false for that field. A constructor ArgumentException returns false, supplies its message as error and produces a predicate that always returns false.
- Match only the in-memory Text and Description from the decrypted summaries. A description overrides display but does not hide the original from search. File paths are searchable. Generated image dimensions, file-count prefix, labels, dates and raw rich bytes are outside the search.

## 6. Windows interop

Implement `NativeMethods` as an internal static Win32 interop layer. Use standard Win32 calling conventions, Windows BOOLs, Unicode string entry points, pointer-sized handles, pointer-sized WPARAM/LPARAM and native alignment. Set last-error capture on calls used for diagnostics. Keep delegates alive for the lifetime of installed hooks. There is no external interop package.

### Surface and constants

| Library | Functions grouped by use |
|---|---|
| user32 clipboard | AddClipboardFormatListener, RemoveClipboardFormatListener, OpenClipboard, CloseClipboard, EmptyClipboard, GetClipboardData, SetClipboardData, IsClipboardFormatAvailable, EnumClipboardFormats, RegisterClipboardFormat, GetClipboardSequenceNumber |
| kernel32 | GlobalAlloc, GlobalLock, GlobalUnlock, GlobalSize, GlobalFree, GetCurrentThreadId, GetModuleHandle |
| kernel32 process shutdown | `SetProcessShutdownParameters(uint dwLevel, uint dwFlags)` returns bool. Import from `kernel32.dll` with `SetLastError=true`. |
| user32 messages/input | RegisterHotKey, UnregisterHotKey, SendInput, GetAsyncKeyState, MapVirtualKey |
| user32 focus and placement | GetForegroundWindow, SetForegroundWindow, BringWindowToTop, AttachThreadInput, IsWindow, IsIconic, GetWindowThreadProcessId, GetClassName, GetGUIThreadInfo, ClientToScreen, GetCursorPos, MonitorFromPoint, GetMonitorInfo, GetWindowRect, SetWindowPos |
| user32 mouse and tray | SetWindowsHookEx, UnhookWindowsHookEx, CallNextHookEx, WindowFromPoint, GetAncestor, DestroyIcon |

The original also declares SetWinEventHook, UnhookWinEvent, WinEventProc, EVENT_SYSTEM_FOREGROUND=3 and WINEVENT_OUTOFCONTEXT=0 but never installs a foreground event hook. Preserve those declarations for structural parity. The active outside-click logic uses the mouse hook described below.

| Group | Values |
|---|---|
| Message window | HWND_MESSAGE=−3, WM_HOTKEY=0x0312, WM_CLIPBOARDUPDATE=0x031D, MOD_NOREPEAT=0x4000 |
| Memory | GMEM_MOVEABLE=0x0002, GMEM_ZEROINIT=0x0040 |
| Process shutdown | `ShutdownLevelDefault = 0x280` preserves default ordering. `SHUTDOWN_NORETRY = 0x1` applies to this process. Both constants are uint. |
| Placement | MONITOR_DEFAULTTONEAREST=2, SWP_NOSIZE=1, SWP_NOZORDER=4, SWP_NOACTIVATE=0x10 |
| Mouse | WH_MOUSE_LL=14, GA_ROOT=2, WM_LBUTTONDOWN=0x0201, WM_RBUTTONDOWN=0x0204, WM_MBUTTONDOWN=0x0207, WM_XBUTTONDOWN=0x020B |
| Input | INPUT_KEYBOARD=1, KEYEVENTF_KEYUP=2, MAPVK_VK_TO_CHAR=2, VK_RETURN=0x0D, VK_SHIFT=0x10, VK_CONTROL=0x11, VK_MENU=0x12, VK_LWIN=0x5B, VK_RWIN=0x5C, VK_V=0x56 |

Use sequential native structures except for the explicit union. In the following table int and uint are signed and unsigned 32-bit, ushort is unsigned 16-bit. Initialize cbSize to the actual marshalled size before each required call.

| Type | Ordered fields |
|---|---|
| POINT | int X, Y |
| RECT | int Left, Top, Right, Bottom |
| GUITHREADINFO | int cbSize, uint flags, six handles hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret, RECT rcCaret |
| MONITORINFO | int cbSize, RECT rcMonitor, RECT rcWork, uint dwFlags |
| MSLLHOOKSTRUCT | POINT pt, uint mouseData, flags, time, pointer dwExtraInfo |
| MOUSEINPUT | int dx, dy, uint mouseData, dwFlags, time, pointer dwExtraInfo |
| KEYBDINPUT | ushort wVk, wScan, uint dwFlags, time, pointer dwExtraInfo |
| InputUnion | MOUSEINPUT mi and KEYBDINPUT ki both at offset zero. The larger member is necessary for correct INPUT size. |
| INPUT | uint type followed by aligned InputUnion u. Use Marshal.SizeOf for SendInput. |

### MessageWindow

Create an IDisposable wrapper around WPF HwndSource named `NetClipboardV2Messages`, parent HWND_MESSAGE, style zero, with a window-procedure hook and public Handle. AddClipboardFormatListener failure throws InvalidOperationException “Couldn't start listening to the clipboard.” WM_CLIPBOARDUPDATE raises ClipboardUpdated. WM_HOTKEY with wParam equal to 1 raises HotkeyPressed. Mark those messages handled and return zero. Ignore other messages.

`RegisterHotkey` first unregisters any active binding, then registers ID 1 with the modifier flags OR MOD_NOREPEAT and the virtual key. Track and return success. Unregister only when registered. Dispose unregisters, removes the clipboard listener, removes the hook and disposes the source.

## 7. Capture and restore

### Capture sequence

1. On update, ignore if ClipboardAccess is unavailable or `CurrentSequence` from GetClipboardSequenceNumber equals `LastWriteSequence` (initially zero). Otherwise reset retry count to zero and stop/start the 100 ms timer. Multiple rapid changes collapse to the latest clipboard state.
2. On tick stop the timer, repeat the null and sequence guards, then call `TryRead(out List<ClipFormatData> formats)`. The internal ReadStatus values in order are Ok, Busy, Ignored, Empty. Both read and write try OpenClipboard with the message HWND up to ten times, sleeping 20 ms after each failure including the last. Always close a successfully opened clipboard in a finally block.
3. Busy means opening failed. Increment retry count and restart the timer if the count is ≤5. After the sixth busy read, log that another app kept it open and stop. A fresh update resets the cycle. Ignore Ignored and Empty without saving.
4. On Ok create an optional image thumbnail, add the formats, log ID, new/duplicate outcome and format names, run retention for new rows, then refresh history only if visible while preserving selection by ID. Log a SqliteException in this save path and continue.

### Privacy and raw reads

Register the three marker names separately from the seven captured formats. Check markers after opening and before reading any supported content.

| Marker | Ignore the entire update when… |
|---|---|
| `Clipboard Viewer Ignore` | present, regardless of value |
| `ExcludeClipboardContentFromMonitorProcessing` | present, regardless of value |
| `CanIncludeInClipboardHistory` | present with a readable block of at least four bytes whose first signed little-endian Int32 is zero |

The last marker alone with missing, short, unreadable or nonzero data permits capture. There is no source-application blacklist or password detection. These opt-outs are the only content exclusion mechanism beyond format support.

Build a map from native IDs to the seven names. Start EnumClipboardFormats at zero and walk until zero, collecting each supported ID once in reported order. Append any remaining supported IDs reported by IsClipboardFormatAvailable in default order. This may add Windows-synthesized formats. For each ID, GetClipboardData returns a borrowed handle. Reject null, GlobalSize outside 1…Int32.MaxValue or failed GlobalLock. Copy the **entire** block with Marshal.Copy and always GlobalUnlock after locking. Never free a borrowed handle. Skip failed/empty blocks. Return Ok if at least one block was captured, Empty otherwise.

### Writes and promotion

`PopupWindow.Paste(item, actualText)` returns immediately for a missing item. It requests plain text only when `actualText` is false and `item.CanPastePlainText` is true. Pass that decision as the `plainText` argument to `App.PasteAsync(clip, plainText, target)`. This distinction gives a textless clip its original content on Enter or double-click without a warning.

`App.PasteAsync` first checks the clipboard service, then calls `Store.GetFormats(clip.Id)` to decrypt all saved formats for either paste mode. If this raises CryptographicException, log `Couldn't decrypt clip {id}` with the exception and show a warning balloon titled `Couldn't paste` with “This clip is damaged and can't be read.” Return immediately with the popup open, clipboard unchanged, history order untouched and no simulated input. A summary marked unreadable can still paste its original formats if those blocks authenticate. Conversely, a readable summary does not guarantee a successful paste.

Plain mode derives text from those fresh bytes via `GetPlainText`, never from the description or preview. Return without hiding if the service or formats are missing, or if an explicitly requested plain write yields null at this stage. Hide the popup immediately before writing. Plain mode writes just CF_UNICODETEXT encoded UTF-16LE with one terminating NUL. Original mode (Actual Text or textless fallback) writes all saved formats in stored order. Leave the result on the clipboard. Neither choice changes the stored format data.

- If opening fails, log the failure, return false, show a warning balloon titled `Couldn't paste` with “Another app is holding the clipboard. Try again.” and skip promotion and sending input.
- After opening, call EmptyClipboard, resolve each known ID or register an unfamiliar stored name, allocate movable zero-initialized global memory of at least one byte, lock, copy data, unlock and submit via SetClipboardData. On lock failure free the allocation. On failed SetClipboardData free the untransferred handle. Successful submission transfers ownership to Windows. Continue after a failed format.
- In finally close the clipboard, then record the current sequence in LastWriteSequence to suppress self-capture. **Parity quirk** — the nonthrowing write returns true after a successful open even if EmptyClipboard or some or all individual writes failed. There is no rollback.
- On reported success move the existing clip to the top before awaiting PasteSender. This happens for clipboard-only use and even when sending input fails. Never create a new plain-text history entry for an app-initiated paste. No automatic clipboard recovery or restoring the previous contents.

## 8. Focus, placement and paste

### Opening and dismissing history

`ShowHistory` is a no-op before popup creation. If visible, a hotkey press while active hides it. Otherwise a request while visible calls TakeFocus and logs the result, retaining the previous target, search and selection. For a hidden popup, determine the target **before** showing the window.

| Origin | Target | Anchor source |
|---|---|---|
| Global hotkey | Current foreground HWND if eligible, otherwise zero | Query the current foreground window again for the caret, even if rejected as a target |
| Tray left click or Show history | Always zero | Cursor position |

`PasteTarget.IsPasteTarget` rejects zero, invalid HWNDs, minimized windows (IsIconic), the app's own process and these exact case-sensitive class names. Obtain the process with GetWindowThreadProcessId and class with GetClassName using a 256-character buffer.

- `Shell_TrayWnd`
- `Shell_SecondaryTrayWnd`
- `NotifyIconOverflowWindow`
- `TopLevelWindowForOverflowXamlIsland`
- `Progman`
- `WorkerW`

Do not track a previous foreground program, restore a minimized window, or choose an alternate destination when the target is missing.

### WindowPlacement and activation

1. `GetAnchor` tries GetGUIThreadInfo for the foreground thread when the HWND is nonzero. Require a caret HWND and a caret rectangle whose four fields are not all zero. A zero-width caret can qualify. Convert its left/bottom client point via ClientToScreen. Fall back to GetCursorPos on failure or absent caret.
2. `ShowFor` saves the target and calls PlaceNear on the ensured window handle. Measure the current native window rectangle. Use the monitor nearest the anchor and its rcWork. Clamp X to [work.Left, max(work.Left, work.Right − width)]. Start Y at anchor.Y + 4. If the bottom exceeds work.Bottom, use max(work.Top, anchor.Y − height − 24). Move with SetWindowPos using NOSIZE, NOZORDER and NOACTIVATE. Skip placement if monitor information fails.
3. Show and call TakeFocus **before** querying the database. Then KeepOnScreen remeasures the rectangle after any DPI change, chooses the nearest monitor to the rectangle center, and clamps both top-left coordinates to keep it in the work area, using the same rule as X above. Move only if changed. Do not resize.
4. Clear the status override and search text, reload without preserving selection, focus SearchBox and restart a one-shot 300 ms dispatcher focus check. Log opening origin, activation result and whether there is a target.
5. `ForceForeground` gets the current foreground thread and own thread. If the former is nonzero and different, try AttachThreadInput(foregroundThread, ownThread, true). Call BringWindowToTop and SetForegroundWindow on the requested handle. Return the latter's result and detach in finally only when attached.
6. `TakeFocus` considers it successful if ForceForeground succeeds and GetForegroundWindow equals the popup handle. Otherwise send Alt down, try ForceForeground, send Alt up, then verify the result and foreground handle. Call WPF Activate in either case. Diagnostic results are `focused`, `focused after Alt fallback` or `NOT focused (Windows refused)`. In the popup's source-initialized HWND hook, handle lone Alt by consuming WM_SYSCOMMAND (0x0112) when wParam masked with 0xFFF0 equals SC_KEYMENU (0xF100) and lParam is zero.
7. On focus-check tick stop the timer. Skip if hidden, editing a description or already foreground. Otherwise log the current foreground **class name** or `(none)` and retry TakeFocus once.

### Outside clicks

While visible, start an idempotent `OutsideClickWatcher`. Install a WH_MOUSE_LL hook with GetModuleHandle(null) and thread 0, retain its delegate and log installation failure with the Win32 error. On nonnegative hook code and left, right, middle or X button down, find the root of WindowFromPoint using GA_ROOT, then its process ID. For a different process, post a Dispatcher.BeginInvoke callback to hide if still visible and no description dialog is active. Same-process menus and dialogs qualify as inside.

Windows calls `HookProc` directly. Guard all synchronous work from the initial message check through posting the dispatcher callback. Catch `Exception` and log `Error in the outside-click watcher` with the exception. After the guard, always return the result of `CallNextHookEx` with the original arguments, even on error or an ignored message. Keep the hook quick, pass the click through and never read clipboard content here.

Stop and clear the hook and stop the focus timer when hidden. Dispose also stops the hook. Deactivation hides unless the description dialog is open. Cancel ordinary Closing and hide unless App.IsExiting. Retain popup size in memory for the next opening. No size or position is saved to settings.

### PasteSender.PasteIntoAsync

The clipboard write and promotion in section 7 precede these steps.

1. Revalidate the saved HWND against the exact eligibility rules. If rejected, log clipboard-only and return false. Use ForceForeground on a valid target without the popup's Alt fallback.
2. Poll GetForegroundWindow every 10 ms for at most 500 ms using monotonic TickCount64 deadlines. If the target still is not foreground, log the skip and return false.
3. Poll the high bit of GetAsyncKeyState every 10 ms for up to 1000 ms until Shift, Control, Alt, left Win, right Win and Return are all up. Wait a further 30 ms for activation. In that order, queue key-up events for any of those keys still down.
4. Append Control down, V down, V up, Control up. Use one SendInput call for this array. Each INPUT is keyboard type with virtual key and KEYEVENTF_KEYUP only on releases, other fields zero. A short send logs sent count, expected count and last Win32 error and returns false. Full count returns true. The caller takes no further action on false.
5. The original rechecks foreground before the key-release wait only. A later focus change can misdirect input. It also revalidates the HWND by current characteristics without storing its original process identity. Preserve and document these limitations. A successful send count cannot establish that the receiving application accepted the paste.

## 9. History window

### Layout and bindings

`NetClipboardV2.Views.PopupWindow` is a WPF ToolWindow titled `NetClipboardV2`, initial width 460 and height 520, minimum 280 × 200, CanResizeWithGrip, Topmost, hidden from taskbar, manual startup location, Segoe UI 13 and dynamic SystemColors.WindowBrush background. Use standard WPF controls. Thickness tuples below are left, top, right, bottom. Two values mean horizontal and vertical.

| Region | Required layout |
|---|---|
| Top, Auto | Grid margin 8,8,8,6. `SearchBox` TextBox with padding 6,4 and centered vertical content. Overlay `Search…` in GrayTextBrush, left margin 10, vertically centered, non-hit-testable, visible only for exactly empty text. |
| Middle, remaining height | `ClipList` ListBox with margin 8,0, single selection, stretched horizontal content, horizontal scrolling disabled, virtualization on with recycling. Row padding 6,5. Per-row context menu, tooltip with 700 ms initial delay, wrapped body maximum width 520. |
| Bottom, Auto | `StatusText` margin 10,6,10,8, 11.5 font, GrayTextBrush and CharacterEllipsis. |

Each row is a three-column grid, Auto, remaining width, Auto.

- Left horizontal stack centered vertically. Thumbnail Image bound to Thumbnail, shown for HasThumbnail via BoolToVisibility, maximum 120 × 60, margin 0,0,8,0, Uniform, DownOnly and left aligned. Then a kind badge shown for HasKindLabel, ControlBrush background, corner radius 3, margin 0,0,8,0, padding 5,0 and gray 11-point KindLabel.
- Center Title is vertically centered, wrapped, CharacterEllipsis, BlockLineHeight 17, maximum height 34.
- Right `ActualTextButton` says “Actual Text”, tooltip “Paste the original, with its formatting (Shift+Enter)”, margin 8,0,0,0, padding 7,1, vertically centered and nonfocusable. Initially collapsed. Use two MultiDataTriggers. Both require `OfferActualText`. One also requires the ancestor ListBoxItem's IsMouseOver and the other its IsSelected. Either trigger makes the button visible. Selected and hovered rows may both show buttons when eligible.
- A fresh `ItemMenu` context menu per item (x:Shared false) has `Paste as _plain text` (Enter, enabled by `CanPastePlainText`), `Paste _actual text` (Shift+Enter, always enabled), separator, `_Edit description…` (F2) and `_Delete` (Del). Use the clicked row's DataContext for each action. The underscores are access keys.

### ClipItem and list state

`ClipItem` is a public sealed wrapper of a ClipSummary and thumbnail-loading delegate. Expose Summary, Id, Title, CanPastePlainText, OfferActualText, HasThumbnail, Thumbnail, KindLabel, HasKindLabel and ToolTipText. Forward both paste flags directly from the summary. HasThumbnail means stored bytes are non-null even when decoding fails. KindLabel is `Files` for Files, `Image` for an image lacking thumbnail bytes, `Rich` for Other and empty otherwise. HasKindLabel tracks nonempty labels.

Decode a thumbnail lazily once per wrapper including null results. The popup additionally caches decoded ImageSource or null by long clip ID across reloads. Reload reads all summaries, drops cached IDs no longer present, recreates wrappers and applies the current filter. Capture, successful description editing and settings application preserve the selected ID where possible. New openings and search changes choose the first result. On an empty list set selected index −1. Otherwise fall back to index 0 if an ID is absent, and scroll selection into view.

ToolTipText starts with Text if non-null, otherwise Title. Truncate that body to 1500 characters plus `…` only if longer. If there is both a nonblank description and non-null Text, prepend the full description and two LF characters. Append two LF characters and `Copied {created} · last used {lastUsed}` with each timestamp converted to local time and formatted using current culture short general format `g`.

Search is synchronous on TextChanged over the complete ordered wrapper list. Replace ItemsSource with matching rows in the original order. A bad regex clears results and displays `Invalid regular expression: {error}`. This is the only status override. A successful filter clears it. Normal status is `{count} clips` when all are visible, otherwise `{count} of {total} clips`, followed by ` · Enter paste plain text · Shift+Enter actual text · Del delete · F2 describe`. Always use “clips”, even for one.

### Interaction contract

| Input | Result |
|---|---|
| Single left click on the row body | Select the row without pasting. |
| Enter or left double-click | Use the selected or double-clicked row respectively. Paste plain text when available, otherwise restore the original formats. |
| Shift+Enter or Shift+left double-click | Restore all original formats. Test the Shift flag even if other modifiers are down. |
| Actual Text button | Select the button's row and restore all original formats. |
| Paste as plain text menu item | Request the default action for the clicked row. Disabled when the row has no text, even though pressing Enter still restores that row's original content. |
| Paste actual text menu item | Restore the clicked row's original formats even when the row button is hidden. |
| Escape | Clear a nonempty search including spaces. Hide if already empty. |
| Up/Down while searching | Move by −1/+1, clamp to list bounds, scroll into view and retain search focus. |
| PageUp/PageDown while searching | As above with page size max(1, integer part of ClipList.ActualHeight / 30). Let the list handle navigation itself when it has focus. |
| Delete | Delete immediately without confirmation unless the search box has focus and nonempty text. In that case let normal text editing handle Delete. |
| F2 | Open the selected row's description editor. |
| Text input while the list has focus | Ignore empty input or a first control character. Otherwise focus SearchBox, replace SelectedText with the incoming text, move caret to the end and mark handled. |
| Close, outside click, deactivation | Hide as specified in section 8. |

Use window PreviewKeyDown and mark handled for intercepted keys. Deletion remembers the previous selected **index**, deletes the specified row in the store, removes its wrapper, filters again, then if rows remain selects min(previous index, new last index) and scrolls. A context action can refer to a row other than the current selection. Direct deletion does not purge the thumbnail dictionary until the next reload.

## 10. Settings, description and tray

### SettingsWindow

Create a single modeless window on demand. If already open, activate it. Clear the cached reference on Closed. Title `NetClipboardV2 settings`, width 460, SizeToContent Height, NoResize, CenterScreen, Segoe UI 13. Use normal taskbar/topmost defaults here. Main vertical StackPanel margin 16. Four GroupBoxes with padding 8 and 10 top margin after the first, in this order.

| Group | Contents |
|---|---|
| Open history | DockPanel with `Hotkey` label width 70 and `HotkeyBox`, read-only TextBox with hidden read-only caret and padding 4,3. Below, wrapped gray 11.5 text with margin 70,4,0,0 saying “Click the box, then press the new key combination (for example Ctrl+Shift+V).” |
| History | Horizontal “Keep up to”, `MaxEntriesBox` width 70, “clips (oldest are deleted first)”. Second row 8 lower with `ExpireCheck` “Delete clips not used for”, `ExpireDaysBox` width 50 and “days”. Both text boxes margin 6,0 and padding 4,2. Bind days enabled to the checkbox. |
| Search | `SearchModeBox` ComboBox with “Simple: every word must appear” then “Regular expression”, index equal to the enum. |
| Windows | `StartupCheck` “Start NetClipboardV2 when I sign in to Windows”. |

Below the groups use a wrapped gray 11.5 text block margin 2,10,0,0 showing “Data folder:” and a hyperlink with `DataFolderText` containing the actual path. Open that directory with Process.Start and UseShellExecute true. Next `ErrorText` wrapped Firebrick, same margin, collapsed until a message exists. Bottom right horizontal buttons with top margin 16 — default Save and IsCancel Cancel, both width 80, gap 8.

Initialize fields from current settings, registry state and data directory. Keep a local candidate binding. On HotkeyBox keyboard focus suspend global registration. On blur and again on window closed resume the app's current binding. Handle PreviewKeyDown resolving Key.System via SystemKey and mapping the WPF modifier flags. Allow bare Tab and Escape through. Consume all other keys. Ignore pure modifier presses. Bare F1…F24 are allowed. Reject other unmodified keys with “Use at least one of Ctrl, Alt, Shift or Win with the key (or a function key on its own).” For a valid key convert via KeyInterop.VirtualKeyFromKey, update the candidate and display, and clear errors.

`KeyNames.Describe` joins enabled names in the order Ctrl, Shift, Alt, Win, then the key with ` + ` separators. Use KeyInterop.KeyFromVirtualKey. For A…Z and F1…F24 use the enum name. Otherwise use MapVirtualKey with MAPVK_VK_TO_CHAR, low 16 bits, uppercase invariant if above space, else the enum name. The displayed grave-accent key depends on the keyboard layout.

**Save sequence**

1. Trim and int.TryParse the count, then days, rejecting out-of-range input with “Number of clips must be between 10 and 100,000.” (upper bound formatted N0 in current culture) or “Days must be between 1 and 3650.” Validate days even when disabled. Construct fresh settings with the candidate, entered values, checkbox and mode index bounded below by zero.
2. Normalize and try registering the new hotkey. On failure try restoring the previous one. Keep the window open and show “{binding} is already used by another app. Pick a different hotkey.” Do not save anything on this branch.
3. On success replace current settings, save JSON, apply retention immediately and refresh a visible popup. Then attempt the registry change. On UnauthorizedAccessException, IOException or SecurityException log the error and display “Settings were saved, but Windows didn't allow changing 'Run at startup'. Your organisation may block it.” Keep the window open. Prior changes and deletions stand.
4. Close on full success. Cancel discards pending edits. Previously applied changes after a registry failure persist.

### StartupRegistration

Use `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` and value `NetClipboardV2`. IsEnabled checks whether the value is a string. To apply settings create/open the writable subkey. Enabling stores Environment.ProcessPath surrounded by double quotes with no arguments. Disabling deletes just that value, tolerating absence. On startup open the existing key writable, and if the string differs from the current quoted command using OrdinalIgnoreCase comparison, replace it and log the update. Never opt in on first run by default.

### DescriptionWindow

Owned modal dialog, Title `Clip description`, width 420, auto height, NoResize, CenterOwner, hidden from taskbar, Topmost, Segoe UI 13. Vertical stack margin 16. Wrapped instruction “Shown in the list instead of the clip's own text. Leave it blank to show the text again.” followed by 8 space and a single-line `DescriptionBox` with padding 4,3. Use the same bottom button layout as settings with default OK and cancel Cancel. Initialize with the existing description or empty, focus and select all on Loaded. OK sets DialogResult true. Expose the box text as Description.

Mark the popup's dialog-open flag before ShowDialog and clear in finally. Only on true save via SetDescription and reload preserving selection. After the dialog, activate the popup and focus search. Editing changes neither raw bytes nor pasted text.

### TrayIcon

Use WinForms NotifyIcon, visible with text `NetClipboardV2`. Left click shows history. ContextMenuStrip items in order are `Show history`, `Settings…`, separator and `Exit`. Request 5000 ms balloons with Info or Warning.

- First successful first-run registration — title `NetClipboardV2 is running`, body “Copy things as usual. Press {binding} to open your clipboard history.”
- Registration conflict — warning title `Hotkey not available`, body “{binding} is already used by another app. Right-click the tray icon > Settings to pick another one.”
- Damaged format data or busy clipboard on paste — use the distinct warning messages and popup behavior in section 7.

Generate the icon in memory. Use a transparent square bitmap of side max(16, SystemInformation.SmallIconSize.Width), antialiased drawing and AntiAliasGridFit text. Fill a rounded square RGB(0,103,192) with corner radius side/4 using four quarter-circle arcs ending at side−1. Center a white bold Segoe UI “N” of 0.62 × side pixels in a rectangle of width side and height side+1. Keep the native HICON from GetHicon, wrap using Icon.FromHandle, dispose drawing resources. On disposal hide the icon, dispose its menu and NotifyIcon, then DestroyIcon the saved handle.

## 11. Diagnostics and known limits

- Initialize `log.txt` inside the data directory. Only at initialization, if its length exceeds 1,048,576 bytes, move it to `log.txt.old` overwriting the prior backup. Ignore IOException on rotation and append. A write before initialization does nothing. Serialize appends under a lock. Each line has local `yyyy-MM-dd HH:mm:ss.fff`, space, INFO or ERROR, space, message and platform newline. For errors with exceptions append a colon, space and full exception string.
- Log operational events, IDs, formats, deletion counts, focus outcomes, window classes, executable path and failures. Keep clip contents, descriptions, keys and window titles out of diagnostic messages. Opt-out depends on the copying application supplying the recognized markers. The history limit counts clips.
- Encryption covers saved content, including paths. SQLite structure, IDs, order, timestamps, Kind, dimensions, format names and keyed hashes remain readable. Each encrypted value is exactly 28 bytes longer than its original, so the byte length of the content can also be worked out. A copy of the database alone does not supply the Windows user context needed to unlock the key. The app decrypts content in memory and restores it to the live clipboard. Programs running as the same user, someone using an unlocked session and determined machine or domain administrators are outside this protection. Settings and logs remain ordinary files.
- Deleting a legacy database does not securely erase disk remnants. Never open the encrypted history with an older build. It may reset the version to 1 and write unencrypted data. Checking for the ClipKey table prevents accidental deletion after a version reset but does not convert mixed data.
- `DispatcherUnhandledException` logs `Unexpected error` with the exception, then sets `e.Handled` true **before** checking `IsExiting`. While exiting, return immediately with no dialog. Otherwise show an error OK dialog titled `NetClipboardV2` with “Something went wrong:” then a blank line, exception message, another blank line and “Details are in {full log path}”.
- `AppDomain.CurrentDomain.UnhandledException` logs `Fatal error (the app is closing)` when `IsTerminating` is true and `Fatal error (the app is continuing)` otherwise. Include `ExceptionObject` if it is an Exception, otherwise wrap its nullable string representation in a new Exception. This handler only logs the error.
- `TaskScheduler.UnobservedTaskException` logs `Unobserved error in a background task` with `args.Exception`, then calls `args.SetObserved()`. Neither last-resort handler opens a dialog. Failures before log initialization and abrupt process failures such as stack overflow may leave no log entry.
- Browser and Electron caret reporting varies. Fallback is the mouse. Concurrent apps can hold the default hotkey. A normal user process may fail to send input to an elevated target. Managed Windows policies can prevent startup registration or running a per-user copy.
- The reference does synchronous clipboard retries, SQLite work, thumbnail generation and filtering on the dispatcher. Rapid updates may be coalesced. Regex timeout applies per field. Large histories or images can delay the UI. Clipboard content can change between restoring a clip and sending the keys. These are compatibility observations, not extra features to implement.

## 12. Recreate the 63 NUnit cases

Use namespace `NetClipboardV2.Tests`. Make a public fixture class in each matching file below, with a public test method for each named row. Use NUnit Test on single cases and separate TestCase attributes for the three parameterized methods. There are 56 methods producing **18 + 8 + 13 + 8 + 8 + 4 + 4 = 63 cases**. Run on Windows with real CurrentUser DPAPI and fresh temporary databases. Use a failing protector only where specified. The suite never launches the app, uses the system clipboard or edits startup registration. All text escape sequences below describe actual characters, so `\0` denotes a NUL and `\r\n` denotes CRLF.

### TestData.cs

Provide internal static TestData helpers. UnicodeText returns a CF_UNICODETEXT record containing UTF-16LE text followed by a NUL character. AnsiText and Rtf use their matching format names and ASCII bytes including a trailing zero. FileDrop takes variable path arguments. Build a zeroed 20-byte header with u32 LE 20 at offset 0, i32 LE 1 at 16 and a UTF-16LE list after the header, each path followed by NUL and an extra NUL at the end.

Png(width, height) returns a PNG format with a synthetic 33-byte block. Use the signature from section 3, big-endian chunk length 13 at 8, ASCII IHDR at 12, big-endian dimensions at 16 and 20, and zeros elsewhere. This fixture is sufficient for metadata and unsuitable for testing the WPF decoder.

Dib(width, height, bitCount=24, colorsUsed=0, compression=0) returns a byte array. Stride is integer division of (width × bitCount + 31) by 32, then multiplied by 4. Allocate 40 header bytes, 12 mask bytes if compression=3, palette bytes per section 3, and stride × absolute height zeroed pixel bytes. Write little-endian header size 40 at 0, signed dimensions at 4 and 8, u16 planes 1 at 12, u16 depth at 14, u32 compression at 16 and u32 colorsUsed at 32.

In this same file add an internal sealed ManualTimeProvider derived from TimeProvider with mutable DateTimeOffset Now initialized from the constructor. GetUtcNow returns Now. Advance(TimeSpan by) adds that interval.

### ClipContentTests.cs — 18 cases

| Method | Inputs and required assertions |
|---|---|
| `GetText_PrefersUnicodeAndStopsAtNull` | ANSI “ansi” first, Unicode “héllo wörld” second → exactly “héllo wörld”. |
| `GetText_FallsBackToAnsi` | ANSI-only “plain ansi” → same text. |
| `GetText_ReturnsNullWithoutText` | PNG 10 × 10 → null. |
| `GetFilePaths_ReadsWideDropFiles` | Parse raw FileDrop bytes for `C:\a\one.txt` and `D:\two folder\two.png` → those exact paths in order. |
| `GetFilePaths_ToleratesGarbage` | Both bytes [1,2,3] and 40 zero bytes → empty list. |
| `GetImageSize_ReadsPngThenDib` | PNG 640 × 480 → (640,480), DIB 3 × −5 → (3,5), Unicode “x” → null. |
| `GetKind_FilesBeatTextAndTextBeatsImage` | Drop `C:\x.txt` plus “x” → Files. “cell” plus PNG 5 × 5 → Text. PNG alone → Image. Two spaces plus RTF `{\rtf1}` → Other. |
| `GetPlainText_UsesTextForFormattedClips` | RTF `{\rtf1 \b bold\b0}` plus Unicode “bold” → “bold”. |
| `GetPlainText_UsesFilePathsOnePerLine` | Drop `C:\a.txt` and `C:\b.txt` → both complete paths separated by one CRLF. |
| `GetPlainText_IsNullForImages` | PNG 5 × 5 → null. |
| `ComputeHash_IgnoresFormatOrderButNotContent` | Unicode “x” plus RTF “r” and reversed order have identical hashes. Replacing “x” with “y” changes the hash. |
| `MakePreview_CollapsesWhitespaceAndTruncates` | **Four cases** — `"  hello \r\n\t world  "` at 50 → `hello world`, `abcdef` at 3 → `abc…`, `abc` at 3 → `abc`, empty at 3 → empty. |
| `MakeTitle_UsesDescriptionThenKind` | Text “text” with description “my note” → “my note”. Image 20 × 10 → “Image 20 × 10”. `C:\dir\one.txt` → “one.txt”. `C:\a.txt` and `C:\b.txt` joined by CRLF → “2 files: a.txt, b.txt”. |
| `CanPastePlainText_FalseForImages` | Image without text → false, Text with “x” → true. |
| `OfferActualText_OnlyForTextWithOtherFormats` | Check three summaries. Kind Text with “x” and HasOtherFormats true → OfferActualText true. Same text with HasOtherFormats false → false. Kind Image with no text and HasOtherFormats true → false. |

### ClipSearchTests.cs — 8 cases

Use Invoice with Kind Text and Text `Invoice 2026-001 for ACME Ltd`, and Noted with Kind Image and Description `Team photo`.

| Method | Inputs and required assertions |
|---|---|
| `BlankQuery_MatchesEverything` | **Three cases** — null, empty and three spaces in Regex mode each construct successfully and match both samples. |
| `Simple_AllWordsMustAppearIgnoringCase` | `acme invoice` matches Invoice. `acme banana` fails. |
| `Simple_SearchesDescription` | `photo` matches Noted only. |
| `Simple_TreatsRegexCharactersLiterally` | `2026-001` matches Invoice. `20.6` fails. |
| `Regex_MatchesIgnoringCase` | `invoice \d{4}-\d+` constructs successfully and matches Invoice. |
| `Regex_InvalidPatternReportsErrorAndMatchesNothing` | `([` returns false, nonempty error and a predicate false for Invoice. |

### ClipStoreTests.cs — 13 cases

For each SetUp create a new directory under the system temporary path in `NetClipboardV2Tests\<GUID without hyphens>`. Initialize a store using `clips.db` there and a ManualTimeProvider at 2026-01-01 12:00:00 UTC. In TearDown clear all SqliteConnection pools before recursively removing just that test directory. In the table, quoted plain strings represent UnicodeText fixtures.

| Method | Arrangement and required assertions |
|---|---|
| `Initialize_CanRunTwice` | Initialize a second time. Count remains zero. |
| `Add_SavesFormatsInOrderAndSummary` | Add RTF `{\rtf1 hi}`, Unicode “hi”, ANSI “hi”. IsNew true. Format names retain order and first block matches original bytes. Summary is Text, “hi”, created at the test clock. |
| `Add_ImageStoresSizeAndThumbnail` | PNG 800 × 600 with thumbnail bytes [1,2,3] → Image with those dimensions, exact thumbnail and null Text. |
| `GetAll_ReportsWhetherClipHasOtherFormats` | Add Unicode and ANSI “plain” together, then RTF `{\rtf1 rich}` with Unicode “rich”, then PNG 5 × 5 alone. Index GetAll results by ID. Assert HasOtherFormats is false, true and true in insertion order. Also assert Get(richId) returns HasOtherFormats true. |
| `Add_NewestIsFirst` | Add “one”, “two” at the same clock time. GetAll IDs are second then first. |
| `Add_DuplicateMovesExistingToTopWithoutNewRow` | Add “one”, “two”, advance five minutes, add “one” again. Result equals first ID with IsNew false, count 2, first ID at top and LastUsedUtc equals now. |
| `Add_RejectsEmptyFormats` | Adding an empty collection throws ArgumentException. |
| `MoveToTop_ReordersAndUpdatesLastUsed` | Add “one”, “two”, advance one hour, promote first. It leads and last use equals now. |
| `Delete_RemovesClipAndItsFormats` | Add “one” with RTF “r”, delete true, Get null, formats empty, delete again false. |
| `SetDescription_SetsTrimsAndClears` | Set “  note  ” → “note”. Three spaces → null. |
| `ApplyRetention_KeepsNewestMaxEntries` | Add “clip 0” through “clip 4”, promote 0, cap at 3 without expiry. Two deleted, surviving indices [0,4,3] in order, formats for index 1 empty. |
| `ApplyRetention_ExpiresUnusedClipsOnlyWhenEnabled` | Add “old”, advance 10 days, add “recent”. Cap 1000 with null days deletes zero. With 7 days deletes one. Only recent remains, Get old returns null. |
| `ApplyRetention_UsingAClipResetsItsExpiry` | Add “used”, advance 10 days, promote it. Cap 1000 and 7 days deletes zero. |

### ClipCipherTests.cs — 8 cases

Use a ClipCipher with a randomly generated key and UTF-8 bytes of `some secret text` as Data. Use associated data `Text:1` unless stated otherwise. For cryptographic failures accept CryptographicException or a derived type.

| Method | Inputs and required assertions |
|---|---|
| `EncryptThenDecrypt_ReturnsTheOriginal` | Round-trip Data and separately an empty byte array. Expect exact original bytes in both cases. |
| `Encrypt_SameDataTwiceGivesDifferentResults` | Encrypt Data twice under the same key and context. Assert that the first 12 bytes differ and, separately, that the ciphertext from offset 28 differs. |
| `Decrypt_RejectsChangedByte` | **Three named cases**. Encrypt afresh and XOR one byte with 1. Use index 0 for `Decrypt_RejectsChangedNonce`, 12 for `Decrypt_RejectsChangedTag` and 28 for `Decrypt_RejectsChangedData`. Each decryption throws CryptographicException. |
| `Decrypt_RejectsOtherContextOtherKeyAndShortValue` | Encrypt once. Separately try context `Text:2`, another random key with the original context and the first 27 bytes with the original key and context. All three must throw CryptographicException. |
| `KeyedHash_DependsOnTheKey` | Hash the literal string `ABC` twice with the same key and once with another random key. Expect equality for the first two and a different value for the third. |
| `DpapiKeyProtector_UnlocksItsOwnKeyAndRejectsDamage` | Protect a new key with the real DpapiKeyProtector. Protected bytes differ from the key. Unprotect recovers the key exactly. XOR the last protected byte with 1 and expect CryptographicException on Unprotect. |

### ClipStoreEncryptionTests.cs — 8 cases

Use a fresh `NetClipboardV2Tests\<unique GUID in N format>\clips.db` under the system temp directory per case. Create the directory in SetUp. Clear all SQLite pools before removing only that directory in TearDown. Use the system clock. `OpenStore` creates a new store on that path, initializes it and returns it. `Execute` runs fixture SQL on a separate SQLite connection to the same file. The nested `FailingKeyProtector` throws CryptographicException with message `locked` from both Protect and Unprotect.

`ReadAllFiles` concatenates the bytes of each file in the temporary directory except names ending in `-shm` (ordinal comparison). Open for shared read with FileShare.ReadWrite and FileShare.Delete so an active WAL is included. The two scans below deliberately exercise both the open and closed database states.

| Method | Inputs and required assertions |
|---|---|
| `SavedFiles_ContainNoReadableClipContents` | Save Unicode and ANSI `SecretClipText` and RTF `{\rtf1 SecretClipText}` together with UTF-8 thumbnail bytes `SecretThumbnail`. Set `SecretDescription`. Scan while pooled connections remain open, clear all pools and scan again. In each snapshot assert absence of the three secret strings and the unkeyed ComputeHash result in both UTF-8 and UTF-16LE. Require UTF-8 `CF_UNICODETEXT` in both as a positive control. |
| `ReopenedStore_ReadsClipsAndStillFindsDuplicates` | Save Unicode `héllo 世界` with thumbnail [1,2,3]. Set description `nöte` through another store. Clear pools, reopen and check text, description, thumbnail and original format bytes exactly. Re-adding the formats returns the same ID with IsNew false. |
| `Initialize_DeletesUnencryptedHistoryOnce` | Create a version-1 database with a minimal Clips table (autoincrement Id, required integer SortOrder and nullable TEXT Text), order 1 and `OldReadableText`, without ClipKey. Clear pools. Initialize returns true, count is zero and the old UTF-8 text is absent from the files. Add Unicode `new`. Initializing another store returns false and the original store counts one row. |
| `Initialize_KeepsEncryptedHistoryWhoseVersionWasSetBack` | Store Unicode `keep me`, force user_version to 1 while retaining ClipKey, then initialize a new store. Expect false and the same readable first clip. |
| `Initialize_RefusesHistoryFromNewerVersion` | Store Unicode `keep me`, force user_version to 99 and initialize a new store. Expect InvalidOperationException and the database file still present. |
| `LockedKey_ChangesNothingUntilSetAside` | Save Unicode `locked`. Initialize a store with FailingKeyProtector and expect KeyUnavailableException. Confirm a normal store still reads the same ID. Call SetAsideDatabase on the failing store. A fresh store at the original path must be empty. Initialize the returned path with a normal store and read the original clip by ID. |
| `MissingKey_IsNotReplacedWhileClipsExist` | Save Unicode `one` and delete the ClipKey row while keeping the table. A new store's Initialize must throw KeyUnavailableException. |
| `DamagedClip_IsShownAsUnreadableAndCanBeDeleted` | Add Unicode `one` and `two`. Copy the second clip's encrypted Text and ClipFormats.Data onto the first via SQL. GetAll indexed by ID still returns “two” for the second. The first has null Text and Title equal to ClipStore.UnreadableClipDescription. Its GetFormats throws CryptographicException and Delete returns true. |

### DibConverterTests.cs — 4 cases

| Method | Inputs and required assertions |
|---|---|
| `ToBmpFile_24Bit_PixelsStartAfterHeaders` | DIB 4 × 2, default depth. Assert BM signature, embedded file length equals actual length, offset 54 and bytes from 14 exactly equal input. |
| `ToBmpFile_8Bit_IncludesColorTable` | DIB 4 × 4, depth 8 → pixel offset 1078. |
| `ToBmpFile_BitFields_IncludesMasks` | DIB 2 × 2, depth 32, compression 3 → offset 66. |
| `ToBmpFile_RejectsShortData` | Ten zero bytes → null. |

### SettingsStoreTests.cs — 4 cases

Set up an isolated temporary file path under `NetClipboardV2Tests\<unique GUID in N format>\settings.json` for each test. Tear down only that test's directory if created.

| Method | Inputs and required assertions |
|---|---|
| `Load_MissingFileGivesDefaults` | Absent file → 1000, expiry disabled, effective days null, Control + 0xC0 and Simple. |
| `SaveThenLoad_RoundTrips` | Control and Shift with 0x56, cap 250, expiry enabled, 14 days, Regex. Reload and assert binding, cap, effective days and mode. |
| `Load_CorruptFileGivesDefaults` | Write `{ not json` → default cap 1000. |
| `Load_ClampsOutOfRangeValues` | File with MaxEntries 5, ExpireAfterDays 0 and hotkey Alt with VirtualKey 0 → cap 10, days 1, default binding. |

## 13. Manual acceptance and delivery

**Manual checks for the user.** The implementing and reviewing agents should run the 63 automated cases on temporary data and leave these desktop scenarios to the user. Do not launch the tray app, send synthetic desktop input or modify startup registration during automated verification.

For manual checks, use a disposable Windows test profile and synthetic data. Set `NETCLIPBOARDV2_DATA_DIR` to a unique temporary directory before launching. Use separate disposable fixtures for upgrade and damage scenarios. The override alone does **not** isolate the live clipboard, registry, mutex or global shortcut. An enabled startup value can be refreshed to point at the test executable even without opening Settings. Legacy deletion and retention run automatically. Never use personal history for these checks.

| Scenario | Steps and expected observation |
|---|---|
| Fresh launch and tray exit | With the shortcut free, launch once. Only the tray icon remains and the welcome appears. The folder contains defaults, log and a version-2 database with one protected key row. A second instance shows the information dialog and exits. Closing history keeps the first instance running. Choose tray Exit. Expect one `Exiting (Exit chosen from the tray menu).` line, no error dialog, removal of the icon and release of the binding and mutex. Relaunch with the same files and verify no second welcome. |
| Encrypted history | Save synthetic text and an annotation. Search and paste after relaunch under the same Windows account. Check that neither the database nor its WAL contains the readable values or plain hash. Verify the format names remain visible and repeating the same copy promotes its existing ID. |
| Legacy upgrade | Use a disposable version-1 fixture without ClipKey. Expect an empty encrypted history and the deletion log entry from section 2. Save a new clip, relaunch and verify that it survives. |
| Unavailable key | In a disposable encrypted fixture with clips, remove the key row while the app is closed. Confirm the warning defaults to No. Decline and verify exit with the history still in place. Relaunch, choose Yes and verify the timestamped locked file is retained and the new history is empty. Renaming preserves the old file without restoring a missing key. |
| Damaged value | Use synthetic fixtures to test summary damage and format damage separately. A damaged summary displays the placeholder and can be deleted. A damaged format triggers the paste warning in both modes, keeps the popup open and leaves the clipboard and history order unchanged. Other clips remain usable. |
| Windows session ending | On a disposable Windows test machine, open history and type in the search box to exercise text input. At the next planned restart, verify Windows does not list NetClipboardV2 as blocking restart and no modal error appears. Inspect the previous session's log before relaunch. Its last message should be `Windows is ending the session (Shutdown); exiting now.` with no shutdown error or separate `Exiting (…)` line. Expect `Logoff` on sign-out. Record any simulated session query separately from a real restart. |
| Startup and error paths | For a handled startup failure after logging begins, expect `Startup failed` with exception details, the startup error dialog and then `Exiting (startup failed).` A failed shutdown-parameter call alone must log the Win32 error and allow startup to continue. Review the dispatcher guard, both last-resort handlers and hook forwarding against sections 8 and 11. Distinguish code review from runtime checks. |
| Plain text only | Copy text containing only Unicode and/or ANSI formats. Single-click selects without pasting. Hover and selection never show the Actual Text button. Both menu actions are enabled. Enter and Shift+Enter produce the same visible text. |
| Rich capture and replay | Copy bold non-ASCII text with a plain-text representation from a rich editor or browser. Wait for capture, copy another item, then open history from a rich editor. Enter, double-click and Paste as plain text paste the older row without formatting. Reopen and verify Shift+Enter, Shift+double-click, Actual Text and Paste actual text preserve formatting. Each paste promotes the same row without creating a plain duplicate. |
| Actual Text visibility | Check an eligible row while selected, while hovered and while neither. Hovering a second eligible row can show both buttons. Clicking its button pastes that row's original content. Check a mixed text-plus-PNG clip as well as RTF or HTML. The tooltip and status line must match section 9. |
| Clipboard-only behavior | Use tray history to choose a clip. Clipboard changes and row moves up without injected paste. Repeat from the desktop and with a target closed or minimized before delivery where possible. No minimized target is restored. Verify manual Ctrl+V still works. |
| Copied files | Copy two test files with spaces in their paths. Check displayed names and full-path search. Enter or double-click in a text editor gives full paths separated by CRLF. Use Shift+Enter or the visible Actual Text button with a disposable Explorer destination to paste the files themselves. |
| Pictures and other textless clips | Copy a bitmap or PNG without text. Check thumbnail scaling and dimensions. Even on hover or selection the button stays hidden. The plain menu item is disabled. Enter, double-click, their Shift variants and Paste actual text all restore the image without a warning. Check the same fallback for RTF or HTML without a text representation. |
| Format and identity checks | With a controlled clipboard producer, provide identical raw blocks in reversed order, then change one byte. Reversal promotes the old row and retains its original format order. Changed data creates a distinct row. Account for synthesized formats and padding when comparing real clipboard snapshots. Check the hash examples in section 3 separately. |
| Opt-out and contention | Using synthetic data, exercise each marker in section 7, including a zero and nonzero history flag. Verify excluded content creates no rows. Hold the clipboard through the retry interval, release it and copy again. The app logs exhaustion and accepts a later update. A blocked paste warns and does not promote. |
| Search and selection | Check literal all-word matching across text and description, case-insensitivity, regex error and recovery, count display, page navigation, typing from the list, two-stage Esc, Delete in a nonempty search versus Delete on a row, and selection preservation during a new capture. |
| Edit and persist | Use F2, check initial selection, cancel, save a trimmed description, find by original text and by description, then clear with blanks. Verify the content pasted never changes. Restart and check that saved rows and annotations persist. |
| Placement and focus | Try a caret-aware editor, a browser without a reported caret, a lower screen edge and two monitors at different scaling. Check on-screen placement, search focus, active-hotkey toggle, outside click delivery, right-click menu and modal editing. |
| Settings and hotkey conflict | Test bounds, bare letter rejection, function-key acceptance, cancel, re-registration after blur, a binding owned by another app and rollback to the previous binding. Confirm the conflict warning still allows tray access if present at launch. |
| Retention and startup | With synthetic rows, reduce the cap to 10 and check immediate removal and cascading format deletion. Verify expiry uses last use. In the disposable profile enable startup, inspect the quoted per-user Run value, launch a relocated copy after exit, check path refresh, then disable and verify removal. |
| Failure and logging | Inspect logs for events without synthetic clip text. Test malformed settings and first-run distinctions. Test a log larger than 1 MiB at launch. Verify rotation to one backup. A denied startup change after Save must leave JSON and retention effects applied. |

### Completion criteria for the implementing LLM

Build the tree from section 1, implement core parsing and encrypted storage first, then complete the Windows integration and layouts. Run restore, build and the full automated suite. Deliver the source tree and README, report actual build and test results, and list any deviations and desktop checks left for the user. A passing core suite alone cannot establish desktop equivalence. Keep any proposed improvements separate from the compatibility build.
