# PlainPaste · Rebuild specification

**Purpose.** Build one small Windows desktop app, PlainPaste, from an empty folder on a Windows 11 computer without admin rights, using Visual Studio, the .NET 10 SDK and GitHub Copilot in agent mode. This document is complete: no other source code, sample or conversation is needed.

**What the app does.** The user copies formatted text (from a web page, Word, an email) and presses **Win+Y**. PlainPaste replaces the clipboard with the same text without formatting and pastes it into the window the user is working in. It sits in the system tray.

**Contents**

1. [For the person running Copilot](#1-for-the-person-running-copilot)
2. [Rules for the implementing model](#2-rules-for-the-implementing-model)
3. [Stages](#3-stages)
4. [Files with exact content](#4-files-with-exact-content)
5. [Hotkeys, settings and command line](#5-hotkeys-settings-and-command-line)
6. [Clipboard, keyboard and converter](#6-clipboard-keyboard-and-converter)
7. [Icon](#7-icon)
8. [Windows](#8-windows)
9. [Tray app and program start](#9-tray-app-and-program-start)
10. [Automated tests](#10-automated-tests)
11. [Manual checks](#11-manual-checks)
12. [README and publishing](#12-readme-and-publishing)
13. [Troubleshooting](#13-troubleshooting)
14. [Final review](#14-final-review)

---

## 1. For the person running Copilot

1. Make an empty folder named `PlainPaste` somewhere in your own user folder, where you can write without admin rights. Put this file in it as `REBUILD_SPEC.md`.
2. In Visual Studio, choose **File > Open > Folder** and open that folder. Open Copilot Chat and switch it to **Agent** mode. If you can choose the model, pick the strongest one.
3. Work **one stage at a time, in a new chat for each stage**. Short chats matter: a model that has to remember too much starts to guess. Attach `REBUILD_SPEC.md` to each chat and paste this, with the stage number filled in:

   > Read REBUILD_SPEC.md, sections 2 and 3, then every section that stage **N** lists. If PROGRESS.md exists, read it too. Do stage **N** only. Create the files exactly as specified, run the stage's check, and fix problems at their cause until the result matches the expected result. Then add a line to PROGRESS.md with the stage number, the command you ran and the actual result. Stop there and tell me the result. Don't start the next stage.

4. Compare the result Copilot reports with the **Expected result** in section 3 before starting the next stage.
5. After stage 7, paste this in a new chat:

   > Read REBUILD_SPEC.md completely. Check the project against section 14, line by line, by opening the files. Don't trust PROGRESS.md. List each item as met or not met, with the file and line that shows it. Don't change anything yet.

6. Do the checks in section 11 yourself. They need real key presses, so Copilot can't do them.

## 2. Rules for the implementing model

1. Follow this document literally. Use the exact file names, type names, member names and user-visible texts given here. The tests depend on them.
2. Copy the files in section 4 character for character. Don't "improve" them.
3. Do the stages in order. Don't start a stage while the check of the one before it fails.
4. Never change, weaken, skip or delete a test to make it pass. Fix the app code instead.
5. Don't add features, NuGet packages, projects or settings that aren't described here.
6. Don't create or run scripts (`.ps1`, `.bat`, `.cmd`, `.vbs`). Run the `dotnet` commands in this document one at a time, in the Visual Studio terminal, from the folder that contains `PlainPaste.slnx`.
7. Everything runs as a normal user. Never ask for admin rights.
8. The app must not contain any of the following:
   - **Registry access.** There is no "start when I sign in" feature. Settings are kept in a file.
   - **A keyboard hook** (`SetWindowsHookEx`) or any other way to see keys pressed outside the app's own windows. The only global hotkey call is `RegisterHotKey`.
   - **Network access, logging of clipboard text, or writing clipboard text to a file.**
9. If something is missing or unclear, stop and say exactly what happened, with the full error text. Don't invent a way around it.
10. Report honestly. Say "not run" for a check you didn't run.

Every `.cs` file of the app uses `namespace PlainPaste;` and every type in it is `internal`. Every test file uses `namespace PlainPaste.Tests;` and test classes are `public`.

`ImplicitUsings` is on, so `System`, `System.IO`, `System.Linq`, `System.Collections.Generic`, `System.Threading`, `System.Threading.Tasks`, `System.Drawing` and `System.Windows.Forms` need no `using` line. Files that call Windows functions add `using static PlainPaste.NativeMethods;`. Files that use `Win32Exception` add `using System.ComponentModel;`. Files that use `Marshal` add `using System.Runtime.InteropServices;`. Files that use `Encoding` add `using System.Text;`.

## 3. Stages

| Stage | Read sections | Make | Check | Expected result |
| --- | --- | --- | --- | --- |
| 0 | 3 | Nothing permanent. See "Stage 0" below. | The commands below | SDK 10 or later, a package source, the test app starts |
| 1 | 4 | All files in section 4 | **Build** | 0 warnings, 0 errors |
| 2 | 5, 10 up to 10.3 | `Hotkey.cs`, `HotkeyRules.cs`, `Settings.cs`, `CommandLine.cs`, `HotkeyTests.cs`, `SettingsTests.cs`, `CommandLineTests.cs` | **Build**, **Test** | 36 passed, 0 failed |
| 3 | 6, 10.4, 10.5 | `Keyboard.cs`, `PlainTextClipboard.cs`, `WindowsClipboard.cs`, `Converter.cs`, `KeyboardTests.cs`, `ClipboardTests.cs` | **Build**, **Test** | 51 passed, 0 failed |
| 4 | 7, 10.6 | `AppIcon.cs`, `AppIconTests.cs` | **Build**, **Test** | 53 passed, 0 failed |
| 5 | 8, 10.7 | `OptionsForm.cs`, `AboutForm.cs`, `OptionsFormTests.cs` | **Build**, **Test** | 59 passed, 0 failed |
| 6 | 9 | `HotkeyListener.cs`, `MessageWindow.cs`, `TrayApp.cs`, and the final `Program.cs` | **Build**, **Test**, then the person does section 11 | 59 passed, 0 failed, all manual checks pass |
| 7 | 12 | `README.md`, the published app | **Publish** | The files listed in section 12 |

**Build**

```text
dotnet build PlainPaste.slnx -c Release
```

**Test**

```text
dotnet test PlainPaste.slnx -c Release --no-build
```

Always build before testing: `--no-build` tests whatever was built last. Every build must report **0 warnings**. Fix warnings; don't suppress them.

### Stage 0: check the computer first

Run these one at a time.

```text
dotnet --list-sdks
dotnet --list-runtimes
dotnet nuget list source
```

- There must be an SDK with version 10 or higher, and a runtime line starting with `Microsoft.WindowsDesktop.App 10.`. If either is missing, stop and report it.
- There must be at least one enabled package source. The app itself uses no packages, but the tests need four (section 4.3). If packages can't be downloaded, say so and ask the person. The app can still be built by building `src/PlainPaste/PlainPaste.csproj` alone, but then the tests are **not run**, and every report must say so.

Then check that a new app builds and starts. Run these in the `PlainPaste` folder:

```text
dotnet new winforms -n StartCheck -f net10.0
dotnet run --project StartCheck
```

An empty window titled `Form1` must open. Close it, then delete the `StartCheck` folder in File Explorer. If the window doesn't open, stop and report the full error text.

## 4. Files with exact content

The finished project has this layout:

```text
PlainPaste/
  .gitignore
  PlainPaste.slnx
  README.md
  REBUILD_SPEC.md
  PROGRESS.md
  src/PlainPaste/
    PlainPaste.csproj    app.manifest          NativeMethods.cs
    Hotkey.cs            HotkeyRules.cs        Settings.cs
    CommandLine.cs       Keyboard.cs           PlainTextClipboard.cs
    WindowsClipboard.cs  Converter.cs          AppIcon.cs
    OptionsForm.cs       AboutForm.cs          HotkeyListener.cs
    MessageWindow.cs     TrayApp.cs            Program.cs
  tests/PlainPaste.Tests/
    PlainPaste.Tests.csproj
    HotkeyTests.cs       SettingsTests.cs      CommandLineTests.cs
    KeyboardTests.cs     ClipboardTests.cs     AppIconTests.cs
    OptionsFormTests.cs
```

Create the files in this section by hand with the content shown. Don't use `dotnet new` or the Visual Studio templates for them: those add files such as `Form1.cs` and `UnitTest1.cs` that don't belong here. Don't create `.Designer.cs` or `.resx` files.

### 4.1 `PlainPaste.slnx`

```xml
<Solution>
  <Project Path="src/PlainPaste/PlainPaste.csproj" />
  <Project Path="tests/PlainPaste.Tests/PlainPaste.Tests.csproj" />
</Solution>
```

### 4.2 `src/PlainPaste/PlainPaste.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <OutputType>WinExe</OutputType>
    <TargetFramework>net10.0-windows</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <UseWindowsForms>true</UseWindowsForms>
    <ApplicationManifest>app.manifest</ApplicationManifest>
    <ApplicationHighDpiMode>PerMonitorV2</ApplicationHighDpiMode>
    <Version>1.0.0</Version>
    <Product>PlainPaste</Product>
    <AssemblyTitle>PlainPaste</AssemblyTitle>
    <Description>Turns the clipboard into plain text, and pastes it, with one hotkey.</Description>
    <IncludeSourceRevisionInInformationalVersion>false</IncludeSourceRevisionInInformationalVersion>
  </PropertyGroup>

  <ItemGroup>
    <InternalsVisibleTo Include="PlainPaste.Tests" />
  </ItemGroup>

</Project>
```

### 4.3 `tests/PlainPaste.Tests/PlainPaste.Tests.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <UseWindowsForms>true</UseWindowsForms>
    <IsPackable>false</IsPackable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.14.0" />
    <PackageReference Include="NUnit" Version="4.3.2" />
    <PackageReference Include="NUnit.Analyzers" Version="4.7.0" />
    <PackageReference Include="NUnit3TestAdapter" Version="5.0.0" />
  </ItemGroup>

  <ItemGroup>
    <Using Include="NUnit.Framework" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="..\..\src\PlainPaste\PlainPaste.csproj" />
  </ItemGroup>

</Project>
```

### 4.4 `src/PlainPaste/app.manifest`

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="PlainPaste.app"/>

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

  <!-- Themed controls, and TaskDialog, need version 6 of the common controls. -->
  <dependency>
    <dependentAssembly>
      <assemblyIdentity type="win32" name="Microsoft.Windows.Common-Controls" version="6.0.0.0"
                        processorArchitecture="*" publicKeyToken="6595b64144ccf1df" language="*" />
    </dependentAssembly>
  </dependency>
</assembly>
```

### 4.5 `src/PlainPaste/NativeMethods.cs`

A small mistake in one of these declarations compiles without an error and then fails in strange ways, so copy this file exactly. It is complete: later stages need nothing added to it.

```csharp
using System.Runtime.InteropServices;

namespace PlainPaste;

/// <summary>The Win32 calls the app needs. Everything here works for a normal, non-admin user.</summary>
internal static class NativeMethods
{
    public const int WM_HOTKEY = 0x0312;
    public const uint MOD_NOREPEAT = 0x4000;
    public const uint INPUT_KEYBOARD = 1;
    public const uint KEYEVENTF_EXTENDEDKEY = 1;
    public const uint KEYEVENTF_KEYUP = 2;
    public const uint CF_TEXT = 1;
    public const uint CF_OEMTEXT = 7;
    public const uint CF_UNICODETEXT = 13;
    public const uint CF_LOCALE = 16;
    public const uint GMEM_MOVEABLE = 2;
    public static readonly nint HWND_BROADCAST = 0xFFFF;

    // ---- Hotkeys and input ----

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(nint hWnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnregisterHotKey(nint hWnd, int id);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vk);

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion
    {
        // Never used, but it is the largest member, so it gives the union its correct size.
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT
    {
        public int dx, dy;
        public uint mouseData, dwFlags, time;
        public nuint dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT
    {
        public ushort wVk, wScan;
        public uint dwFlags, time;
        public nuint dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint count, INPUT[] inputs, int size);

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKeyW(uint code, uint mapType);

    [DllImport("user32.dll")]
    public static extern nint GetForegroundWindow();

    public const uint ASFW_ANY = uint.MaxValue;

    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(uint processId);

    // ---- Messages ----

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostMessageW(nint hWnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint RegisterWindowMessageW(string name);

    // ---- Clipboard ----

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool OpenClipboard(nint owner);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint EnumClipboardFormats(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nint GetClipboardData(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern nint SetClipboardData(uint format, nint memory);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern uint RegisterClipboardFormatW(string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern nint GlobalAlloc(uint flags, nuint bytes);

    [DllImport("kernel32.dll")]
    public static extern nint GlobalFree(nint memory);

    [DllImport("kernel32.dll")]
    public static extern nint GlobalLock(nint memory);

    [DllImport("kernel32.dll")]
    public static extern bool GlobalUnlock(nint memory);

    [DllImport("kernel32.dll")]
    public static extern nuint GlobalSize(nint memory);

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(nint icon);
}
```

### 4.6 `src/PlainPaste/Program.cs` for stages 1 to 5

This is a placeholder, so that the project builds. Stage 6 replaces it.

```csharp
namespace PlainPaste;

internal static class Program
{
    [STAThread]
    private static int Main() => 0;
}
```

### 4.7 `.gitignore`

```text
bin/
obj/
artifacts/
TestResults/
.vs/
*.user
```

## 5. Hotkeys, settings and command line

### 5.1 `Hotkey.cs`: three types

**`[Flags] enum Modifiers`**: `None = 0`, `Alt = 1`, `Ctrl = 2`, `Shift = 4`, `Win = 8`. These values are the ones `RegisterHotKey` expects, so don't change them.

**`readonly record struct Hotkey(Modifiers Modifiers, Keys Key)`**

| Member | Behaviour |
| --- | --- |
| `static readonly Hotkey Default` | Win+Y |
| `override string ToString()` | The held modifiers, always in the order `Ctrl`, `Alt`, `Shift`, `Win`, then the key's name, joined by `+` without spaces. Example: `Ctrl+Alt+Shift+Win+F9`. A key without a name is written as `0x` and two hex digits. |
| `static bool TryParse([NotNullWhen(true)] string? text, out Hotkey hotkey)` | The reverse. See the steps below. Needs `using System.Diagnostics.CodeAnalysis;`. |

`TryParse` steps:

1. Set `hotkey` to `default`. Return false for null, empty or blank text.
2. Split on `+` and trim each part.
3. Every part except the last must be `ctrl`, `alt`, `shift` or `win`, in any letter case and any order. Otherwise return false.
4. The last part must be a key name known to `KeyNames.KeyOf`. Otherwise return false. (`"Ctrl"` alone therefore fails, because `Ctrl` isn't a key name.)

**`static class KeyNames`**: the keys that can be part of a hotkey.

| Member | Behaviour |
| --- | --- |
| `static IReadOnlyList<(Keys Key, string Name)> All { get; }` | Every key below, in this order. The options window lists them in this order. |
| `static string? NameOf(Keys key)` | The name, or null. |
| `static Keys? KeyOf(string name)` | The key, or null. Ignores letter case. |

Use two private static dictionaries built from `All` for the lookups. **Declare `All` above them in the file.** C# runs static initializers from top to bottom, so dictionaries declared first would see `All` as null and crash.

The keys, in order. No name contains `+`, because `+` separates the parts. Read the tables from left to right, row by row.

1. `A` to `Z`, named by their letter.
2. `D0` to `D9`, named `0` to `9`.
3. `F1` to `F24`, named `F1` to `F24`.
4. These, as `Keys` member = name:

   | Key | Key | Key |
   | --- | --- | --- |
   | `Space` = `Space` | `Enter` = `Enter` | `Tab` = `Tab` |
   | `Back` = `Backspace` | `Escape` = `Esc` | `Insert` = `Insert` |
   | `Delete` = `Delete` | `Home` = `Home` | `End` = `End` |
   | `PageUp` = `Page Up` | `PageDown` = `Page Down` | `Up` = `Up` |
   | `Down` = `Down` | `Left` = `Left` | `Right` = `Right` |
   | `Pause` = `Pause` | `Scroll` = `Scroll Lock` | `Oemtilde` = `` ` `` (backtick) |
   | `OemMinus` = `-` | `Oemplus` = `=` | `OemOpenBrackets` = `[` |
   | `OemCloseBrackets` = `]` | `OemPipe` = `\` | `OemSemicolon` = `;` |
   | `OemQuotes` = `'` | `Oemcomma` = `,` | `OemPeriod` = `.` |
   | `OemQuestion` = `/` | `OemBackslash` = `OEM 102` |  |

5. `NumPad0` to `NumPad9`, named `Num 0` to `Num 9`.
6. These:

   | Key | Key | Key |
   | --- | --- | --- |
   | `Multiply` = `Num Multiply` | `Add` = `Num Add` | `Subtract` = `Num Subtract` |
   | `Decimal` = `Num Decimal` | `Divide` = `Num Divide` | `BrowserBack` = `Browser Back` |
   | `BrowserForward` = `Browser Forward` | `BrowserRefresh` = `Browser Refresh` | `BrowserStop` = `Browser Stop` |
   | `BrowserSearch` = `Browser Search` | `BrowserFavorites` = `Browser Favorites` | `BrowserHome` = `Browser Home` |
   | `VolumeMute` = `Volume Mute` | `VolumeDown` = `Volume Down` | `VolumeUp` = `Volume Up` |
   | `MediaNextTrack` = `Next Track` | `MediaPreviousTrack` = `Previous Track` | `MediaStop` = `Stop Media` |
   | `MediaPlayPause` = `Play/Pause` | `LaunchMail` = `Launch Mail` | `SelectMedia` = `Select Media` |
   | `LaunchApplication1` = `Launch App 1` | `LaunchApplication2` = `Launch App 2` |  |

### 5.2 `HotkeyRules.cs`: `static class HotkeyRules`

**`static string? BlockReason(Hotkey hotkey)`** says why a hotkey can't be used at all, or returns null.

| Hotkey | Text |
| --- | --- |
| The key has no name in `KeyNames` (check this first) | `Choose a key.` |
| `Ctrl+V` | `Ctrl+V can't be used: it is the normal paste, which PlainPaste itself sends.` |
| `Ctrl+Win+V` | `Ctrl+Win+V can't be used: it clashes with the paste that PlainPaste sends.` |
| `Win+L` or `Ctrl+Alt+Delete` | `{hotkey} can't be used: Windows always keeps it for itself.` |

**`static IReadOnlyList<string> Warnings(Hotkey hotkey, bool paste)`** returns these, in this order, each only when it applies:

1. The hotkey's text is in `CommonUses`: `Normally used to: {use}.`
2. No modifier, or only Shift, together with a key used in everyday typing: `This key is used in everyday typing and would stop working for that.`
3. `paste` is true and the modifiers are exactly Alt: `Alt on its own can clash with the menus of some apps.`

"Keys used in everyday typing" are: `A` to `Z`, `D0` to `D9`, `NumPad0` to `Divide`, `Oem1` to `OemBackslash`, `Space`, `Enter`, `Tab`, `Back`, `Escape`, `Delete`, `Home`, `End`, `PageUp`, `PageDown` and the four arrow keys.

**`CommonUses`** is a `private static readonly Dictionary<string, string>` field with exactly this name, because a test looks it up. The keys must be written the way `Hotkey.ToString` writes them.

| Hotkey | Use |
| --- | --- |
| `Win+V` | open the Windows clipboard history |
| `Ctrl+Shift+V` | paste without formatting in many browsers and editors |
| `Ctrl+C` | copy |
| `Ctrl+X` | cut |
| `Ctrl+Z` | undo |
| `Ctrl+Y` | redo |
| `Ctrl+A` | select everything |
| `Ctrl+S` | save |
| `Ctrl+O` | open a file |
| `Ctrl+N` | create something new |
| `Ctrl+P` | print |
| `Ctrl+F` | find |
| `Ctrl+W` | close a tab or document |
| `Ctrl+T` | open a new tab |
| `Ctrl+Tab` | switch tabs |
| `Ctrl+Shift+Tab` | switch tabs backwards |
| `Ctrl+Insert` | copy |
| `Shift+Insert` | paste |
| `Shift+Delete` | cut or delete permanently |
| `Ctrl+Esc` | open Start |
| `Ctrl+Shift+Esc` | open Task Manager |
| `Alt+Tab` | switch windows |
| `Alt+Shift+Tab` | switch windows backwards |
| `Alt+F4` | close the window |
| `Alt+Space` | open the window menu |
| `Alt+Left` | go back |
| `Alt+Right` | go forward |
| `F1` | open help |
| `F2` | rename |
| `F3` | find the next match |
| `F5` | refresh |
| `F11` | switch to full screen |
| `Win+A` | open quick settings |
| `Win+D` | show the desktop |
| `Win+E` | open File Explorer |
| `Win+G` | open the Game Bar |
| `Win+H` | start voice typing |
| `Win+I` | open Settings |
| `Win+K` | connect to a wireless display |
| `Win+M` | minimize all windows |
| `Win+N` | open notifications and the calendar |
| `Win+P` | choose how to use a second screen |
| `Win+R` | open Run |
| `Win+S` | open search |
| `Win+W` | open widgets |
| `Win+X` | open the Start button menu |
| `Win+Z` | open snap layouts |
| `Win+.` | open the emoji panel |
| `Win+;` | open the emoji panel |
| `Win+Space` | switch the keyboard layout |
| `Win+Tab` | open Task View |
| `Win+Up` | maximize or snap the window |
| `Win+Down` | restore or minimize the window |
| `Win+Left` | snap the window to the left |
| `Win+Right` | snap the window to the right |
| `Shift+Win+S` | take a screenshot |

### 5.3 `Settings.cs`

**`enum PasteTiming`**: `Reliable`, `Immediate`. Section 6.4 explains them.

**`sealed record Settings`**, all properties `{ get; init; }`:

| Property | Type | Default |
| --- | --- | --- |
| `Hotkey` | `Hotkey` | `Hotkey.Default` |
| `Paste` | `bool` | `true` |
| `PasteTiming` | `PasteTiming` | `PasteTiming.Reliable` |
| `WelcomeShown` | `bool` | `false` |

The `Hotkey` property has a `[JsonConverter(...)]` attribute naming a private nested `JsonConverter<Hotkey>`. It writes `ToString()`. It reads a string with `Hotkey.TryParse`, and gives `Hotkey.Default` when that fails or when `HotkeyRules.BlockReason` isn't null.

**`sealed class SettingsStore(string folder)`** keeps the settings in one file.

| Member | Behaviour |
| --- | --- |
| `const string FolderVariable` | `"PLAINPASTE_DATA"` |
| `string FilePath { get; }` | `settings.json` in `folder` |
| `static SettingsStore ForCurrentUser()` | Uses the folder in the environment variable `PLAINPASTE_DATA` if it is set and not blank, otherwise the folder `PlainPaste` in `Environment.SpecialFolder.LocalApplicationData`. |
| `Settings Load()` | Reads the file. If it is missing or damaged, returns `new Settings()`. Catch `IOException`, `UnauthorizedAccessException`, `JsonException` and `InvalidOperationException`. A file that contains `null` also gives `new Settings()`. |
| `void Save(Settings settings)` | Creates the folder, writes the JSON to `FilePath + ".tmp"`, then moves that file over `FilePath` with `File.Move(..., overwrite: true)`. A crash halfway then can't leave a damaged file. |
| `void Delete()` | Returns if the folder doesn't exist. Deletes the settings file and the `.tmp` file, then deletes the folder **only if it is empty**. |

JSON options: `WriteIndented = true`, a `JsonStringEnumConverter`, and `Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping`. Without that encoder the `+` signs are written as `\u002B`. The default file looks like this:

```json
{
  "Hotkey": "Win+Y",
  "Paste": true,
  "PasteTiming": "Reliable",
  "WelcomeShown": false
}
```

### 5.4 `CommandLine.cs`: `sealed record CommandLine`

Properties, all `{ get; private init; }`: `bool Convert`, `Paste`, `NoIcon`, `Exit`, `Uninstall`, `Help`, and `string? Unknown`.

**`static CommandLine Parse(IEnumerable<string> args)`** goes through the arguments in order. An argument counts as an option when it starts with `/` or `-`. Remove all leading `/` and `-` characters and ignore letter case, so `/c`, `-C` and `--c` mean the same.

| Option | Sets |
| --- | --- |
| `c` | `Convert` |
| `p` | `Convert` and `Paste` |
| `n` | `NoIcon` |
| `x` | `Exit` |
| `u` | `Uninstall` |
| `?`, `h`, `help` | `Help` |
| Anything else, or an argument without `/` or `-` | `Unknown` = that argument as typed. Keep the first unknown one. |

**`const string Usage`** is this text:

```text
PlainPaste.exe [/C] [/P] [/N] [/X] [/U]

/C  Convert the clipboard to plain text, then quit.
/P  Also paste it into the active window (implies /C).
/N  Run without a tray icon.
/X  Close the PlainPaste that is already running.
/U  Remove the settings.

Without options, PlainPaste runs in the system tray. Starting it a second time opens the options of the one that is running.
```

## 6. Clipboard, keyboard and converter

### 6.1 `PlainTextClipboard.cs`

This file holds the decisions. It reads and changes the clipboard only through the interface below, so that the tests can use a fake clipboard and never touch the real one.

**`enum ConvertResult`**: `Converted`, `AlreadyPlain`, `NoText`, `Busy`.

**`interface IClipboard`**

```csharp
bool Open();
void Close();
IReadOnlyList<uint> Formats();
byte[]? Read(uint format);
bool Replace(IReadOnlyList<(uint Format, byte[] Data)> items);
```

**`static class PlainTextClipboard`**

`internal static readonly uint[] PrivacyMarkers` holds the results of `RegisterClipboardFormatW` for these four names, in this order. Password managers use them to keep a password out of the clipboard history, so they must survive the conversion.

1. `ExcludeClipboardContentFromMonitorProcessing`
2. `CanIncludeInClipboardHistory`
3. `CanUploadToCloudClipboard`
4. `Clipboard Viewer Ignore`

`static ConvertResult TryConvert(IClipboard clipboard)`:

1. If `Open()` returns false, return `Busy`. Don't call `Close()` in this case.
2. Do everything else inside `try`, with `Close()` in `finally`.
3. Get the formats. If `CF_UNICODETEXT` isn't among them, return `NoText`. Images and files are left alone this way.
4. If every format is one of `CF_UNICODETEXT`, `CF_TEXT`, `CF_OEMTEXT`, `CF_LOCALE` or a privacy marker, return `AlreadyPlain`. Windows adds the last three text formats by itself.
5. Read `CF_UNICODETEXT`. If the result is null, return `Busy`.
6. Decode it as UTF-16 (`Encoding.Unicode`), using an even number of bytes. Cut the text at the first `\0` if there is one: the memory block can be larger than the text, with leftovers behind it. If the text is now empty, return `NoText`.
7. Make the list of items to write: first `CF_UNICODETEXT` with the text plus one `\0`, encoded as UTF-16. Then each privacy marker that was among the formats, with the bytes that `Read` gives for it, or four zero bytes when `Read` gives null.
8. Return `Converted` if `Replace(items)` returns true, otherwise `Busy`.

Don't trim the text or change its line breaks, tabs, quotes or emoji.

### 6.2 `WindowsClipboard.cs`: `sealed class WindowsClipboard(nint owner) : IClipboard`

`owner` is the handle of the app's own window. Don't use `System.Windows.Forms.Clipboard` anywhere in the app.

- **`Open`** returns `OpenClipboard(owner)`. **`Close`** calls `CloseClipboard()`.
- **`Formats`** starts with `EnumClipboardFormats(0)` and passes each result back in, until it returns 0.
- **`Read`** calls `GetClipboardData`, then `GlobalLock`. If either gives 0, return null. Copy `GlobalSize` bytes with `Marshal.Copy`, and call `GlobalUnlock` in `finally`. **Never free this memory**: it belongs to the clipboard.
- **`Replace`**:
  1. For every item, allocate memory and copy the data into it, **before** emptying the clipboard. If memory runs out, the user's clipboard is then still intact.
  2. Call `EmptyClipboard()`. If it returns false, free all the allocated memory and return false.
  3. Call `SetClipboardData` for each item, in order. If it returns 0, throw `new Win32Exception()`. Return true after the last item.
  4. After a successful `SetClipboardData`, that memory belongs to Windows and must not be freed. Memory that wasn't handed over must be freed with `GlobalFree`, also when an exception is thrown. A queue works well: take an item off the queue only after it has been handed over, and free whatever is still in the queue in `finally`.
- To allocate: `GlobalAlloc(GMEM_MOVEABLE, size)` with a size of at least 1, then `GlobalLock`, `Marshal.Copy`, `GlobalUnlock`. Throw `new Win32Exception()` if `GlobalAlloc` or `GlobalLock` returns 0, and free the memory first in the second case.

### 6.3 `Keyboard.cs`

**`readonly record struct KeyStroke(Keys Key, bool Up)`**: one key going down (`Up` false) or up.

**`static class Keyboard`**

The eight modifier keys, in this order: `LControlKey`, `RControlKey` (Ctrl), `LShiftKey`, `RShiftKey` (Shift), `LMenu`, `RMenu` (Alt), `LWin`, `RWin` (Win).

| Member | Behaviour |
| --- | --- |
| `internal const Keys MaskKey = (Keys)0xE8` | A key code that no app reacts to. |
| `static bool IsModifier(Keys key)` | True for the eight keys above, and for `ControlKey`, `ShiftKey` and `Menu`. |
| `static List<Keys> HeldModifierKeys()` | Those of the eight for which `GetAsyncKeyState` returns a negative number, which means "down now". |
| `static Modifiers HeldModifiers()` | The same, combined into one `Modifiers` value. |
| `internal static List<KeyStroke> PasteStrokes(IReadOnlyCollection<Keys> held)` | See below. |
| `static bool SendPaste()` | Sends the strokes for the keys that are held now. See **Sending** below. |

**Why `PasteStrokes` is needed.** The user can still be holding the hotkey's keys when the app pastes. With a hotkey such as Ctrl+Shift+F9, simply typing Ctrl+V would reach the other app as Ctrl+Shift+V. So the app must let go of the extra keys, type Ctrl+V, and press the extra keys again, because the user's fingers are still on them. Also, letting go of Win or Alt without another key in between opens Start or a menu. Tapping the mask key prevents that.

`PasteStrokes` builds this list:

1. `inTheWay` = the held keys except `LControlKey` and `RControlKey`, in their given order. `ctrlHeld` = a Ctrl key is held. `needsMask` = an Alt or Win key is held.
2. If `needsMask`: mask key down, mask key up.
3. Each key in `inTheWay`: up.
4. If not `ctrlHeld`: `LControlKey` down.
5. `V` down, `V` up.
6. If not `ctrlHeld`: `LControlKey` up.
7. Each key in `inTheWay`: down.
8. If `needsMask`: mask key down, mask key up.

For example, with the left Ctrl and left Shift keys held, the result is: LShift up, V down, V up, LShift down.

**Sending.** A private method `ToInputs(List<KeyStroke> strokes)` turns each stroke into an `INPUT` with `type = INPUT_KEYBOARD` and these `ki` values: `wVk` = the key, `wScan` = `MapVirtualKeyW(key, 0)`, `dwFlags` = `KEYEVENTF_KEYUP` when going up, plus `KEYEVENTF_EXTENDEDKEY` for `RControlKey`, `RMenu`, `LWin` and `RWin`.

`SendPaste` must not use an old list of held keys. If the user lets go of Ctrl while the strokes are being prepared, the other app gets V alone and types the letter v, and Shift stays stuck. The first call of a method in .NET takes a few milliseconds, so this really happens on the first paste. Therefore:

1. Put `Marshal.SizeOf<INPUT>()` in a variable `size`, and call `SendInput(0, [], size)`. This sends nothing. It only gets `SendInput` ready.
2. Start the loop `for (var pass = 1; ; pass++)`. Points 3 to 5 are inside it.
3. Get `held` from `HeldModifierKeys()`, and prepare the inputs with `ToInputs(PasteStrokes(held))`.
4. Call `HeldModifierKeys()` again and compare the result with `held`, using `SequenceEqual`. If `pass` is 1 or the lists are different, use `continue`. The first pass never sends anything. It only gets the methods ready.
5. Otherwise send all inputs in **one** `SendInput` call, so that no real key press can land in the middle. Return true when the result equals the number of inputs.

Don't use `SendKeys`.

### 6.4 `Converter.cs`: `static class Converter`

**`static async Task<ConvertResult> ConvertAsync(IClipboard clipboard)`** calls `PlainTextClipboard.TryConvert` up to 20 times, with `await Task.Delay` of 25 ms between tries, as long as the result is `Busy`. Other apps often hold the clipboard for a moment right after a copy. Return the first result that isn't `Busy`, or `Busy` after the 20th try.

**`static async Task<bool> PasteAsync(nint target, PasteTiming timing)`**

1. If `timing` is `Reliable` and the Win key is held: wait until **no** modifier key is held, checking every 10 ms with `await Task.Delay`. Give up and return false after 10 seconds. (So the default, Win+Y, pastes when the user lets go of the Windows key. Hotkeys without the Windows key never wait.)
2. If `target` is 0, or `GetForegroundWindow()` is no longer `target`, return false. The user has moved to another window, and the text must not land there.
3. Return `Keyboard.SendPaste()`.

Never use `Thread.Sleep` or `ConfigureAwait(false)` here. The clipboard calls must come back to the thread that owns the window.

## 7. Icon

The icon is drawn in code, so the project needs no image files.

### 7.1 `AppIcon.cs`: `static class AppIcon`

**`static Icon Create(int size, double width = 1)`** draws the icon: a white T on a teal tile, with a light line under it. Add `using System.Drawing.Drawing2D;`.

1. Make a `Bitmap` of `size` × `size` and a `Graphics` for it, with `SmoothingMode.AntiAlias`.
2. Draw in a grid of 16 × 16 units. `width` makes the picture narrower around its centre: call `TranslateTransform(size * (1 - width) / 2, 0)`, then `ScaleTransform(size / 16.0 * width, size / 16.0)`, with the values cast to `float`.
3. Fill a rounded square with RGB 13, 122, 116. Its path consists of four arcs, each in a 6 × 6 box, followed by `CloseFigure()`:

   | Box X, Y | Start angle | Sweep |
   | --- | ---: | ---: |
   | 0.25, 0.25 | 180 | 90 |
   | 9.75, 0.25 | 270 | 90 |
   | 9.75, 9.75 | 0 | 90 |
   | 0.25, 9.75 | 90 | 90 |

4. Fill these rectangles (X, Y, width, height): white 4, 3, 8, 2. White 7, 3, 2, 7. `Brushes.PaleTurquoise` 4, 12, 8, 1.
5. Turn the bitmap into an icon: call `GetHicon()`, then `Icon.FromHandle(handle)`, and return a `Clone()` of that icon. Call `NativeMethods.DestroyIcon(handle)` in `finally`. Without the clone, the icon stops working when the handle is destroyed. Without `DestroyIcon`, the app leaks a handle each time.

**`static Icon[] CreateSpin(int size)`** returns five icons, with widths 0.7, 0.35, 0.1, 0.35 and 0.7. Shown one after the other, the icon seems to turn around once.

## 8. Windows

Build both windows in code. Both use these settings: `AutoScaleDimensions = new SizeF(96, 96)`, `AutoScaleMode = AutoScaleMode.Dpi`, `FormBorderStyle = FixedDialog`, `MaximizeBox` and `MinimizeBox` false, `StartPosition = CenterScreen`, `AutoSize = true`, `AutoSizeMode = GrowAndShrink`, and `Icon = AppIcon.Create(SystemInformation.SmallIconSize.Width)`.

Put the margin around the content on the outer `TableLayoutPanel` (its `Padding`), **not** on the form. WinForms ignores the form's `Padding` for controls that aren't docked.

Don't set any colours. The app follows the light or dark mode of Windows.

### 8.1 `OptionsForm.cs`: `sealed class OptionsForm : Form`

```csharp
public OptionsForm(Settings settings, Func<Hotkey, bool> isFree, Action<bool> suspendHotkey, Action<Settings> apply)
```

- `isFree` says whether a hotkey is available.
- `suspendHotkey(true)` switches the current global hotkey off, and `suspendHotkey(false)` switches it on again.
- `apply` uses and saves new settings. It throws when that fails.

The form knows nothing about `TrayApp`, so the tests can create it on its own.

**Layout.** Title `PlainPaste options`. One column with a padding of 12, containing four parts from top to bottom. In the texts, `&` marks the access key.

| Part | Title | Content |
| --- | --- | --- |
| Box 1 | `Hotkey` | One row: check boxes `&Ctrl`, `&Alt`, `&Shift`, `&Windows`, then the key list, then the button `Press a &hotkey...`. Below that row: the information text. |
| Box 2 | `When the hotkey is pressed` | Check box `&Paste the plain text into the active window`. |
| Box 3 | `When to paste` | Radio button `&Reliable: if the hotkey uses the Windows key, paste once you let go of it`. Below it: radio button `&Immediate: paste while the keys are still held down`. |
| Buttons | | `OK` and `Cancel` in one row, at the right |

- Each box is a `GroupBox` with `AutoSize`, `AutoSizeMode = GrowAndShrink`, `Dock = Fill`, `Padding(10, 6, 10, 10)` and `Margin(3, 3, 3, 10)`. It contains one auto-sized `TableLayoutPanel` with one column and `Dock = Fill`.
- The first row and the buttons are auto-sized `FlowLayoutPanel`s with `WrapContents = false` and no margin. Each control in them has `Anchor = Left`, which centres it vertically.
- All check boxes, radio buttons and buttons have `AutoSize = true`.
- The key list is a `ComboBox` with `DropDownStyle = DropDownList` and width 130, filled with the names from `KeyNames.All`.
- The information text is a `Label` with `Dock = Fill` in a `Panel` of 540 × 72 with `Margin(3, 8, 3, 0)`. Its size is fixed so that the window doesn't change size when the text changes.
- The row with the buttons has `Anchor = Right`. `AcceptButton` is OK, `CancelButton` is Cancel.

**Members for the tests**

| Member | Behaviour |
| --- | --- |
| `internal Settings SelectedSettings { get; }` | The settings the form was given, `with` the hotkey, paste and timing that the controls show now. `WelcomeShown` stays as given. |
| `internal string InfoText { get; }` | The information text. |
| `internal bool IsCapturing { get; private set; }` | True while the form waits for a hotkey to be pressed. |
| `internal void ToggleCapture()` | What the "Press a hotkey..." button does. |
| `internal bool CaptureKey(Keys keyData)` | Handles one key press while capturing. Don't name it `Capture`: `Control` already has a member with that name. |

**Information text.** Update it when the form opens, and when a modifier box, the key or the paste box changes. Do nothing while capturing.

1. If `HotkeyRules.BlockReason` gives a reason, show only that.
2. Otherwise show one line for each of `HotkeyRules.Warnings`, and then one of these lines:
   - `isFree` returns true: `{hotkey} is available.`
   - `isFree` returns false: `Windows or another app already uses {hotkey}. Choose another one.`

**Capturing a hotkey**

- `ToggleCapture` while not capturing: set `IsCapturing`, call `suspendHotkey(true)`, change the button text to `Cancel (Esc)`, and show `Press the keys you want to use. For a hotkey with the Windows key, use the boxes above.` The current hotkey has to be off, or pressing it would paste instead of being captured.
- `ToggleCapture` while capturing: stop capturing.
- Stop capturing: do nothing if not capturing. Otherwise clear `IsCapturing`, call `suspendHotkey(false)`, restore the button text and update the information text. Also stop when the form loses focus (`Deactivate`) and when it closes (`FormClosed`).
- Override `ProcessCmdKey` so that it returns `CaptureKey(keyData) || base.ProcessCmdKey(ref msg, keyData)`. This sees keys such as Tab, Enter and the arrows before the controls use them. It only sees keys pressed in this window.

`CaptureKey(Keys keyData)`:

1. Return false if not capturing.
2. `key = keyData & Keys.KeyCode`. If `Keyboard.IsModifier(key)`, return true and keep waiting.
3. Work out the modifiers from `Keys.Control`, `Keys.Alt` and `Keys.Shift` in `keyData`.
4. Stop capturing.
5. If the key is Esc without modifiers, return true. The old hotkey stays.
6. If `KeyNames.NameOf(key)` is null, show `That key can't be used in a hotkey.` Otherwise show the new hotkey in the boxes and the key list.
7. Return true.

**OK.** If there is a `BlockReason`, show it in a message box and stay open. Otherwise call `apply(SelectedSettings)`. If that throws `Win32Exception`, `IOException` or `UnauthorizedAccessException`, show `The options could not be saved: {message}` in a message box and stay open. Otherwise close. Message boxes use the window's title, an OK button and the warning icon.

**Cancel** closes without saving. The app shows this window with `Show()`, so both buttons need a `Click` handler that calls `Close()`. Setting `DialogResult` isn't enough.

### 8.2 `AboutForm.cs`: `sealed class AboutForm : Form`

Title `About PlainPaste`. An auto-sized `TableLayoutPanel` with one column and a padding of 16 contains:

1. An auto-sized label `PlainPaste`, 16 points, bold.
2. An auto-sized label with `Margin(3, 6, 3, 12)` and this text. The version comes from `Application.ProductVersion`.

   ```text
   Version 1.0.0

   Turns the clipboard into plain text, and pastes it, with one hotkey.
   ```

3. A `Close` button on the right. It is both the `AcceptButton` and the `CancelButton`, and its `Click` handler calls `Close()`.

## 9. Tray app and program start

### 9.1 `HotkeyListener.cs`: `sealed class HotkeyListener(nint window) : IDisposable`

| Member | Behaviour |
| --- | --- |
| `Hotkey? Current { get; private set; }` | The hotkey that is registered now, or null. |
| `void Start(Hotkey hotkey)` | Calls `Stop()`, then `RegisterHotKey` with id 1, the modifiers combined with `MOD_NOREPEAT`, and the key. If that returns false, throws `new Win32Exception()`. Otherwise sets `Current`. |
| `void Stop()` | If `Current` isn't null: `UnregisterHotKey` with id 1, and sets `Current` to null. |
| `bool IsFree(Hotkey hotkey)` | True if it equals `Current`. Otherwise tries to register it with id 2. If that works, unregisters it at once and returns true. If not, returns false. |
| `void Dispose()` | Calls `Stop()`. |

`MOD_NOREPEAT` makes a held key count once. All calls must come from the thread that created the window.

### 9.2 `MessageWindow.cs`: `sealed class MessageWindow : NativeWindow`

The constructor takes `Func<Message, bool>? handle = null`, stores it in a field, and **then** calls `CreateHandle(new CreateParams { Caption = "PlainPaste.MessageWindow" })`. The order matters, because messages arrive while the window is being created. `WndProc` calls `handle` if there is one, and calls `base.WndProc` unless `handle` returned true.

The window is never shown. It owns the clipboard data and receives the hotkey message. Don't make it a message-only window (`HWND_MESSAGE`): those don't receive the broadcasts that a second start of the app sends.

### 9.3 `TrayApp.cs`: `sealed class TrayApp : ApplicationContext`

Constructor: `TrayApp(SettingsStore store, bool showIcon)`.

Two `public static readonly uint` fields hold the results of `RegisterWindowMessageW`: `ShowOptionsMessage` for `PlainPaste.ShowOptions` and `ExitMessage` for `PlainPaste.Exit`.

**Starting**, in this order:

1. Load the settings. Create the icon and the spin icons at `SystemInformation.SmallIconSize.Width`.
2. Create the `MessageWindow`, then a `WindowsClipboard` and a `HotkeyListener` with its handle.
3. If `showIcon`, create a visible `NotifyIcon` with the menu below. A left click converts the clipboard without pasting. Use `MouseClick` and check the button.
4. Start the hotkey. If that throws `Win32Exception`, keep running and show the balloon `The hotkey {hotkey} could not be set: {message}`. The tray icon and the options still work.
5. If `showIcon` and `WelcomeShown` is false, show the welcome message through `SynchronizationContext.Current!.Post(...)`, because it must wait for the message loop.

When the hotkey starts, set the icon's tooltip to `PlainPaste ({hotkey})`, a line break (`\n`), and `Click to convert the clipboard`.

**Menu**

| Item | Action |
| --- | --- |
| `&Convert to plain text` (bold) | Convert without pasting |
| `&Options...` | Show the options |
| `&About PlainPaste...` | Show the About window |
| separator | |
| `E&xit` | `ExitThread()` |

**Messages.** `WM_HOTKEY`: convert, and paste if `Settings.Paste` is true. `ShowOptionsMessage`: show the options. `ExitMessage`: `ExitThread()`. Return true for these three and false for everything else.

**Converting**: `private async Task RunAsync(bool paste)`

1. Return at once if a conversion is already running. Use a `bool` field, and reset it in `finally`.
2. Remember `GetForegroundWindow()` **first**, before any `await`.
3. Await `Converter.ConvertAsync`. If the result is `Busy`, show the balloon `Another app is using the clipboard. Please try again.` and stop. Don't paste, because the clipboard still holds the formatted text.
4. Start the icon animation. Do this for the other three results, including `NoText`: it confirms that the hotkey was seen.
5. If `paste` is true, await `Converter.PasteAsync` with the remembered window and the paste timing. Do this for the other three results too. The hotkey then also works for an image.
6. Catch `Win32Exception` and show the balloon `The clipboard could not be converted: {message}`.

Event handlers start it with `_ = RunAsync(...)`.

**Animation.** A `System.Windows.Forms.Timer` with an interval of 40 ms shows the five spin icons one after the other, then the normal icon, and stops. Write the type name in full, because `System.Threading` also has a `Timer`.

**Balloons.** `ShowBalloonTip(4000, "PlainPaste", text, ToolTipIcon.Warning)`, only when there is a tray icon.

**Welcome message.** A `TaskDialog` with caption `PlainPaste`, heading `PlainPaste is running`, the information icon, and the buttons `&Options...` and Close (the default). The text is:

```text
Press {hotkey} to turn what you copied into plain text and paste it.

You can also click its icon in the system tray, near the clock. Windows may have put it behind the small arrow. Right-click the icon for the options.
```

When `Paste` is false, leave out ` and paste it`. Afterwards, save the settings with `WelcomeShown = true`. If saving fails with `IOException` or `UnauthorizedAccessException`, show the balloon `The settings could not be saved: {message}`. If the user chose Options, show the options.

**Options and About.** Keep one instance of each. If it is already open, only call `Activate()`. Set the field back to null in `FormClosed`. Create the options window with the current settings, the listener's `IsFree`, and the two methods below.

**`SuspendHotkey(bool suspend)`** stops the hotkey. If `suspend` is false, it then starts the hotkey from the current settings and ignores `Win32Exception`: the hotkey was unavailable before as well, and the options window says so.

**`Apply(Settings settings)`** remembers the old settings, then uses the new ones but keeps the current `WelcomeShown`. It starts the new hotkey, then saves. If either throws, it puts the old settings back, calls `SuspendHotkey(false)` to bring the old hotkey back, and rethrows with `throw;`.

**`Dispose(bool disposing)`** disposes the timer, both windows, the listener, the menu, the tray icon and all icons, destroys the message window's handle, and calls the base method. Set `NotifyIcon.Visible = false` before disposing it, or the icon stays in the tray until the mouse passes over it.

### 9.4 `Program.cs`: `static class Program`

`[STAThread] private static int Main(string[] args)` replaces the placeholder from section 4.6. Exit codes: 0 = done, 1 = it didn't work, 2 = wrong option. Do these steps in this order:

1. Call these three first:

   ```csharp
   ApplicationConfiguration.Initialize();
   Application.SetColorMode(SystemColorMode.System);
   SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
   ```

   The third line makes every `await` continue on this thread.
2. Parse the command line. For `Help`, show `CommandLine.Usage` in a message box titled `PlainPaste` and return 0. For `Unknown`, put `Unknown option: {option}` and a blank line in front of it, and return 2.
3. `Uninstall`: close the running app (see below), then call `SettingsStore.ForCurrentUser().Delete()`. Show `The settings are gone. You can now delete the PlainPaste folder.` and return 0. If the app doesn't close, or on `IOException` or `UnauthorizedAccessException`, show `PlainPaste could not be removed completely: {message}` and return 1. The message for an app that doesn't close is `PlainPaste is still running.`
4. `Exit`: close the running app. Return 0 if it closed, otherwise 1.
5. `Convert`: convert once and quit, without a tray icon.
   - Create a `MessageWindow` and an `ApplicationContext`. Post the work to `SynchronizationContext.Current`, then call `Application.Run(context)`. The work calls `context.ExitThread()` in `finally`.
   - The work: remember the foreground window, then await `Converter.ConvertAsync`. Return 1 if the result is `Busy`. If `Paste` is set, await `Converter.PasteAsync` with the saved `PasteTiming`. Return 0, or 1 if the paste failed. `Win32Exception` gives 1.
6. Otherwise start the tray app. Create a `Mutex` named `Local\PlainPaste.Running` with `initiallyOwned: true`, and keep it for as long as the app runs (`using var`).
   - If it already existed, the app is already running: call `AllowSetForegroundWindow(ASFW_ANY)`, broadcast `TrayApp.ShowOptionsMessage`, and return 0.
   - Otherwise create a `TrayApp`, with `showIcon` false when `NoIcon` is set, call `Application.Run` with it, and return 0.

**Close the running app:** broadcast `TrayApp.ExitMessage`. Then check up to 30 times, with `Thread.Sleep(100)` in between, whether the mutex still exists (`Mutex.TryOpenExisting`; dispose it when found). The app has closed when the mutex is gone.

**Broadcast:** `PostMessageW(HWND_BROADCAST, message, 0, 0)`.

## 10. Automated tests

Use NUnit 4 and `Assert.That(...)`. Use exactly these class and test names. There are **59 test cases**. Each `[TestCase]` line and each `[ValueSource]` item counts as one case.

| File | Cases |
| --- | ---: |
| `HotkeyTests.cs` | 21 |
| `SettingsTests.cs` | 9 |
| `CommandLineTests.cs` | 6 |
| `KeyboardTests.cs` | 8 |
| `ClipboardTests.cs` | 7 |
| `AppIconTests.cs` | 2 |
| `OptionsFormTests.cs` | 6 |

The tests never change the real clipboard, use the real settings file or type keys.

A public test method can't have a parameter of an `internal` type (compiler error CS0051). Where a test case needs a `Modifiers` value, declare the parameter as `object` and cast it.

### 10.1 `HotkeyTests`

| Test | Cases | What it checks |
| --- | ---: | --- |
| `EveryKeyWithEveryModifierSurvivesBeingWrittenAndRead` | 1 | For every key in `KeyNames.All` and every modifier value 0 to 15: `TryParse(hotkey.ToString())` returns true and gives an equal hotkey. |
| `ReadingIsForgiving` | 2 | `"win+v"` gives Win and V. `" Shift + Ctrl + F9 "` gives Ctrl, Shift and F9. |
| `NonsenseIsRejected` | 6 | `TryParse` returns false for `null`, `""`, `"Ctrl"`, `"Ctrl+"`, `"Hyper+V"`, `"Ctrl+Banana"`. |
| `HotkeysThatCannotWorkAreBlocked` | 4 | `BlockReason` isn't null for `"Ctrl+V"`, `"Ctrl+Win+V"`, `"Win+L"`, `"Ctrl+Alt+Delete"`. |
| `TheDefaultIsWinYWhichNeedsNoWarningUnlikeWinV` | 1 | `Hotkey.Default` is Win+Y, its `BlockReason` is null, and it has no warnings (with `paste: true`). For Win+V, exactly one warning contains `clipboard history`. |
| `WarnsAboutKeysUsedForTyping` | 5 | Whether any warning (with `paste: true`) contains `typing`. `"X"`: yes. `"Shift+X"`: yes. `"Shift+;"`: yes. `"Ctrl+Shift+X"`: no. `"F9"`: no. |
| `WarnsAboutAltAloneOnlyWhenPasting` | 1 | Alt+F9 has a warning with `paste: true` and none with `paste: false`. |
| `EveryCommonUseIsWrittenTheWayHotkeysAreWritten` | 1 | Gets the private field `CommonUses` by reflection (`BindingFlags.NonPublic` and `BindingFlags.Static`). Every key in it can be parsed, and writing it again gives the same text. This catches entries such as `Win+Shift+S`, which could never match. |

### 10.2 `SettingsTests`

`[SetUp]` makes a `SettingsStore` for a folder named `PlainPaste.Tests.` plus a new GUID in `Path.GetTempPath()`. It doesn't create the folder. `[TearDown]` deletes that folder if it exists.

| Test | Cases | What it checks |
| --- | ---: | --- |
| `SettingsSurviveSavingAndLoading` | 1 | Saves Ctrl+Alt+`Keys.OemPipe`, `Paste` false, `Immediate`, `WelcomeShown` true. `Load` gives an equal record. |
| `AMissingFileGivesTheDefaults` | 1 | `Load` gives `new Settings()`. |
| `ADamagedFileGivesTheDefaults` | 6 | Creates the folder and writes the text below to the file. `Load` gives `new Settings()`. Texts: an empty file, `null`, `{ not json`, `{ "Hotkey": 5 }`, `{ "Hotkey": "Ctrl+Banana" }`, `{ "Hotkey": "Ctrl+V" }`. |
| `DeletingKeepsFilesThatAreNotOurs` | 1 | Saves settings and adds `other.txt` to the folder. After `Delete`, the settings file is gone and `other.txt` is still there. After removing `other.txt` and calling `Delete` again, the folder is gone. |

### 10.3 `CommandLineTests`

| Test | Cases | What it checks |
| --- | ---: | --- |
| `PasteImpliesConvert` | 3 | Expected `(Convert, Paste)`. `"/c"`: true, false. `"-P"`: true, true. `"--p"`: true, true. |
| `NoOptionsStartsTheTrayApp` | 1 | No arguments give a record equal to `new CommandLine()`. |
| `UnknownOptionsAreReported` | 2 | For `"/z"` and `"c"`: parsing `["/n", arg]` gives `Unknown` equal to `arg`. |

### 10.4 `KeyboardTests`

| Test | Cases | What it checks |
| --- | ---: | --- |
| `TheAppSeesExactlyCtrlVAndTheHeldKeysAreRestored` | 6 | Plays `PasteStrokes(held)` on a set of keys that are down. See below. |
| `WindowsAndAltNeverLookTappedOnTheirOwn` | 2 | For `LWin` and `LMenu` held alone: the first and the last stroke are both `Keyboard.MaskKey`. |

The first test takes `[ValueSource(nameof(HeldKeys))] Keys[] held`, from a `private static readonly Keys[][] HeldKeys`, and has the `[Test]` attribute. Don't use `[TestCaseSource]`: NUnit would spread each array over several parameters. The six arrays:

1. none
2. `LControlKey`
3. `RControlKey`, `LShiftKey`
4. `LWin`
5. `LMenu`, `RShiftKey`
6. `LControlKey`, `LMenu`, `LShiftKey`, `RWin`

Start with a set that holds the held keys, then go through the strokes:

- A key going up must be in the set. Remove it.
- A key going down must not be in the set. Add it.
- When `V` goes down, the other keys in the set must be only `LControlKey` and/or `RControlKey`, and at least one of them.

At the end, `V` was pressed exactly once and the set equals the held keys.

### 10.5 `ClipboardTests`

Write a private nested class `FakeClipboard : IClipboard`:

- A `Dictionary<uint, byte[]?>` called `Content` is the clipboard's content.
- `CanOpen` and `CanReplace` (both true unless set) decide what `Open` and `Replace` return.
- `IsOpen` is true between a successful `Open` and `Close`.
- `Formats` returns the keys in the order they were added. `Read` returns the stored value.
- `Replace` throws `InvalidOperationException` if the clipboard isn't open. It returns false and leaves the content alone when `CanReplace` is false. Otherwise it makes the given items the only content, adds 1 to `Replacements` and returns true.

Use `0xC0F1` as the HTML format and `0xC0F2` as the PNG format. "Text" below means UTF-16 bytes with a `\0` at the end.

| Test | Cases | What it checks |
| --- | ---: | --- |
| `KeepsTheTextAndDropsTheFormatting` | 1 | The text `"Kia ora\r\n\tnaïve 😀 “quotes”"`, plus HTML and `CF_TEXT` data. The result is `Converted`, the only format left is `CF_UNICODETEXT`, and its bytes are unchanged. A second `TryConvert` gives `AlreadyPlain`, and `Replacements` is still 1. |
| `LeavesContentWithoutTextAlone` | 1 | Only a PNG: `NoText`. An empty clipboard: `NoText`. Empty text plus HTML: `NoText`. The content doesn't change. |
| `KeepsPasswordManagerMarkers` | 1 | Text, HTML, marker 0 with null data and marker 1 with the bytes 0, 0, 0, 0, 9. The result is `Converted` with three formats. Marker 0 now has four zero bytes, and marker 1 is unchanged. |
| `MarkersDoNotMakePlainTextLookFormatted` | 1 | Text, `CF_LOCALE` and marker 3: `AlreadyPlain`. The content doesn't change. |
| `StopsAtTheFirstNullOrAtTheEnd` | 2 | Stored without adding a `\0`, plus HTML. `"abc\0leftover"` and `"abc"` both become the text `abc` with one `\0`. |
| `ReportsBusyWithoutChangingAnything` | 1 | `Busy`, and the content doesn't change, in three situations, each with HTML as well: `CanOpen` is false, `CanReplace` is false, the text's data is null. |

Markers are numbered from 0, as in the `PrivacyMarkers` array. In every check that the content doesn't change, also check that `IsOpen` is false afterwards.

### 10.6 `AppIconTests`

| Test | Cases | What it checks |
| --- | ---: | --- |
| `TheIconHasTheRequestedSize` | 2 | For 16 and 32: the icon has that width and height, the pixel at (size / 2, size / 4) of `icon.ToBitmap()` is white, and `CreateSpin(size)` gives 5 icons. Compare colours with `ToArgb()`. |

### 10.7 `OptionsFormTests`

Put `[Apartment(ApartmentState.STA)]` on the class, because forms need it. A helper makes the form with given settings, an `isFree` that always gives one answer (true unless stated), and actions that do nothing unless stated. Never call `Show()`. Dispose every form.

| Test | Cases | What it checks |
| --- | ---: | --- |
| `ShowsTheSettingsItWasGiven` | 1 | `SelectedSettings` equals the settings given, for the defaults and for: Alt+Win+F9, `Paste` false, `Immediate`, `WelcomeShown` true. |
| `SaysWhetherTheHotkeyIsAvailable` | 2 | With the default settings, `InfoText` contains `Win+Y is available.` when free, or `already uses Win+Y` when not. |
| `CapturesThePressedHotkey` | 1 | The steps below. |
| `EscAndUnsupportedKeysKeepTheOldHotkey` | 2 | After `ToggleCapture`, `CaptureKey` with `Keys.Escape` and with `Keys.Apps` returns true, ends the capture and keeps Win+Y. `InfoText` contains `available` after Esc and `can't be used` after Apps. |

`CapturesThePressedHotkey` starts with the default settings and records the values passed to `suspendHotkey`:

1. `CaptureKey(Ctrl+F9)` returns false, because `ToggleCapture` wasn't called yet.
2. Call `ToggleCapture`. `CaptureKey(Keys.Control | Keys.ControlKey)` returns true and `IsCapturing` stays true.
3. `CaptureKey(Keys.Control | Keys.Alt | Keys.F9)` returns true and `IsCapturing` is false.
4. The selected hotkey is Ctrl+Alt+F9, and the recorded values are true, false.

## 11. Manual checks

The person does these after stage 6, with the app started from Visual Studio (Ctrl+F5) or from `src\PlainPaste\bin\Release\net10.0-windows\PlainPaste.exe`.

| # | Do | Expect |
| ---: | --- | --- |
| 1 | Start the app. | The welcome message names Win+Y. A teal icon with a T is in the tray, perhaps behind the small arrow. No admin prompt. |
| 2 | Copy a bold, coloured heading from a web page. Press Win+Y in Word or a new Outlook email, and let go. | The text arrives once, when you let go, without the web page's formatting. The Start menu doesn't open. The tray icon turns around once. |
| 3 | Type a few letters right after the paste. | Normal letters: no capitals and no shortcuts. No modifier key is stuck. |
| 4 | Press Ctrl+V in the same place. | The plain text is pasted again. |
| 5 | Copy a heading again, left-click the tray icon, then press Ctrl+V in Word. | Plain text. The click itself pasted nothing. |
| 6 | Take a picture with Win+Shift+S, then press Win+Y in Word or Paint. | The picture is pasted, unchanged. |
| 7 | Press Win+V. | The normal Windows clipboard history, not PlainPaste. |
| 8 | Start the app a second time. | The options of the running app open. There is still one tray icon. |
| 9 | In the options, click **Press a hotkey...** and press Ctrl+Alt+F9. Click OK. | Ctrl+Alt+F9 works at once, and Win+Y no longer triggers PlainPaste. Change it back afterwards with the boxes: only **Windows** ticked, and Y. |
| 10 | In the options, choose only Windows and V. | The text says that Windows or another app already uses it. OK shows an error, and the old hotkey keeps working. |
| 11 | Switch off **Paste the plain text** and press the hotkey. | Nothing is pasted, but a normal Ctrl+V then gives plain text. Switch it on again. |
| 12 | Right-click the icon and open About. Then choose Exit. | Version 1.0.0 is shown. After Exit the icon is gone, and Task Manager shows no PlainPaste. |
| 13 | Start it again. | No welcome message, and the settings are still there. |
| 14 | Run `.\PlainPaste.exe /x` in a terminal, in the app's folder. | The running app closes. |

PlainPaste can't paste into a program that runs as administrator. Windows blocks that for every normal app, and it isn't a defect.

While PlainPaste runs, other apps no longer receive Win+Y themselves.

## 12. README and publishing

**`README.md`** is a short user guide. It covers:

- what the app does, how to start it, and that it doesn't start by itself after signing in
- the hotkey and how to change it, the two paste timings, the tray menu and the command-line options
- where the settings are kept, and how to remove the app (`PlainPaste.exe /u`, then delete the folder)
- that it uses no registry, keyboard hook or network, and can't paste into programs running as administrator
- the build, test and publish commands

**Publish.** Close PlainPaste first.

```text
dotnet publish src/PlainPaste/PlainPaste.csproj -c Release -o artifacts/PlainPaste
```

`artifacts\PlainPaste` must contain `PlainPaste.exe`, `PlainPaste.dll`, `PlainPaste.deps.json` and `PlainPaste.runtimeconfig.json`. There is also a `PlainPaste.pdb`, which only helps with debugging. Keep the files together. This version needs the .NET 10 Desktop Runtime, which stage 0 confirmed.

Start `artifacts\PlainPaste\PlainPaste.exe` and repeat manual checks 2 to 4.

## 13. Troubleshooting

| Problem | Cause and fix |
| --- | --- |
| Build error MSB3021 or MSB3027: the file is in use | PlainPaste is still running. Exit it from the tray menu, then build again. |
| `NETSDK1045`: the SDK doesn't support .NET 10 | The wrong SDK is used. Run `dotnet --list-sdks`, and look for a `global.json` in a parent folder. |
| Visual Studio can't open the project, but `dotnet build` works | This Visual Studio version may be too old for .NET 10 or `.slnx`. Keep using the `dotnet` commands, and report the version. |
| `NU1101` or `NU1301`: a package can't be found or the source can't be reached | There is no internet access, or NuGet is not set up. Report it. Don't add another package source yourself. |
| CS5001: no suitable `Main` | `Program.cs` is missing (section 4.6). |
| CS0051 in a test | A public test method has a parameter of an internal type. Use `object` and cast it (section 10). |
| CS0122 in a test: inaccessible due to its protection level | `InternalsVisibleTo` is missing from `PlainPaste.csproj`, or the member should be `internal` instead of `private`. |
| CS0108: `Capture` hides an inherited member | Name the method `CaptureKey`. |
| NUnit1029 in `KeyboardTests` | Use `[ValueSource]` on the parameter, not `[TestCaseSource]` (section 10.4). |
| `TypeInitializationException` in `KeyNames` | `All` must be declared above the dictionaries (section 5.1). |
| `TaskDialog` fails, or the controls look old-fashioned | `app.manifest` isn't used. Compare it and `ApplicationManifest` with section 4. |
| The hotkey does nothing | Another app may own it. Open the options and read the information text. Try Ctrl+Alt+F9. |
| The text is pasted with formatting | The app pasted although the result was `Busy`, or the target app got other keys together with Ctrl+V. Check sections 6.3 and 9.3. |
| `SendInput` returns 0 | Usually a wrong size. Compare `INPUT`, `InputUnion` and `MOUSEINPUT` with section 4.5. It also happens when the target runs as administrator. |
| Shift seems stuck after a paste, or the letter v is typed | Tap Shift once to free it. The app used an old list of held keys: compare `SendPaste` with section 6.3, including the first pass and the second check. With a hotkey such as Ctrl+Shift+F9, it can still happen very rarely after a very quick tap. |
| The text goes to the wrong window, or nowhere | `GetForegroundWindow()` must be called before any `await` in `RunAsync` (section 9.3). |
| The app crashes or hangs after an `await` | The third line in section 9.4, step 1 is missing, or `ConfigureAwait(false)` is used. |
| The options window has no margin | Put the padding on the `TableLayoutPanel`, not on the form (section 8). |
| A second start doesn't open the options | The message window is message-only, or the two message names differ (sections 9.2 and 9.3). |

## 14. Final review

Check each line by opening the files or running the command.

- [ ] The files are exactly those in section 4's layout. There are no scripts, `.Designer.cs`, `.resx`, `Form1.cs` or `UnitTest1.cs` files.
- [ ] The files of sections 4.1 to 4.5 and 4.7 match this document character for character.
- [ ] A search of the `.cs` files in `src` finds none of these: `Registry`, `SetWindowsHookEx`, `HttpClient`, `Socket`, `SendKeys`, `Clipboard.Set`, `Clipboard.Get`, `ConfigureAwait`. It finds `Thread.Sleep` once, in `Program.cs`.
- [ ] The app project has no `PackageReference`.
- [ ] The manifest says `asInvoker`.
- [ ] The default hotkey is Win+Y.
- [ ] `dotnet build PlainPaste.slnx -c Release` reports 0 warnings and 0 errors.
- [ ] `dotnet test PlainPaste.slnx -c Release --no-build` reports 59 passed, 0 failed, 0 skipped.
- [ ] Every test in section 10 exists with that name and checks everything its row says.
- [ ] Every user-visible text matches this document.
- [ ] The person has done all 14 manual checks, and the result of each is written in `PROGRESS.md`.
- [ ] The published folder contains the files listed in section 12.

The final report lists the output folder, the test totals, the manual checks that passed, anything that was not run, and every difference from this document.
