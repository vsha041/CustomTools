# NetClipboardV2 — complete rebuild specification

This document describes **NetClipboardV2** completely enough to rebuild it from scratch without the original
source. It covers behaviour, architecture, every type and method, the database schema, the Win32 calls, the
exact algorithms, the XAML layouts, the project files and the tests. It also lists the pitfalls found while
building it; skipping them brings back real bugs.

Read it all before you start. Where this document gives code, reproduce its logic exactly. Where it gives
only a description, any implementation with the same behaviour is fine.

---

## 1. What the app is

A small clipboard-history tool for Windows, a basic take on the open-source clipboard manager *Ditto*:

- It runs in the background with a notification-area (tray) icon and **no main window**.
- It saves everything copied to the Windows clipboard (7 formats, raw bytes) in a local SQLite database,
  **encrypted** with a key that only the user's Windows account can unlock.
- **Ctrl + `** (backtick) opens a popup list of earlier clips near the text cursor. You search, then paste
  a clip **as plain text** by default (Enter or double-click) or **as the actual text, with its formatting**
  (Shift+Enter, Shift+double-click or a per-row "Actual Text" button) straight into the app you were using.
  Clips without text (images) always paste their original content.
- It runs as a normal user. **Nothing may need admin rights** (the target PC has no admin access).
- It is local only: no network, no telemetry, no login.

### 1.1 Hard constraints (from the owner)

These come from the owner's own requirements, given while the app was designed. They are not visible in the
repository itself, but they are binding.

| Constraint | Consequence |
|---|---|
| Target: Windows 11, user is **not admin** | Per-user only: HKCU registry, `%LOCALAPPDATA%`, manifest `asInvoker`. No services, no installers, no HKLM. |
| Only **source code** can be moved to the target PC; it is built there with `dotnet build` | No binary files in the repo (no `.ico`, no images, no DLLs). The tray icon is drawn in code. |
| Target PC has the .NET 10 SDK, the .NET 10 Desktop Runtime 10.0.15, and NuGet access | Framework-dependent build targeting `net10.0-windows`. |
| Tests must use **NUnit** (known to work on the target PC) | Not xUnit or MSTest. |
| **All of the app's C# in one file**: `NetClipboardV2.cs` | Only the 4 XAML layout files, `app.manifest` and the `.csproj` sit beside it. Tests may be split across several files. |
| Separate identity from its sibling app "NetClipboard" (V1) | Every name inside Windows uses `NetClipboardV2`: data folder, mutex, Run value, window class and titles, environment variable. |

---

## 2. Repository layout

```
NetClipboardV2/
├─ .gitignore                         standard `dotnet new gitignore` output (ignores bin/, obj/, .vs/ …)
├─ NetClipboardV2.sln                 classic .sln format (not .slnx), 2 projects
├─ README.md                          user-facing readme
├─ REBUILD_SPEC.LLM1.md             this file
├─ src/NetClipboardV2/
│  ├─ NetClipboardV2.csproj           WPF app (WinExe)
│  ├─ NetClipboardV2.cs               ALL C# of the app (~3,400 lines)
│  ├─ App.xaml                        Application: no StartupUri, resources
│  ├─ PopupWindow.xaml                history popup layout
│  ├─ SettingsWindow.xaml             settings window layout
│  ├─ DescriptionWindow.xaml          "edit description" dialog layout
│  └─ app.manifest                    asInvoker + per-monitor-V2 DPI
└─ tests/NetClipboardV2.Tests/
   ├─ NetClipboardV2.Tests.csproj     NUnit, references the app project
   ├─ TestData.cs                     helpers that build raw clipboard bytes + a fake clock
   ├─ ClipContentTests.cs
   ├─ DibConverterTests.cs
   ├─ ClipCipherTests.cs
   ├─ ClipStoreTests.cs
   ├─ ClipStoreEncryptionTests.cs
   ├─ ClipSearchTests.cs
   └─ SettingsStoreTests.cs
```

Create the solution with `dotnet new sln -n NetClipboardV2 --format sln`. Add the app project, then add the
test project with `dotnet sln add --solution-folder tests tests/NetClipboardV2.Tests/NetClipboardV2.Tests.csproj`.
(Newer SDKs try to add the test project's referenced app project again and fail with "Solution folder 'src'
already contains a project…" unless you give an explicit solution folder.)

---

## 3. Project files (reproduce exactly)

### 3.1 `src/NetClipboardV2/NetClipboardV2.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseWPF>true</UseWPF>
    <!-- Only for the tray icon (System.Windows.Forms.NotifyIcon); WPF has no tray icon of its own. -->
    <UseWindowsForms>true</UseWindowsForms>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <Version>0.1.0</Version>
    <Product>NetClipboardV2</Product>
    <!-- WFO0003 is a WinForms hint; this is a WPF app, which takes its DPI mode from app.manifest. -->
    <NoWarn>$(NoWarn);WFO0003</NoWarn>
  </PropertyGroup>

  <ItemGroup>
    <!-- WinForms is only used for the tray icon; keep its names from clashing with WPF's. -->
    <Using Remove="System.Windows.Forms" />
    <Using Remove="System.Drawing" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.Data.Sqlite" Version="10.0.16" />
  </ItemGroup>

</Project>
```

### 3.2 `tests/NetClipboardV2.Tests/NetClipboardV2.Tests.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <!-- Windows-only because the code under test now lives in the WPF app project. -->
    <TargetFramework>net10.0-windows</TargetFramework>
    <LangVersion>latest</LangVersion>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="coverlet.collector" Version="6.0.4" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.0" />
    <PackageReference Include="NUnit" Version="4.3.2" />
    <PackageReference Include="NUnit.Analyzers" Version="4.7.0" />
    <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
  </ItemGroup>

  <ItemGroup>
    <Using Include="NUnit.Framework" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\NetClipboardV2\NetClipboardV2.csproj" />
  </ItemGroup>

</Project>
```

### 3.3 `src/NetClipboardV2/app.manifest`

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="NetClipboardV2.app"/>

  <!-- Runs as the normal user; never asks for admin. -->
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security>
      <requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
        <requestedExecutionLevel level="asInvoker" uiAccess="false" />
      </requestedPrivileges>
    </security>
  </trustInfo>

  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <!-- Windows 10 and 11 -->
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}" />
    </application>
  </compatibility>

  <!-- Per-monitor DPI awareness, so caret and screen positions are real pixels on every monitor. -->
  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/PM</dpiAware>
      <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2, PerMonitor</dpiAwareness>
    </windowsSettings>
  </application>
</assembly>
```

---

## 4. Structure of `NetClipboardV2.cs`

The file uses **block-scoped namespaces**, repeated as needed, with `using` directives **inside** each
namespace block. This matters: the tray-icon block needs `System.Drawing` and `System.Windows.Forms`, which
would clash with WPF names (`Brushes`, `Image`, `Application`, …) if they were file-wide.

Order of sections:

1. File header comment, then the assembly attribute (it must come before any namespace):
   ```csharp
   [assembly: System.Windows.ThemeInfo(
       System.Windows.ResourceDictionaryLocation.None,
       System.Windows.ResourceDictionaryLocation.SourceAssembly)]
   ```
2. **CORE** (`namespace NetClipboardV2.Core`, public types, no UI): `ClipFormatNames`, models
   (`ClipFormatData`, `ClipKind`, `AddResult`, `ClipSummary`), `ClipContent`, `DibConverter`,
   `IKeyProtector` + `DpapiKeyProtector` + `KeyUnavailableException` + `ClipCipher`, `ClipStore`, `SearchMode` + `ClipSearch`, `HotkeyModifiers` + `HotkeyBinding` + `AppSettings` + `SettingsStore`.
3. **INTEROP** (`namespace NetClipboardV2.Interop`): `internal static class NativeMethods`.
4. **SERVICES** (`namespace NetClipboardV2.Services`, internal): `Log`, `MessageWindow`, `ClipboardAccess`
   (+ `ReadStatus`), `PasteTarget`, `PasteSender`, `WindowPlacement`, `OutsideClickWatcher`,
   `ThumbnailFactory`, `StartupRegistration`, `KeyNames`, `TrayIcon`.
5. **VIEWS** (`namespace NetClipboardV2.Views`): `ClipItem`, `PopupWindow` (partial, code-behind),
   `SettingsWindow` (partial), `DescriptionWindow` (partial).
6. **APP** (`namespace NetClipboardV2`): `App` (partial, code-behind of App.xaml).

**Important WPF detail:** WPF projects do **not** get `System.IO` as an implicit global using (it would clash
with `System.Windows.Shapes.Path`). Every namespace block that uses `File`, `Directory` or `Path` must say
`using System.IO;` itself (that includes the Core blocks for `ClipContent`, `ClipStore` and `AppSettings`).

The implicit usings in this WPF project are exactly (from the generated `GlobalUsings.g.cs`): `System`,
`System.Collections.Generic`, `System.Linq`, `System.Threading`, `System.Threading.Tasks`. WPF drops both
`System.IO` and `System.Net.Http` from the usual SDK list; nothing in the app needs `System.Net.Http`.

---

## 5. Behaviour specification

### 5.1 Startup

1. Register a dispatcher unhandled-exception handler: log `Unexpected error` with the exception and mark it
   handled. If `IsExiting` is true, stop there: **never show a dialog while exiting** (pitfall P14). Otherwise
   show the MessageBox *"Something went wrong:\n\n{message}\n\nDetails are in {data folder}\log.txt"*
   (title `NetClipboardV2`, Error icon) so the app keeps running.
   Also register last-resort logging for errors that never reach that handler:
   ```csharp
   AppDomain.CurrentDomain.UnhandledException += (_, args) =>
       Log.Error($"Fatal error (the app is {(args.IsTerminating ? "closing" : "continuing")})",
           args.ExceptionObject as Exception ?? new Exception(args.ExceptionObject?.ToString()));
   TaskScheduler.UnobservedTaskException += (_, args) =>
   {
       Log.Error("Unobserved error in a background task", args.Exception);
       args.SetObserved();
   };
   ```
   (Before the log is initialised in step 4, these log nothing, like every other log call.)
2. Single instance: `new Mutex(initiallyOwned: true, @"Local\NetClipboardV2-SingleInstance", out createdNew)`.
   If another instance exists, show the MessageBox *"NetClipboardV2 is already running. Look for its icon in
   the notification area."* (Information), dispose the mutex and shut down.
3. Data folder: environment variable `NETCLIPBOARDV2_DATA_DIR` if it is set and non-empty, else
   `%LOCALAPPDATA%\NetClipboardV2`. Create it.
4. Start the log (`log.txt` in the data folder). Log `Starting NetClipboardV2 {assembly version} from {process path}`.
   Then call `SetProcessShutdownParameters(0x280, SHUTDOWN_NORETRY = 0x1)` (default shutdown order; tells Windows
   to end this background app at restart/shutdown without a "this app is preventing restart" prompt). On
   failure, log `Couldn't set shutdown parameters (error {win32 error}).` and continue. See §5.13 and pitfall P14.
5. Settings: `settings.json` in the data folder. First run means the file doesn't exist; then save the defaults.
6. Database: `clips.db` in the data folder. `Initialize()` (§6.5), then apply retention.
   - If it returns true, log `Deleted the old, unencrypted history and started a new, encrypted one.`
   - On `KeyUnavailableException`: log `Couldn't unlock the clipboard history` with the exception, and show a
     Yes/No MessageBox (Warning, **default No**): *"Your saved clipboard history can't be read. {ex.Message}\n\nThis
     can happen after an administrator resets your password, or if the history came from another PC or Windows
     account. On a work PC it can be temporary: try connecting to your company network and signing in
     again.\n\nStart a new history? The old one is renamed and kept.\n\nYes: start a new history\nNo: exit and change
     nothing"*. Yes → `SetAsideDatabase()`, log `Kept the locked history as {file name}; starting a new one.`,
     `Initialize()` again, continue. No → `ExitApp("the history's key couldn't be unlocked")`.
7. Create the hidden message window (clipboard listener + hotkey), the clipboard accessor, the popup (and
   **prewarm** it), and the tray icon.
8. Start the hourly retention timer.
9. `StartupRegistration.RefreshPathIfEnabled()` (catch `UnauthorizedAccessException`, `IOException` and
   `SecurityException`, and log them).
10. Register the hotkey. If that fails, log an error and show a **warning** balloon: title *"Hotkey not
    available"*, text *"{hotkey} is already used by another app. Right-click the tray icon > Settings to pick
    another one."*, then stop here. On success, log `Hotkey {hotkey} registered.`; on first run, also show an
    info balloon: title *"NetClipboardV2 is running"*, text *"Copy things as usual. Press {hotkey} to open your
    clipboard history."*

If steps 3–10 throw `IOException`, `UnauthorizedAccessException`, `SqliteException`,
`InvalidOperationException` or `CryptographicException`: log *"Startup failed"*, show the MessageBox *"NetClipboardV2 couldn't
start:\n\n{message}"* (Error), and exit.

`App.xaml` has `ShutdownMode="OnExplicitShutdown"` and **no StartupUri**; the app lives in the tray.

### 5.2 Capturing the clipboard

- A hidden message-only window calls `AddClipboardFormatListener`; Windows sends `WM_CLIPBOARDUPDATE` (0x031D)
  on every change.
- On `WM_CLIPBOARDUPDATE`: if `GetClipboardSequenceNumber()` equals the sequence number recorded right after
  **this app's own last write**, ignore it (that was our own paste). Otherwise reset the retry counter and
  (re)start a **100 ms one-shot timer** (debounce: apps often update the clipboard several times in a row).
- When the timer fires: stop it; check the own-write sequence again; call `TryRead`:
  - `Busy` (couldn't open the clipboard): retry by restarting the timer, up to 5 times, then log
    *"Gave up reading the clipboard: another app kept it open."*
  - `Ignored` or `Empty`: do nothing.
  - `Ok`: if `GetKind(formats) == Image`, make a thumbnail; `Store.Add(formats, thumbnail)`; log
    `Captured clip {id} (new|already saved, moved to top; {comma-separated format names}).`; if the clip was new,
    apply retention; refresh the popup if it is visible. Catch `SqliteException` and log it.
- **Never log clip contents**, only ids, format names and events.

#### Formats saved (Ditto's 7 defaults)

| Stored name | Win32 id |
|---|---|
| `CF_UNICODETEXT` | 13 |
| `CF_TEXT` | 1 |
| `Rich Text Format` | `RegisterClipboardFormat("Rich Text Format")` |
| `HTML Format` | `RegisterClipboardFormat("HTML Format")` |
| `CF_HDROP` | 15 |
| `CF_DIB` | 8 |
| `PNG` | `RegisterClipboardFormat("PNG")` |

#### "Don't record" markers (check after opening, before reading)

Skip the copy (`Ignored`) if any of these is true:
- format `"Clipboard Viewer Ignore"` is available;
- format `"ExcludeClipboardContentFromMonitorProcessing"` is available;
- format `"CanIncludeInClipboardHistory"` is available **and** its data is ≥ 4 bytes and the first int32
  (little-endian) is 0.

Password managers set these.

#### Read order

Keep the order the copying app used: walk `EnumClipboardFormats(0)`, `EnumClipboardFormats(id)`, … and collect
the wanted ids in that order (no duplicates). Then append any wanted id not seen during the walk for which
`IsClipboardFormatAvailable` is true. For each, `GetClipboardData(id)` → `GlobalSize` → `GlobalLock` → copy the
bytes → `GlobalUnlock`. Keep only formats with ≥ 1 byte. Status is `Ok` if at least one format was read,
else `Empty`. Always `CloseClipboard()` in a `finally`.

Note: Windows synthesises some formats (`CF_TEXT` from `CF_UNICODETEXT` and vice versa), so text clips
normally store both. That is expected (Ditto does the same).

#### Opening the clipboard

`OpenClipboard(messageWindowHandle)`, up to **10 attempts**; after **every** failed attempt, including the
tenth, `Thread.Sleep(20)`. So giving up takes about 200 ms. Reading and writing use the same loop.

### 5.3 The popup (history window)

Opened by the hotkey (or a left click on the tray icon / "Show history" in the tray menu).

**`App.ShowHistory(fromHotkey)`:**
- If the popup is visible: if `fromHotkey` and the popup is active → hide it (the hotkey toggles). Otherwise
  `TakeFocus()` and log `History already open; bringing it to the front: {result}.`
- Else:
  - `target = fromHotkey ? PasteTarget.FromForegroundWindow() : IntPtr.Zero` (from the tray there is no
    target, because the taskbar is in front).
  - `anchor = WindowPlacement.GetAnchor(fromHotkey ? GetForegroundWindow() : IntPtr.Zero)`.
  - `activation = popup.ShowFor(target, anchor)`.
  - Log `Opened history (hotkey|tray): {activation}; paste target found|none (clipboard only).`

**`PopupWindow.ShowFor(target, anchor)`. The order matters (see pitfall P1):**
1. Remember `target`.
2. `WindowPlacement.PlaceNear(hwnd, anchor)`, then `Show()`, then `activation = TakeFocus()`, then
   `WindowPlacement.KeepOnScreen(hwnd)`.
3. **Only then** clear the status message, clear the search box, reload the list (no kept selection), focus
   the search box, and (re)start the 300 ms focus-check timer.
4. Return `activation`.

**`TakeFocus()`:**
```csharp
if (ForceForeground(Handle) && GetForegroundWindow() == Handle) { Activate(); return "focused"; }
var focused = SetForegroundWithAltNudge(Handle) && GetForegroundWindow() == Handle;
Activate();
return focused ? "focused after Alt fallback" : "NOT focused (Windows refused)";
```

**Focus check** (300 ms after opening, one shot): if the popup is visible, no dialog is open, and the foreground
window isn't the popup, log `Popup lost focus right after opening (now in front: window class '{class}'); retry:
{TakeFocus()}.` (class name only, or `(none)`).

**Prewarm** (at startup): reload the list; set `Left = Top = -32000`; `ShowActivated = false`; `Show()`;
`Hide()`; `ShowActivated = true`. This creates the window and lays it out once, so the first real open is fast.

**WndProc hook on the popup** (added in `SourceInitialized`): swallow `WM_SYSCOMMAND` (0x0112) when
`(wParam & 0xFFF0) == SC_KEYMENU (0xF100)` and `lParam == 0`. That is a lone Alt press; without this, the Alt
fallback would open the window's system menu.

**Hiding:**
- `Deactivated` → hide, unless a dialog (description) is open.
- `Closing` → if the app isn't exiting, cancel and hide (the X button only hides).
- **Click outside**: while the popup is visible, a low-level mouse hook watches clicks; any mouse-button-down
  outside this process's windows hides it (unless a dialog is open). This works even if Windows never gave
  the popup focus (see pitfall P2). Start the hook when `IsVisible` becomes true; stop it (and the focus-check
  timer) when it becomes false.

**List content:**
- Load all clips (`Store.GetAll()`, newest first), wrap each in a `ClipItem`, filter with the current search
  text and mode.
- Thumbnail cache: a `Dictionary<long, ImageSource?>` keyed by clip id. On reload, remove ids that no longer
  exist. Thumbnails load lazily (only when a row is rendered).
- Invalid regex: show no items, and the status text `Invalid regular expression: {error}`.
- Selection after filtering: keep the requested id if it is still visible, else index 0 (or none if the list
  is empty). Scroll the selected item into view.
- Status text: `{n} clips` (or `{n} of {total} clips` when filtered) + ` · Enter paste plain text · Shift+Enter
  actual text · Del delete · F2 describe`, unless a message is set (the only message is the invalid-regex one).
- `RefreshIfVisible()` reloads with the selection kept (called after a capture, settings change or
  description change).

**Keyboard (`PreviewKeyDown` on the window):**

| Key | Action |
|---|---|
| Enter | Paste the selected clip as plain text; the actual text (original, with formatting) if Shift is held |
| Esc | Clear the search if it has text, else hide |
| Down / Up | When the search box has focus: move the selection by ±1 |
| PgDn / PgUp | When the search box has focus: move by ±`max(1, ListActualHeight / 30)` |
| Delete | Only when the search box doesn't have focus, **or** it is empty: delete the selected clip |
| F2 | Edit the selected clip's description |

All the above set `e.Handled = true` when they act. Selection moves clamp to `[0, count-1]` and scroll into view.

**Typing while the list has focus** goes to the search box (`PreviewTextInput` on the ListBox: ignore empty or
control characters; focus the search box; `SelectedText = e.Text`; caret to the end; handled).

**Mouse:**
- A single click only selects a row; it never pastes.
- Double-click (left button) on a row → paste as plain text (the actual text if Shift is held).
- "Actual Text" button on the row → select that row, paste the actual text (original, with formatting). The
  button has `Focusable=False` and is visible only when `OfferActualText` is true (the clip has text **and**
  other formats, so the result differs from the default) **and** the row is hovered **or** selected.
- Right-click menu on rows: *Paste as plain text* (Enter, disabled when the clip has no text), *Paste actual
  text* (Shift+Enter), separator, *Edit description…* (F2), *Delete* (Del).

**Paste from the popup (`PopupWindow.Paste(item, actualText)`):** `plainText = !actualText &&
item.CanPastePlainText`, then `await App.PasteAsync(item.Summary, plainText, target)`. So the default is plain
text, and a clip without text (an image) falls back to pasting its original content; nothing is ever blocked.

**Delete:** remember the selected index, delete from the store, remove from the in-memory list, re-filter, then
select `min(index, count-1)` and scroll to it. **No confirmation.**

**Edit description:** open `DescriptionWindow(currentDescription)` with `Owner = popup` as a modal dialog. Set a
`_dialogOpen` flag around `ShowDialog()` (so the popup doesn't hide on deactivate or outside click). On OK:
`Store.SetDescription(id, text)` and reload with the selection kept. Afterwards `Activate()` and focus the
search box.

### 5.4 Pasting

**`App.PasteAsync(clip, plainText, target)`:**
1. Load the clip's formats from the store; if there are none, stop. On `CryptographicException` (damaged data): log
   `Couldn't decrypt clip {id}` with the exception, show a warning balloon *"Couldn't paste"* / *"This clip is damaged
   and can't be read."* and stop. The popup stays open.
2. Plain text: `text = ClipContent.GetPlainText(formats)`; if null, stop. Hide the popup, then
   `clipboard.WriteText(text)` (only `CF_UNICODETEXT` = UTF-16LE of `text + "\0"`).
   Formatted: hide the popup, then `clipboard.Write(formats)` (all saved formats in their stored order).
3. If writing failed: warning balloon *"Couldn't paste"* / *"Another app is holding the clipboard. Try again."*
   and stop.
4. `Store.MoveToTop(clip.Id)` (no duplicate row is created: our own write is skipped by the sequence-number
   check).
5. `await PasteSender.PasteIntoAsync(target)`.

The pasted content **stays on the clipboard** afterwards (like Windows' own Win+V).

**Where a paste goes:** only into the window that was in front when the hotkey was pressed. When there is no
valid target (opened from the tray, desktop or taskbar in front, or the window was minimized or closed in the
meantime) the clip is only put on the clipboard, with **no notification**, and **minimized windows are never
restored**.

**`PasteTarget.IsPasteTarget(hwnd)`** is true when: hwnd ≠ 0, `IsWindow`, **not** `IsIconic`, the owning process
isn't this process, and the window class is **not** one of: `Shell_TrayWnd`, `Shell_SecondaryTrayWnd`,
`NotifyIconOverflowWindow`, `TopLevelWindowForOverflowXamlIsland`, `Progman`, `WorkerW`.
`FromForegroundWindow()` returns `GetForegroundWindow()` if that passes, else `IntPtr.Zero`.

**`PasteSender.PasteIntoAsync(target)`:**
```csharp
private static readonly ushort[] KeysToRelease = [VK_SHIFT, VK_CONTROL, VK_MENU, VK_LWIN, VK_RWIN, VK_RETURN];

if (!PasteTarget.IsPasteTarget(target)) { Log.Info("No window to paste into; the clip is on the clipboard only."); return false; }
ForceForeground(target);
// wait up to 500 ms (poll every 10 ms with await Task.Delay(10)) for GetForegroundWindow() == target
// if still not: Log.Info("Paste skipped: the target window didn't come to the front."); return false;
// wait up to 1000 ms (poll every 10 ms) until none of KeysToRelease is down  (GetAsyncKeyState(k) & 0x8000)
await Task.Delay(30);                                   // let the target finish activating
var inputs = new List<INPUT>();
foreach (var key in KeysToRelease.Where(IsDown)) inputs.Add(KeyInput(key, up: true));   // release keys still held
inputs.Add(KeyInput(VK_CONTROL, false)); inputs.Add(KeyInput(VK_V, false));
inputs.Add(KeyInput(VK_V, true));        inputs.Add(KeyInput(VK_CONTROL, true));
var sent = SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<INPUT>());
// if sent != inputs.Count: Log.Error($"SendInput sent {sent} of {inputs.Count} key events (error {GetLastWin32Error})"); return false;
return true;
```
Why it waits for keys: the user is still holding Shift from Shift+Enter, so the target would otherwise see
Ctrl+**Shift**+V.

### 5.5 Writing the clipboard

```csharp
if (!Open()) { Log.Error("Couldn't open the clipboard to paste."); return false; }
try {
    EmptyClipboard();
    foreach (var f in formats) {
        var id = knownIds.TryGetValue(f.Format, out var k) ? k : RegisterClipboardFormat(f.Format);
        var h = WriteGlobal(f.Data);
        if (h != IntPtr.Zero && SetClipboardData(id, h) == IntPtr.Zero) GlobalFree(h);
    }
} finally {
    CloseClipboard();
    LastWriteSequence = GetClipboardSequenceNumber();   // used to skip capturing our own write
}
return true;
```
`WriteGlobal`: `GlobalAlloc(GMEM_MOVEABLE | GMEM_ZEROINIT, max(len, 1))` → `GlobalLock` → copy →
`GlobalUnlock`. **`GMEM_ZEROINIT` is required** (pitfall P3). On a lock failure, free the block and return 0.
After a successful `SetClipboardData` the system owns the memory: don't free it.

### 5.6 Window placement (physical pixels)

**`GetAnchor(foreground)`:** if `foreground ≠ 0`: get its thread (`GetWindowThreadProcessId`), call
`GetGUIThreadInfo(thread, ref info)` with `info.cbSize = sizeof(GUITHREADINFO)`. If that succeeds, `hwndCaret ≠ 0`
and `rcCaret` isn't all zeros, then point = (rcCaret.Left, rcCaret.Bottom); `ClientToScreen(hwndCaret, ref point)`;
return it. Otherwise return `GetCursorPos`. (Browsers and Electron apps usually don't report a caret, so they get
the mouse position.)

**`PlaceNear(window, anchor)`:** take the window size from `GetWindowRect`. Monitor = `MonitorFromPoint(anchor,
MONITOR_DEFAULTTONEAREST)`; work area = `GetMonitorInfo(...).rcWork`.
`x = clamp(anchor.X, work.Left, max(work.Left, work.Right - width))`; `y = anchor.Y + 4`; if
`y + height > work.Bottom` then `y = max(work.Top, anchor.Y - height - 24)` (open above).
`SetWindowPos(window, 0, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE)`.

**`KeepOnScreen(window)`:** take the window rect; monitor from the window's centre point; clamp left/top into
the work area the same way; call `SetWindowPos` only if the position changed. (Showing on a monitor with a
different DPI can resize the window.)

### 5.7 Taking focus (pitfall P1)

```csharp
public static bool ForceForeground(IntPtr hwnd)
{
    var foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
    var ownThread = GetCurrentThreadId();
    var attached = foregroundThread != 0 && foregroundThread != ownThread
                   && AttachThreadInput(foregroundThread, ownThread, true);
    try { BringWindowToTop(hwnd); return SetForegroundWindow(hwnd); }
    finally { if (attached) AttachThreadInput(foregroundThread, ownThread, false); }
}

public static bool SetForegroundWithAltNudge(IntPtr hwnd)   // fallback only
{
    var size = Marshal.SizeOf<INPUT>();
    SendInput(1, [KeyInput(VK_MENU, up: false)], size);
    var result = ForceForeground(hwnd);
    SendInput(1, [KeyInput(VK_MENU, up: true)], size);
    return result;
}

public static INPUT KeyInput(ushort key, bool up) => new()
{
    type = INPUT_KEYBOARD,
    u = new InputUnion { ki = new KEYBDINPUT { wVk = key, dwFlags = up ? KEYEVENTF_KEYUP : 0 } },
};
```
Do **not** change the system foreground-lock timeout (`SPI_SETFOREGROUNDLOCKTIMEOUT`); that changes a Windows
setting.

### 5.8 Outside-click watcher

`OutsideClickWatcher(Dispatcher dispatcher, Action onOutsideClick)`:
- `Start()`: if not hooked, `SetWindowsHookEx(WH_MOUSE_LL = 14, callback, GetModuleHandle(null), 0)`. **Keep the
  delegate in a field** so the GC can't collect it. On failure log
  `Couldn't watch for clicks outside the popup (error {win32 error}).`
- `Stop()`: `UnhookWindowsHookEx`, reset the handle. `Dispose()` calls `Stop()`.
- Callback: if `nCode >= 0` and `wParam` is one of `WM_LBUTTONDOWN 0x0201`, `WM_RBUTTONDOWN 0x0204`,
  `WM_MBUTTONDOWN 0x0207`, `WM_XBUTTONDOWN 0x020B`: read `MSLLHOOKSTRUCT` from `lParam`;
  `root = GetAncestor(WindowFromPoint(info.pt), GA_ROOT = 2)`; if the root's process id ≠ this process id →
  `dispatcher.BeginInvoke(onOutsideClick)`. Always return `CallNextHookEx(...)` (the click still reaches the
  clicked app). Keep the callback fast. Wrap everything before `CallNextHookEx` in `try`/`catch (Exception)`
  that logs `Error in the outside-click watcher` and still calls `CallNextHookEx`: Windows calls this function
  directly, so an exception escaping it would crash the app with no log entry.
- Clicks on the popup, its context menu, tooltips or dialogs belong to this process, so they are ignored.

### 5.9 Tray icon

WinForms `NotifyIcon` (the only WinForms use):
- Icon drawn in code at `max(16, SystemInformation.SmallIconSize.Width)` px: transparent background; a rounded
  square in RGB(0, 103, 192) (corner radius = size/4, path built from 4 arcs of diameter 2·radius, with the right
  and bottom edges at `size - 1`); a white bold **"N"** in "Segoe UI" at `size * 0.62` px (GraphicsUnit.Pixel),
  centred in `RectangleF(0, 0, size, size + 1)`; AntiAlias smoothing; AntiAliasGridFit text.
  `bitmap.GetHicon()` → `Icon.FromHandle`; call `DestroyIcon` on dispose.
- Tooltip text: `NetClipboardV2`.
- Context menu (`ContextMenuStrip`): **Show history**, **Settings…**, separator, **Exit**.
- Left mouse click → show history (from the tray, so no paste target).
- `ShowBalloon(title, text, warning)`: `ShowBalloonTip(5000, title, text, warning ? Warning : Info)`.
- Dispose: `Visible = false`, dispose the menu and the icon, `DestroyIcon(handle)`.

### 5.10 Settings window

Opened from the tray menu. Only one instance: if it is open, `Activate()` it. Clear the reference on `Closed`.

Fields, loaded from current settings:
- **Hotkey** box (read-only TextBox) showing `KeyNames.Describe(hotkey)`.
  - `GotKeyboardFocus` → `App.SuspendHotkey()` (unregister); `LostKeyboardFocus` and window `OnClosed` →
    `App.ResumeHotkey()` (re-register the saved hotkey). This stops the hotkey from opening the popup while
    you record a new one.
  - `PreviewKeyDown`: `key = e.Key == Key.System ? e.SystemKey : e.Key`; modifiers from `Keyboard.Modifiers`
    (Control, Shift, Alt, Windows → `HotkeyModifiers`). If there are no modifiers and the key is Tab or Escape,
    let it through (don't handle). Otherwise `e.Handled = true`. Ignore pure modifier keys (L/R Ctrl, Shift,
    Alt, Win). If there are no modifiers and the key isn't F1–F24 → error *"Use at least one of Ctrl, Alt, Shift
    or Win with the key (or a function key on its own)."* Else `_hotkey = new HotkeyBinding(modifiers,
    KeyInterop.VirtualKeyFromKey(key))`, update the box, clear the error.
- **Keep up to [N] clips (oldest are deleted first)**: integer 10–100,000.
- **[ ] Delete clips not used for [D] days**: the days box is enabled only when checked; integer 1–3650.
- **Search**: ComboBox, index 0 *"Simple: every word must appear"*, index 1 *"Regular expression"* (index =
  `(int)SearchMode`).
- **[ ] Start NetClipboardV2 when I sign in to Windows**: initial value from `StartupRegistration.IsEnabled()`.
- **Data folder:** a hyperlink showing the path; clicking it opens it in Explorer (`Process.Start` with
  `UseShellExecute = true`).
- A red (Firebrick) error text, collapsed when empty.
- **Save** (default) / **Cancel** (cancel).

Save validates: invalid clip count → *"Number of clips must be between 10 and 100,000."* (formatted with `N0`);
invalid days → *"Days must be between 1 and 3650."* Then it builds a new `AppSettings` and calls
`App.ApplySettings(settings, startupChecked)`; if an error string comes back, show it and stay open, else close.

**`App.ApplySettings(newSettings, runAtStartup)`:** `Normalize()`; try to register the new hotkey. If that fails,
re-register the old one and return *"{hotkey} is already used by another app. Pick a different hotkey."* Else
store the settings, save the file, apply retention, refresh the popup if visible, then
`StartupRegistration.SetEnabled(runAtStartup)` (on `UnauthorizedAccessException`, `IOException` or
`SecurityException`: log, and return *"Settings were saved, but Windows didn't allow changing 'Run at startup'.
Your organisation may block it."*). Return null on success.

### 5.11 Run at startup

`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value name **`NetClipboardV2`**, value
`"\"" + Environment.ProcessPath + "\""`.
- `IsEnabled()`: the value exists as a string.
- `SetEnabled(true)` writes it (`CreateSubKey(path, writable: true)`); `SetEnabled(false)` deletes it
  (`throwOnMissingValue: false`).
- `RefreshPathIfEnabled()`: if the value exists and differs (ordinal ignore-case) from the current command,
  rewrite it and log *"Updated the startup entry to this copy of the app."* (so it follows the app after a
  rebuild in another folder).

### 5.12 Retention

Runs at startup, after each **new** clip, after saving settings, and every hour.
`Store.ApplyRetention(settings.MaxEntries, settings.EffectiveExpireDays)`; log `Deleted {n} old clip(s).` when
n > 0; catch `SqliteException` and log it.

### 5.13 Exit

`ExitApp(string reason)` is used by tray **Exit** (reason `Exit chosen from the tray menu`) and by a failed
start (reason `startup failed`): log `Exiting ({reason}).`, set `IsExiting = true`, run cleanup, `Shutdown()`, so
every session in the log has a clear end line. `OnExit` also runs cleanup (it must be safe to
run twice): stop both timers; dispose the tray (null it); dispose the message window (unregister the hotkey,
remove the clipboard listener; null it); release and dispose the mutex (null it).

**Windows restart, shutdown or sign-out:** override `Application.OnSessionEnding(SessionEndingCancelEventArgs e)`
(WPF raises it while handling `WM_QUERYENDSESSION`). Never cancel. Exit at once, silently:
```csharp
protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
{
    Log.Info($"Windows is ending the session ({e.ReasonSessionEnding}); exiting now.");
    IsExiting = true;
    _captureTimer.Stop();
    _retentionTimer.Stop();
    _messages?.Dispose();          // releases the hotkey and the clipboard listener
    _messages = null;
    // Don't remove the tray icon here: that call goes to Explorer, which may itself be closing and
    // could stall the exit. Windows removes the icon when the process ends.
    if (_singleInstance is not null) { _singleInstance.ReleaseMutex(); _singleInstance.Dispose(); _singleInstance = null; }
    Environment.Exit(0);
}
```
Nothing is lost: clips are saved as they are copied. The process ends while handling that one message, so
Windows gets no further answers from this process's windows (see pitfall P14).

### 5.14 Log

`Log` static class: `Initialize(dir)` sets the path `dir\log.txt`; if the file is larger than 1 MB, move it to
`log.txt.old` (overwrite), ignoring `IOException`. `Info(msg)` and `Error(msg, ex?)` append
`yyyy-MM-dd HH:mm:ss.fff LEVEL message` + newline under a lock, ignoring `IOException`. `Error` with an exception
appends `": " + ex.ToString()`. Writes before `Initialize` are dropped.

---

## 6. Core types (public, `NetClipboardV2.Core`)

### 6.1 `ClipFormatNames` (static)

Constants: `UnicodeText = "CF_UNICODETEXT"`, `Text = "CF_TEXT"`, `Rtf = "Rich Text Format"`,
`Html = "HTML Format"`, `FileDrop = "CF_HDROP"`, `Dib = "CF_DIB"`, `Png = "PNG"`.
`IReadOnlyList<string> Defaults` = those 7 in that order.

### 6.2 Models

```csharp
public sealed record ClipFormatData(string Format, byte[] Data);
public enum ClipKind { Text = 0, Files = 1, Image = 2, Other = 3 }
public readonly record struct AddResult(long Id, bool IsNew);

public sealed class ClipSummary
{
    public long Id { get; init; }
    public ClipKind Kind { get; init; }
    public string? Text { get; init; }          // plain text, or file paths joined by "\r\n"; null for images
    public string? Description { get; init; }   // user-typed; shown instead of the text
    public int? ImageWidth { get; init; }
    public int? ImageHeight { get; init; }
    public byte[]? Thumbnail { get; init; }     // small PNG, image clips only
    public DateTimeOffset CreatedUtc { get; init; }
    public DateTimeOffset LastUsedUtc { get; init; }
    public bool CanPastePlainText => !string.IsNullOrEmpty(Text);
    public bool HasOtherFormats { get; init; }   // any format besides CF_UNICODETEXT / CF_TEXT (RTF, HTML, files, image)
    public bool OfferActualText => CanPastePlainText && HasOtherFormats;   // "Actual Text" differs from the default
    public string Title => ClipContent.MakeTitle(this);
}
```

### 6.3 `ClipContent` (static): exact rules

- `Find(formats, name)`: first format with an ordinal-equal name, or null.
- `GetText(formats)`: if `CF_UNICODETEXT` exists → decode UTF-16LE over `length & ~1` bytes and cut at the first
  `'\0'`. Else if `CF_TEXT` exists → decode the bytes up to the first 0 byte with the **ANSI code page**
  (`Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`, then
  `Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage)`; on `ArgumentException` or
  `NotSupportedException` fall back to `Encoding.Latin1`). Else null.
- `GetFilePaths(byte[] dropFiles)`, the DROPFILES layout: `uint32 pFiles` @0, `POINT pt` @4, `int32 fNC` @12,
  `int32 fWide` @16; header size 20.
  ```
  if bytes.Length < 20 → []
  offset = (int) u32 LE @0; wide = i32 LE @16 != 0
  if offset < 20 or offset >= bytes.Length → []
  list = bytes[offset..]                                   // the path list after the header
  text = wide ? UTF16LE(list[..(list.Length & ~1)])        // list.Length, NOT bytes.Length: drop an odd final byte
              : ANSI(list)
  cut text at the first "\0\0" if present
  return text.Split('\0', RemoveEmptyEntries)
  ```
  Example: a 92-byte block with the list starting at offset 20 has a 72-byte list; decode those 72 bytes
  (using the full 92 would read past the end and throw).
- `GetFilePaths(formats)`: of the `CF_HDROP` format, or empty.
- `GetImageSize(formats)`: PNG first (signature `89 50 4E 47 0D 0A 1A 0A`, length ≥ 24; read width = u32
  **big-endian** @16 and height = u32 BE @20, **cast each to a signed `int`**, and require both > 0 after the cast,
  so values above `Int32.MaxValue` become negative and are rejected), else DIB via `DibConverter.TryGetSize`,
  else null. No IHDR or CRC check.
- `GetKind(formats)`: **Files** if there are any file paths; else **Text** if `GetText` isn't null or whitespace;
  else **Image** if `GetImageSize` isn't null; else **Other**. (Files beat text, text beats image: Excel puts both
  text and a picture on the clipboard, and that clip should count as text.)
- `GetPlainText(formats)`: file paths joined with `"\r\n"` if there are any; else the text if it isn't null or
  empty; else null.
- `ComputeHash(formats)`: SHA-256 (`IncrementalHash`) over the formats **sorted by name (ordinal)**; for each:
  UTF-8 bytes of the name, then the data length as **int64 little-endian** (8 bytes), then the data. Result:
  `Convert.ToHexString` (uppercase hex). The order of formats on the clipboard doesn't change the hash; the
  content does.
- `MakePreview(text, maxLength)`: walk the characters; whitespace or control characters set "pending space"
  (only if something has already been written); before the next normal character write one space. Stop when the
  built length exceeds `maxLength`: return the first `maxLength` characters + `"…"`. Examples:
  `"  hello \r\n\t world  "`, 50 → `"hello world"`; `"abcdef"`, 3 → `"abc…"`; `"abc"`, 3 → `"abc"`; `""` → `""`.
- `MakeTitle(clip)`:
  - Description not blank → `MakePreview(description, 300)`.
  - Files: split `Text` by `"\r\n"` (remove empty). The name of each = `Path.GetFileName(path.TrimEnd('\\'))`, or
    the whole path if that is empty. One path → that name. Several → `"{count} files: " + MakePreview(join(", ",
    names), 280)`.
  - Text → `MakePreview(text ?? "", 300)`.
  - Image → `"Image {w} × {h}"` (the × is U+00D7) if both sizes are known, else `"Image"`.
  - Other → `"(formatted content without text)"`.

### 6.4 `DibConverter` (static)

CF_DIB = a BITMAPINFOHEADER (or larger V4/V5 header) followed by an optional colour table or masks, then the
pixels. No 14-byte file header.

- `TryGetSize(dib, out size)`: needs length ≥ 40; width = i32 LE @4, height = i32 LE @8; fail if `width <= 0`,
  `height == 0` or `height == int.MinValue`; size = (width, |height|). A negative height means a top-down DIB.
- `ToBmpFile(dib)`: returns a .bmp file (14-byte BITMAPFILEHEADER + the DIB) or null.
  ```
  if dib.Length < 40 → null
  headerSize = u32 @0; if headerSize < 40 or headerSize > dib.Length → null
  bitCount = u16 @14; compression = u32 @16; colorsUsed = u32 @32
  // ALL of the following arithmetic is 64-bit (long), so damaged headers can't overflow and wrap around:
  long colorTable = colorsUsed > 0 ? colorsUsed * 4L : (bitCount <= 8 ? (1L << bitCount) * 4 : 0)
  long masks = (compression == 3 /*BI_BITFIELDS*/ && headerSize == 40) ? 12 : 0
  long pixelOffset = 14 + headerSize + masks + colorTable
  if pixelOffset > 14 + (long)dib.Length → null           // equal is allowed
  bmp = new byte[14 + dib.Length]; 'B','M'; u32 @2 = bmp.Length; u32 @10 = (uint)pixelOffset; copy the dib to @14
  ```

### 6.5 `ClipStore` (SQLite via Microsoft.Data.Sqlite)

Constructor `(string databasePath, TimeProvider? time = null, IKeyProtector? keyProtector = null)` (default
`DpapiKeyProtector`, §6.5.1); the connection string uses `DataSource = path`,
`ForeignKeys = true`, `Pooling = true`. Every method opens its own connection (`using`), and commands use named
parameters (`$name`, with null → `DBNull.Value`). Time = `time ?? TimeProvider.System`; timestamps are stored as
**Unix milliseconds (UTC)**.

**What is encrypted:** `Text`, `Description`, `Thumbnail` and `ClipFormats.Data` are encrypted by `ClipCipher` in
the app, so SQLite (and its WAL file) never sees readable contents. `Hash` is keyed. Dates, SortOrder, Kind, image
size and format names stay readable. Each encrypted value is exactly 28 bytes longer than its original, so the byte
length of the content can also be worked out.

**`Initialize() → bool`** (true = an old, unencrypted history was deleted). First, if the file exists, read
`PRAGMA user_version` and whether the table `ClipKey` exists:
- version > 2 → throw `InvalidOperationException("The clipboard history was saved by a newer version of this app.")`.
- version 1 **and** no `ClipKey` table → a history from before encryption. Close the pooled connections
  (`SqliteConnection.ClearPool`), then delete `-wal`, `-shm` and the database, in that order. (An old build that
  opens a new database sets its version back to 1, so the version alone isn't enough.)

Then run this in order on one connection, with everything after the first two pragmas in **one transaction**:
```sql
PRAGMA auto_vacuum = FULL;   -- only takes effect on a new, empty database
PRAGMA journal_mode = WAL;
CREATE TABLE IF NOT EXISTS ClipKey(
    Id INTEGER PRIMARY KEY CHECK (Id = 1),
    ProtectedKey BLOB NOT NULL);
CREATE TABLE IF NOT EXISTS Clips(
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    SortOrder INTEGER NOT NULL,
    CreatedUtc INTEGER NOT NULL,
    LastUsedUtc INTEGER NOT NULL,
    Kind INTEGER NOT NULL,
    Text BLOB NULL,
    Description BLOB NULL,
    ImageWidth INTEGER NULL,
    ImageHeight INTEGER NULL,
    Hash TEXT NOT NULL,
    Thumbnail BLOB NULL);
CREATE INDEX IF NOT EXISTS IX_Clips_SortOrder ON Clips(SortOrder DESC);
CREATE INDEX IF NOT EXISTS IX_Clips_Hash ON Clips(Hash);
CREATE TABLE IF NOT EXISTS ClipFormats(
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ClipId INTEGER NOT NULL REFERENCES Clips(Id) ON DELETE CASCADE,
    Format TEXT NOT NULL,
    Data BLOB NOT NULL);
CREATE INDEX IF NOT EXISTS IX_ClipFormats_ClipId ON ClipFormats(ClipId);
-- load or create the key here (see below)
PRAGMA user_version = 2;
```
It must be safe to call twice.

Key: if `ClipKey` has a row, `Unprotect` it; a `CryptographicException`, or a result that isn't 32 bytes, →
`KeyUnavailableException` (*"Windows couldn't unlock the clipboard history's key."* / *"The clipboard history's key is
damaged."*). No row but `Clips` has rows → `KeyUnavailableException` (*"The clipboard history's key is missing."*);
never make a new key for existing clips. Otherwise create a key and insert it, protected. An exception rolls the
transaction back, so nothing changes.

**`SetAsideDatabase() → string`**: clear the pool, then rename the database (and first its `-wal` file, if one is
left) to `clips.locked-{local time yyyyMMdd-HHmmss}.db`; delete `-shm`. Returns the new path.

History order = **SortOrder descending**. "Move to top" = set SortOrder to `(SELECT COALESCE(MAX(SortOrder),0)+1
FROM Clips)`.

**`Add(formats, thumbnail = null) → AddResult`:** throw `ArgumentException` if `formats` is empty. Compute the
hash (`cipher.KeyedHash(ComputeHash(formats))`) and `now`. In one transaction:
- If `SELECT Id FROM Clips WHERE Hash = $hash LIMIT 1` finds a row → `UPDATE Clips SET SortOrder = (max+1),
  LastUsedUtc = $now WHERE Id = $id`; commit; return `(existingId, IsNew: false)`. A duplicate keeps its old
  description and formats.
- Else `INSERT INTO Clips(SortOrder, CreatedUtc, LastUsedUtc, Kind, Text, Description, ImageWidth, ImageHeight,
  Hash, Thumbnail) VALUES((max+1), $now, $now, $kind, NULL, NULL, $width, $height, $hash, NULL)`, where
  `kind = GetKind` and the size comes from `GetImageSize`. Then `SELECT last_insert_rowid()`, and `UPDATE` the row
  with the encrypted `Text` (`GetPlainText`) and `Thumbnail`: they are tied to the Id, which is only known now.
  Insert each format **in the given order** into ClipFormats (ClipId, Format, encrypted Data). Commit and return
  `(id, IsNew: true)`.

**`GetAll()`**: `SELECT Id, Kind, Text, Description, ImageWidth, ImageHeight, Thumbnail, CreatedUtc, LastUsedUtc,
EXISTS(SELECT 1 FROM ClipFormats f WHERE f.ClipId = Clips.Id AND f.Format NOT IN ('CF_UNICODETEXT', 'CF_TEXT'))
FROM Clips ORDER BY SortOrder DESC` → `ClipSummary` list (nullable columns become null; times via
`DateTimeOffset.FromUnixTimeMilliseconds`; the last column → `HasOtherFormats = value != 0`). The `EXISTS`
reads only format names, never the data. Text, Description and Thumbnail are decrypted; if any of them fails with
`CryptographicException`, that clip gets null text and thumbnail and the description `UnreadableClipDescription` =
`"(This clip is damaged and can't be read)"`, so one damaged clip doesn't hide the rest and can be deleted.
**`Get(id)`**: same select `WHERE Id = $id`, first or null.
**`GetFormats(id)`**: `SELECT Format, Data FROM ClipFormats WHERE ClipId = $id ORDER BY Id` (original clipboard
order), Data decrypted; damaged data throws `CryptographicException`.
**`MoveToTop(id)`**: SortOrder = max+1, LastUsedUtc = now.
**`Delete(id) → bool`**: `DELETE FROM Clips WHERE Id = $id`; true if a row was deleted (formats cascade away).
**`SetDescription(id, text)`**: store `text.Trim()` encrypted, or NULL when null or whitespace.
**`ApplyRetention(int maxEntries, int? expireAfterDays) → int`**: throw if `maxEntries < 0`. In one transaction:
`DELETE FROM Clips WHERE Id NOT IN (SELECT Id FROM Clips ORDER BY SortOrder DESC LIMIT $max)`; then, if days is
set, `DELETE FROM Clips WHERE LastUsedUtc < $cutoff` with `cutoff = now - days`. Return the total number of
deleted Clips rows.
**`Count()`**: `SELECT COUNT(*) FROM Clips`.

#### 6.5.1 `ClipCipher` and the key

- `IKeyProtector { byte[] Protect(byte[] key); byte[] Unprotect(byte[] protectedKey); }`. `DpapiKeyProtector` calls
  `ProtectedData.Protect/Unprotect(data, optionalEntropy: null, DataProtectionScope.CurrentUser)`. `ProtectedData`
  is part of the .NET Desktop Runtime: **no extra package**, no admin rights.
- `KeyUnavailableException(string message, Exception? innerException = null) : Exception`.
- `ClipCipher(byte[] key)`: `KeySize` = 32, else `ArgumentException`. Derives two 32-byte keys with
  `HKDF.DeriveKey(SHA256, key, 32, info: …)`, no salt, info = UTF-8 `"NetClipboardV2 clip encryption"` and
  `"NetClipboardV2 duplicate check"`. `static CreateKey()` = `RandomNumberGenerator.GetBytes(32)`.
- `Encrypt(byte[] data, string context)`: AES-256-GCM → nonce (12 bytes, **new and random every time**) + tag (16) +
  encrypted data. The UTF-8 context is the associated data.
- `Decrypt(byte[] encrypted, string context)`: the reverse. Shorter than 28 bytes, changed data, another key or
  another context → `CryptographicException`.
- `KeyedHash(string hash)`: uppercase hex of HMAC-SHA256(duplicate-check key, UTF-8 of `hash`). A plain SHA-256
  would let anyone who can read the file check whether a guessed text is in the history.
- Contexts: `Text:{clipId}`, `Description:{clipId}`, `Thumbnail:{clipId}`, `Format:{clipId}:{format name}`. Text is
  encrypted as UTF-8. A value copied to another clip or column is therefore rejected.

### 6.6 `ClipSearch`

```csharp
public enum SearchMode { Simple = 0, Regex = 1 }
public static bool TryCreateMatcher(string? query, SearchMode mode, out Func<ClipSummary,bool> matcher, out string? error)
```
- Blank (null, empty or whitespace) query → match everything; return true.
- Simple: split on whitespace (remove empties); **every** word must appear (`CurrentCultureIgnoreCase`) in
  `Text` **or** `Description`. Regex characters are literal.
- Regex: `new Regex(query, IgnoreCase | CultureInvariant, timeout 250 ms)`. If it doesn't parse
  (`ArgumentException`) → matcher = always false, error = the exception message, return false. A match on `Text`
  or `Description`; null fields never match; `RegexMatchTimeoutException` counts as no match.

### 6.7 Settings

```csharp
[Flags] public enum HotkeyModifiers { None = 0, Alt = 1, Control = 2, Shift = 4, Windows = 8 }   // = Win32 MOD_* values
public sealed record HotkeyBinding(HotkeyModifiers Modifiers, int VirtualKey)
{
    public const int VirtualKeyBacktick = 0xC0;                   // VK_OEM_3
    public static HotkeyBinding Default { get; } = new(HotkeyModifiers.Control, VirtualKeyBacktick);
}
public sealed class AppSettings
{
    // consts: DefaultMaxEntries 1000, MinMaxEntries 10, MaxMaxEntries 100_000, MinExpireDays 1, MaxExpireDays 3650
    public HotkeyBinding Hotkey { get; set; } = HotkeyBinding.Default;
    public int MaxEntries { get; set; } = 1000;
    public bool ExpireEnabled { get; set; }                       // default false
    public int ExpireAfterDays { get; set; } = 30;
    public SearchMode SearchMode { get; set; } = SearchMode.Simple;
    [JsonIgnore] public int? EffectiveExpireDays => ExpireEnabled ? ExpireAfterDays : null;
    public AppSettings Normalize();   // clamp MaxEntries and ExpireAfterDays; Hotkey null or VK outside 1..0xFE → Default;
                                      // an undefined SearchMode → Simple; returns this
    public AppSettings Clone();       // copy of all properties (currently unused)
}
```
`SettingsStore.Load(path)`: if the file exists, deserialize with `WriteIndented = true` and a
`JsonStringEnumConverter`, then `Normalize()`. A missing file, a null result or a `JsonException` → `new
AppSettings()`. `SettingsStore.Save(path, settings)`: create the folder; write `path + ".tmp"`, then
`File.Move(tmp, path, overwrite: true)`.

Example `settings.json`:
```json
{
  "Hotkey": { "Modifiers": "Control", "VirtualKey": 192 },
  "MaxEntries": 1000,
  "ExpireEnabled": false,
  "ExpireAfterDays": 30,
  "SearchMode": "Simple"
}
```
"Run at startup" is **not** stored here; the registry is the source of truth.

---

## 7. Services and interop details

### 7.1 `NativeMethods` (internal static, `System.Runtime.InteropServices`)

Constants: `WM_HOTKEY 0x0312`, `WM_CLIPBOARDUPDATE 0x031D`, `HWND_MESSAGE = new IntPtr(-3)`, `CF_TEXT 1`,
`CF_DIB 8`, `CF_UNICODETEXT 13`, `CF_HDROP 15`, `GMEM_MOVEABLE 0x2`, `GMEM_ZEROINIT 0x40`, `MOD_NOREPEAT 0x4000`,
`MONITOR_DEFAULTTONEAREST 2`, `SWP_NOSIZE 0x1`, `SWP_NOZORDER 0x4`, `SWP_NOACTIVATE 0x10`, `INPUT_KEYBOARD 1`,
`KEYEVENTF_KEYUP 0x2`, `VK_RETURN 0x0D`, `VK_SHIFT 0x10`, `VK_CONTROL 0x11`, `VK_MENU 0x12`, `VK_LWIN 0x5B`,
`VK_RWIN 0x5C`, `VK_V 0x56`, `MAPVK_VK_TO_CHAR 2`, `WH_MOUSE_LL 14`, the 4 button-down messages, `GA_ROOT 2`.

Structs (sequential layout): `POINT {int X, Y}`, `RECT {int Left, Top, Right, Bottom}`,
`GUITHREADINFO {int cbSize; uint flags; IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize,
hwndCaret; RECT rcCaret}`, `MONITORINFO {int cbSize; RECT rcMonitor, rcWork; uint dwFlags}`,
`MSLLHOOKSTRUCT {POINT pt; uint mouseData, flags, time; IntPtr dwExtraInfo}`,
`KEYBDINPUT {ushort wVk, wScan; uint dwFlags, time; IntPtr dwExtraInfo}`,
`MOUSEINPUT {int dx, dy; uint mouseData, dwFlags, time; IntPtr dwExtraInfo}`.
`INPUT {uint type; InputUnion u}` where `InputUnion` uses explicit layout with **both** `MOUSEINPUT mi` and
`KEYBDINPUT ki` at offset 0. The mouse member is the largest and makes `INPUT` the right size (40 bytes on x64);
with only the keyboard member, `SendInput` fails.

Delegate: `LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam) → IntPtr`.

P/Invokes (`[DllImport]`, user32 unless noted; `SetLastError = true` where errors are read):
`AddClipboardFormatListener`, `RemoveClipboardFormatListener`, `OpenClipboard`, `CloseClipboard`,
`EmptyClipboard`, `GetClipboardData(uint)`, `SetClipboardData(uint, IntPtr)`, `IsClipboardFormatAvailable`,
`EnumClipboardFormats`, `RegisterClipboardFormat` (Unicode), `GetClipboardSequenceNumber`;
kernel32 `GlobalAlloc(uint, UIntPtr)`, `GlobalLock`, `GlobalUnlock`, `GlobalSize → UIntPtr`, `GlobalFree`;
`RegisterHotKey(hwnd, int id, uint mods, uint vk)`, `UnregisterHotKey`; `GetForegroundWindow`,
`SetForegroundWindow`, `BringWindowToTop`, `AttachThreadInput(uint, uint, bool)`, kernel32 `GetCurrentThreadId`,
`IsIconic`, `IsWindow`, `GetWindowThreadProcessId(hwnd, out uint pid) → uint threadId`,
`GetClassName(hwnd, char[] buf, int max)` (Unicode), `GetGUIThreadInfo(uint, ref GUITHREADINFO)`,
`ClientToScreen(hwnd, ref POINT)`, `GetCursorPos(out POINT)`, `MonitorFromPoint(POINT, uint)`,
`GetMonitorInfo(IntPtr, ref MONITORINFO)`, `GetWindowRect(hwnd, out RECT)`, `SetWindowPos(...)`,
`SetWindowsHookEx(int, LowLevelMouseProc, IntPtr, uint)`, `UnhookWindowsHookEx`, `CallNextHookEx`,
kernel32 `GetModuleHandle(string?)` (Unicode), `WindowFromPoint(POINT)`, `GetAncestor(hwnd, uint)`,
`SendInput(uint, INPUT[], int)`, `GetAsyncKeyState(int) → short`, `MapVirtualKey(uint, uint)`, `DestroyIcon`,
kernel32 `SetProcessShutdownParameters(uint dwLevel, uint dwFlags) → bool` (`SetLastError = true`), with constants
`ShutdownLevelDefault = 0x280` and `SHUTDOWN_NORETRY = 0x1`.
Helpers: `ForceForeground`, `SetForegroundWithAltNudge`, `KeyInput` (see §5.7), and
`GetClassNameOf(hwnd)` (a 256-char buffer → string).

(The original file also declares `SetWinEventHook`/`UnhookWinEvent`/`EVENT_SYSTEM_FOREGROUND`/
`WINEVENT_OUTOFCONTEXT`, left over from an earlier version. They are **unused** and can be left out.)

### 7.2 `MessageWindow` (IDisposable)

- Constructor: `new HwndSource(new HwndSourceParameters("NetClipboardV2Messages") { ParentWindow = HWND_MESSAGE,
  WindowStyle = 0 })`, add the hook, `AddClipboardFormatListener(Handle)`. If that fails, throw
  `InvalidOperationException("Couldn't start listening to the clipboard.")`.
- `Handle` = `_source.Handle`. Events: `ClipboardUpdated`, `HotkeyPressed`.
- Hotkey id = 1. `RegisterHotkey(binding)`: unregister any current one, then `RegisterHotKey(Handle, 1,
  (uint)modifiers | MOD_NOREPEAT, (uint)vk)`; remember and return the result. `UnregisterHotkey()` only acts if
  one is registered.
- WndProc: `WM_CLIPBOARDUPDATE` → raise `ClipboardUpdated`, handled; `WM_HOTKEY` with `wParam == 1` → raise
  `HotkeyPressed`, handled.
- `Dispose`: unregister the hotkey, remove the listener, remove the hook, dispose the source.

### 7.3 `ClipboardAccess(IntPtr owner)`

- `_formatIds`: name → id for the 7 defaults (the 4 standard ids, the rest via `RegisterClipboardFormat`).
- Marker ids registered once (see §5.2).
- `uint LastWriteSequence { get; private set; }`; `static uint CurrentSequence => GetClipboardSequenceNumber()`.
- `ReadStatus TryRead(out List<ClipFormatData>)` (§5.2), `bool Write(IReadOnlyList<ClipFormatData>)` (§5.5),
  `bool WriteText(string)`.
- `ReadGlobal(handle)`: null if the handle is 0, the size is ≤ 0 or > int.MaxValue, or the lock fails; else copy
  `GlobalSize` bytes and unlock in a `finally`. (Data can be longer than the real content, because blocks are
  rounded up; text decoding stops at the terminator.)

### 7.4 `ThumbnailFactory`

- `Create(formats) → byte[]?`: source = the PNG bytes, else `DibConverter.ToBmpFile(dib)`; none → null. Decode with
  `BitmapDecoder.Create(stream, None, OnLoad).Frames[0]`; `scale = min(1, min(240 / w, 120 / h))`; if scale < 1
  use `TransformedBitmap(frame, ScaleTransform(scale, scale))`; encode with `PngBitmapEncoder`; return the bytes.
  Catch `NotSupportedException`, `FileFormatException`, `ArgumentException`, `InvalidOperationException` and
  `OverflowException` → log *"Couldn't make an image preview"* and return null.
- `Load(png) → ImageSource?`: `BitmapImage` with `CacheOption = OnLoad`, a `MemoryStream`, then `Freeze()`; on
  `NotSupportedException` or `FileFormatException` → null.

Thumbnails are made **only for clips whose kind is Image**, and stored in the `Clips.Thumbnail` column.

### 7.5 `KeyNames.Describe(binding)`

Parts in this order: `Ctrl`, `Shift`, `Alt`, `Win` (each if set), then the key name, joined with `" + "`.
Key name: `KeyInterop.KeyFromVirtualKey(vk)`; F1–F24 or A–Z → `key.ToString()`; otherwise the character from
`MapVirtualKey(vk, MAPVK_VK_TO_CHAR) & 0xFFFF`, upper-cased if it is > space, else `key.ToString()`. The default
shows as **"Ctrl + `"** on a US layout.

---

## 8. Views

### 8.1 `ClipItem` (public sealed; the row view-model)

Constructor `(ClipSummary summary, Func<ClipSummary, ImageSource?> loadThumbnail)`.
Properties: `Summary`, `Id`, `Title`, `CanPastePlainText`, `OfferActualText`, `HasThumbnail` (`summary.Thumbnail != null`),
`KindLabel` (`Files` → "Files"; `Image` without a thumbnail → "Image"; `Other` → "Rich"; else ""), `HasKindLabel`,
`Thumbnail` (lazy: calls `loadThumbnail` once and caches the result, even null), and `ToolTipText`:
```
body = summary.Text ?? summary.Title;  if body.Length > 1500 → body[..1500] + "…"
if Description isn't blank and Text != null → body = Description + "\n\n" + body
return $"{body}\n\nCopied {CreatedUtc.LocalDateTime:g} · last used {LastUsedUtc.LocalDateTime:g}"
```

### 8.2 `App.xaml`

```xml
<Application x:Class="NetClipboardV2.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             ShutdownMode="OnExplicitShutdown">
    <Application.Resources>
        <BooleanToVisibilityConverter x:Key="BoolToVisibility" />
    </Application.Resources>
</Application>
```

### 8.3 `PopupWindow.xaml` (reproduce exactly; the triggers implement the "Actual Text" button rule)

```xml
<Window x:Class="NetClipboardV2.Views.PopupWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:views="clr-namespace:NetClipboardV2.Views"
        Title="NetClipboardV2"
        Width="460" Height="520" MinWidth="280" MinHeight="200"
        WindowStyle="ToolWindow" ResizeMode="CanResizeWithGrip"
        ShowInTaskbar="False" Topmost="True" WindowStartupLocation="Manual"
        FontFamily="Segoe UI" FontSize="13"
        Background="{DynamicResource {x:Static SystemColors.WindowBrushKey}}"
        PreviewKeyDown="OnPreviewKeyDown" Deactivated="OnDeactivated" Closing="OnClosing">

    <Window.Resources>
        <ContextMenu x:Key="ItemMenu" x:Shared="False">
            <MenuItem Header="Paste as _plain text" InputGestureText="Enter" Click="OnMenuPastePlain"
                      IsEnabled="{Binding CanPastePlainText}" />
            <MenuItem Header="Paste _actual text" InputGestureText="Shift+Enter" Click="OnMenuPasteActual" />
            <Separator />
            <MenuItem Header="_Edit description…" InputGestureText="F2" Click="OnMenuDescribe" />
            <MenuItem Header="_Delete" InputGestureText="Del" Click="OnMenuDelete" />
        </ContextMenu>
    </Window.Resources>

    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <Grid Margin="8,8,8,6">
            <TextBox x:Name="SearchBox" Padding="6,4" VerticalContentAlignment="Center" TextChanged="OnSearchChanged" />
            <TextBlock Text="Search…" Margin="10,0,0,0" VerticalAlignment="Center" IsHitTestVisible="False"
                       Foreground="{DynamicResource {x:Static SystemColors.GrayTextBrushKey}}">
                <TextBlock.Style>
                    <Style TargetType="TextBlock">
                        <Setter Property="Visibility" Value="Collapsed" />
                        <Style.Triggers>
                            <DataTrigger Binding="{Binding Text, ElementName=SearchBox}" Value="">
                                <Setter Property="Visibility" Value="Visible" />
                            </DataTrigger>
                        </Style.Triggers>
                    </Style>
                </TextBlock.Style>
            </TextBlock>
        </Grid>

        <ListBox x:Name="ClipList" Grid.Row="1" Margin="8,0" SelectionMode="Single"
                 HorizontalContentAlignment="Stretch"
                 ScrollViewer.HorizontalScrollBarVisibility="Disabled"
                 VirtualizingPanel.IsVirtualizing="True" VirtualizingPanel.VirtualizationMode="Recycling"
                 PreviewTextInput="OnListTextInput">
            <ListBox.ItemContainerStyle>
                <Style TargetType="ListBoxItem">
                    <Setter Property="Padding" Value="6,5" />
                    <Setter Property="ContextMenu" Value="{StaticResource ItemMenu}" />
                    <Setter Property="ToolTipService.InitialShowDelay" Value="700" />
                    <Setter Property="ToolTip">
                        <Setter.Value>
                            <ToolTip>
                                <TextBlock Text="{Binding ToolTipText}" MaxWidth="520" TextWrapping="Wrap" />
                            </ToolTip>
                        </Setter.Value>
                    </Setter>
                    <EventSetter Event="MouseDoubleClick" Handler="OnItemDoubleClick" />
                </Style>
            </ListBox.ItemContainerStyle>

            <ListBox.ItemTemplate>
                <DataTemplate DataType="{x:Type views:ClipItem}">
                    <Grid>
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="Auto" />
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="Auto" />
                        </Grid.ColumnDefinitions>

                        <StackPanel Orientation="Horizontal" VerticalAlignment="Center">
                            <Image Source="{Binding Thumbnail}" MaxWidth="120" MaxHeight="60" Margin="0,0,8,0"
                                   Stretch="Uniform" StretchDirection="DownOnly" HorizontalAlignment="Left"
                                   Visibility="{Binding HasThumbnail, Converter={StaticResource BoolToVisibility}}" />
                            <Border Margin="0,0,8,0" Padding="5,0" CornerRadius="3" VerticalAlignment="Center"
                                    Background="{DynamicResource {x:Static SystemColors.ControlBrushKey}}"
                                    Visibility="{Binding HasKindLabel, Converter={StaticResource BoolToVisibility}}">
                                <TextBlock Text="{Binding KindLabel}" FontSize="11"
                                           Foreground="{DynamicResource {x:Static SystemColors.GrayTextBrushKey}}" />
                            </Border>
                        </StackPanel>

                        <TextBlock Grid.Column="1" Text="{Binding Title}" VerticalAlignment="Center"
                                   TextWrapping="Wrap" TextTrimming="CharacterEllipsis"
                                   LineHeight="17" LineStackingStrategy="BlockLineHeight" MaxHeight="34" />

                        <Button x:Name="ActualTextButton" Grid.Column="2" Margin="8,0,0,0" Padding="7,1"
                                VerticalAlignment="Center" Focusable="False" Visibility="Collapsed"
                                Content="Actual Text" ToolTip="Paste the original, with its formatting (Shift+Enter)"
                                Click="OnActualTextClick" />
                    </Grid>

                    <DataTemplate.Triggers>
                        <MultiDataTrigger>
                            <MultiDataTrigger.Conditions>
                                <Condition Binding="{Binding OfferActualText}" Value="True" />
                                <Condition Binding="{Binding IsMouseOver, RelativeSource={RelativeSource AncestorType=ListBoxItem}}" Value="True" />
                            </MultiDataTrigger.Conditions>
                            <Setter TargetName="ActualTextButton" Property="Visibility" Value="Visible" />
                        </MultiDataTrigger>
                        <MultiDataTrigger>
                            <MultiDataTrigger.Conditions>
                                <Condition Binding="{Binding OfferActualText}" Value="True" />
                                <Condition Binding="{Binding IsSelected, RelativeSource={RelativeSource AncestorType=ListBoxItem}}" Value="True" />
                            </MultiDataTrigger.Conditions>
                            <Setter TargetName="ActualTextButton" Property="Visibility" Value="Visible" />
                        </MultiDataTrigger>
                    </DataTemplate.Triggers>
                </DataTemplate>
            </ListBox.ItemTemplate>
        </ListBox>

        <TextBlock x:Name="StatusText" Grid.Row="2" Margin="10,6,10,8" FontSize="11.5"
                   TextTrimming="CharacterEllipsis"
                   Foreground="{DynamicResource {x:Static SystemColors.GrayTextBrushKey}}" />
    </Grid>
</Window>
```
Code-behind (`public partial class PopupWindow : Window`) has an `internal PopupWindow(App app)` constructor and
the handlers named in the XAML: `OnPreviewKeyDown`, `OnDeactivated`, `OnClosing`, `OnSearchChanged` (→ re-filter
with no kept selection), `OnListTextInput`, `OnItemDoubleClick`, `OnActualTextClick`, `OnMenuPastePlain`,
`OnMenuPasteActual`, `OnMenuDescribe`, `OnMenuDelete` (menu handlers take the item from
`((FrameworkElement)sender).DataContext as ClipItem`). Its `Handle` property is
`new WindowInteropHelper(this).EnsureHandle()`.

### 8.4 `SettingsWindow.xaml`

```xml
<Window x:Class="NetClipboardV2.Views.SettingsWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="NetClipboardV2 settings" Width="460" SizeToContent="Height" ResizeMode="NoResize"
        WindowStartupLocation="CenterScreen" FontFamily="Segoe UI" FontSize="13">
    <StackPanel Margin="16">
        <GroupBox Header="Open history" Padding="8">
            <StackPanel>
                <DockPanel>
                    <TextBlock Text="Hotkey" Width="70" VerticalAlignment="Center" />
                    <TextBox x:Name="HotkeyBox" IsReadOnly="True" Padding="4,3" IsReadOnlyCaretVisible="False"
                             PreviewKeyDown="OnHotkeyKeyDown"
                             GotKeyboardFocus="OnHotkeyFocus" LostKeyboardFocus="OnHotkeyBlur" />
                </DockPanel>
                <TextBlock Margin="70,4,0,0" TextWrapping="Wrap" FontSize="11.5"
                           Foreground="{DynamicResource {x:Static SystemColors.GrayTextBrushKey}}"
                           Text="Click the box, then press the new key combination (for example Ctrl+Shift+V)." />
            </StackPanel>
        </GroupBox>

        <GroupBox Header="History" Padding="8" Margin="0,10,0,0">
            <StackPanel>
                <StackPanel Orientation="Horizontal">
                    <TextBlock Text="Keep up to" VerticalAlignment="Center" />
                    <TextBox x:Name="MaxEntriesBox" Width="70" Margin="6,0" Padding="4,2" />
                    <TextBlock Text="clips (oldest are deleted first)" VerticalAlignment="Center" />
                </StackPanel>
                <StackPanel Orientation="Horizontal" Margin="0,8,0,0">
                    <CheckBox x:Name="ExpireCheck" Content="Delete clips not used for" VerticalAlignment="Center" />
                    <TextBox x:Name="ExpireDaysBox" Width="50" Margin="6,0" Padding="4,2"
                             IsEnabled="{Binding IsChecked, ElementName=ExpireCheck}" />
                    <TextBlock Text="days" VerticalAlignment="Center" />
                </StackPanel>
            </StackPanel>
        </GroupBox>

        <GroupBox Header="Search" Padding="8" Margin="0,10,0,0">
            <ComboBox x:Name="SearchModeBox">
                <ComboBoxItem Content="Simple: every word must appear" />
                <ComboBoxItem Content="Regular expression" />
            </ComboBox>
        </GroupBox>

        <GroupBox Header="Windows" Padding="8" Margin="0,10,0,0">
            <CheckBox x:Name="StartupCheck" Content="Start NetClipboardV2 when I sign in to Windows" />
        </GroupBox>

        <TextBlock Margin="2,10,0,0" TextWrapping="Wrap" FontSize="11.5"
                   Foreground="{DynamicResource {x:Static SystemColors.GrayTextBrushKey}}">
            <Run Text="Data folder:" />
            <Hyperlink Click="OnOpenDataFolder"><Run x:Name="DataFolderText" /></Hyperlink>
        </TextBlock>

        <TextBlock x:Name="ErrorText" Margin="2,10,0,0" Foreground="Firebrick" TextWrapping="Wrap" Visibility="Collapsed" />

        <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,16,0,0">
            <Button Content="Save" Width="80" IsDefault="True" Click="OnSave" />
            <Button Content="Cancel" Width="80" Margin="8,0,0,0" IsCancel="True" />
        </StackPanel>
    </StackPanel>
</Window>
```
Code-behind: an `internal SettingsWindow(App app)` constructor (it fills the fields from settings), and the
handlers `OnHotkeyKeyDown`, `OnHotkeyFocus`, `OnHotkeyBlur`, `OnSave`, `OnOpenDataFolder`; override `OnClosed` to
resume the hotkey (§5.10).

### 8.5 `DescriptionWindow.xaml`

```xml
<Window x:Class="NetClipboardV2.Views.DescriptionWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="Clip description" Width="420" SizeToContent="Height" ResizeMode="NoResize"
        WindowStartupLocation="CenterOwner" ShowInTaskbar="False" Topmost="True"
        FontFamily="Segoe UI" FontSize="13">
    <StackPanel Margin="16">
        <TextBlock Text="Shown in the list instead of the clip's own text. Leave it blank to show the text again."
                   TextWrapping="Wrap" Margin="0,0,0,8" />
        <TextBox x:Name="DescriptionBox" Padding="4,3" />
        <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,16,0,0">
            <Button Content="OK" Width="80" IsDefault="True" Click="OnOk" />
            <Button Content="Cancel" Width="80" Margin="8,0,0,0" IsCancel="True" />
        </StackPanel>
    </StackPanel>
</Window>
```
Code-behind: a `public DescriptionWindow(string? description)` constructor (it sets the text; on `Loaded` it
focuses the box and selects all), `public string Description => DescriptionBox.Text`, and `OnOk` →
`DialogResult = true`.

---

## 9. Tests (NUnit 4, constraint model `Assert.That`)

Namespace `NetClipboardV2.Tests`; `using NetClipboardV2.Core;`. Run with `dotnet test`. **63 tests** in total
(`[TestCase]` rows count separately).

### 9.1 `TestData.cs` helpers

```csharp
internal static class TestData
{
    UnicodeText(string t) => new(CF_UNICODETEXT, Encoding.Unicode.GetBytes(t + "\0"));
    AnsiText(string t)    => new(CF_TEXT, Encoding.ASCII.GetBytes(t + "\0"));
    Rtf(string r)         => new("Rich Text Format", Encoding.ASCII.GetBytes(r + "\0"));
    FileDrop(params string[] paths):  list = UTF16(join of p+"\0") + "\0";  data = byte[20 + list.Length];
                                      u32 @0 = 20 (pFiles); i32 @16 = 1 (fWide); copy list @20
    Png(int w, int h): 33 bytes: PNG signature, u32 BE @8 = 13, "IHDR" @12, u32 BE @16 = w, u32 BE @20 = h
    byte[] Dib(int width, int height, ushort bitCount = 24, uint colorsUsed = 0, uint compression = 0):
        stride = ((width*bitCount + 31)/32)*4
        colorTable = colorsUsed > 0 ? colorsUsed*4 : (bitCount <= 8 ? (1 << bitCount)*4 : 0)
        masks = compression == 3 ? 12 : 0
        data = new byte[40 + masks + colorTable + stride * |height|]     // |height|: negative = top-down
        u32 @0 = 40; i32 @4 = width; i32 @8 = height; u16 @12 = 1; u16 @14 = bitCount; u32 @16 = compression; u32 @32 = colorsUsed
}
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{   public DateTimeOffset Now { get; set; } = start;
    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by; }
```

### 9.2 Test cases

**ClipContentTests**
- `GetText_PrefersUnicodeAndStopsAtNull`: [AnsiText("ansi"), UnicodeText("héllo wörld")] → "héllo wörld".
- `GetText_FallsBackToAnsi`: [AnsiText("plain ansi")] → "plain ansi".
- `GetText_ReturnsNullWithoutText`: [Png(10,10)] → null.
- `GetFilePaths_ReadsWideDropFiles`: FileDrop(@"C:\a\one.txt", @"D:\two folder\two.png") → both paths.
- `GetFilePaths_ToleratesGarbage`: `{1,2,3}` → empty; `new byte[40]` → empty.
- `GetImageSize_ReadsPngThenDib`: Png(640,480) → (640,480); a DIB of (3, -5) → (3,5); text only → null.
- `GetKind_FilesBeatTextAndTextBeatsImage`: files + text → Files; text + png → Text; png → Image;
  whitespace text + RTF → Other.
- `GetPlainText_UsesTextForFormattedClips`: RTF + UnicodeText("bold") → "bold".
- `GetPlainText_UsesFilePathsOnePerLine`: two paths → `"C:\\a.txt\r\nC:\\b.txt"`.
- `GetPlainText_IsNullForImages`: [Png(5,5)] → `GetPlainText` is null.
- `ComputeHash_IgnoresFormatOrderButNotContent`: a = [UnicodeText("x"), Rtf("r")], b = [Rtf("r"),
  UnicodeText("x")], c = [UnicodeText("y"), Rtf("r")] → hash(a) == hash(b) and hash(a) != hash(c).
- `MakePreview_CollapsesWhitespaceAndTruncates`: the 4 cases from §6.3.
- `MakeTitle_UsesDescriptionThenKind`: description wins ("my note"); image 20×10 → "Image 20 × 10"; one file
  `C:\dir\one.txt` → "one.txt"; two files → "2 files: a.txt, b.txt".
- `CanPastePlainText_FalseForImages`: `new ClipSummary { Kind = Image }` → false; `new ClipSummary { Kind = Text,
  Text = "x" }` → true.
- `OfferActualText_OnlyForTextWithOtherFormats`: Text "x" + `HasOtherFormats = true` → true; Text "x" +
  `HasOtherFormats = false` → false; Image (no text) + `HasOtherFormats = true` → false.

**DibConverterTests**
- `ToBmpFile_24Bit_PixelsStartAfterHeaders`: 'B','M', size = length, offset = 54, payload = the DIB.
- `ToBmpFile_8Bit_IncludesColorTable`: offset = 14 + 40 + 1024.
- `ToBmpFile_BitFields_IncludesMasks`: 32-bit with compression 3 → offset = 14 + 40 + 12.
- `ToBmpFile_RejectsShortData`: 10 bytes → null.

**ClipStoreTests** (SetUp: a temp folder `%TEMP%\NetClipboardV2Tests\{guid}`, a clock at 2026-01-01 12:00 UTC, a
store on `clips.db`, `Initialize()`. TearDown: **`SqliteConnection.ClearAllPools()`** before deleting the folder,
because pooled connections lock the file.)
- `Initialize_CanRunTwice` → count 0.
- `Add_SavesFormatsInOrderAndSummary`: formats [RTF, Unicode, Ansi] come back in the same order with the same
  bytes; kind Text; text "hi"; CreatedUtc = the clock.
- `Add_ImageStoresSizeAndThumbnail`: Png(800,600) with thumbnail `{1,2,3}` → kind Image, size, thumbnail, null
  text.
- `GetAll_ReportsWhetherClipHasOtherFormats`: add [UnicodeText("plain"), AnsiText("plain")], [Rtf(@"{\rtf1 rich}"),
  UnicodeText("rich")] and [Png(5,5)] → `HasOtherFormats` is false, true, true (also true via `Get(rich)`).
- `Add_NewestIsFirst`: add UnicodeText("one") then UnicodeText("two") at the same clock time → `GetAll()` ids are
  [second, first] (order comes from SortOrder, not the timestamp).
- `Add_DuplicateMovesExistingToTopWithoutNewRow`: after 5 minutes the same content again →
  `AddResult(firstId, false)`, count stays 2, it is first, LastUsedUtc updated.
- `Add_RejectsEmptyFormats` → `ArgumentException`.
- `MoveToTop_ReordersAndUpdatesLastUsed`: add "one", add "two", advance 1 hour, `MoveToTop(first)` → `GetAll()[0]`
  is first and its LastUsedUtc equals the clock.
- `Delete_RemovesClipAndItsFormats`: true, then `Get` null, formats empty, and a second delete is false.
- `SetDescription_SetsTrimsAndClears`: "  note  " → "note"; "   " → null.
- `ApplyRetention_KeepsNewestMaxEntries`: 5 clips, move the first to the top, max 3 → 2 deleted; order
  [ids0, ids4, ids3]; the formats of a deleted clip are gone.
- `ApplyRetention_ExpiresUnusedClipsOnlyWhenEnabled`: one old clip, +10 days, one recent clip;
  `(1000, null)` → 0; `(1000, 7)` → 1; only the recent one is left.
- `ApplyRetention_UsingAClipResetsItsExpiry`: add, +10 days, `MoveToTop`, then `(1000, 7)` → 0.

**ClipCipherTests** (a cipher with a random key; data = UTF-8 "some secret text")
- `EncryptThenDecrypt_ReturnsTheOriginal` (also for empty data).
- `Encrypt_SameDataTwiceGivesDifferentResults`: both the nonces (first 12 bytes) and the encrypted data differ.
- `Decrypt_RejectsChangedByte`: 3 cases, flip a bit in byte 0 (nonce), 12 (tag), 28 (data) → `CryptographicException`.
- `Decrypt_RejectsOtherContextOtherKeyAndShortValue`: the short value is the first 27 bytes.
- `KeyedHash_DependsOnTheKey`: same key → same result; another key → different.
- `DpapiKeyProtector_UnlocksItsOwnKeyAndRejectsDamage`: uses the real DPAPI; flip a bit in the last byte → throws.

**ClipStoreEncryptionTests** (a temp folder as in ClipStoreTests, the real clock and the real DPAPI)
- `SavedFiles_ContainNoReadableClipContents`: save text, RTF, a thumbnail and a description, then search all files
  except `-shm`, both while the store is open and after `ClearAllPools()`, for each secret and for the plain
  `ComputeHash` value, in UTF-8 and UTF-16 → not found. `CF_UNICODETEXT` **is** found, which proves the search works.
- `ReopenedStore_ReadsClipsAndStillFindsDuplicates`: non-ASCII text and description, thumbnail, format bytes.
- `Initialize_DeletesUnencryptedHistoryOnce`: a hand-made version 1 database → true, count 0, old text gone from the
  files; add a clip; a second store's `Initialize()` → false and the clip is still there.
- `Initialize_KeepsEncryptedHistoryWhoseVersionWasSetBack`: set `user_version = 1` → false, clip still readable.
- `Initialize_RefusesHistoryFromNewerVersion`: `user_version = 99` → `InvalidOperationException`, file still there.
- `LockedKey_ChangesNothingUntilSetAside`: a protector that always throws → `KeyUnavailableException`, and the history
  still opens with the real one. After `SetAsideDatabase()` a new store is empty, and the renamed file still opens.
- `MissingKey_IsNotReplacedWhileClipsExist`: delete the `ClipKey` row → `KeyUnavailableException`.
- `DamagedClip_IsShownAsUnreadableAndCanBeDeleted`: copy one clip's encrypted text and data to another → that clip has
  null text and the "damaged" title, `GetFormats` throws, `Delete` works, and the other clip is unaffected.

**ClipSearchTests** (fixtures: a Text clip "Invoice 2026-001 for ACME Ltd"; an Image clip with the description
"Team photo")
- `BlankQuery_MatchesEverything` (null / "" / "   ", Regex mode).
- `Simple_AllWordsMustAppearIgnoringCase` ("acme invoice" true; "acme banana" false).
- `Simple_SearchesDescription` ("photo").
- `Simple_TreatsRegexCharactersLiterally` ("2026-001" true; "20.6" false).
- `Regex_MatchesIgnoringCase` (`invoice \d{4}-\d+`).
- `Regex_InvalidPatternReportsErrorAndMatchesNothing` ("([" → false, error non-empty, matcher false).

**SettingsStoreTests** (temp path `%TEMP%\NetClipboardV2Tests\{guid}\settings.json`)
- `Load_MissingFileGivesDefaults` (1000, expiry off, null effective days, Ctrl + 0xC0, Simple).
- `SaveThenLoad_RoundTrips` (Ctrl|Shift + 0x56, 250, expiry 14, Regex).
- `Load_CorruptFileGivesDefaults` ("{ not json").
- `Load_ClampsOutOfRangeValues`: `{"MaxEntries":5,"ExpireAfterDays":0,"Hotkey":{"Modifiers":"Alt","VirtualKey":0}}`
  → 10, 1, the default hotkey.

---

## 10. Pitfalls found during development (each one is a real bug if ignored)

**P1. The popup must take focus immediately.** Windows only lets an app take the foreground while the hotkey
press is the latest input event; the user releasing Ctrl moves that right back to the other app. If the popup
reloads data and lays out the WPF list *before* showing, focus fails nearly every time (the title bar stays grey
and typing goes to the other app). Fixes, all of them needed: show and focus first, then load the list; prewarm
the window at startup; `AttachThreadInput` + `BringWindowToTop` + `SetForegroundWindow`; the Alt-key fallback
with the `SC_KEYMENU` swallow.

**P2. "Deactivated" alone can't close an unfocused window.** A window that never got focus never deactivates, so
clicking outside did nothing. The low-level mouse hook makes outside clicks always close it.

**P3. Zero-fill clipboard memory (`GMEM_ZEROINIT`).** `GlobalAlloc` rounds blocks up, and some apps (e.g. the
RichEdit control) read up to the block size instead of stopping at the terminator, so stray characters appeared
after pasted text.

**P4. Don't capture your own paste.** Record `GetClipboardSequenceNumber()` right after `CloseClipboard()` in
`Write`, and ignore `WM_CLIPBOARDUPDATE` (and the debounced read) while the sequence still equals it. Otherwise a
plain-text paste would create a new history entry.

**P5. Release modifier keys before sending Ctrl+V** (§5.4), or Shift+Enter turns into Ctrl+Shift+V.

**P6. Paste only into the window that was in front at hotkey time.** Don't track "the last app window" and don't
restore minimized windows: that pasted into windows the user had minimized. From the tray, only put the clip on
the clipboard.

**P7. `INPUT` must include the `MOUSEINPUT` member in its union** for the correct struct size (§7.1).

**P8. Keep hook delegates in fields** (`LowLevelMouseProc`), or the GC collects them and the process crashes.

**P9. WPF projects lack the implicit `System.IO` using** (§4).

**P10. Per-monitor-V2 DPI (manifest)** makes caret, cursor and window coordinates all physical pixels; placement
uses `SetWindowPos` with those pixels, then `KeepOnScreen` after showing.

**P11. The hotkey must not fire while recording a new one** (suspend and resume around the settings hotkey box).

**P12. Use the Win32 clipboard API, not WPF's `Clipboard`/`IDataObject`.** WPF converts data; the raw API keeps
the bytes exact, so pasted clips are identical to what was copied.

**P13. Tests on SQLite files must call `SqliteConnection.ClearAllPools()`** before deleting temp folders.

**P14. Exit immediately and silently when Windows ends the session.** Without this, restarting Windows while
the app sat in the tray showed "this app is preventing restart". What actually happened (from the app's log):
a .NET update had installed a new runtime patch and **removed the folder of the runtime the app was running
on**. At restart, WPF's own shutdown code (`WmQueryEndSession` → `CriticalShutdown` →
`ControlsTraceLogger.LogUsedControlsDetails`) needed `System.Diagnostics.Tracing.dll` from that deleted folder
and threw `FileNotFoundException`. The app's error handler then opened a modal "Something went wrong" dialog,
and Windows waited for it. A contributing factor: WPF's default handling only exits about a second later,
and meanwhile Windows' text-input helper windows on the UI thread (`CiceroUIWndFrame`, `MSCTFIME UI`, present
once you've typed in the popup) answer "no" to `WM_QUERYENDSESSION`. Fix, all three parts:
- Exit inside `OnSessionEnding` (§5.13). WPF calls `OnSessionEnding` **before** `Shutdown()` and
  `CriticalShutdown` (verified by decompiling PresentationFramework 10.0.16), so the failing code never runs.
- Call `SetProcessShutdownParameters(0x280, SHUTDOWN_NORETRY)` at startup (§5.1), so Windows ends the app
  without prompting.
- Never show an error dialog while `IsExiting` is true (§5.1 step 1). This also covers tray **Exit**, which
  goes through the same WPF shutdown code.

**P15. Never reuse a GCM nonce with the same key** (§6.5.1). Make a new random one for every `Encrypt` call, also when
changing an existing value such as a description. Reuse leaks information about the contents and allows forgeries.

---

## 11. Build, run, install

```powershell
dotnet build
dotnet test
dotnet run --project src/NetClipboardV2
dotnet publish src/NetClipboardV2 -c Release -o "$env:LOCALAPPDATA\Programs\NetClipboardV2"
```
Data lives in `%LOCALAPPDATA%\NetClipboardV2\` (`clips.db`, `settings.json`, `log.txt`); override it with
`NETCLIPBOARDV2_DATA_DIR`.

### Known limits (expected, not bugs)

- Encryption doesn't stop programs running as the user, or a determined administrator of the PC or its domain.
- Pasting into apps running as administrator doesn't work (Windows blocks input from a normal app into an
  elevated one).
- Browsers and Electron apps often don't expose their caret, so the popup opens at the mouse pointer.
- The original Ditto and NetClipboard (V1) also default to Ctrl + `; only one program can hold a hotkey, so the
  second shows the "Hotkey not available" balloon.
- Managed PCs may block programs in the user profile or the Run key; nothing in the app can work around that.

## 12. Acceptance checklist

- [ ] `dotnet build` gives 0 warnings and 0 errors; `dotnet test` passes 63 tests.
- [ ] Copying text, rich text (Word or Outlook), files (Explorer) and images (browser or Snipping Tool) creates
      clips; copying the same thing again moves it to the top without a new row.
- [ ] Ctrl+` over Notepad opens a focused popup (blue title bar) at the caret; typing filters; Enter or
      double-click pastes plain text (file clips paste their paths one per line); Shift+Enter, Shift+double-click
      or the Actual Text button pastes the original with formatting; the Actual Text button appears only on
      rows with text plus formatting, files or an image; image rows show thumbnails, have no Actual Text button,
      and Enter pastes the image itself.
- [ ] Clicking anywhere outside closes the popup; Esc clears the search, then closes; Ctrl+` toggles.
- [ ] Opened from the tray: Enter only puts the clip on the clipboard; nothing is restored or pasted.
- [ ] Del deletes, F2 sets a description that replaces the title, and the right-click menu works.
- [ ] Settings: change the hotkey (it can be recorded without opening the popup), the clip limit (old clips are
      deleted), expiry, search mode, start at sign-in (HKCU Run value `NetClipboardV2`), and open the data folder.
- [ ] A second launch shows "already running"; Exit removes the tray icon and releases the hotkey.
- [ ] With the app running (after typing in the popup at least once), restarting Windows doesn't list it as
      preventing the restart, and `log.txt` ends with `Windows is ending the session (…); exiting now.`
- [ ] `log.txt` never contains clip contents, and copied text can't be found in `clips.db` or `clips.db-wal`.
- [ ] Starting on a history from a version without encryption deletes it and starts an empty one.
