# PlainPaste · Step-by-step rebuild for GitHub Copilot in Ask mode

PlainPaste is a small Windows tray app. The user copies formatted text and presses **Windows+Y**. PlainPaste turns the clipboard into plain text and pastes it into the active window.

This document builds it in **35 steps, one file per step**. Copilot shows the file, you save it, and you type `Next`.

- **Section 1** is for you, the person.
- **Section 2** is for Copilot.
- **Section 3** is the list of steps.
- **Section 4** has the steps: first the app (steps 1 to 24), then the tests (steps 25 to 32), then the last files (steps 33 to 35).
- **Section 5** is what you do at the end.
- **Section 6** helps when something goes wrong.

---

## 1. For you: how to use this document

In Ask mode, Copilot can't create files or run commands. You do that. No step needs admin rights.

### 1.1 Prepare once

1. Open a terminal and run `dotnet --list-sdks`. There must be a version that starts with `10.` or higher.
2. In your own user folder, create this folder structure:

   ```text
   PlainPaste\
     src\
       PlainPaste\
     tests\
       PlainPaste.Tests\
   ```

3. Put this document in the top `PlainPaste` folder.
4. In Visual Studio, choose **File > Open > Folder** and open the top `PlainPaste` folder.
5. Open the terminal with **View > Terminal**. It must be in the top `PlainPaste` folder. All commands in this document are run there.
6. Open Copilot Chat and choose **Ask** mode. If you can choose a model, pick the strongest one.

### 1.2 Start

Attach this document to the chat, then send this message:

> Read the attached file REBUILD_SPEC_ASK.md. Follow the rules in section 2 exactly. Give me step 1 only.

### 1.3 Repeat for every step

1. Copilot shows one complete file. Create that file in the folder it names: in Solution Explorer, right-click the folder and choose **Add > New File**.
2. Use the copy button on the code block, paste it into the file and save it. If the file already exists, replace everything in it.
3. Do what the step says under **After saving**. Usually that is one command. From step 4 on, it must report **0 errors**.
4. If it does, type `Next`.
5. If it doesn't, paste the error lines into the chat. Copilot gives you the corrected file. Save it and run the command again. **Don't type `Next` while there are errors.** Each step builds on the ones before it.

### 1.4 Start a new chat now and then

Basic models forget the beginning of a long chat. Start a new chat **about every 5 steps**, and whenever Copilot gives the wrong file, leaves out code or ignores the rules. Attach this document again and send this, with the right number:

> Read the attached file REBUILD_SPEC_ASK.md. Follow the rules in section 2 exactly. All steps before step 12 are done. Give me step 12 only.

If that doesn't help, don't attach the document. Paste section 2 and the text of that one step into a new chat instead. Every step contains everything it needs.

---

## 2. For Copilot: rules

You are in Ask mode. You can't create files or run commands. The person saves each file and runs each command.

1. **Give exactly one step per answer.** Never give two files in one answer, and never skip a step.
2. **When the person types `Next`, give the next step in the list in section 3.** Your previous answer says which step it was.
3. **Always write the complete file**, in one code block. Never write `...`, "rest of the code", "same as before" or `TODO`.
4. **Use exactly the names, signatures and texts in the step.** Other files depend on them. Text shown in `code style` must be copied character for character.
5. **For a step marked EXACT, copy the given content unchanged.** For all other steps, write the code from the description.
6. **Don't add anything that isn't described**: no extra features, files, packages, settings, logging or comments about the steps.
7. **Don't use** the registry, a keyboard hook (`SetWindowsHookEx`), the network, `SendKeys`, `System.Windows.Forms.Clipboard` or `ConfigureAwait`.
8. **When the person pastes errors**, compare your file with the step's description, find the cause, and give the complete corrected file again. Say in one sentence what was wrong. Stay on the same step until the person types `Next`.
9. **When a test fails**, compare the test with its description first. If the test matches it, the app file is wrong. Never change an expected value or remove a check to make a test pass.

**C# rules for every `.cs` file**

- It's C# 14 on .NET 10, with nullable reference types on.
- The first lines are the `using` lines that the step names, and no others. Then an empty line, then the namespace line with a semicolon (`namespace PlainPaste;`).
- `System`, `System.IO`, `System.Linq`, `System.Collections.Generic`, `System.Threading`, `System.Threading.Tasks`, `System.Drawing` and `System.Windows.Forms` are imported automatically.
- App types are `internal`, never `public`. Test classes are `public`.
- Don't create `.Designer.cs` or `.resx` files, and don't use `InitializeComponent`.

**Every answer looks like this:**

> **Step 5 of 35: `src/PlainPaste/KeyNames.cs`**
>
> (one code block with the complete file)
>
> **After saving:** (copied from the step)
>
> Type `Next` for step 6: `src/PlainPaste/Hotkey.cs`.

---

## 3. List of steps

| Step | File | Kind |
| ---: | --- | --- |
| 1 | `src/PlainPaste/PlainPaste.csproj` | EXACT |
| 2 | `src/PlainPaste/app.manifest` | EXACT |
| 3 | `src/PlainPaste/NativeMethods.cs` | EXACT |
| 4 | `src/PlainPaste/Program.cs`, temporary | EXACT |
| 5 | `src/PlainPaste/KeyNames.cs` | Write from the description |
| 6 | `src/PlainPaste/Hotkey.cs` | Write from the description |
| 7 | `src/PlainPaste/HotkeyRules.cs` | Write from the description |
| 8 | `src/PlainPaste/Settings.cs` | Write from the description |
| 9 | `src/PlainPaste/SettingsStore.cs` | Write from the description |
| 10 | `src/PlainPaste/CommandLine.cs` | Write from the description |
| 11 | `src/PlainPaste/IClipboard.cs` | Write from the description |
| 12 | `src/PlainPaste/PlainTextClipboard.cs` | Write from the description |
| 13 | `src/PlainPaste/WindowsClipboard.cs` | Write from the description |
| 14 | `src/PlainPaste/Keyboard.cs` | Write from the description |
| 15 | `src/PlainPaste/Converter.cs` | Write from the description |
| 16 | `src/PlainPaste/AppIcon.cs` | Write from the description |
| 17 | `src/PlainPaste/Ui.cs` | Write from the description |
| 18 | `src/PlainPaste/OptionsForm.cs` | Write from the description |
| 19 | `src/PlainPaste/AboutForm.cs` | Write from the description |
| 20 | `src/PlainPaste/WelcomeMessage.cs` | Write from the description |
| 21 | `src/PlainPaste/HotkeyListener.cs` | Write from the description |
| 22 | `src/PlainPaste/MessageWindow.cs` | Write from the description |
| 23 | `src/PlainPaste/TrayApp.cs` | Write from the description |
| 24 | `src/PlainPaste/Program.cs`, final | Write from the description |
| 25 | `tests/PlainPaste.Tests/PlainPaste.Tests.csproj` | EXACT |
| 26 | `tests/PlainPaste.Tests/HotkeyTests.cs` | Write from the description |
| 27 | `tests/PlainPaste.Tests/SettingsTests.cs` | Write from the description |
| 28 | `tests/PlainPaste.Tests/CommandLineTests.cs` | Write from the description |
| 29 | `tests/PlainPaste.Tests/KeyboardTests.cs` | Write from the description |
| 30 | `tests/PlainPaste.Tests/ClipboardTests.cs` | Write from the description |
| 31 | `tests/PlainPaste.Tests/AppIconTests.cs` | Write from the description |
| 32 | `tests/PlainPaste.Tests/OptionsFormTests.cs` | Write from the description |
| 33 | `PlainPaste.slnx` | EXACT |
| 34 | `README.md` | Write from the description |
| 35 | `.gitignore` | EXACT |

"Build" in the steps means this command:

```text
dotnet build src/PlainPaste/PlainPaste.csproj
```

"Test" means this command:

```text
dotnet test tests/PlainPaste.Tests/PlainPaste.Tests.csproj
```

---

## 4. The steps

# Part A: the app

### Step 1: `src/PlainPaste/PlainPaste.csproj` (EXACT)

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

**After saving:** nothing to run yet.

### Step 2: `src/PlainPaste/app.manifest` (EXACT)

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

**After saving:** nothing to run yet.

### Step 3: `src/PlainPaste/NativeMethods.cs` (EXACT)

These are the Windows functions the app uses. A small mistake here causes strange failures later, so copy it exactly.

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

**After saving:** nothing to run yet.

### Step 4: `src/PlainPaste/Program.cs`, temporary (EXACT)

This placeholder makes the project build. Step 24 replaces it.

```csharp
namespace PlainPaste;

internal static class Program
{
    [STAThread]
    private static int Main() => 0;
}
```

**After saving:** build. Expect 0 warnings and 0 errors.

### Step 5: `src/PlainPaste/KeyNames.cs`

The keys that can be part of a hotkey, with their names.

**Using lines:** none.

**Type:** `internal static class KeyNames` with exactly these members:

```csharp
public static IReadOnlyList<(Keys Key, string Name)> All { get; }
public static string? NameOf(Keys key)
public static Keys? KeyOf(string name)
```

**What to write**

1. `All` gets its value from a private static method that builds a `List<(Keys, string)>` with these keys, in this order:
   1. `Keys.A` to `Keys.Z`, named by their letter: `A` to `Z`.
   2. `Keys.D0` to `Keys.D9`, named `0` to `9` (not `D0`).
   3. `Keys.F1` to `Keys.F24`, named `F1` to `F24`.
   4. The keys in table 1.
   5. `Keys.NumPad0` to `Keys.NumPad9`, named `Num 0` to `Num 9`.
   6. The keys in table 2.
2. Two private static readonly dictionaries, both built from `All`: one from key to name, and one from name to key. The second one uses `StringComparer.OrdinalIgnoreCase`.
3. `NameOf` returns the name, or null if the key isn't in the list.
4. `KeyOf` returns the key, or null if the name isn't in the list.

Table 1:

| Key | Name |
| --- | --- |
| `Keys.Space` | `Space` |
| `Keys.Enter` | `Enter` |
| `Keys.Tab` | `Tab` |
| `Keys.Back` | `Backspace` |
| `Keys.Escape` | `Esc` |
| `Keys.Insert` | `Insert` |
| `Keys.Delete` | `Delete` |
| `Keys.Home` | `Home` |
| `Keys.End` | `End` |
| `Keys.PageUp` | `Page Up` |
| `Keys.PageDown` | `Page Down` |
| `Keys.Up` | `Up` |
| `Keys.Down` | `Down` |
| `Keys.Left` | `Left` |
| `Keys.Right` | `Right` |
| `Keys.Pause` | `Pause` |
| `Keys.Scroll` | `Scroll Lock` |
| `Keys.Oemtilde` | `` ` `` (a backtick) |
| `Keys.OemMinus` | `-` |
| `Keys.Oemplus` | `=` |
| `Keys.OemOpenBrackets` | `[` |
| `Keys.OemCloseBrackets` | `]` |
| `Keys.OemPipe` | `\` |
| `Keys.OemSemicolon` | `;` |
| `Keys.OemQuotes` | `'` |
| `Keys.Oemcomma` | `,` |
| `Keys.OemPeriod` | `.` |
| `Keys.OemQuestion` | `/` |
| `Keys.OemBackslash` | `OEM 102` |

Table 2:

| Key | Name |
| --- | --- |
| `Keys.Multiply` | `Num Multiply` |
| `Keys.Add` | `Num Add` |
| `Keys.Subtract` | `Num Subtract` |
| `Keys.Decimal` | `Num Decimal` |
| `Keys.Divide` | `Num Divide` |
| `Keys.BrowserBack` | `Browser Back` |
| `Keys.BrowserForward` | `Browser Forward` |
| `Keys.BrowserRefresh` | `Browser Refresh` |
| `Keys.BrowserStop` | `Browser Stop` |
| `Keys.BrowserSearch` | `Browser Search` |
| `Keys.BrowserFavorites` | `Browser Favorites` |
| `Keys.BrowserHome` | `Browser Home` |
| `Keys.VolumeMute` | `Volume Mute` |
| `Keys.VolumeDown` | `Volume Down` |
| `Keys.VolumeUp` | `Volume Up` |
| `Keys.MediaNextTrack` | `Next Track` |
| `Keys.MediaPreviousTrack` | `Previous Track` |
| `Keys.MediaStop` | `Stop Media` |
| `Keys.MediaPlayPause` | `Play/Pause` |
| `Keys.LaunchMail` | `Launch Mail` |
| `Keys.SelectMedia` | `Select Media` |
| `Keys.LaunchApplication1` | `Launch App 1` |
| `Keys.LaunchApplication2` | `Launch App 2` |

**Avoid these mistakes**

- `All` must be **above** the two dictionaries in the file. C# fills static members from top to bottom. In the wrong order the app crashes with `TypeInitializationException`.
- The name of `Keys.OemPipe` is one backslash. In C# you write it as `"\\"`.

**After saving:** build. Expect 0 errors.

### Step 6: `src/PlainPaste/Hotkey.cs`

A key together with the modifier keys held with it. It is written as text, such as `Ctrl+Shift+F9`.

**Using lines:** `using System.Diagnostics.CodeAnalysis;`

**Already exists:** `KeyNames.NameOf(Keys key)` returns `string?`. `KeyNames.KeyOf(string name)` returns `Keys?`.

**Type 1:** `internal enum Modifiers` with the `[Flags]` attribute and exactly these values: `None = 0`, `Alt = 1`, `Ctrl = 2`, `Shift = 4`, `Win = 8`. Windows needs these numbers.

**Type 2:** `internal readonly record struct Hotkey(Modifiers Modifiers, Keys Key)` with exactly these members:

```csharp
public static readonly Hotkey Default
public override string ToString()
public static bool TryParse([NotNullWhen(true)] string? text, out Hotkey hotkey)
```

**What to write**

1. `Default` is the Windows key with Y: `Modifiers.Win` and `Keys.Y`.
2. `ToString` makes a list of texts and joins them with `+`, without spaces. First the modifiers that are held, always in this order: `Ctrl`, `Alt`, `Shift`, `Win`. Then the key's name from `KeyNames.NameOf`. If the key has no name, use `0x` and the key's number as two hex digits. Example: `Ctrl+Alt+Shift+Win+F9`.
3. `TryParse` is the reverse:
   1. Set `hotkey` to `default`.
   2. Return false if the text is null, empty or only spaces.
   3. Split the text on `+` and trim each part.
   4. Every part except the last must be `ctrl`, `alt`, `shift` or `win`. Ignore upper and lower case, and accept any order. Return false for anything else.
   5. Look up the last part with `KeyNames.KeyOf`. Return false if it's null.
   6. Set `hotkey` and return true.

**Avoid these mistakes**

- The text `Ctrl` alone must fail: its only part is the last one, and `Ctrl` isn't a key name.
- Don't change the order of the modifiers in `ToString`. Other files compare this text.

**After saving:** build. Expect 0 errors.

### Step 7: `src/PlainPaste/HotkeyRules.cs`

Says which hotkeys can't be used, and which ones get a warning.

**Using lines:** none.

**Already exists:** `Hotkey` with `Modifiers`, `Key` and `ToString()`, which gives text such as `Ctrl+Win+V`. `KeyNames.NameOf(Keys key)` returns `string?`.

**Type:** `internal static class HotkeyRules` with exactly these members:

```csharp
public static string? BlockReason(Hotkey hotkey)
public static IReadOnlyList<string> Warnings(Hotkey hotkey, bool paste)
private static readonly Dictionary<string, string> CommonUses
```

**What to write**

1. `BlockReason` returns a text if the hotkey can't be used, otherwise null. Check the first row first. For the others, compare `hotkey.ToString()`.

   | Hotkey | Text |
   | --- | --- |
   | `KeyNames.NameOf(hotkey.Key)` is null | `Choose a key.` |
   | `Ctrl+V` | `Ctrl+V can't be used: it is the normal paste, which PlainPaste itself sends.` |
   | `Ctrl+Win+V` | `Ctrl+Win+V can't be used: it clashes with the paste that PlainPaste sends.` |
   | `Win+L` or `Ctrl+Alt+Delete` | `{hotkey} can't be used: Windows always keeps it for itself.` |

   `{hotkey}` stands for the hotkey's text.
2. `Warnings` returns a list with these texts, in this order. Add each one only if its condition is true.
   1. `CommonUses` contains `hotkey.ToString()`: `Normally used to: {use}.` where `{use}` is the value from the dictionary.
   2. The hotkey has no modifier or only Shift, **and** its key is a typing key: `This key is used in everyday typing and would stop working for that.`
   3. `paste` is true **and** the modifiers are exactly `Modifiers.Alt`: `Alt on its own can clash with the menus of some apps.`
3. The typing keys are: `Keys.A` to `Keys.Z`, `Keys.D0` to `Keys.D9`, `Keys.NumPad0` to `Keys.Divide`, `Keys.Oem1` to `Keys.OemBackslash`, `Space`, `Enter`, `Tab`, `Back`, `Escape`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`, `Up`, `Down`, `Left` and `Right`. "To" means a range of numbers, for example `key >= Keys.A && key <= Keys.Z`.
4. `CommonUses` contains exactly these entries:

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

**Avoid these mistakes**

- Write the hotkeys in `CommonUses` exactly as shown. The order is always Ctrl, Alt, Shift, Win. `Win+Shift+S` would never be found.
- The function keys, such as F9, are not typing keys.

**After saving:** build. Expect 0 errors.

### Step 8: `src/PlainPaste/Settings.cs`

The app's settings.

**Using lines:** `using System.Text.Json;` and `using System.Text.Json.Serialization;`

**Already exists:** `Hotkey.Default`, `Hotkey.TryParse(string? text, out Hotkey hotkey)`, `Hotkey.ToString()`. `HotkeyRules.BlockReason(Hotkey hotkey)` returns null when the hotkey can be used.

**Type 1:** `internal enum PasteTiming` with `Reliable` and `Immediate`, in this order.

**Type 2:** `internal sealed record Settings` with exactly these properties, all `{ get; init; }`:

| Property | Type | Default |
| --- | --- | --- |
| `Hotkey` | `Hotkey` | `Hotkey.Default` |
| `Paste` | `bool` | `true` |
| `PasteTiming` | `PasteTiming` | `PasteTiming.Reliable` |
| `WelcomeShown` | `bool` | `false` |

**Type 3:** inside `Settings`, `private sealed class HotkeyConverter : JsonConverter<Hotkey>`. It saves the hotkey as text.

**What to write**

1. Put `[JsonConverter(typeof(HotkeyConverter))]` on the `Hotkey` property.
2. `Write` writes `value.ToString()` as a JSON string.
3. `Read` gets the text with `reader.GetString()` and calls `Hotkey.TryParse`. If that works **and** `HotkeyRules.BlockReason` gives null, return the hotkey. Otherwise return `Hotkey.Default`.

**Avoid these mistakes**

- Don't catch exceptions in `Read`. The next file handles damaged files.
- `Settings` must be a `record`, because other files use `with` and compare two settings.

**After saving:** build. Expect 0 errors.

### Step 9: `src/PlainPaste/SettingsStore.cs`

Loads and saves the settings in one JSON file in the user's own profile.

**Using lines:** `using System.Text.Encodings.Web;`, `using System.Text.Json;` and `using System.Text.Json.Serialization;`

**Already exists:** the record `Settings`. `new Settings()` gives the defaults.

**Type:** `internal sealed class SettingsStore(string folder)` with exactly these members:

```csharp
public const string FolderVariable = "PLAINPASTE_DATA";
public string FilePath { get; }
public static SettingsStore ForCurrentUser()
public Settings Load()
public void Save(Settings settings)
public void Delete()
```

**What to write**

1. A private static readonly `JsonSerializerOptions` with `WriteIndented = true`, a `JsonStringEnumConverter` in `Converters`, and `Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping`. Without this encoder, `+` is written as `\u002B`.
2. `FilePath` is the file `settings.json` in `folder`.
3. `ForCurrentUser` reads the environment variable named by `FolderVariable`. If it is set and not blank, use that folder. Otherwise use the folder `PlainPaste` inside `Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)`.
4. `Load` reads the file and deserializes it with the options. If the result is null, return `new Settings()`. Catch `IOException`, `UnauthorizedAccessException`, `JsonException` and `InvalidOperationException`, and return `new Settings()` for them.
5. `Save` creates the folder, writes the JSON to `FilePath + ".tmp"`, and then calls `File.Move` from that file to `FilePath` with `overwrite: true`.
6. `Delete`: return if the folder doesn't exist. Delete `FilePath` and `FilePath + ".tmp"`. Then delete the folder **only if it is empty**.

**Avoid these mistakes**

- `Load` must use the same options as `Save`.
- Never delete the folder with `recursive: true`. It can contain the user's own files.

**After saving:** build. Expect 0 errors.

### Step 10: `src/PlainPaste/CommandLine.cs`

Reads the command-line options.

**Using lines:** none.

**Type:** `internal sealed record CommandLine` with exactly these members:

```csharp
public bool Convert { get; private init; }
public bool Paste { get; private init; }
public bool NoIcon { get; private init; }
public bool Exit { get; private init; }
public bool Uninstall { get; private init; }
public bool Help { get; private init; }
public string? Unknown { get; private init; }
public const string Usage
public static CommandLine Parse(IEnumerable<string> args)
```

**What to write**

1. `Parse` starts with `new CommandLine()` and goes through the arguments in order. For each one it makes a changed copy using `with`.
2. An argument is an option if it starts with `/` or `-`. Remove **all** `/` and `-` characters at its start and make it lower case. So `/c`, `-C` and `--c` are the same.

   | Option | Set to true |
   | --- | --- |
   | `c` | `Convert` |
   | `p` | `Convert` and `Paste` |
   | `n` | `NoIcon` |
   | `x` | `Exit` |
   | `u` | `Uninstall` |
   | `?`, `h` or `help` | `Help` |

3. For any other option, and for an argument that doesn't start with `/` or `-`, set `Unknown` to the argument as it was typed. If `Unknown` already has a value, keep that value.
4. `Usage` is this text. Write it as a raw string literal, between two lines with `"""`:

```text
PlainPaste.exe [/C] [/P] [/N] [/X] [/U]

/C  Convert the clipboard to plain text, then quit.
/P  Also paste it into the active window (implies /C).
/N  Run without a tray icon.
/X  Close the PlainPaste that is already running.
/U  Remove the settings.

Without options, PlainPaste runs in the system tray. Starting it a second time opens the options of the one that is running.
```

**Avoid these mistakes**

- The argument `c` without `/` or `-` is unknown. It doesn't mean `Convert`.

**After saving:** build. Expect 0 errors.

### Step 11: `src/PlainPaste/IClipboard.cs`

An interface for the clipboard, so that the tests can use a fake one.

**Using lines:** none.

**Type 1:** `internal enum ConvertResult` with `Converted`, `AlreadyPlain`, `NoText` and `Busy`, in this order.

**Type 2:** `internal interface IClipboard` with exactly these members:

```csharp
bool Open();
void Close();
IReadOnlyList<uint> Formats();
byte[]? Read(uint format);
bool Replace(IReadOnlyList<(uint Format, byte[] Data)> items);
```

**After saving:** build. Expect 0 errors.

### Step 12: `src/PlainPaste/PlainTextClipboard.cs`

Decides what to do with the clipboard's content: keep the text and drop the formatting.

**Using lines:** `using System.Text;` and `using static PlainPaste.NativeMethods;`

**Already exists:**

- `ConvertResult` and `IClipboard` from step 11.
- `RegisterClipboardFormatW(string name)` returns `uint`.
- The constants `CF_UNICODETEXT`, `CF_TEXT`, `CF_OEMTEXT` and `CF_LOCALE`, all `uint`.

**Type:** `internal static class PlainTextClipboard` with exactly these members:

```csharp
internal static readonly uint[] PrivacyMarkers
public static ConvertResult TryConvert(IClipboard clipboard)
```

**What to write**

1. `PrivacyMarkers` holds the results of `RegisterClipboardFormatW` for these four names, in this order. Password managers use them, so they must be kept.
   1. `ExcludeClipboardContentFromMonitorProcessing`
   2. `CanIncludeInClipboardHistory`
   3. `CanUploadToCloudClipboard`
   4. `Clipboard Viewer Ignore`
2. `TryConvert` does this:
   1. Call `clipboard.Open()`. If it returns false, return `Busy` at once, without calling `Close()`.
   2. Do everything else inside `try`, and call `clipboard.Close()` in `finally`.
   3. Get `clipboard.Formats()`. If it doesn't contain `CF_UNICODETEXT`, return `NoText`.
   4. If **every** format is `CF_UNICODETEXT`, `CF_TEXT`, `CF_OEMTEXT`, `CF_LOCALE` or one of the `PrivacyMarkers`, return `AlreadyPlain`.
   5. Read the bytes of `CF_UNICODETEXT`. If the result is null, return `Busy`.
   6. Turn the bytes into text with `Encoding.Unicode`. If the number of bytes is odd, leave out the last byte.
   7. If the text contains `\0`, keep only the part before the first `\0`. If the text is now empty, return `NoText`.
   8. Make a list of items to write. The first item is `CF_UNICODETEXT` with the bytes of the text plus one `\0` at the end, using `Encoding.Unicode`.
   9. For each marker in `PrivacyMarkers` that was in the formats, add an item with that marker and the bytes from `clipboard.Read(marker)`. If `Read` gives null, use `new byte[4]`.
   10. Call `clipboard.Replace(items)`. Return `Converted` if it returns true, otherwise `Busy`.

**Avoid these mistakes**

- Don't trim the text, and don't change line breaks or tabs.
- Read the markers **before** calling `Replace`.

**After saving:** build. Expect 0 errors.

### Step 13: `src/PlainPaste/WindowsClipboard.cs`

The real Windows clipboard.

**Using lines:** `using System.ComponentModel;`, `using System.Runtime.InteropServices;` and `using static PlainPaste.NativeMethods;`

**Already exists:**

- `IClipboard` from step 11: `Open`, `Close`, `Formats`, `Read`, `Replace`.
- `OpenClipboard(nint owner)`, `CloseClipboard()` and `EmptyClipboard()` return `bool`.
- `EnumClipboardFormats(uint format)` returns `uint`.
- `GetClipboardData(uint format)` and `SetClipboardData(uint format, nint memory)` return `nint`.
- `GlobalAlloc(uint flags, nuint bytes)`, `GlobalLock(nint memory)` and `GlobalFree(nint memory)` return `nint`.
- `GlobalUnlock(nint memory)` returns `bool`. `GlobalSize(nint memory)` returns `nuint`.
- The constant `GMEM_MOVEABLE`.

**Type:** `internal sealed class WindowsClipboard(nint owner) : IClipboard`

**What to write**

1. `Open` returns `OpenClipboard(owner)`. `Close` calls `CloseClipboard()`.
2. `Formats` returns a list. Start with `EnumClipboardFormats(0)`, and pass each result back in until the result is 0.
3. `Read`:
   1. Call `GetClipboardData(format)`. If it returns 0, return null.
   2. Call `GlobalLock` on the result. If it returns 0, return null.
   3. Copy `GlobalSize` bytes into a new array with `Marshal.Copy`. Call `GlobalUnlock` in `finally`.
4. A private static method `Allocate(byte[] bytes)` returns `nint`:
   1. Call `GlobalAlloc(GMEM_MOVEABLE, size)`. The size is the number of bytes, but at least 1. If it returns 0, throw `new Win32Exception()`.
   2. Call `GlobalLock`. If it returns 0, call `GlobalFree` and throw `new Win32Exception()`.
   3. Copy the bytes with `Marshal.Copy`, call `GlobalUnlock`, and return the memory (the result of `GlobalAlloc`, not of `GlobalLock`).
5. `Replace` uses a `Queue<(uint Format, nint Memory)>` named `pending`:
   1. Inside `try`: for every item, call `Allocate` and add the format and the memory to `pending`.
   2. Then call `EmptyClipboard()`. If it returns false, return false.
   3. While `pending` isn't empty: look at the first entry with `Peek`, and call `SetClipboardData` with it. If that returns 0, throw `new Win32Exception()`. Otherwise remove the entry with `Dequeue`.
   4. Return true.
   5. In `finally`: call `GlobalFree` for every entry that is still in `pending`.

**Avoid these mistakes**

- Allocate all the memory **before** `EmptyClipboard`. Otherwise the user's clipboard is lost if something fails.
- After `SetClipboardData` works, the memory belongs to Windows. Don't free it. That is why the entry is removed from the queue.
- Never free the memory from `GetClipboardData`.

**After saving:** build. Expect 0 errors.

### Step 14: `src/PlainPaste/Keyboard.cs`

Reads which modifier keys are held, and types Ctrl+V.

**Using lines:** `using System.Runtime.InteropServices;` and `using static PlainPaste.NativeMethods;`

**Already exists:**

- `Modifiers` with `None`, `Alt`, `Ctrl`, `Shift` and `Win`.
- `GetAsyncKeyState(int vk)` returns `short`. `MapVirtualKeyW(uint code, uint mapType)` returns `uint`.
- `SendInput(uint count, INPUT[] inputs, int size)` returns `uint`.
- The struct `INPUT` has `uint type` and `InputUnion u`. `InputUnion` has `KEYBDINPUT ki`. `KEYBDINPUT` has `ushort wVk`, `ushort wScan` and `uint dwFlags`.
- The constants `INPUT_KEYBOARD`, `KEYEVENTF_KEYUP` and `KEYEVENTF_EXTENDEDKEY`, all `uint`.

**Type 1:** `internal readonly record struct KeyStroke(Keys Key, bool Up);` It is one key going down (`Up` is false) or going up (`Up` is true).

**Type 2:** `internal static class Keyboard` with exactly these members that other files use:

```csharp
internal const Keys MaskKey = (Keys)0xE8;
public static bool IsModifier(Keys key)
public static List<Keys> HeldModifierKeys()
public static Modifiers HeldModifiers()
internal static List<KeyStroke> PasteStrokes(IReadOnlyCollection<Keys> held)
public static bool SendPaste()
```

**What to write**

1. A private static readonly array with these eight pairs, in this order: `LControlKey` and `RControlKey` with `Ctrl`, `LShiftKey` and `RShiftKey` with `Shift`, `LMenu` and `RMenu` with `Alt`, `LWin` and `RWin` with `Win`.
2. `IsModifier` returns true for these eight keys, and also for `Keys.ControlKey`, `Keys.ShiftKey` and `Keys.Menu`.
3. `HeldModifierKeys` returns those of the eight keys for which `GetAsyncKeyState((int)key)` is less than 0. Less than 0 means the key is down now.
4. `HeldModifiers` returns the modifiers of those keys, combined with `|`.
5. `PasteStrokes` returns the list of key strokes that types Ctrl+V while the keys in `held` are down. First work out:
   - `inTheWay`: the keys in `held` except `LControlKey` and `RControlKey`, in the same order.
   - `ctrlHeld`: true if `held` contains `LControlKey` or `RControlKey`.
   - `needsMask`: true if `held` contains an Alt key (`LMenu`, `RMenu`) or a Windows key (`LWin`, `RWin`).

   Then add these strokes, in exactly this order:
   1. If `needsMask`: `MaskKey` down, `MaskKey` up.
   2. Every key in `inTheWay`: up.
   3. If `ctrlHeld` is false: `LControlKey` down.
   4. `V` down, `V` up.
   5. If `ctrlHeld` is false: `LControlKey` up.
   6. Every key in `inTheWay`: down.
   7. If `needsMask`: `MaskKey` down, `MaskKey` up.
6. A private static method `ToInputs(List<KeyStroke> strokes)` returns an `INPUT[]` with one `INPUT` for each stroke:
   - `type` is `INPUT_KEYBOARD`.
   - `wVk` is the key as `ushort`. `wScan` is `MapVirtualKeyW((uint)key, 0)` as `ushort`.
   - `dwFlags` is `KEYEVENTF_KEYUP` when the key goes up, otherwise 0. For `RControlKey`, `RMenu`, `LWin` and `RWin`, also add `KEYEVENTF_EXTENDEDKEY`.
7. `SendPaste` checks the held keys twice, because the user can let go of a key at any moment:
   1. Put `Marshal.SizeOf<INPUT>()` in a variable named `size`.
   2. Call `SendInput(0, [], size)`. It sends nothing. It only gets `SendInput` ready, because the first call of a method in .NET is slow.
   3. Start the loop `for (var pass = 1; ; pass++)`. Points 4 to 8 are inside it.
   4. Get the held keys with `HeldModifierKeys()` and keep them in a variable named `held`.
   5. Prepare the inputs with `ToInputs(PasteStrokes(held))`.
   6. Call `HeldModifierKeys()` **again** and compare the result with `held`, using `SequenceEqual`.
   7. If `pass` is 1, or if the two lists are different, use `continue`. The first pass never sends anything. It only gets the methods ready.
   8. Otherwise send all inputs with **one** call to `SendInput`. Return true if the result equals the number of inputs.

**Example:** with `LControlKey` and `LShiftKey` held, the strokes are: `LShiftKey` up, `V` down, `V` up, `LShiftKey` down.

**Avoid these mistakes**

- Don't leave out strokes 6 and 7 in `PasteStrokes`. The user's fingers are still on those keys.
- Don't simplify `SendPaste`. Without the first pass and the second check, a key that is let go at the wrong moment makes the app type the letter v, or leaves Shift stuck.
- The mask key stops the Start menu from opening. It must be the first and the last key when `needsMask` is true.

**After saving:** build. Expect 0 errors.

### Step 15: `src/PlainPaste/Converter.cs`

Converts the clipboard and pastes it, with some patience.

**Using lines:** none.

**Already exists:**

- `PlainTextClipboard.TryConvert(IClipboard clipboard)` returns `ConvertResult`, which can be `Busy`.
- `PasteTiming.Reliable` and `PasteTiming.Immediate`.
- `Keyboard.HeldModifiers()` returns `Modifiers`. `Keyboard.SendPaste()` returns `bool`.
- `NativeMethods.GetForegroundWindow()` returns `nint`.

**Type:** `internal static class Converter` with exactly these members:

```csharp
public static async Task<ConvertResult> ConvertAsync(IClipboard clipboard)
public static async Task<bool> PasteAsync(nint target, PasteTiming timing)
```

**What to write**

1. `ConvertAsync` calls `TryConvert`. If the result is `Busy`, wait 25 milliseconds with `await Task.Delay` and try again, up to 20 tries in total. Return the first result that isn't `Busy`. After the 20th try, return `Busy`.
2. `PasteAsync`:
   1. If `timing` is `Reliable` **and** `HeldModifiers()` contains `Modifiers.Win`: wait until `HeldModifiers()` is `Modifiers.None`. Check every 10 milliseconds with `await Task.Delay`. After 10 seconds, give up and return false.
   2. If `target` is 0, or `GetForegroundWindow()` isn't equal to `target`, return false. The user has moved to another window.
   3. Return `Keyboard.SendPaste()`.

**Avoid these mistakes**

- Use `await Task.Delay`, never `Thread.Sleep`, `Task.Run` or `ConfigureAwait`. The clipboard only works on the thread that started.
- Once the waiting in `PasteAsync` has started, wait for **all** modifier keys, not only the Windows key.

**After saving:** build. Expect 0 errors.

### Step 16: `src/PlainPaste/AppIcon.cs`

Draws the app's icon: a white T with a light line under it, on a blue-green tile.

**Using lines:** `using System.Drawing.Drawing2D;`

**Already exists:** `NativeMethods.DestroyIcon(nint icon)`.

**Type:** `internal static class AppIcon` with exactly these members:

```csharp
public static Icon Create(int size, double width = 1)
public static Icon[] CreateSpin(int size)
```

**What to write**

1. `Create` makes a `Bitmap` of `size` by `size` and draws on it with a `Graphics`:
   1. Set `SmoothingMode` to `SmoothingMode.AntiAlias`.
   2. Call `TranslateTransform` with x = `size * (1 - width) / 2` and y = 0. Then call `ScaleTransform` with x = `size / 16.0 * width` and y = `size / 16.0`. Cast the values to `float`. After this, the picture is 16 units wide and 16 units high.
   3. Make a `GraphicsPath` with four arcs, then call `CloseFigure()`. Every arc has width 6, height 6 and sweep angle 90:

      | x | y | Start angle |
      | ---: | ---: | ---: |
      | 0.25 | 0.25 | 180 |
      | 9.75 | 0.25 | 270 |
      | 9.75 | 9.75 | 0 |
      | 0.25 | 9.75 | 90 |

   4. Fill the path with `Color.FromArgb(13, 122, 116)`.
   5. Fill these rectangles (x, y, width, height), in this order: white 4, 3, 8, 2. White 7, 3, 2, 7. `Brushes.PaleTurquoise` 4, 12, 8, 1.
2. After the `Graphics` is disposed, turn the bitmap into an icon:
   1. `handle` is the result of `bitmap.GetHicon()`.
   2. Inside `try`: get an icon with `Icon.FromHandle(handle)`, and return `(Icon)icon.Clone()`.
   3. In `finally`: call `NativeMethods.DestroyIcon(handle)`.
3. `CreateSpin` returns five icons, made with `Create(size, width)` for the widths 0.7, 0.35, 0.1, 0.35 and 0.7.

**Avoid these mistakes**

- Return the clone, not the icon from `FromHandle`. That one stops working when the handle is destroyed.
- Write the decimal numbers for the drawing calls as `float`, for example `0.25f`.

**After saving:** build. Expect 0 errors.

### Step 17: `src/PlainPaste/Ui.cs`

Small helpers for building the options window.

**Using lines:** none.

**Type:** `internal static class Ui` with exactly these members:

```csharp
public static CheckBox Check(string text)
public static GroupBox Group(string title, params Control[] rows)
public static TableLayoutPanel Column(params Control[] rows)
public static FlowLayoutPanel Row(params Control[] items)
```

**What to write**

1. `Check` returns a `CheckBox` with `AutoSize = true` and the text.
2. `Column` returns a `TableLayoutPanel` with `AutoSize = true`, `AutoSizeMode = AutoSizeMode.GrowAndShrink` and `ColumnCount = 1`. It contains the rows, in order.
3. `Row` returns a `FlowLayoutPanel` with `AutoSize = true`, `AutoSizeMode = AutoSizeMode.GrowAndShrink`, `WrapContents = false` and `Margin = Padding.Empty`. It contains the items, in order. Set `Anchor = AnchorStyles.Left` on each item. This centres the items vertically.
4. `Group` returns a `GroupBox` with the title as its text, `AutoSize = true`, `AutoSizeMode = AutoSizeMode.GrowAndShrink`, `Dock = DockStyle.Fill`, `Padding = new Padding(10, 6, 10, 10)` and `Margin = new Padding(3, 3, 3, 10)`. It contains one control: the result of `Column(rows)`, with `Dock = DockStyle.Fill`.

**After saving:** build. Expect 0 errors.

### Step 18: `src/PlainPaste/OptionsForm.cs`

The options window. This is the longest file, so take care to write all of it.

**Using lines:** `using System.ComponentModel;`

**Already exists:**

- `Settings` with `Hotkey`, `Paste`, `PasteTiming` and `WelcomeShown`. It is a record, so `with` works.
- `Hotkey(Modifiers Modifiers, Keys Key)`. `Modifiers` has `Ctrl`, `Alt`, `Shift` and `Win`.
- `KeyNames.All` is a list of `(Keys Key, string Name)`. `KeyNames.NameOf(Keys key)` returns `string?`. `KeyNames.KeyOf(string name)` returns `Keys?`.
- `HotkeyRules.BlockReason(Hotkey hotkey)` returns `string?`. `HotkeyRules.Warnings(Hotkey hotkey, bool paste)` returns a list of texts.
- `Keyboard.IsModifier(Keys key)` returns `bool`.
- `AppIcon.Create(int size)` returns `Icon`.
- `Ui.Check(text)`, `Ui.Group(title, rows)`, `Ui.Column(rows)` and `Ui.Row(items)` from step 17.

**Type:** `internal sealed class OptionsForm : Form` with exactly these members that other files use:

```csharp
public OptionsForm(Settings settings, Func<Hotkey, bool> isFree, Action<bool> suspendHotkey, Action<Settings> apply)
internal bool IsCapturing { get; private set; }
internal string InfoText { get; }
internal Settings SelectedSettings { get; }
internal void ToggleCapture()
internal bool CaptureKey(Keys keyData)
```

The constructor's parameters: `isFree` says whether a hotkey is available. `suspendHotkey(true)` switches the app's hotkey off, and `suspendHotkey(false)` switches it on again. `apply` uses and saves the settings, and throws if that fails. Keep all four in fields.

**Controls** (private readonly fields)

| Control | Text or settings |
| --- | --- |
| Four check boxes made with `Ui.Check` | `&Ctrl`, `&Alt`, `&Shift`, `&Windows` |
| `ComboBox` for the key | `DropDownStyle = ComboBoxStyle.DropDownList`, `Width = 130` |
| `Button` for capturing | `AutoSize = true`, text `Press a &hotkey...` |
| `Label` for information | `Dock = DockStyle.Fill` |
| Check box made with `Ui.Check` | `&Paste the plain text into the active window` |
| `RadioButton`, `AutoSize = true` | `&Reliable: if the hotkey uses the Windows key, paste once you let go of it` |
| `RadioButton`, `AutoSize = true` | `&Immediate: paste while the keys are still held down` |

**Constructor**, in this order

1. Keep the parameters in fields. Call `SuspendLayout()`.
2. Set these properties of the form: `Text = "PlainPaste options"`, `Icon = AppIcon.Create(SystemInformation.SmallIconSize.Width)`, `AutoScaleDimensions = new SizeF(96, 96)`, `AutoScaleMode = AutoScaleMode.Dpi`, `FormBorderStyle = FormBorderStyle.FixedDialog`, `MaximizeBox = false`, `MinimizeBox = false`, `StartPosition = FormStartPosition.CenterScreen`, `AutoSize = true`, `AutoSizeMode = AutoSizeMode.GrowAndShrink`.
3. Add the names of all keys in `KeyNames.All` to the combo box.
4. Make two buttons with `AutoSize = true` and the texts `OK` and `Cancel`. A click on OK calls `Save()`. A click on Cancel calls `Close()`. Set the form's `AcceptButton` to OK and its `CancelButton` to Cancel.
5. Make a `Panel` with width 540, height 72 and `Margin = new Padding(3, 8, 3, 0)`. Put the information label in it.
6. Put OK and Cancel in a `Ui.Row`, and set the `Anchor` of that row to `AnchorStyles.Right`.
7. Make a `Ui.Column` with these four things:
   1. `Ui.Group` with the title `Hotkey`. Its first row is a `Ui.Row` with the four modifier check boxes, the combo box and the capture button. Its second row is the panel from point 5.
   2. `Ui.Group` with the title `When the hotkey is pressed`, containing the paste check box.
   3. `Ui.Group` with the title `When to paste`, containing the two radio buttons.
   4. The row with OK and Cancel.
8. Set the column's `Padding` to `new Padding(12)`, add it to the form's `Controls`, and call `ResumeLayout(true)`.
9. Show the given settings in the controls: call `ShowHotkey(settings.Hotkey)`, set the paste check box, and select one of the two radio buttons.
10. Now connect the events:
    - `CheckedChanged` of the four modifier boxes and of the paste box, and `SelectedIndexChanged` of the combo box: call `ShowInfo()`.
    - `Click` of the capture button: call `ToggleCapture()`.
    - `Deactivate` and `FormClosed` of the form: call `StopCapture()`.
11. Call `ShowInfo()`.

**Other members**

1. `InfoText` returns the text of the information label.
2. `SelectedSettings` returns the given settings `with` these changes: `Hotkey` from the four boxes and the combo box, `Paste` from its box, and `PasteTiming` from the radio buttons. Get the key with `KeyNames.KeyOf` and the combo box's `Text`. If that gives null, use `Keys.None`.
3. `private void ShowHotkey(Hotkey hotkey)` ticks the right modifier boxes, and sets the combo box's `SelectedItem` to `KeyNames.NameOf(hotkey.Key)`.
4. `private void ShowInfo()`:
   1. Return at once if `IsCapturing` is true.
   2. If `BlockReason` of the selected hotkey isn't null, show only that text in the label and return.
   3. Otherwise make a list with all texts from `Warnings`. Then add one more text. If `isFree` returns true for the hotkey, add `{hotkey} is available.` Otherwise add `Windows or another app already uses {hotkey}. Choose another one.`
   4. Show the texts in the label, joined with `Environment.NewLine`.
5. `ToggleCapture()`: if `IsCapturing` is true, call `StopCapture()` and return. Otherwise set `IsCapturing` to true, call `suspendHotkey(true)`, set the capture button's text to `Cancel (Esc)`, and show this in the label: `Press the keys you want to use. For a hotkey with the Windows key, use the boxes above.`
6. `private void StopCapture()`: return at once if `IsCapturing` is false. Otherwise set `IsCapturing` to false, call `suspendHotkey(false)`, set the capture button's text back to `Press a &hotkey...`, and call `ShowInfo()`.
7. `protected override bool ProcessCmdKey(ref Message msg, Keys keyData)`: return true if `CaptureKey(keyData)` returns true. Otherwise return `base.ProcessCmdKey(ref msg, keyData)`.
8. `CaptureKey(Keys keyData)`:
   1. Return false if `IsCapturing` is false.
   2. The key is `keyData & Keys.KeyCode`. If `Keyboard.IsModifier(key)` is true, return true and keep capturing.
   3. Work out the modifiers: `Keys.Control` in `keyData` means `Ctrl`, `Keys.Alt` means `Alt`, and `Keys.Shift` means `Shift`.
   4. Call `StopCapture()`.
   5. If the key is `Keys.Escape` and there are no modifiers, return true.
   6. If `KeyNames.NameOf(key)` is null, show `That key can't be used in a hotkey.` in the label. Otherwise call `ShowHotkey` with the new hotkey.
   7. Return true.
9. `private void Save()`:
   1. If `BlockReason` of the selected hotkey isn't null, show it with `ShowError` and return.
   2. Call `apply(SelectedSettings)`. Catch `Win32Exception`, `IOException` and `UnauthorizedAccessException`: show `The options could not be saved: {message}` with `ShowError`, and return.
   3. Call `Close()`.
10. `private void ShowError(string text)` shows a `MessageBox` that belongs to this form, with the text, the form's title, an OK button and the warning icon.

**Avoid these mistakes**

- The method is called `CaptureKey`, not `Capture`. Every control already has a member named `Capture`.
- In `CaptureKey`, call `StopCapture()` **before** showing the text about a key that can't be used. Otherwise `ShowInfo()` replaces that text.
- Put the padding on the column, not on the form. The form ignores it.
- Don't set `DialogResult`. The window is opened with `Show()`, so OK and Cancel must call `Close()`.
- Don't set any colours.

**After saving:** build. Expect 0 errors.

### Step 19: `src/PlainPaste/AboutForm.cs`

The About window.

**Using lines:** none.

**Already exists:** `AppIcon.Create(int size)` returns `Icon`.

**Type:** `internal sealed class AboutForm : Form` with a public constructor without parameters.

**What to write**

1. Set these properties of the form: `Text = "About PlainPaste"`, `Icon = AppIcon.Create(SystemInformation.SmallIconSize.Width)`, `AutoScaleDimensions = new SizeF(96, 96)`, `AutoScaleMode = AutoScaleMode.Dpi`, `FormBorderStyle = FormBorderStyle.FixedDialog`, `MaximizeBox = false`, `MinimizeBox = false`, `StartPosition = FormStartPosition.CenterScreen`, `AutoSize = true`, `AutoSizeMode = AutoSizeMode.GrowAndShrink`.
2. Make a `TableLayoutPanel` with `AutoSize = true`, `ColumnCount = 1` and `Padding = new Padding(16)`. Add these three controls to it, in this order:
   1. A `Label` with `AutoSize = true`, the text `PlainPaste`, and the font `new Font(Font.FontFamily, 16, FontStyle.Bold)`.
   2. A `Label` with `AutoSize = true`, `Margin = new Padding(3, 6, 3, 12)` and this text: `Version `, then `Application.ProductVersion`, then an empty line, then `Turns the clipboard into plain text, and pastes it, with one hotkey.` Use `\n` for the line breaks.
   3. A `Button` with `AutoSize = true`, the text `Close` and `Anchor = AnchorStyles.Right`. A click calls `Close()`. It is both the form's `AcceptButton` and its `CancelButton`.
3. Add the panel to the form's `Controls`.

**After saving:** build. Expect 0 errors.

### Step 20: `src/PlainPaste/WelcomeMessage.cs`

The message shown the first time the app starts.

**Using lines:** none.

**Already exists:** `Settings` with `Hotkey` and `Paste`. `Hotkey.ToString()` gives text such as `Win+Y`.

**Type:** `internal static class WelcomeMessage` with exactly this member. It returns true if the user chose the Options button:

```csharp
public static bool Show(Settings settings)
```

**What to write**

1. Make a `TaskDialogButton` with the text `&Options...`. The second button is `TaskDialogButton.Close`. Keep both in variables.
2. Call `TaskDialog.ShowDialog` with a `TaskDialogPage` that has these properties:
   - `Caption`: `PlainPaste`
   - `Heading`: `PlainPaste is running`
   - `Icon`: `TaskDialogIcon.Information`
   - `Buttons`: the two buttons. Write it as `Buttons = { options, close }`.
   - `DefaultButton`: the Close button
   - `Text`: the text below. `{hotkey}` is `settings.Hotkey`. If `settings.Paste` is false, leave out ` and paste it`.

   ```text
   Press {hotkey} to turn what you copied into plain text and paste it.

   You can also click its icon in the system tray, near the clock. Windows may have put it behind the small arrow. Right-click the icon for the options.
   ```

3. Return true if the result is the Options button, otherwise false.

**After saving:** build. Expect 0 errors.

### Step 21: `src/PlainPaste/HotkeyListener.cs`

Asks Windows for the hotkey.

**Using lines:** `using System.ComponentModel;` and `using static PlainPaste.NativeMethods;`

**Already exists:**

- `Hotkey` with `Modifiers` and `Key`.
- `RegisterHotKey(nint hWnd, int id, uint modifiers, uint vk)` and `UnregisterHotKey(nint hWnd, int id)` return `bool`.
- The constant `MOD_NOREPEAT`, a `uint`.

**Type:** `internal sealed class HotkeyListener(nint window) : IDisposable` with exactly these members:

```csharp
public Hotkey? Current { get; private set; }
public void Start(Hotkey hotkey)
public void Stop()
public bool IsFree(Hotkey hotkey)
public void Dispose()
```

**What to write**

1. `Start`: call `Stop()`. Then call `RegisterHotKey` with `window`, id 1, the modifiers as `uint` combined with `MOD_NOREPEAT`, and the key as `uint`. If it returns false, throw `new Win32Exception()`. Otherwise set `Current` to the hotkey.
2. `Stop`: return at once if `Current` is null. Otherwise call `UnregisterHotKey` with `window` and id 1, and set `Current` to null.
3. `IsFree`: return true if the hotkey equals `Current`. Otherwise try to register it with id **2**. If that returns false, return false. If it returns true, unregister id 2 at once and return true.
4. `Dispose` calls `Stop()`.

**Avoid these mistakes**

- `throw new Win32Exception()` must come directly after `RegisterHotKey`, with no other call in between. It reads the last Windows error.

**After saving:** build. Expect 0 errors.

### Step 22: `src/PlainPaste/MessageWindow.cs`

An invisible window. It receives the hotkey message and owns the clipboard data.

**Using lines:** none.

**Type:** `internal sealed class MessageWindow : NativeWindow` with exactly this constructor:

```csharp
public MessageWindow(Func<Message, bool>? handle = null)
```

**What to write**

1. The constructor first keeps `handle` in a private readonly field. **After that** it calls `CreateHandle(new CreateParams { Caption = "PlainPaste.MessageWindow" })`.
2. `protected override void WndProc(ref Message m)`: if there is a `handle` function and it returns true for the message, do nothing more. Otherwise call `base.WndProc(ref m)`.

**Avoid these mistakes**

- Set the field before `CreateHandle`. Messages arrive while the window is being created.
- Don't set `Parent` and don't use `HWND_MESSAGE`. Such a window wouldn't receive messages from a second copy of the app.

**After saving:** build. Expect 0 errors.

### Step 23: `src/PlainPaste/TrayApp.cs`

The running app: the tray icon, the hotkey and the windows. This is the second long file.

**Using lines:** `using System.ComponentModel;` and `using static PlainPaste.NativeMethods;`

**Already exists:**

- `SettingsStore` with `Load()` and `Save(Settings settings)`.
- `Settings`, a record with `Hotkey`, `Paste`, `PasteTiming` and `WelcomeShown`.
- `MessageWindow(Func<Message, bool>? handle)` with `Handle` and `DestroyHandle()`.
- `WindowsClipboard(nint owner)`.
- `HotkeyListener(nint window)` with `Start(Hotkey)`, `Stop()`, `IsFree(Hotkey)` and `Dispose()`. `Start` throws `Win32Exception` if the hotkey isn't available.
- `Converter.ConvertAsync(IClipboard clipboard)` returns `Task<ConvertResult>`. `Converter.PasteAsync(nint target, PasteTiming timing)` returns `Task<bool>`.
- `AppIcon.Create(int size)` returns `Icon`. `AppIcon.CreateSpin(int size)` returns `Icon[]`.
- `OptionsForm(Settings settings, Func<Hotkey, bool> isFree, Action<bool> suspendHotkey, Action<Settings> apply)`.
- `AboutForm()`. `WelcomeMessage.Show(Settings settings)` returns true if the user chose Options.
- `RegisterWindowMessageW(string name)` returns `uint`. `GetForegroundWindow()` returns `nint`. `WM_HOTKEY` is an `int`.

**Type:** `internal sealed class TrayApp : ApplicationContext` with exactly these members that other files use:

```csharp
public static readonly uint ShowOptionsMessage = RegisterWindowMessageW("PlainPaste.ShowOptions");
public static readonly uint ExitMessage = RegisterWindowMessageW("PlainPaste.Exit");
public TrayApp(SettingsStore store, bool showIcon)
```

**Constructor**, in this order

1. Keep the store. Load the settings into a field that can change.
2. Create the normal icon with `AppIcon.Create`, and the five spin icons with `AppIcon.CreateSpin`. Use the size `SystemInformation.SmallIconSize.Width` for both.
3. Create the `MessageWindow` with `OnMessage`. Then create the `WindowsClipboard` and the `HotkeyListener`, both with the window's `Handle`.
4. A `System.Windows.Forms.Timer` with `Interval = 40` calls `ShowNextSpinFrame()` on every tick. Don't start it yet.
5. If `showIcon` is true, create a `NotifyIcon` with the normal icon, the menu from `CreateMenu()` and `Visible = true`. On `MouseClick`, if the **left** button was used, run `RunAsync(false)`. If `showIcon` is false, the field for the `NotifyIcon` stays null.
6. Call `StartListening()`. If it throws `Win32Exception`, call `Notify` with `The hotkey {hotkey} could not be set: {message}`. The app keeps running.
7. If `showIcon` is true and `WelcomeShown` is false, call `SynchronizationContext.Current!.Post(_ => ShowWelcome(), null)`.

**Other members** (all private)

1. `void StartListening()`: call the listener's `Start` with the settings' hotkey. Then, if there is a tray icon, set its `Text` to `PlainPaste ({hotkey})`, a `\n`, and `Click to convert the clipboard`.
2. `bool OnMessage(Message message)`: compare `message.Msg`.
   - `WM_HOTKEY`: run `RunAsync` with the setting `Paste`.
   - `ShowOptionsMessage`: call `ShowOptions()`.
   - `ExitMessage`: call `ExitThread()`.
   - Return true for these three, and false for every other message.
3. `async Task RunAsync(bool paste)`:
   1. If a conversion is already running, return. Remember this in a `bool` field. Set the field to true now, and back to false in `finally`.
   2. Get the active window with `GetForegroundWindow()`. This must come **before** any `await`.
   3. Await `Converter.ConvertAsync`. If the result is `Busy`, call `Notify` with `Another app is using the clipboard. Please try again.` and return without pasting.
   4. For every other result, start the icon animation: set the frame number to 0 and start the timer.
   5. If `paste` is true, await `Converter.PasteAsync` with the window from point 2 and the setting `PasteTiming`. Do this for `NoText` too, so that the hotkey also pastes images.
   6. Catch `Win32Exception` and call `Notify` with `The clipboard could not be converted: {message}`.
4. `void ShowNextSpinFrame()`: while there are spin icons left, show the next one in the tray. After the last one, show the normal icon and stop the timer.
5. `void Notify(string text)`: if there is a tray icon, call `ShowBalloonTip(4000, "PlainPaste", text, ToolTipIcon.Warning)`.
6. `ContextMenuStrip CreateMenu()` with these items:

   | Item | Action |
   | --- | --- |
   | `&Convert to plain text`, in bold | `RunAsync(false)` |
   | `&Options...` | `ShowOptions()` |
   | `&About PlainPaste...` | `ShowAbout()` |
   | a `ToolStripSeparator` | |
   | `E&xit` | `ExitThread()` |

7. `void ShowWelcome()`: call `WelcomeMessage.Show` and remember the result. Set `WelcomeShown` to true in the settings (using `with`) and save them. If saving throws `IOException` or `UnauthorizedAccessException`, call `Notify` with `The settings could not be saved: {message}`. Then, if the user chose Options, call `ShowOptions()`.
8. `void ShowOptions()`: if the options window isn't open, create it with the current settings, the listener's `IsFree`, `SuspendHotkey` and `Apply`. Set the field back to null when the window's `FormClosed` event comes, and call `Show()`. In every case, call `Activate()` at the end.
9. `void ShowAbout()`: the same for the About window.
10. `void SuspendHotkey(bool suspend)`: stop the listener. If `suspend` is false, call `StartListening()` and ignore `Win32Exception`.
11. `void Apply(Settings settings)`:
    1. Remember the old settings.
    2. Use the new settings, but keep the old value of `WelcomeShown`.
    3. Inside `try`: call `StartListening()`, then save the settings.
    4. In `catch`: put the old settings back, call `SuspendHotkey(false)`, and rethrow with `throw;`.
12. `protected override void Dispose(bool disposing)`: if `disposing` is true, dispose the timer, both windows if they are open, the listener, the tray icon with its menu, and all icons. Then call `DestroyHandle()` on the message window. Set the tray icon's `Visible` to false before disposing it. At the end, always call `base.Dispose(disposing)`.

**Avoid these mistakes**

- Write `System.Windows.Forms.Timer` in full. The name `Timer` alone is ambiguous.
- `RunAsync` returns a `Task`. In event handlers, start it with `_ = RunAsync(...)`.
- `Apply` must rethrow the exception. The options window shows it to the user.

**After saving:** build. Expect 0 errors.

### Step 24: `src/PlainPaste/Program.cs`, final

The start of the app. This **replaces** the temporary file from step 4.

**Using lines:** `using System.ComponentModel;` and `using static PlainPaste.NativeMethods;`

**Already exists:**

- `CommandLine.Parse(args)` returns a `CommandLine` with `Convert`, `Paste`, `NoIcon`, `Exit`, `Uninstall`, `Help` and `Unknown` (a `string?`). `CommandLine.Usage` is a text.
- `SettingsStore.ForCurrentUser()` returns a `SettingsStore` with `Load()` and `Delete()`.
- `TrayApp(SettingsStore store, bool showIcon)`, `TrayApp.ShowOptionsMessage` and `TrayApp.ExitMessage`.
- `MessageWindow()` with `Handle` and `DestroyHandle()`. `WindowsClipboard(nint owner)`.
- `Converter.ConvertAsync(IClipboard clipboard)` and `Converter.PasteAsync(nint target, PasteTiming timing)`.
- `PostMessageW(nint hWnd, uint message, nint wParam, nint lParam)`, `GetForegroundWindow()`, `AllowSetForegroundWindow(uint processId)`, and the constants `HWND_BROADCAST` and `ASFW_ANY`.

**Type:** `internal static class Program` with this method. It returns 0 when it worked, 1 when it didn't, and 2 for a wrong option:

```csharp
[STAThread]
private static int Main(string[] args)
```

**`Main`**, in this order

1. Call these three lines first:

   ```csharp
   ApplicationConfiguration.Initialize();
   Application.SetColorMode(SystemColorMode.System);
   SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
   ```

2. Parse the arguments with `CommandLine.Parse`.
3. If `Unknown` isn't null: show a message box with `Unknown option: {option}`, an empty line and `CommandLine.Usage`, and return 2.
4. If `Help` is true: show a message box with `CommandLine.Usage`, and return 0.
5. If `Uninstall` is true: return the result of `Uninstall()`.
6. If `Exit` is true: return 0 if `CloseRunningApp()` returns true, otherwise 1.
7. If `Convert` is true: return the result of `ConvertOnce(command)`.
8. Create a `Mutex` with `initiallyOwned: true`, the name `Local\PlainPaste.Running` and `out var isFirst`. Declare it with `using var`, so that it exists as long as the app runs.
9. If `isFirst` is false, the app is already running: call `AllowSetForegroundWindow(ASFW_ANY)`, broadcast `TrayApp.ShowOptionsMessage`, and return 0.
10. Otherwise create a `TrayApp` with `SettingsStore.ForCurrentUser()` and `showIcon` set to the opposite of `NoIcon`. Declare it with `using var`. Call `Application.Run` with it, and return 0.

All message boxes have the title `PlainPaste`.

**Other methods** (all private static)

1. `void Broadcast(uint message)`: call `PostMessageW(HWND_BROADCAST, message, 0, 0)`.
2. `bool CloseRunningApp()`: broadcast `TrayApp.ExitMessage`. Then try up to 30 times: call `Mutex.TryOpenExisting` with the name from point 8. If it returns false, the app has closed, so return true. If it returns true, dispose the mutex you got and call `Thread.Sleep(100)`. After 30 tries, return false.
3. `int Uninstall()`:
   1. Inside `try`: if `CloseRunningApp()` returns false, throw `new IOException("PlainPaste is still running.")`. Then call `SettingsStore.ForCurrentUser().Delete()`.
   2. Catch `IOException` and `UnauthorizedAccessException`: show `PlainPaste could not be removed completely: {message}` and return 1.
   3. Show `The settings are gone. You can now delete the PlainPaste folder.` and return 0.
4. `int ConvertOnce(CommandLine command)`:
   1. Start with exit code 1. Create a `MessageWindow` and an `ApplicationContext`.
   2. Call `SynchronizationContext.Current!.Post` with an `async` function. It does the work in point 5 and stores the result as the exit code. It catches `Win32Exception` and leaves the exit code at 1. In `finally` it calls `ExitThread()` on the `ApplicationContext`.
   3. Call `Application.Run` with the `ApplicationContext`.
   4. Call `DestroyHandle()` on the window and return the exit code.
   5. The work: get the active window with `GetForegroundWindow()`. Await `Converter.ConvertAsync` with a new `WindowsClipboard` for the window's `Handle`. If the result is `Busy`, the exit code is 1. If `command.Paste` is true, await `Converter.PasteAsync` with the active window and the `PasteTiming` from the saved settings. The exit code is 0 if that returns true, otherwise 1. If `command.Paste` is false, the exit code is 0.

**Avoid these mistakes**

- Write the mutex name as `@"Local\PlainPaste.Running"`, with `@` in front.
- In `ConvertOnce`, call `Post` **before** `Application.Run`. `Application.Run` waits until `ExitThread()` is called.

**After saving:** build. Expect 0 errors. Then start the app:

```text
dotnet run --project src/PlainPaste/PlainPaste.csproj
```

A welcome message must appear, and a blue-green icon with a T must be in the system tray, near the clock. Copy some formatted text, press Windows+Y in another app and let go: plain text must appear. Then right-click the tray icon and choose **Exit**. The app must be closed before you go on.

# Part B: the tests

The tests are compulsory. They check the app without touching your real clipboard or settings. **PlainPaste must be closed while you build or test.** Otherwise its files are locked.

The test files use NUnit 4: `[Test]`, `[TestCase(...)]` and `Assert.That(...)`. `NUnit.Framework` is imported automatically. Each `[TestCase(...)]` line counts as one test.

### Step 25: `tests/PlainPaste.Tests/PlainPaste.Tests.csproj` (EXACT)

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

**After saving:** run this. It downloads the four packages. Expect 0 errors.

```text
dotnet build tests/PlainPaste.Tests/PlainPaste.Tests.csproj
```

### Step 26: `tests/PlainPaste.Tests/HotkeyTests.cs`

**Using lines:** `using System.Reflection;` The namespace is `PlainPaste.Tests`.

**Already exists:** `Hotkey(Modifiers Modifiers, Keys Key)` with `Default`, `ToString()` and `TryParse(string? text, out Hotkey hotkey)`. `KeyNames.All` is a list of `(Keys Key, string Name)`. `HotkeyRules.BlockReason(Hotkey)` returns `string?`. `HotkeyRules.Warnings(Hotkey hotkey, bool paste)` returns a list of texts.

**Type:** `public class HotkeyTests` with these tests:

| Test method | Number of cases | What it checks |
| --- | ---: | --- |
| `EveryKeyWithEveryModifierSurvivesBeingWrittenAndRead` | 1 | For every key in `KeyNames.All` and every number from 0 to 15 as `Modifiers`: `TryParse(hotkey.ToString(), ...)` returns true and gives an equal hotkey. |
| `ReadingIsForgiving` | 2 | `"win+v"` gives `Modifiers.Win` and `Keys.V`. `" Shift + Ctrl + F9 "` gives `Modifiers.Ctrl \| Modifiers.Shift` and `Keys.F9`. |
| `NonsenseIsRejected` | 6 | `TryParse` returns false for `null`, `""`, `"Ctrl"`, `"Ctrl+"`, `"Hyper+V"` and `"Ctrl+Banana"`. |
| `HotkeysThatCannotWorkAreBlocked` | 4 | Parse the text. `BlockReason` isn't null for `"Ctrl+V"`, `"Ctrl+Win+V"`, `"Win+L"` and `"Ctrl+Alt+Delete"`. |
| `TheDefaultIsWinYWhichNeedsNoWarningUnlikeWinV` | 1 | `Hotkey.Default` equals `Modifiers.Win` with `Keys.Y`. Its `BlockReason` is null, and its `Warnings` (with `paste: true`) are empty. For `Modifiers.Win` with `Keys.V`, exactly one warning contains `clipboard history`. |
| `WarnsAboutKeysUsedForTyping` | 5 | Parse the text. Is there a warning (with `paste: true`) that contains `typing`? `"X"`: true. `"Shift+X"`: true. `"Shift+;"`: true. `"Ctrl+Shift+X"`: false. `"F9"`: false. |
| `WarnsAboutAltAloneOnlyWhenPasting` | 1 | For `Modifiers.Alt` with `Keys.F9`: the warnings aren't empty with `paste: true`, and are empty with `paste: false`. |
| `EveryCommonUseIsWrittenTheWayHotkeysAreWritten` | 1 | Get the private static field `CommonUses` of `HotkeyRules` with reflection, and cast its value to `Dictionary<string, string>`. Every key in it can be parsed, and `ToString()` of the result gives the same text. |

**Avoid these mistakes**

- In `ReadingIsForgiving`, declare the parameter for the modifiers as `object`, and cast it to `Modifiers` in the method. A public method can't have a parameter of an internal type (error CS0051). `Keys` is fine as a parameter type.
- In `NonsenseIsRejected`, the parameter is a `string?`.

**After saving:** test. Expect 21 passed, 0 failed.

### Step 27: `tests/PlainPaste.Tests/SettingsTests.cs`

**Using lines:** none. The namespace is `PlainPaste.Tests`.

**Already exists:** `SettingsStore(string folder)` with `FilePath`, `Load()`, `Save(Settings settings)` and `Delete()`. `Settings`, a record with `Hotkey`, `Paste`, `PasteTiming` and `WelcomeShown`. `new Settings()` gives the defaults.

**Type:** `public class SettingsTests`

- A `[SetUp]` method makes a folder **name**: `Path.GetTempPath()` with `PlainPaste.Tests.` plus a new GUID. It makes a `SettingsStore` for that folder. It doesn't create the folder.
- A `[TearDown]` method deletes the folder with everything in it, if it exists.

| Test method | Number of cases | What it checks |
| --- | ---: | --- |
| `SettingsSurviveSavingAndLoading` | 1 | Make settings with the hotkey `Modifiers.Ctrl \| Modifiers.Alt` with `Keys.OemPipe`, `Paste` false, `PasteTiming.Immediate` and `WelcomeShown` true. Save them. `Load()` gives equal settings. |
| `AMissingFileGivesTheDefaults` | 1 | `Load()` equals `new Settings()`. |
| `ADamagedFileGivesTheDefaults` | 6 | Create the folder and write the text to `FilePath`. `Load()` equals `new Settings()`. The six texts are: an empty text, `null`, `{ not json`, `{ "Hotkey": 5 }`, `{ "Hotkey": "Ctrl+Banana" }` and `{ "Hotkey": "Ctrl+V" }`. |
| `DeletingKeepsFilesThatAreNotOurs` | 1 | Save `new Settings()`, and write a file `other.txt` into the folder. Call `Delete()`: `FilePath` doesn't exist any more, but `other.txt` does. Delete `other.txt` and call `Delete()` again: the folder doesn't exist any more. |

**Avoid these mistakes**

- The text `null` in `ADamagedFileGivesTheDefaults` is the word in quotes, `"null"`, not a C# null.
- Never use `SettingsStore.ForCurrentUser()` in a test. That would change the real settings.
- The two fields are set in `[SetUp]`, so start them with `""` and `null!` to avoid warnings.

**After saving:** test. Expect 30 passed, 0 failed.

### Step 28: `tests/PlainPaste.Tests/CommandLineTests.cs`

**Using lines:** none. The namespace is `PlainPaste.Tests`.

**Already exists:** `CommandLine`, a record with `Convert`, `Paste` and `Unknown`. `CommandLine.Parse(IEnumerable<string> args)`.

**Type:** `public class CommandLineTests` with these tests:

| Test method | Number of cases | What it checks |
| --- | ---: | --- |
| `PasteImpliesConvert` | 3 | Parse one argument and check `Convert` and `Paste`. `"/c"`: true and false. `"-P"`: true and true. `"--p"`: true and true. |
| `NoOptionsStartsTheTrayApp` | 1 | Parsing no arguments gives a record equal to `new CommandLine()`. |
| `UnknownOptionsAreReported` | 2 | For `"/z"` and for `"c"`: parse the two arguments `"/n"` and this one. `Unknown` equals this one. |

**After saving:** test. Expect 36 passed, 0 failed.

### Step 29: `tests/PlainPaste.Tests/KeyboardTests.cs`

**Using lines:** none. The namespace is `PlainPaste.Tests`.

**Already exists:** `KeyStroke(Keys Key, bool Up)`. `Keyboard.PasteStrokes(IReadOnlyCollection<Keys> held)` returns `List<KeyStroke>`. `Keyboard.MaskKey`.

**Type:** `public class KeyboardTests`

A field `private static readonly Keys[][] HeldKeys` with these six arrays:

1. an empty array
2. `LControlKey`
3. `RControlKey`, `LShiftKey`
4. `LWin`
5. `LMenu`, `RShiftKey`
6. `LControlKey`, `LMenu`, `LShiftKey`, `RWin`

| Test method | Number of cases | What it checks |
| --- | ---: | --- |
| `TheAppSeesExactlyCtrlVAndTheHeldKeysAreRestored` | 6 | See below. |
| `WindowsAndAltNeverLookTappedOnTheirOwn` | 2 | A `[TestCase]` for `Keys.LWin` and one for `Keys.LMenu`. With only this key held, the **first** and the **last** stroke are both `Keyboard.MaskKey`. |

The first test has the `[Test]` attribute and this signature:

```csharp
public void TheAppSeesExactlyCtrlVAndTheHeldKeysAreRestored([ValueSource(nameof(HeldKeys))] Keys[] held)
```

It does this:

1. Make a `HashSet<Keys>` named `down` that contains the held keys. Count the presses of `V`, starting at 0.
2. Go through the strokes of `Keyboard.PasteStrokes(held)`:
   - If the key goes up: it must be in `down`. Remove it.
   - If the key goes down: it must not be in `down`. Add it.
   - If the key is `V` and it goes down: add 1 to the count. Apart from `V`, `down` must contain at least one key, and only `LControlKey` or `RControlKey`.
3. At the end, the count is 1, and `down` contains the same keys as `held`.

**Avoid these mistakes**

- Use `[ValueSource]` on the parameter, not `[TestCaseSource]`. With `[TestCaseSource]`, each array would be spread over several parameters.

**After saving:** test. Expect 44 passed, 0 failed.

### Step 30: `tests/PlainPaste.Tests/ClipboardTests.cs`

**Using lines:** `using System.Text;` and `using static PlainPaste.NativeMethods;` The namespace is `PlainPaste.Tests`.

**Already exists:**

- `ConvertResult` with `Converted`, `AlreadyPlain`, `NoText` and `Busy`.
- `IClipboard` with `bool Open()`, `void Close()`, `IReadOnlyList<uint> Formats()`, `byte[]? Read(uint format)` and `bool Replace(IReadOnlyList<(uint Format, byte[] Data)> items)`.
- `PlainTextClipboard.TryConvert(IClipboard clipboard)` and `PlainTextClipboard.PrivacyMarkers`, an array of four `uint`.
- The `uint` constants `CF_UNICODETEXT`, `CF_TEXT` and `CF_LOCALE`.

**Type:** `public class ClipboardTests`

**Helpers in the class**

1. `private const uint Html = 0xC0F1;` and `private const uint Png = 0xC0F2;`
2. `private static byte[] Text(string text)` returns the bytes of the text plus one `\0`, using `Encoding.Unicode`.
3. `private sealed class FakeClipboard : IClipboard`:
   - `public Dictionary<uint, byte[]?> Content { get; private set; }` is the content. It starts empty.
   - `public byte[]? this[uint format]` has only a setter, which stores the value in `Content`. So a test can write `new FakeClipboard { [Html] = [1] }`.
   - `public bool CanOpen { get; init; }` and `public bool CanReplace { get; init; }` both start as true.
   - `public bool IsOpen { get; private set; }` and `public int Replacements { get; private set; }`.
   - `Open` sets `IsOpen` to the value of `CanOpen` and returns it. `Close` sets `IsOpen` to false.
   - `Formats` returns the keys of `Content`. `Read` returns the stored value.
   - `Replace`: if `IsOpen` is false, throw `InvalidOperationException`. If `CanReplace` is false, return false. Otherwise make a new `Content` with only the given items, add 1 to `Replacements`, and return true.
4. `private static void Check(FakeClipboard clipboard, ConvertResult expected)`: remember a copy of `Content` as an array. `TryConvert` must return `expected`. After that, `Content` must be the same as before, and `IsOpen` must be false.

| Test method | Number of cases | What it checks |
| --- | ---: | --- |
| `KeepsTheTextAndDropsTheFormatting` | 1 | The clipboard has `CF_UNICODETEXT` with the text below, `Html` with the byte 1 and `CF_TEXT` with the byte 2. `TryConvert` returns `Converted`. The only format left is `CF_UNICODETEXT`, and its bytes are the same as before. A second `TryConvert` returns `AlreadyPlain`, and `Replacements` is 1. |
| `LeavesContentWithoutTextAlone` | 1 | Three uses of `Check` with `NoText`: only `Png`. An empty clipboard. An empty text (`Text("")`) together with `Html`. |
| `KeepsPasswordManagerMarkers` | 1 | The clipboard has the text `secret`, `Html`, `PrivacyMarkers[0]` with null, and `PrivacyMarkers[1]` with the bytes 0, 0, 0, 0, 9. `TryConvert` returns `Converted`. `Content` has 3 entries. `PrivacyMarkers[0]` now has four zero bytes. `PrivacyMarkers[1]` still has 0, 0, 0, 0, 9. |
| `MarkersDoNotMakePlainTextLookFormatted` | 1 | `Check` with `AlreadyPlain`, for a clipboard with the text `a`, `CF_LOCALE` and `PrivacyMarkers[3]`. |
| `StopsAtTheFirstNullOrAtTheEnd` | 2 | The cases are `"abc\0leftover"` and `"abc"`. Store the text's bytes **without** adding a `\0`, together with `Html`. After `TryConvert`, `CF_UNICODETEXT` equals `Text("abc")` in both cases. |
| `ReportsBusyWithoutChangingAnything` | 1 | Three uses of `Check` with `Busy`, each with `Html` too: a text with `CanOpen = false`. A text with `CanReplace = false`. `CF_UNICODETEXT` with null. |

The text for the first test, as a C# string. The `\u` codes stand for accented letters, an emoji and curly quotes:

```csharp
"Kia ora\r\n\tna\u00EFve \uD83D\uDE00 \u201Cquotes\u201D"
```

**Avoid these mistakes**

- Never use the real clipboard in a test.
- For the text without a `\0` at the end, use `Encoding.Unicode.GetBytes(...)`, not the helper `Text`.

**After saving:** test. Expect 51 passed, 0 failed.

### Step 31: `tests/PlainPaste.Tests/AppIconTests.cs`

**Using lines:** none. The namespace is `PlainPaste.Tests`.

**Already exists:** `AppIcon.Create(int size, double width = 1)` returns `Icon`. `AppIcon.CreateSpin(int size)` returns `Icon[]`.

**Type:** `public class AppIconTests` with this test:

| Test method | Number of cases | What it checks |
| --- | ---: | --- |
| `TheIconHasTheRequestedSize` | 2 | For the sizes 16 and 32: the icon's `Size` is `new Size(size, size)`. In `icon.ToBitmap()`, the pixel at x = `size / 2`, y = `size / 4` is white. `CreateSpin(size)` returns 5 icons. |

**Avoid these mistakes**

- Compare colours with `ToArgb()` on both sides. `Color.White` isn't equal to a white pixel otherwise.

**After saving:** test. Expect 53 passed, 0 failed.

### Step 32: `tests/PlainPaste.Tests/OptionsFormTests.cs`

**Using lines:** none. The namespace is `PlainPaste.Tests`.

**Already exists:**

- `OptionsForm(Settings settings, Func<Hotkey, bool> isFree, Action<bool> suspendHotkey, Action<Settings> apply)` with `SelectedSettings`, `InfoText`, `IsCapturing`, `ToggleCapture()` and `CaptureKey(Keys keyData)`, which returns `bool`.
- `Settings`, a record with `Hotkey`, `Paste`, `PasteTiming` and `WelcomeShown`. `Hotkey.Default` is Win+Y.

**Type:** `public class OptionsFormTests` with the attribute `[Apartment(ApartmentState.STA)]` on the class.

**Helper:** `private static OptionsForm Create(Settings settings, bool free = true, Action<bool>? suspend = null)`. It creates the form. `isFree` always returns `free`. `suspendHotkey` is `suspend`, or does nothing if that is null. `apply` does nothing.

| Test method | Number of cases | What it checks |
| --- | ---: | --- |
| `ShowsTheSettingsItWasGiven` | 1 | `SelectedSettings` equals the settings the form was given. Check this for `new Settings()`, and for settings with `Modifiers.Alt \| Modifiers.Win` and `Keys.F9`, `Paste` false, `PasteTiming.Immediate` and `WelcomeShown` true. |
| `SaysWhetherTheHotkeyIsAvailable` | 2 | With `new Settings()`. If `free` is true, `InfoText` contains `Win+Y is available.` If `free` is false, it contains `already uses Win+Y`. |
| `CapturesThePressedHotkey` | 1 | See below. |
| `EscAndUnsupportedKeysKeepTheOldHotkey` | 2 | With `new Settings()`, call `ToggleCapture()`, then `CaptureKey` with the key. It returns true, `IsCapturing` is false, and the selected hotkey is still `Hotkey.Default`. For `Keys.Escape`, `InfoText` contains `available`. For `Keys.Apps`, it contains `can't be used`. |

`CapturesThePressedHotkey` does this:

1. Make a `List<bool>`. Create the form with `new Settings()` and a `suspend` action that adds the value to the list.
2. `CaptureKey(Keys.Control | Keys.F9)` returns false, because the form isn't capturing yet.
3. Call `ToggleCapture()`.
4. `CaptureKey(Keys.Control | Keys.ControlKey)` returns true, and `IsCapturing` is still true.
5. `CaptureKey(Keys.Control | Keys.Alt | Keys.F9)` returns true, and `IsCapturing` is false.
6. The selected hotkey is `Modifiers.Ctrl | Modifiers.Alt` with `Keys.F9`.
7. The list contains exactly true, false.

**Avoid these mistakes**

- Don't call `Show()` or `ShowDialog()` on the form. Create it with `using var`, so that it is disposed.

**After saving:** test. Expect **59 passed, 0 failed**. This is the final number.

# Part C: the last files

### Step 33: `PlainPaste.slnx` (EXACT)

This file goes in the top `PlainPaste` folder. It lets you open both projects together in Visual Studio.

```xml
<Solution>
  <Project Path="src/PlainPaste/PlainPaste.csproj" />
  <Project Path="tests/PlainPaste.Tests/PlainPaste.Tests.csproj" />
</Solution>
```

**After saving:** run these two commands. Expect 0 warnings and 0 errors, then 59 passed.

```text
dotnet build PlainPaste.slnx -c Release
```

```text
dotnet test PlainPaste.slnx -c Release --no-build
```

### Step 34: `README.md`

A short user guide in Markdown, in the top `PlainPaste` folder. Write it in plain English, with these sections:

1. **What it does:** Windows+Y turns the clipboard into plain text and pastes it. Clicking the tray icon converts without pasting. Images and files are left alone.
2. **Options:** right-click the tray icon and choose Options to change the hotkey, to switch pasting off, and to choose when to paste. *Reliable* pastes when the user lets go of the Windows key. *Immediate* pastes while the keys are still held down.
3. **Command line:** a table with `/C`, `/P`, `/N`, `/X`, `/U` and `/?`. Take the descriptions from step 10. `/?` shows the options.
4. **Good to know:** it runs without admin rights. It can't paste into programs that run as administrator. It can't use a hotkey that Windows or another app already uses, such as Win+V. It doesn't start by itself after signing in. It uses no registry, no keyboard hook and no network. The settings are in `%LOCALAPPDATA%\PlainPaste\settings.json`.
5. **Build and test:** the two commands from step 33.
6. **Remove it:** run `PlainPaste.exe /U`, then delete the folder.

**After saving:** nothing to run.

### Step 35: `.gitignore` (EXACT)

This file goes in the top `PlainPaste` folder. Its name starts with a dot and has no extension.

```text
bin/
obj/
artifacts/
TestResults/
.vs/
*.user
```

**After saving:** nothing to run. This was the last file. Instead of "Type `Next`", tell the person: "All 35 steps are done. Continue with section 5."

---

## 5. For you: finish

### 5.1 Make the version you will use

Close PlainPaste first. Then run:

```text
dotnet publish src/PlainPaste/PlainPaste.csproj -c Release -o artifacts/PlainPaste
```

Start `artifacts\PlainPaste\PlainPaste.exe`. Keep all the files in that folder together. The app doesn't start by itself after you sign in, so start it when you need it.

### 5.2 Check it by hand

| # | Do | Expect |
| ---: | --- | --- |
| 1 | Copy a bold, coloured heading from a web page. Press Windows+Y in Word or a new email, and let go. | The text appears once, when you let go, without the web page's formatting. The Start menu doesn't open. The tray icon turns around once. |
| 2 | Type a few letters right after that. | Normal letters. No key is stuck. |
| 3 | Copy a heading again, left-click the tray icon, then press Ctrl+V in Word. | Plain text. The click itself pasted nothing. |
| 4 | Take a picture with Windows+Shift+S, then press Windows+Y in Word or Paint. | The picture is pasted. |
| 5 | Start `PlainPaste.exe` a second time. | The options window opens. There is still only one tray icon. |
| 6 | In the options, click **Press a hotkey...**, press Ctrl+Alt+F9 and click OK. | Ctrl+Alt+F9 works at once, and Windows+Y doesn't any more. |
| 7 | In the options, tick only **Windows**, choose Y and click OK. | Windows+Y works again. |
| 8 | In the options, tick only **Windows** and choose V. | The text says that Windows or another app already uses it. Click Cancel. |
| 9 | Right-click the tray icon and choose **About PlainPaste...** | It shows version 1.0.0. |
| 10 | Right-click the tray icon and choose **Exit**. | The icon is gone. |

---

## 6. For you: when something goes wrong

| Problem | What to do |
| --- | --- |
| Copilot gives two files, skips a step or shortens the code with `...` | Send: "Follow section 2. Give me step N again, as one complete file." If it happens again, start a new chat (section 1.4). |
| Copilot's answer stops in the middle | Send: "Continue exactly where you stopped." If the parts don't fit together, ask for the whole file again. |
| Copilot refuses to show a file because it matches public code | This can happen with the EXACT files. Copy the content from this document yourself. |
| The same error comes back three times | Start a new chat. Paste section 2, the text of that step, your current file and the error. |
| An error is in a file from an earlier step | Send: "The error is in step N's file. Compare it with step N and give me that complete file again." |
| MSB3021 or MSB3027: the file is in use | PlainPaste is still running. Exit it from the tray menu, then build again. |
| CS5001: no suitable `Main` | `Program.cs` is missing or empty. See step 4. |
| CS0246 or CS0103: a name doesn't exist | A file from an earlier step is missing, is in the wrong folder, or a name in it is spelled differently. Compare it with its step. |
| CS0051 in a test: inconsistent accessibility | A test method has a parameter of an internal type. See step 26. |
| CS0122: inaccessible due to its protection level | A member that should be `internal` or `public` is `private`. Compare the file with the member list in its step. |
| CS0104: `Timer` is ambiguous | Write `System.Windows.Forms.Timer`. See step 23. |
| NETSDK1045: the SDK doesn't support .NET 10 | The .NET 10 SDK is missing, or a `global.json` in a parent folder chooses an older one. |
| NU1101 or NU1301 in step 25: a package can't be loaded | Run `dotnet nuget list source`. `https://api.nuget.org/v3/index.json` must be in the list and enabled. |
| The app closes at once with `TypeInitializationException` | In `KeyNames.cs`, `All` must be above the two dictionaries. See step 5. |
| The Start menu opens after pasting | The mask key is missing in `Keyboard.cs`. See step 14. |
| The letter v is typed instead of the text, or Shift stays stuck | If a key is stuck, tap it once. If this happens often, `SendPaste` in `Keyboard.cs` is wrong. See step 14. It can still happen very rarely with a very quick tap. It can't happen with the default settings, because PlainPaste then waits until you let go of the keys. |
| Nothing is pasted | In `TrayApp.cs`, `GetForegroundWindow()` must come before the first `await`. See step 23. Also try again and let go of the Windows key. |
| A message says the hotkey could not be set | Another app uses Windows+Y. Choose another hotkey in the options. |
