# TextSearchV3

A single-window, non-indexed Windows file and source search tool. The application runs independently and uses its own configuration.

## Run

Extract the **entire** Windows x64 ZIP to a folder where you can run applications. Start **TextSearchV3.exe**. Keep its neighboring files and subfolders together. The self-contained build includes the .NET 10 desktop runtime. It starts as the caller, with no installation, service or shell registration. A managed PC may still restrict unsigned applications and access to files.

## Your first search

1. Choose one or more folders using **Browse folders** or enter paths separated by semicolons in **Look in**. Subfolders are included by default.
2. Enter `*.cs` under **File name** and `exception` under **Containing text**. The default content mode is Plain text with Match case off, so this finds the substring in `InvalidOperationException`.
3. Optionally enter `.git;bin;obj;node_modules` in **Exclude folders**. There are no preset exclusions enabled. Save an exclusion list under **Saved filters** to reuse it with different queries.
4. Press Enter or F5. Results appear as workers finish files. Pause and resume during a scan, or press Esc to stop and retain completed rows. Some results already queued may still appear. See **Details** for skipped items and the first 100 errors.
5. Select a row to see the current file with syntax coloring where supported. Press F3 or Shift+F3 to cycle through matches. The active match is green and other matches are gold. Click in the preview to move the caret.
6. Use **Open in editor** or Ctrl+Enter to open the file at the caret. Double-clicking a row also opens the editor. Right-click to copy the path or show the file in Explorer.

## Search rules

**Stop after first match** starts checked. For Plain text, Whole word and Regex, each worker stops reading a file after the first matching line and moves to the next file. `1+` means at least one hit. Clear the checkbox to count every hit. Boolean searches always count fully, and filename-only searches leave Hits blank. Selecting a file still scans its full preview within the preview limits.

The scanner checks each decoded block for binary data before matching its lines. An early result can miss binary data or errors in a later block. Clear the checkbox if you need the whole file checked. History and favorites remember the checkbox. Reset criteria and older saved searches default to checked.

In **Exclude folders**, `bin` skips the entire folder named bin but keeps binary. To skip paths containing common OneDrive spellings, use `*onedrive*;*one drive*;*one - drive*`. Combine these with other masks using semicolons. This is a case-insensitive path filter. Synced folders with unrelated names still receive the normal cloud checks.

| Field | Examples and behavior |
| --- | --- |
| Wildcard filename | `*.cs;*.xaml;!*.g.cs;!*.Designer.cs`. Each mask matches a full leaf name. `*` matches zero or more characters, `?` matches one. Prefix each excluded mask with `!` or `NOT:`. Use `*` for all files, including extensionless files. |
| Folder exclusions | Match a folder name or path suffix case-insensitively. `build*;src\generated` skips matching folders and their descendants. Pick a saved filter to replace the exclusion field. |
| Plain text | A literal substring. Leave content empty to search names only, including binary files. |
| Whole word | A literal phrase bounded by non-word characters or the start/end of a line. Underscores count as word characters. |
| Regex | .NET patterns, evaluated on each individual line or on the filename. For example, `throw\s+new\s+\w+Exception`. A 500 ms match timeout guards against expensive expressions. |
| Boolean | Uppercase `NOT`, `AND`, `OR` in decreasing precedence. Adjacent terms imply AND. Use parentheses and double quotes for phrases. Example `("invalid operation" OR exception) AND NOT debug`. Terms match literal substrings. |
| Scope | Boolean content defaults to **Whole file**. Terms can occur on separate lines. **Same line** requires the entire expression on one line. Only positive terms are highlighted, so a negative-only search may have matching files with zero hits. |

Filename and content matching have independent case switches. Hits count non-overlapping occurrences per positive term. Different terms can overlap. The search and preview read separately, so a file changed during a search may show newer text in the preview.

## OneDrive and synced SharePoint folders

Cloud protection is always on. Leave **Containing text** empty to find online-only files by name. The application checks Windows file metadata before content search, automatic or manual preview, and opening a result in your editor. For online-only or partially downloaded files, it shows a notice instead of loading the preview. Make a file available locally through your sync client, wait for it to finish, then reselect it or run the search again.

**Cloud skipped** counts filename candidates whose content could not be searched because Windows reported offline or incomplete data. Filename-only results and blocked previews do not increment this count. Availability check failures are reported separately. Locally available synced files remain searchable.

Listing synced directories can fetch filenames and metadata. This protection depends on the sync provider's current Windows attributes and cloud placeholder state. It cannot guarantee zero network activity or control other programs, including File Explorer.

## Settings and limits

- **Settings** controls 1–64 concurrent file-search workers, default 2, starting with the next search. Windows schedules them. This does not enforce CPU affinity or a CPU percentage.
- The editor defaults to VS Code when found in its usual user or system location. Otherwise browse to an editor executable. For VS Code use `--goto "{file}:{line}:{column}"`. For Notepad++ use `-n{line} -c{column} "{file}"`. Other editors may accept only `"{file}"`. Position support depends on the editor.
- Preferences, the 20 most recent distinct searches, named favorites and named exclusion filters are stored as plain JSON in `%LOCALAPPDATA%\TextSearchV3\settings.json`. The last criteria are restored at startup. Clear history through **History**. Favorites and saved filters are managed separately. No file contents or indexes are stored there.
- Content matching is for UTF-8 and BOM-marked UTF-16/UTF-32 text. Binary detection is heuristic. Decoded control characters U+0000–0008 and U+FFFD cause a skip. Legacy encodings may be skipped. No Office, archive, PDF or OCR extraction.
- Search traverses ordinary folders and Windows Cloud Files directories. It skips junctions, directory symbolic links and other unrecognized directory reparse points. File links are never followed for content, preview or editor launch. File access errors are reported. A line exceeding 16,777,216 characters produces an error for that file. Pause and stop are cooperative, so a pending filesystem operation may need to finish.
- The read-only preview is limited to 8 MiB and navigation to 50,000 hits. Larger files can still be searched. Use the external editor to view them. Zero-width regex matches position the caret but have no characters to color.

## Build and run tests

Use PowerShell on Windows with a .NET SDK capable of targeting .NET 10 and NuGet access on the build machine. Open `TextSearchV3.slnx` or run these commands from its directory.

```powershell
dotnet test Tests/Search.Tests.csproj -c Release
dotnet run --project Desktop/TextSearchV3.csproj -c Release
.\Publish.ps1
```

The publish script produces `artifacts\TextSearchV3-win-x64` and a corresponding ZIP. The NUnit suite includes a WPF window test and requires a Windows desktop session. The test window uses temporary settings and sample data.

- `Desktop/TextSearchV3.cs` contains all application C# code, including the search engine, settings, dialogs and WPF code-behind.
- `Desktop/App.xaml` and `Desktop/MainWindow.xaml` define the application resources and main window. WPF generates the remaining partial class members during the build.
- `Tests` contains the NUnit search, settings and WPF tests.

The packaged app includes the applicable .NET and AvalonEdit notices under `licenses`.
