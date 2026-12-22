# TextSearchV2 · Standalone rebuild specification for GitHub Copilot Ask mode

**For the user.** In Ask mode, attach this specification and paste the contents of `REBUILD_PROMPT_ASK.md` into chat. Use only this pair for the rebuild. No original code, reference application, screenshots or previous conversation are needed. Save each reply's file yourself. Enter `Next` when ready for another. You decide when to build, test or package locally.

## 1. Ask mode workflow

**Copilot writes text in chat only.** Stay in Ask mode. Never use tools, change files, invoke a terminal, restore dependencies, compile, execute anything, launch windows, run tests, publish or create archives. Never request a switch to Agent mode. Do not generate scripts. A user message such as `Next` authorizes only another chat response.

Sections 2–10 define what the files must contain and how the resulting program must behave. Section 11 describes tests to generate as C# text. The commands and packaging steps in section 12 are for the user alone. Include the required instructions as text in the README. Otherwise give commands only on explicit request. Section 13 separates a review of visible text from checks the user may perform. This division applies throughout the document, including imperatives such as “run”, “open” or “verify”.

### Conversation protocol

1. **First reply.** Show the section 2 tree, manual Visual Studio setup and ordered checklist below. Identify file 01. Provide no file contents yet. Stop and wait for `Next`.
2. **One file per Next.** Give its number and exact relative path, then one fenced block with the complete copyable file. Use a longer outer fence for Markdown containing fences. Keep labels and status outside the block. Include all imports, declarations, methods, UI handlers and required closing lines. No stubs, ellipses standing for missing code, “unchanged” sections or diffs. Reference later files by their intended contracts. Do not create temporary replacements or extra files.
3. **Progress.** After each file show a compact checklist, for example `Generated 01–06 of 21 | Next 07 Core/TextSearch.cs | Pending 07–21 | Verification unreported`. Include any unresolved issue. Stop. “Generated” tracks complete chat output only. Never infer a save or successful build from `Next`.
4. **Corrections.** If the user sends an error or asks a question, pause the sequence. Use the supplied diagnostics and current file text. Request missing details if needed. For a fix, return one complete replacement at the same path and identify any related files still needing changes. Keep the original next position. Preserve the required behavior, test counts and assertions. Do not advance on a question.
5. **Interrupted output.** Prefer a complete file in one reply. If cut off, leave the file pending. On `Continue` resume only that file from the exact last complete line supplied by the user, without duplicating it. Ask for that line and nearby context if necessary. The user joins the pieces before saving. Mark the file generated only after its final line.
6. **Limited context.** Check the relevant sections before each file. If unavailable, ask for the specific sections and any earlier signatures, XAML names or helper definitions needed. Never guess missing requirements. To resume in a new chat, the user supplies the Ask prompt and specification again with the latest checklist, any interrupted file and any local corrections. Confirm the next path and wait for `Next`.
7. **After file 21.** Wait for one more `Next`. Give the static review and the user checklist in section 13. Explicitly flag unavailable files or evidence. Do not claim any local action was performed by Copilot.

### File order

Read sections 2 and 3 for shared contracts. Consult section 11 for the expected behavior of each feature. Work through the list in order. Each numbered path is one separate reply.

| Stage | Sections | Files in reply order |
| --- | --- | --- |
| A · Solution | 2 | 01 `Directory.Build.props` · 02 `Core/Search.Core.csproj` · 03 `Desktop/TextSearchV2.csproj` · 04 `Tests/Search.Tests.csproj` · 05 `TextSearchV2.slnx` |
| B · Core | 3–7 | 06 `Core/Expressions.cs` · 07 `Core/TextSearch.cs` · 08 `Core/SearchRun.cs` · 09 `Core/Preferences.cs` |
| C · Desktop | 3, 7–10 | 10 `Desktop/App.xaml` · 11 `Desktop/App.xaml.cs` · 12 `Desktop/MainWindow.xaml` · 13 `Desktop/MainWindow.xaml.cs` · 14 `Desktop/Dialogs.cs` |
| D · Tests | 3–11 | 15 `Tests/SearchTests.cs` · 16 `Tests/BoundaryTests.cs` · 17 `Tests/TraversalTests.cs` · 18 `Tests/DifferentialTests.cs` · 19 `Tests/WindowTests.cs` |
| E · Documentation | 2, 4–10, 12 | 20 `README.md` · 21 `AvalonEdit-LICENSE.txt` |
| F · Review | 13 | No extra file. Summarize the static comparison and list outstanding user checks. |

Keep the exact product name, file boundaries, public contracts, settings schema, controls, visual dimensions, keyboard behavior, limits and documented quirks. Preserve all OneDrive safeguards. Do not add features or substitute a framework.

**Target experience.** Enter `*.cs`, `exception` and a directory, then press Enter. Rows arrive during a recursive scan. When the scan ends the first row is selected unless the user already selected one. The right pane shows its C# source, with a green highlight on `Exception` inside `InvalidOperationException`. F3 advances to the next occurrence. Ctrl+Enter opens the external editor at the caret. Every search uses the current files. There is no index.

**Scope boundaries.** One window with a single search surface and modal dialogs. No tabs, editable file view, viewer-specific second search, background service, automatic exclusion list, document conversion, archive extraction, OCR, file mutation tools, shell registration, telemetry or administrator requirement. Preserve the distinction between files, occurrences and displayed highlights. The target is equivalent behavior and appearance. Build hashes, elapsed times, filesystem enumeration order, DPI and native Windows controls can vary.

## 2. Project and environment

### Manual setup for the user

1. Choose an empty, writable `TextSearchV2` folder on your Windows x64 computer. Create `Core`, `Desktop` and `Tests` directly inside it. Use an approved text editor or Visual Studio's **File → Open → Folder** to work with these paths. You can also save the files with a plain text editor before opening the solution. No project templates are needed.
2. Save each block as UTF-8 under its exact relative path. Omit chat labels and Markdown fences surrounding the file. Show file extensions in File Explorer to catch accidental `.txt` suffixes. The solution and project files are supplied as XML in stage A.
3. After saving files 01–19, open `TextSearchV2.slnx` via **File → Open → Project/Solution** in a compatible Visual Studio installation. Confirm the three projects and their references. Select the Desktop project `TextSearchV2` as the startup project. Use section 12 when you choose to restore, build or test. The earlier stages alone do not contain a complete solution.
4. Save the two documentation files in the solution root. Keep these Ask instructions outside the published folder. If sharing an error in chat, include the file, line number, error code and relevant text. Remove unrelated private data.

### Local prerequisites for the user

The manual build requires Windows x64, a standard account, a .NET SDK targeting `net10.0-windows`, Windows desktop targeting support, the .NET 10 Desktop Runtime for framework-dependent tests and access to the listed NuGet packages. The reference setup used SDK 11.0.101 and desktop runtime 10.0.16. Those patch versions describe one working setup. Keep the target at .NET 10.

Use approved tools, a writable temporary directory and a writable package cache. A missing SDK, unavailable package feed, unavailable desktop session or application control policy can block individual steps. Record the limitation. Do not require elevation, change system policy or install services. The distributed application includes its runtime. No PowerShell or build scripts are needed.

### Required tree

All paths are relative to the solution root.

```text
TextSearchV2/
  Directory.Build.props
  TextSearchV2.slnx
  README.md
  AvalonEdit-LICENSE.txt
  Core/
    Search.Core.csproj
    Expressions.cs
    TextSearch.cs
    SearchRun.cs
    Preferences.cs
  Desktop/
    TextSearchV2.csproj
    App.xaml
    App.xaml.cs
    MainWindow.xaml
    MainWindow.xaml.cs
    Dialogs.cs
  Tests/
    Search.Tests.csproj
    SearchTests.cs
    BoundaryTests.cs
    TraversalTests.cs
    DifferentialTests.cs
    WindowTests.cs
```

### Solution and dependencies

Create `TextSearchV2.slnx` in XML solution format with exactly the three project paths below. If the SDK defaults to the older solution format, select SLNX explicitly. All three use `Microsoft.NET.Sdk`. Place a single `Directory.Build.props` beside the solution. In its common property group set `TargetFramework` to `net10.0-windows`, `Nullable` to `enable` and `ImplicitUsings` to `enable`. All three projects inherit these properties. Set WPF support individually as specified below.

| Solution entry | Project settings and packages | Direct project reference |
| --- | --- | --- |
| `Core/Search.Core.csproj` | SDK library with default output `Search.Core.dll`. No WPF, UI package or test package. | None |
| `Desktop/TextSearchV2.csproj` | `OutputType=WinExe`, `UseWPF=true`, `RootNamespace=TextSearchV2`. Reference NuGet **AvalonEdit 6.3.1.120**. The assembly and executable use the stem `TextSearchV2`. | `../Core/Search.Core.csproj` |
| `Tests/Search.Tests.csproj` | `IsTestProject=true`, `UseWPF=true`. Reference **Microsoft.NET.Test.Sdk 17.14.0**, **NUnit 4.3.2** and **NUnit3TestAdapter 5.0.0**. | `../Desktop/TextSearchV2.csproj` |

Use ProjectReference entries relative to each referencing project. The dependency chain is **Tests → Desktop → Core**. Tests get Core transitively. Keep the default SDK compile items inside each directory. The desktop executable depends on the separate Core assembly. Do not copy Core source files into Desktop or add references back from Core.

### File responsibilities

Use the explicit namespace `TextSearchV2` in **all seven** application C# files, including the four in the library. The project name `Search.Core` determines the library filename. It does not determine the namespace of these types. Tests use `TextSearchV2.Tests`. Keep contracts used across assemblies public. Internal helpers such as the scanner's worker buffers stay inside Core.

| File | Define here | Implementation details |
| --- | --- | --- |
| `Core/Expressions.cs` | MatchMode, Query, Hit, Expression | Matching rules, wildcard optimization, Boolean parser and term handling in sections 3–4. |
| `Core/TextSearch.cs` | FileAvailability, FileAccessPolicy, Scan, Preview, TextSearch | Windows metadata checks and native interop, streaming reader, reusable buffers, hit collection and preview limits in section 5. |
| `Core/SearchRun.cs` | Result, SearchRun | Query validation, traversal, producer and workers, cancellation, pause, status counters and issue tracking in section 6. |
| `Core/Preferences.cs` | Preferences | Settings persistence, history, editor discovery and editor command construction in section 7. Keep UI interactions in Desktop. |
| `Desktop/App.xaml.cs` | Public partial App derived from System.Windows.Application | Use the startup window and resources from App.xaml. Let the WPF build generate the entry point. |
| `Desktop/MainWindow.xaml.cs` | Public partial MainWindow derived from Window and internal sealed HitColorizer | Both constructors, search and preview lifecycle, shortcuts, match navigation, file actions and highlighting in sections 8–9. |
| `Desktop/Dialogs.cs` | Another declaration of the same public partial MainWindow | Browse, reset, saved items, settings, details and help handlers in section 10. Build secondary dialogs in C#. |

`App.xaml` declares `TextSearchV2.App` and startup URI `MainWindow.xaml`. `MainWindow.xaml` declares `TextSearchV2.MainWindow`. Keep the paired code-behind files in Desktop. Use default WPF build actions. Import `System.IO` explicitly where needed in WPF files. Qualify `System.IO.Path` when a member named Path shadows the type. Use WPF dialogs from `Microsoft.Win32`. AvalonEdit uses the CLR namespace `ICSharpCode.AvalonEdit` and XAML namespace `http://icsharpcode.net/sharpdevelop/avalonedit`.

Use an observable results collection and asynchronous code-behind handlers. Exclude generated files under `bin/`, `obj/`, `TestResults/`, `artifacts/`, `.vs/` and `*.user` from version control. The seven-file count includes the two code-behind files and excludes generated code and tests.

## 3. Public contracts

Use the following identifiers and member order so the tests and persisted data agree. Use the tables as interface definitions.

### Criteria and records

`MatchMode` is an enum. Numeric values are part of the settings format.

| Value | Member | UI label | Name dropdown index | Content dropdown index |
| ---: | --- | --- | ---: | ---: |
| 0 | Wildcards | Wildcards | 0 | unavailable |
| 1 | PlainText | Plain text | 1 | 0 |
| 2 | WholeWord | Whole word | 2 | 1 |
| 3 | Regex | Regex | 3 | 2 |
| 4 | Boolean | Boolean | 4 | 3 |

`Query` is a public sealed positional record with optional parameters in this exact order. Preserve raw strings in the record for history, equality and reloading.

| Position | Property | Type | Default |
| ---: | --- | --- | --- |
| 1 | Roots | string | empty |
| 2 | Names | string | `*` |
| 3 | Content | string | empty |
| 4 | Exclusions | string | empty |
| 5 | NameMode | MatchMode | Wildcards |
| 6 | ContentMode | MatchMode | PlainText |
| 7 | NameCase | bool | false |
| 8 | ContentCase | bool | false |
| 9 | Recursive | bool | true |
| 10 | SameLine | bool | false |
| 11 | StopAfterFirstMatch | bool | true |

| Public type | Data in constructor order | Interpretation |
| --- | --- | --- |
| `Hit`, readonly record struct | int Line, int Column, int Length | Line and column start at 1. Column and length use UTF-16 code units. |
| `Scan`, record | bool Matches, long Count, bool Binary default false, FileAvailability Availability default Local | Count can be zero for a qualifying negative query. |
| `Preview`, record | string Text, List of Hit named Hits, string Notice, FileAvailability Availability default Local | Empty string means no notice. |
| `Result`, record | string Path, nullable long Hits, bool FirstOnly default false | Add computed string Name from the leaf filename and Folder from its parent directory. HitsDisplay returns blank for null Hits (filename-only), `1+` for FirstOnly, or the exact N0-formatted count otherwise. |

### Callable surface

| Owner | Members and return values |
| --- | --- |
| `Expression` | Constructor takes string value, MatchMode mode, bool sensitive. Read-only int Count. Provide three static helpers. Pattern(pattern, sensitive) returns a Regex, Glob(mask) a regex fragment, and Parts(list) a string array. |
| `Expression` matching | Accept ReadOnlySpan<char> for text. IsMatch(text) returns bool. Check(text, bool[] flags) overwrites each flag. Accepts(flags) returns bool. Collect(text, int line, flags, nullable hit list, CancellationToken token) returns a long and overwrites the flags in the same pass. Pass null for the list during scanning. |
| `TextSearch`, static | Constants HitLimit = 50,000 and PreviewBytes = 8,388,608. File(path, Expression expr, bool sameLine, ManualResetEventSlim gate, CancellationToken token) returns an exact Scan. Use an internal overload for worker-owned buffers and firstOnly. Load(path, nullable Expression expr, bool sameLine, CancellationToken token) returns Preview. |
| `SearchRun`, sealed and disposable | Constructor takes Query query and int workers. Expose Query, nullable Expression Content, bool SameLine, FirstOnly, Paused and Cancelled. Read-only int Checked, Scanned, Binary, CloudSkipped, Excluded, Errors, Links, Found. Issues returns a string-array snapshot. Pause(), Resume(), Cancel(), Dispose(). |
| `SearchRun.ExecuteAsync` | Returns Task. Single argument is a callback accepting Result and CancellationToken and returning ValueTask. Multiple workers may call it concurrently. Await every call. |
| `Preferences` | Six public read/write properties in section 7. Static Load(file) returns Preferences. Save(file) and Remember(Query item) return void. EditorCommand(file, int line, int column) returns ProcessStartInfo without starting it. |
| `MainWindow` | Public default constructor and public overload taking string settingsFile. The overload must use only the supplied path for preferences. It is essential for the UI test. |
| `HitColorizer` | Internal sealed AvalonEdit DocumentColorizingTransformer. Index hits by line, track the active Hit, support resetting the collection. |

## 4. Matching rules

### Rules common to the two fields

- A null, empty or whitespace-only **filename** criterion disables name filtering. Empty **content** disables content matching. Spaces alone in Plain text content are significant. Do not trim the two expressions globally.
- Construct a separate expression per enabled field once per run. Only the current case switch applies. Match the filename against the **leaf name including extension**. Match content against lines without their delimiters. Plain text and Boolean terms are ordinal substring comparisons, with ordinal ignore-case when insensitive.
- Regex, Whole word, fallback wildcard masks and folder exclusions use .NET Regex with CultureInvariant, plus IgnoreCase when insensitive. Give each regex a **500 ms match timeout**. Use the user's regex as supplied. Do not inject multiline, singleline or whole-string anchors into ordinary regex mode. Invalid patterns surface as RegexParseException at construction.
- Whole word treats the entire value as a single literal. Surround the regex-escaped value with `(?<!\w)` and `(?!\w)`. Underscores belong to words. Literal `a.b` must not match `aab`.
- The list splitter used for masks, roots and excluded folders splits on semicolon, CR or LF, trims entries and discards empty entries. Quotes cannot protect embedded separators. It does not apply to ordinary text or regex fields.

### Wildcards

Escape all regex metacharacters, then translate escaped `*` to `.*` and escaped `?` to `.`. Anchor every filename pattern between `\A` and `\z`. One mask starting with `!` or case-insensitive `NOT:` is an exclusion. Remove only that prefix. Every exclusion needs its own prefix. A matching exclusion wins over every inclusion. Otherwise accept any positive match, or accept all if there are no positive masks. `*` includes extensionless files. `*.*` requires a dot.

For simple masks trim outer stars once. If the remainder is ASCII with no internal `*` or `?`, use span equality for literals, suffix comparison for `*.cs`, prefix for `Test*`, and substring for `*Service*`. An all-star mask accepts every valid leaf name. Use ordinal or ordinal ignore-case as appropriate. Retain the anchored regex fallback for complex masks, non-ASCII literals, insensitive matching against non-ASCII names and inputs with LF. Reuse a dedicated producer flag array for compound filename expressions.

Example for `*.cs;*.xaml;!*.g.cs;!*.Designer.cs`: include `Window.xaml` and `App.cs`, reject `App.g.cs`, `View.Designer.cs` and `App.cs.bak`. For `!*.tmp;*.log` only non-excluded LOG files pass.

### Boolean syntax

Tokenize left to right. Skip whitespace outside quotes. Parentheses are individual tokens. A bare word ends at whitespace, a parenthesis or a double quote. Only the exact uppercase bare words `AND`, `OR`, `NOT` are operators, even when Match case is off. Quoted phrases are single literal terms. Inside double quotes, backslash followed by a double quote represents a literal quote. Keep other backslashes. A quoted operator is a term. Limit input to 256 tokens before the end marker.

```text
expression  = disjunction, end
disjunction = conjunction, zero or more (OR, conjunction)
conjunction = factor, zero or more (AND, factor) or adjacent factors
factor      = NOT, factor
            | opening parenthesis, disjunction, closing parenthesis
            | literal term
```

Interpret an upcoming term, opening parenthesis or NOT immediately after a factor as implicit AND. NOT binds tightest, then AND, then OR. Parse the entire input. Build an evaluator over term-presence flags rather than reparsing lines. When a loop combines expressions, capture the previous evaluator and the new operand separately to avoid a self-referencing closure.

Assign each distinct literal term one index using the chosen ordinal case comparer. Propagate a negative-polarity flag through nested groups, toggling it at each NOT. Record an index as **positive** if it appears under an even number of negations anywhere. The same term in both polarities remains positive. Repeated terms share one index. Boolean terms have no wildcard, stemming, proximity or word-boundary behavior.

**Acceptance and counting are separate.** Check every distinct term even if Boolean evaluation could short-circuit. In Whole file mode, OR each term’s presence across lines, then evaluate the expression once at EOF. Count occurrences of every positive term on every line in an accepted file. Same line evaluates each line independently and counts positive terms only on accepted lines. Same line applies only to Boolean content. In either mode a match can have zero hits. Terms in an unsatisfied branch can still be highlighted if another branch qualifies the file or line.

| Content with `\n` indicating LF | Boolean expression | Whole file | Same line |
| --- | --- | --- | --- |
| `alpha\nbeta` | `alpha AND beta` | accepted, 2 | rejected |
| `alpha beta\nalpha` | `alpha NOT beta` | rejected | accepted, 1 on line 2 |
| `alpha\nbeta` | `NOT zeta` | accepted, 0 | accepted, 0 |
| Empty file | `NOT zeta` | accepted, 0 | rejected, no lines |
| `cat dog` | `cat OR (dog AND bird)` | accepted, 2 | accepted, 2 |
| `Alpha alpha` | `alpha OR ALPHA`, insensitive | accepted, 2 | accepted, 2 |

For **filename** matching, the reference uses a shortcut when there is exactly one distinct term and it is positive. It returns that term's match directly. This also applies to unusual mixed expressions such as `cat OR NOT cat` used as a name query. Preserve this distinction from the full content evaluator.

### Validation messages

Reject invalid input before replacing a prior run. Use ArgumentException for these expression errors.

| Condition | Message |
| --- | --- |
| Direct expression construction with an empty value | Please enter a search term. |
| Nonblank wildcard list containing no patterns | Enter a filename pattern. |
| A bare exclusion prefix | Enter a pattern after the exclusion prefix. |
| More than 256 Boolean tokens | Use at most 256 Boolean tokens. |
| Empty or unterminated quoted phrase | Check the quotes in the Boolean expression. |
| Trailing unmatched close | Unexpected closing parenthesis. |
| A group lacks its closing delimiter | Missing closing parenthesis. |
| No valid factor where a term is required | Expected a word or phrase in the Boolean expression. |

## 5. Scanning and preview data

### Always protect online-only content

Cloud protection is permanent. No checkbox, preference, confirmation override or retry that opens an unknown file. Apply it to the search engine, automatic selection, manual preview and every external editor action. Filename matching uses only directory entries and still lists online-only files with blank Hits. Directory discovery can fetch names and metadata. Do not issue requests to download, pin or change the sync state of any file.

Include a public `FileAvailability` enum (Local, OnlineOnly, Link) and static `FileAccessPolicy` in `Core/TextSearch.cs`. Use Windows metadata, never assumptions about path names or extensions. The rules below describe .NET interop with the Windows SDK. They require no extra NuGet dependency.

1. `Inspect(path)` resolves the absolute path. For drive/share roots permit enumeration. Otherwise use Unicode `FindFirstFileW` on the exact path, with extended drive or UNC syntax for long paths, and release the search handle with `FindClose`. A failed lookup is an IOException. WIN32_FIND_DATAW is 592 bytes with DWORD attributes at byte 0 and reparse tag (dwReserved0) at byte 36. This checks the entry before opening its data stream.
2. `Classify(attributes, tag)` identifies a Windows cloud tag when clearing mask `0x0000F000` leaves `0x9000001A`. All 16 variants count. If ReparsePoint is present but this test fails, return Link. Never follow a junction, symbolic link or unknown reparse point for content. Ordinary and recognized cloud directories may be enumerated even when their contents are virtual. Classify their children individually.
3. For files, Offline (`0x1000`), RecallOnOpen (`0x00040000` from directory enumeration) or RecallOnDataAccess (`0x00400000`) each mean OnlineOnly. An ordinary file without these markers is Local. A pinning preference alone cannot establish availability.
4. For a cloud reparse file with none of those flags use `CfGetPlaceholderStateFromAttributeTag` in the Windows system library `CldApi.dll` with the attributes and tag. Invalid state (all bits set), missing placeholder bit (`0x01`) or unavailable API is an IOException. Partial (`0x10`) or partially on disk (`0x20`) means OnlineOnly. Otherwise the file is Local. On failure never fall back to reading the file.
5. For both File and Load, check cancellation, then call Inspect immediately before opening. Only if Local, open the stream and recheck the actual handle with `GetFileInformationByHandleEx`, FileAttributeTagInfo (class 9, two DWORDs, 8 bytes) before reading any bytes. Mask off the RecallOnOpen bit for this second query because that bit can represent extended attributes outside directory enumeration. Dispose the stream on rejection or metadata failure. This reduces the risk of state changes while files are queued. A provider can still change state independently.
6. Return a rejected Scan with zero count, Binary false and the specific blocked availability. A blocked Preview has empty text and hit list, the availability and one of these notices.
   - OnlineOnly — `Online-only or partially downloaded. Make this file available locally, then select it again.`
   - Link — `This link cannot be opened here. Select the original local file instead.`

### Streaming content scan

Open existing files read-only with FileShare.ReadWrite and FileShare.Delete combined, sequential access, FileStream buffer size 1. Use a StreamReader with UTF-8 fallback, BOM detection enabled and a 4,096-byte buffer. Support UTF-8 with or without BOM and BOM-marked UTF-16 and UTF-32. There is no extension allowlist or legacy encoding retry.

Use the same scanner for search and preview. Each worker doing content search owns one 8,192-character block and two Boolean arrays sized to the expression. Clear file flags before each file and overwrite line flags on each line. Keep split lines in a growable character buffer, reset it between lines and files, and discard capacities over 65,536 characters before the next file. Each preview gets independent buffers. Never share mutable state between workers.

**First match.** Enable FirstOnly only for nonempty content, StopAfterFirstMatch checked and Plain text, Whole word or Regex. For each decoded block apply the binary check first. On the first accepted line, including an unterminated final line, close the stream and return success with count 1 immediately. A binary marker or read error in a later block may go undetected. Keep the full scan for Boolean expressions, exact counts and every preview. All availability checks still run.

```text
scan(reader, optional matcher, sameLine, optional hit list, optional pause gate, cancellation, buffers, firstOnly):
    initialize line number and 64-bit occurrence count to zero
    initialize line flags and file flags to false for every term
    initialize acceptedAnyLine and previousBlockEndedInCR to false
    use the worker or preview buffer for reads of up to 8,192 characters
    for each nonempty decoded block:
        check cancellation and wait on the gate if supplied
        if any decoded character is U+0000 through U+0008 inclusive or U+FFFD:
            return a binary rejection with count zero, even after earlier matches
        if no matcher: continue checking blocks for binary data only
        if previous block ended in CR and first character is LF: consume that LF
        remember whether this block's original final character is CR
        split on CRLF, lone CR or lone LF, retaining any unfinished line
        for each terminated line, including empty lines: process it exactly once
    process any unfinished final line, without inventing a line after a trailing delimiter
    release the reader and stream even on early return, error or cancellation
    accept when no matcher, otherwise use acceptedAnyLine for Same line
        or evaluate the accumulated file flags for Whole file
    return acceptance, count and binary=false

process(line):
    check cancellation and wait on the gate if supplied
    increment the line number. Use a span over the block for complete lines and a span over scratch for split lines
    if firstOnly: return success for this file on a match, otherwise move to the next line
    save the previous hit list length and zero the provisional line count
    for each positive term: enumerate once, checking cancellation, counting and optionally collecting capped positions
    set positive flags from those counts and negative-only flags from presence checks
    if Same line:
        if expression fails here: undo any hits added for this line and discard its count and return from this line
        set acceptedAnyLine
    otherwise accumulate each line flag into the corresponding file flag using OR
    add the provisional count to the file count
```

- Limit one physical line to **16,777,216 decoded characters**, including any fragment accumulated from earlier blocks. Check before appending each segment. Exceeding it throws IOException with `A text line exceeded the 16 million character limit.` Record the error and skip that file. A line exactly at the limit is allowed.
- Search literals by successive index lookups advancing by the matched term length. For regex terms enumerate .NET matches, including zero-length matches, using the engine’s advancement rules. Each positive term counts independently. `aa` in `aaaa` counts twice. Different terms may overlap. In exact mode keep counting beyond the navigation limit.
- Supply Hit(line number, match offset plus one, length) for every recorded occurrence. For a tab, count one character in the column calculation. A decoded U+FFFD triggers binary rejection even when it is an intentional replacement character. A filename-only search never opens the file during discovery.

### Preview outcomes

Recheck availability on every selection using the policy above. Only for a local file, use the run's original expression and scope with the current data. Apply these rules in order.

| Condition | Text, hit list and notice |
| --- | --- |
| Stream length greater than 8,388,608 bytes | Empty text and hits. `Over 8 MB. Open in your external editor to view this file.` |
| At or below that size | Read the entire string using UTF-8 with BOM detection and a 16,384-byte reader buffer. Check cancellation after reading. Run the shared scanner over the string, without the search pause gate. |
| Binary detection | Empty text and hits. `Binary or unsupported encoding. No text preview.` |
| No longer qualifies | Show current text, clear hits and display `This file no longer matches the search.` |
| More than 50,000 occurrences | Retain the first 50,000 positions collected, then sort by line and column. Display `Navigation limited to 50,000 hits.` with culture-aware integer formatting. |
| Other success | Show current text and positions sorted by line then column. No notice. Filename-only previews still perform the binary check. |

The 8 MiB limit only applies to preview. The 50,000 limit applies to stored positions and the navigation denominator. The result row retains its search-time display even when the preview changes. Show `1+` for FirstOnly, the exact count for a full content scan and a blank for filename-only results.

## 6. Search execution

### Validate the entire run synchronously

1. Require 1 through 64 search workers, otherwise show `Choose between 1 and 64 workers.` Workers limit concurrent file searches. Windows schedules them. There is no affinity mask or CPU percentage setting.
2. Split Roots using the list splitter. For each entry trim surrounding double quotes, expand environment variables, resolve a full Windows path and trim its ending directory separator while preserving drive roots. Deduplicate with ordinal ignore-case, keeping the first occurrence. Keep the original query for display.
3. No roots gives `Choose a folder to search.` Accept existing directories and explicit files. If any root is unavailable, reject the entire new run with `Cannot access this location: {root}`. Perform this check before compiling the matchers.
4. Compile the enabled name and content expressions and the folder masks. Effective SameLine is true only when the query requests it and ContentMode is Boolean.
5. For each exclusion entry normalize forward slashes to backslashes, remove trailing backslashes, convert glob characters as for filenames and match case-insensitively against the directory's full path. Require the start of the path or a literal backslash immediately before the mask and end of string immediately after it. The regex prefix is `(?:\A|\\)` and suffix is `\z`. Wildcards can span separators. `obj` matches a final folder named obj and leaves `objects` alone. `src\generated` matches that suffix at any depth. No exclusions are enabled initially.

### Queues, workers and cancellation

```text
one traversal task
    -> bounded channel of 512 candidate paths, single writer, wait when full
    -> N worker tasks (default 2)
    -> awaited emit(result, run token)
    -> bounded channel of 2,048 results, single reader, wait when full
    -> UI dispatcher timer every 60 ms, at most 500 rows per flush
    -> observable collection and virtualized DataGrid
```

**Producer.** Run on the thread pool. Initialize a LIFO stack from the reversed root list and an ordinal-ignore-case visited set. Pop a path, wait on the initially open pause gate with the cancellation token, skip repeats and mark it visited. For an explicit file run the name check immediately. If a path disappeared after validation, record `Folder unavailable.` For a directory, check its Windows reparse tag before enumeration, including explicitly entered directories. Count a Link and skip it. For ordinary or recognized cloud folders, test exclusions. Count an excluded directory once and prune its descendants.

Use FileSystemEnumerable with FileSystemEntry and nonrecursive EnumerationOptions, AttributesToSkip zero and IgnoreInaccessible false. In the inclusion predicate test the leaf span before creating a full path. Only materialize accepted paths, recursive directories or paths for error reports. Report filename regex timeouts per file and continue. Check the gate between entries. Consider all files, including hidden and system files. For directories, recurse only if enabled. If recursing, push each directory. Apply the directory policy when popping it. Explicit files still use the same protected content and preview paths. An excluded parent prunes that traversal, but an explicitly supplied descendant is evaluated as its own root. The visited set tracks popped paths. It prevents repeated directory walks, but an explicitly supplied file also found under a supplied directory can appear twice. Preserve this edge case.

For a file increment Checked, test the leaf name if a name matcher exists, then await a token-aware write if accepted. Always complete the path writer in a finally step. Do not require a fully enumerated tree before searching content.

**Workers.** Start exactly N thread-pool consumers and one producer. Each consumer asynchronously reads paths with the run token, waits on the gate, performs the optional guarded scan, counts OnlineOnly and Link skips separately before incrementing Scanned, skips rejected scans, waits on the gate again, and awaits the output callback. A filename-only result has null Hits. A first-match result stores Hits 1 and FirstOnly true. Other qualifying content results store the exact 64-bit count, possibly zero. Increment Found only after emission succeeds. Row arrival order can differ between runs.

**State and failures.** One cancellation source and an initially signaled ManualResetEventSlim per run. Pause resets the gate. Resume sets it. Cancel cancels the token, including waits while paused, reads, writes and blocked output callbacks. Do not block the dispatcher awaiting a worker. Ignore OperationCanceledException only for cancellation of this run. On an unexpected failure cancel siblings and propagate the failure. Await all tasks before disposing run resources. Keep completed run metadata available for Details and previews until replaced or closed.

| Counter | Exact increment point |
| --- | --- |
| Checked | Each file considered, before the name filter. |
| Scanned, rendered as read | Each content scan that read a local stream, including binary or nonmatching files. Excludes failed reads, blocked files and filename-only results. |
| Binary | Returned scan marked binary. |
| Excluded | Encountered directory pruned by a mask. |
| CloudSkipped | Filename candidates skipped for OnlineOnly availability during a content scan. Exclude previews, editor attempts, filename-only matches, filtered names and errors. |
| Links | Non-cloud directory reparse points skipped during traversal and file links blocked during content search. |
| Errors | Each recoverable exception. Store the first 100 details only. |
| Found | Each result successfully emitted. The UI shows the separate count of rows already added. |

Use interlocked increments and volatile reads or equivalent. Store issue strings in a concurrent queue as `path — exception message`. Handle IOException, UnauthorizedAccessException, RegexMatchTimeoutException and System.Security.SecurityException at the affected entry, directory or file. Continue elsewhere. A directory enumeration failure can terminate that directory's enumeration. Never report a cancellation as a file error.

**Diagnostic fixture.** Under one temporary root create `a.cs` containing `exception exception`, `b.cs` containing `other`, `c.txt` containing `exception`, `bad.cs` containing a NUL, and `obj\skip.cs` containing `exception`. Use `*.cs`, Plain text `exception`, recursive on and `obj` excluded. Expect Checked 4, Scanned 3, Binary 1, Excluded 1, Links 0, Errors 0, Found 1 and a single row `a.cs` showing `1+`. Clear Stop after first match and rerun to see 2 hits. Clear content and rerun. Expect Checked 4, Scanned 0, Binary 0, Excluded 1 and 3 rows with blank Hits.

## 7. Settings and editor

### JSON compatibility

Use `%LOCALAPPDATA%\TextSearchV2\settings.json` for the normal constructor. No writes to the application folder. Serialize the following PascalCase properties with System.Text.Json, indented, numeric enums, no custom converters. This synthetic example shows one saved search and a different favorite. Use the fresh defaults below on first launch.

```json
{
  "Workers": 2,
  "Editor": "C:\\Program Files\\Microsoft VS Code\\Code.exe",
  "Arguments": "--goto \"{file}:{line}:{column}\"",
  "History": [
    {
      "Roots": "C:\\Example",
      "Names": "*.cs",
      "Content": "exception",
      "Exclusions": "obj;bin",
      "NameMode": 0,
      "ContentMode": 1,
      "NameCase": false,
      "ContentCase": false,
      "Recursive": true,
      "SameLine": false,
      "StopAfterFirstMatch": true
    }
  ],
  "Favorites": {
    "C# errors": {
      "Roots": "C:\\Example",
      "Names": "*.cs;!*.g.cs",
      "Content": "throw AND exception",
      "Exclusions": "obj;bin",
      "NameMode": 0,
      "ContentMode": 4,
      "NameCase": false,
      "ContentCase": false,
      "Recursive": true,
      "SameLine": true,
      "StopAfterFirstMatch": false
    }
  },
  "Filters": {
    "Build folders": "obj;bin"
  }
}
```

- Defaults are 2 workers, editor discovery below, the VS Code argument template, an empty List of Query for History, an empty SortedDictionary from string to Query for Favorites and an empty SortedDictionary from string to string for Filters. Use the ordinary sorted dictionary comparer. No canned data, saved results or cached content.
- Missing file gives defaults. Invalid JSON propagates from the loader. Reject null deserialized preferences, worker count outside 1–64 or null Editor, Arguments, History, Favorites or Filters with InvalidDataException, `Invalid settings.` At startup catch load errors, use defaults and set the status to `Settings could not be loaded. ` followed by the exception message. Do not erase the bad file just by opening the window.
- Apply the same invalid-settings handling to each nested entry before binding the UI. Reject null filter values, null history or favorite queries, null Roots, Names, Content or Exclusions strings, NameMode outside 0–4 and ContentMode outside 1–4. Absent optional fields use the Query defaults. Do not validate the current existence of saved paths or compile saved expressions until a search is requested.
- Remember a query immediately after valid construction, even if subsequently cancelled. Remove every equal record, insert it first and retain the newest 20 distinct queries. Equality includes all eleven raw fields. Restore missing StopAfterFirstMatch as true for older queries in both history and favorites. No date or time is part of the record. Restore only the newest criteria on startup. Do not auto-run.
- On each save create the parent if needed, write a UTF-8 file alongside the target whose name is the full target name plus a dot, a fresh 32-hex-digit GUID and `.tmp`. Replace the destination by moving the temporary file with overwrite. In finally remove only a leftover temporary file from this save. Display `Could not save settings. ` plus the error on failure. Preserve in-memory choices and allow the search to continue.

### External editor and file operations

Look for `Code.exe` under the Windows special folders. Check LocalApplicationData plus `Programs\Microsoft VS Code` first, then ProgramFiles plus `Microsoft VS Code`, then ProgramFilesX86 plus `Microsoft VS Code`. Use the first existing executable or an empty path. Default arguments are `--goto "{file}:{line}:{column}"`.

On editor launch require a selected row. Check that the selected file still exists, otherwise alert `File is no longer available.` Recheck availability even when a local preview is cached. If blocked, show its notice, disable OpenEditor and return without launching any process. Apply to the button, context menu, double-click and Ctrl+Enter. If the configured executable is missing open Settings, stop on Cancel, and repeat the availability check after saving. Use the **current viewer caret**, including a manual reposition, with one-based line and column. Validate the executable and `{file}` placeholder. EditorCommand errors are `Choose an editor executable in Settings.` and `Editor arguments must include {file}.` Replace literal placeholders in order `{line}`, `{column}`, then `{file}`. Keep quoting controlled by the argument template. Use ProcessStartInfo with the executable separate from arguments and UseShellExecute false. Do not pass the command through a shell. Start the editor without waiting and dispose of the process handle.

**Copy path** and **Copy full path** copy the selected full path as text. **Show in Explorer** starts `explorer.exe` with `/select,"{full path}"`. With no selected row these actions do nothing. Show failures in an owner-bound information message box titled `TextSearchV2` with OK.

## 8. Window and visual design

Use standard resizable Windows chrome and native WPF controls. Measurements are device-independent units. Four numbers mean left, top, right, bottom. Two numbers mean horizontal, vertical. The sketch shows positions after searching. Use section 9 for the initial empty state. The dimensions below govern sizing.

```text
┌──────────────────────────────────────────────────────────────────────────────────────────┐
│ [⌕] TextSearchV2                              History    Favorites    Settings    Help   │
├──────────────────────────────────────────────────────────────────────────────────────────┤
│ File name       [ *.cs            ] [Wildcards ▾] □ Match case [Reset criteria] [Search] │
│ Containing text  [ exception              ] [ Plain text▾ ] □ Match case      [ Pause  ] │
│ Look in          [ C:\Example             ] [Browse folders…] ☑ Include subfolders [Stop] │
│ Exclude folders [                 ] [Saved filters ▾] ☑ Stop after first match  2 workers │
├────────────────────────────────────────┬─┬───────────────────────────────────────────────┤
│ Results   1                 Copy path  │ │ MessageWindow.cs   1 / 2  ↑ ↓ Open in editor ↗│
├───────────────┬────────────────┬───────┤ │  1 using System;                              │
│ Name          │ Location       │ Hits  │ │  2                                            │
│ MessageWindow…│ C:\Example     │ 1+    │ │  3 public class MessageWindow                 │
│                                        │ │  …                                            │
│                                        │ │  7     throw new InvalidOperationException(); │
│                                        │ │  …                                            │
├────────────────────────────────────────┴─┴───────────────────────────────────────────────┤
│ ● Completed   •   2 checked   •   1 read   •   …   •   0 errors          0.12 s  Details │
└──────────────────────────────────────────────────────────────────────────────────────────┘
```

### Global style and geometry

- Title `TextSearchV2`. Width 1320, height 830, minimum 1020 × 570, centered on screen. Clamp requested starting dimensions individually to SystemParameters.WorkArea. Enable layout rounding. White window and root DockPanel. Segoe UI 13, text `#1C3049`. Define application brushes Line `#D7DFE8`, Dim `#506279`, Accent `#1261C8`.
- Default button template is a one-unit border with corner radius 5 around centered content recognizing access keys. White background, text `#24374F`, Line border, padding 12,5, minimum height 30, hand cursor. Hover sets border `#5992D6` and surface opacity 0.82. Keyboard focus border `#0867DE`. Pressed opacity 0.65, disabled 0.48. `Primary` derives from the default with Accent fill and border, white semibold text. `Flat` derives from default with transparent background and border and padding 9,4.
- TextBoxes use padding 7,3, border `#BBC9D9`, minimum height 29. ComboBoxes use padding 7,4 and minimum height 29. Center content vertically. Center CheckBoxes and their content vertically. Field labels are semibold and vertically centered. Icon font is Segoe MDL2 Assets, size 14 with right margin 7 unless overridden.
- Dock the toolbar top, criteria top, status bottom, then let the two-pane workspace fill the remainder. Toolbar and status backgrounds `#F3F7FC`. One-unit Line separators.

### Toolbar and criteria

Toolbar padding 17,8. On the left draw a 30 × 30 Accent tile with corner radius 7 and white magnifier. Use stroke width 2, circular lens radius 6 centered at (11,11), handle from (15,15) to (20,20) with rounded end and top-left inset 2. Leave 10 units then render adjacent semibold size-17 runs `TextSearch` in body color and `V2` in Accent with no intervening space. Right-aligned horizontal flat buttons in order History (U+E81C), Favorites (U+E734), Settings (U+E713), Help (text only). Help tooltip `Search syntax and shortcuts (F1)`.

Criteria border padding 18,10,18,11. Outer grid has flexible left column and 145-unit action column. Name the left grid `Criteria`. Four 36-unit rows, five columns of widths 115, remaining width, 146, 118, 121. All fields are single-line. Center vertically. The identifiers below are WPF names and must match exactly.

| Row label | Flexible edit box | Column 3 | Column 4 | Column 5 |
| --- | --- | --- | --- | --- |
| File name | `Names` | `NameMode` ComboBox | `NameCase` Match case | Reset criteria |
| Containing text | `ContentTerm` | `ContentMode` ComboBox | `ContentCase` Match case | `Scope` ComboBox |
| Look in | `Roots` | Browse folders… | `Recursive` Include subfolders, span two | continued |
| Exclude folders | `Exclusions` | Saved filters ▾ | `FirstMatch` Stop after first match, span two | continued |

Column 3 has left margin 8. Checkboxes have left margin 11. Reset criteria is a left-aligned flat Accent button with left margin 4. Use the mode labels and indices from section 3. Scope items are `Whole file` then `Same line`. Collapse the entire control except when ContentMode index is 3. Guard against initialization events before Scope exists. Preserve the hidden scope selection when modes change. Apply and read all eleven fields, adding 1 to the content index on read and subtracting 1 on load. FirstMatch defaults to checked. Disable it for Boolean content without changing its saved state. Guard against early initialization. Tooltip `Show 1+ per matching file. Later binary data may go undetected. Boolean searches and previews always scan fully.`

Field tooltips in row order are `Example: *.cs;*.xaml;!*.g.cs`, `Leave blank for a filename-only search`, `Separate folders with semicolons` and `Folder names or paths, separated by semicolons. Example: .git;bin;obj;build*`. Scope tooltip is `Boolean scope`.

Use local WPF tab navigation on the Criteria grid. Assign TabIndex 0–13 in column order, top to bottom within each column. The sequence is Names → ContentTerm → Roots → Exclusions → NameMode → ContentMode → Browse folders… → Saved filters → NameCase → ContentCase → Recursive → FirstMatch → Reset criteria → Scope. Skip disabled or collapsed controls. Tab leaves the grid for Search, and Shift+Tab follows the reverse order. Preserve the startup focus rule in section 9 and normal navigation outside the grid.

In the right column, stack controls vertically with outer margin 16,3,0,0. First `Start` is a Primary button labeled Search, magnifier U+E721, height 35, tooltip `Start search (Enter or F5)`. Then `Pause`, `Stop` and `WorkerInfo` each separated by 6 units. Stop tooltip `Cancel search (Esc)`. WorkerInfo is centered, size 12 Dim with singular `1 worker` or plural `2 workers` etc.

### Workspace and status

Use column widths 46-star, 5, 54-star with minimum pane widths 320 and 460. The central GridSplitter fills its column, color `#DFE6EF`, drag preview enabled. Both pane headers are 45 high with `#F7F9FC` backgrounds and bottom Line border. Titles are size 14 semibold.

**Left pane.** Header padding 13,6, `ResultsTitle` on the left initially Results, flat `Copy` button labeled Copy path at the right. Below place `Results` DataGrid and overlay `EmptyResults` in the same grid.

| Column header | Binding | Width and cell behavior |
| --- | --- | --- |
| Name | Name | 2-star, minimum 90, character ellipsis, full Path tooltip |
| Location | Folder | 3-star, minimum 95, character ellipsis, full Path tooltip |
| Hits | HitsDisplay | 68, sort numerically by Hits, null is blank |

Use read-only, single full-row selection, column headers only, manual columns, row virtualization, no add-row, no grid lines or outer border. Allow normal WPF column sorting. White background with alternating `#F7F9FC`, row height 29. Header cells white, Dim semibold, padding 10,6, one-unit bottom and right borders. Body cells vertically centered with padding 10,0, no border, foreground `#23384F`. Selected cells `#D8EAFF` with foreground `#074698`. Context menu order is Open in external editor, Show in Explorer, Copy full path.

Center the non-interactive empty overlay. Stack magnifier U+E721 size 28 in `#6587B0`, `EmptyTitle` size 17 semibold with margin 0,12,0,5, then `EmptyHint` in Dim. Initial copy is `Search your files` and `Choose a folder and press Enter to begin.`

**Right pane.** Header padding 12,6,9,6. Left-to-right order is `FileTitle` initially Preview with character ellipsis, `HitInfo` Dim with margin 6,0,10,0, `Prev` labeled ↑, `Next` labeled ↓, `OpenEditor` labeled Open in editor ↗. Dock the last four to the right. Arrows use font size 15, padding 9,1, separation 4. Editor button left margin 9. Tooltips are `Previous match (Shift+F3)`, `Next match (F3)` and `Open at the current line (Ctrl+Enter)`. Below the header dock a collapsed notice `Notice` at the bottom, wrapping, background `#FFF5D6` and padding 10,6.

Fill the middle with an AvalonEdit TextEditor named `Viewer`, read-only, line numbers visible, Consolas 14, padding 6,8, auto horizontal and vertical scrollbars, no word wrap. Disable clickable web and email links. A vertically centered, noninteractive white overlay `EmptyViewer` shows centered U+E943 size 30 in `#6587B0` and `PreviewHint` in Dim with top margin 12, initially `Select a file to preview its contents.`

**Footer.** Top Line border, padding 14,3. From left to right show an 8 × 8 `StatusLight` ellipse initially `#8194A9` with margin 2,0,9,0, `Status` initially Ready with character ellipsis, right-aligned Dim `Elapsed` with horizontal margin 12 and a flat Accent `Details` button. Initially the time and hit count are blank. Pause, Stop, Details, Copy, Prev, Next and OpenEditor are disabled.

## 9. Window behavior

### Initialization and input

Load preferences using the specified file, set the two item lists, apply the most recent query or defaults, bind Results to one ObservableCollection of Result, attach one HitColorizer to the viewer’s TextView line transformers, wire a DispatcherTimer and display the worker count. On Loaded focus Roots if its string is empty, otherwise ContentTerm. Settings changes affect the next search.

Handle shortcuts at window PreviewKeyDown. Mark handled only when recognized. In priority order:

| Input | Action |
| --- | --- |
| F3, with Shift for reverse | Next or previous occurrence. No hits is harmless. |
| Esc during active run | Stop, even while paused. |
| Ctrl+Enter with exactly Control | Open editor at current caret. |
| F1 | Search help. |
| F5 or Enter when a criteria TextBox is focused | F5 starts from anywhere. Enter starts from a criteria text field only. Ignore a second start during a run. |

Browse folders opens a multiselect OpenFolderDialog titled `Choose one or more search folders`. Initialize to the first split root if it is an existing directory. On OK replace Roots with the selection joined by semicolon and space. Reset criteria applies a new default Query. It leaves history, current results, preview and the captured run untouched. Loading a history item or favorite changes criteria only. Editing fields after a run must never change which expression the old results use for previews.

### Search lifecycle

| Event | Exact effects |
| --- | --- |
| Search requested | Read criteria and construct a candidate SearchRun. Show the error and return without disturbing existing results on failure. Only after success dispose the old run, install the candidate, remember it and save preferences. |
| Start | Clear rows and selection. Show EmptyResults with `Searching…` and `Results appear as files are found.` State Searching. Disable Criteria and Start, enable Pause, Stop and Details, reset Pause label and use DodgerBlue status. Start a new stopwatch and result channel, start the timer, flush once and await execution. |
| Timer tick | On the UI thread, try to dequeue up to 500 items per tick without blocking. Add them to the observable collection, collapse EmptyResults once nonempty, update the counter, status, tooltip and elapsed time. Users may select results during search. |
| Pause | Reset the gate. State Paused, button Resume. Flush immediately. Keep timer and clock running. Already queued results can appear. |
| Resume | Signal the gate. State Searching, button Pause. Flush. |
| Stop | Disable Pause and Stop, set Stopping, cancel and flush. Keep completed rows. No thread abort. |
| Tasks done | Drain all pending rows in batches, yielding at dispatcher Background priority between batches. Use Stopped if cancelled, otherwise Completed. Unexpected exceptions set Failed and alert unless closing. |
| Finalize | Stop timer and clock. Re-enable Criteria and Start. Disable Pause and Stop, restore Pause label, keep Details enabled. SeaGreen status for clean completion, DarkOrange for errors or any other terminal state. Flush. If rows exist and there is no selection, select index 0. |
| Close | Set closing flag, stop timer, cancel preview. Cancel an active run and dispose after its tasks settle. Dispose an idle run immediately. Avoid late window updates. |

On completion with no rows show `No matching files` for Completed, otherwise show the terminal state. The hint is `Check your criteria or search another folder.` or, when there were errors or cloud skips, `Some items were unavailable. See Details.`

After a flush, title is `Results   {row count}`. Use N0 for all counters and N2 then ` s` for stopwatch total seconds. Status doubles as its own full tooltip. Use three spaces around each bullet. Example for the diagnostic fixture:

```text
Completed   •   4 checked   •   3 read   •   0 cloud skipped   •   1 binary / unsupported   •   1 excluded folders   •   0 links skipped   •   0 errors
```

### Selection, navigation and highlighting

1. On selection change cancel the previous preview using its own cancellation source. Enable Copy if a row exists. Disable OpenEditor until local availability is confirmed. Disable both arrows, clear the notice and HitInfo, reset active index to −1, clear hits, coloring, syntax definition and text. Show filename and full path tooltip, or Preview with no row. Show the overlay with `Loading…` or the original selection hint.
2. If there is a row, capture its path, the run's matcher and effective SameLine. Run section 5 preview loading on a background task. Check the specific request's token before applying the result. An old request cannot overwrite newer text or clear a newer request's cancellation source. Ignore cancellation. On other current-request errors show `Preview unavailable` and the exception message in Notice.
3. On success collapse EmptyViewer and show Notice only if nonempty. If availability is OnlineOnly or Link, stop with the viewer empty and navigation and editor disabled. For Local enable OpenEditor and install the hit lookup. Use AvalonEdit HighlightingManager's extension lookup with the lowercased extension including its dot. Unknown extensions use plain text. Assign text, scroll home and, when hits exist, enable the two arrows and call Next once. Otherwise leave HitInfo blank for a filename-only run or display `0 hits` for a content query.
4. For modular navigation the new index equals (old index + direction + count) modulo count. Direction is +1 or −1. Set Active, set the caret offset via the document’s one-based line and column conversion, redraw the text view and scroll to that position. Display `1 / 2` etc. with N0 formatting. A manual caret move changes editor launch position but does not reset the current hit index.
5. For each visible document line, shade the active hit’s full nonempty line LemonChiffon. Paint hit ranges from line offset plus column minus one, excluding the end offset. Use black foreground and Aquamarine on the active hit, Gold on the rest. Ignore zero-length and out-of-bounds spans for painting. Zero-width hits still participate in navigation. Preserve syntax coloring outside hit ranges.
6. Route double-clicks only from actual DataGrid rows to the editor action. A header double-click must not launch the editor. Use section 7 for file actions.

## 10. Menus and dialogs

Build history, favorites and filter menus on demand, placed below the invoking button. Render dynamic labels in a TextBlock with maximum width 620, character ellipsis and full tooltip. Preserve literal underscores. Retain all menu items in dictionary order or history order as appropriate.

- **History** lists newest first using `{Names}   {Content}   —   {Roots}`. Applying a query is disabled while searching. Show a separator if nonempty, then Clear history enabled only when nonempty. Clear the list and save immediately. Current fields and results stay as they are.
- **Favorites** starts with `Save current favorite…`, saving all eleven criteria. **Saved filters** starts with `Save current filter…`, saving only the raw Exclusions field. Disable these save actions while active and disable saving a blank filter. A favorite can be saved without search validation. If entries exist, follow with a separator, individual apply items, a separator and a `Remove…` submenu with one action per key. Applying a filter replaces the exclusion field. Show the stored value as tooltip. Removal saves immediately. Do not disable the entire toolbar during a run.
- **Save favorite / Save filter** uses an owned 400-wide dialog, Name label and initially focused 80-character input. Trim the key. Reject blank with `Enter a name.` If the key exists, show Yes/No prompt `Replace “{key}”?` titled Confirm. No leaves the dialog open. Yes replaces the entry and saves.

**Dialog style.** White, owner centered, no taskbar entry, fixed width, size height to content, no resizing, main foreground, font size 13. Stack content with margin 20,12,20,18. Semibold wrapping labels have margin 0,9,0,6. Right-align the button row with top margin 16. Cancel is the cancel action. Save is Primary, default, minimum width 80, left margin 8. Keep the dialog open on validation errors with a message titled like the dialog.

**Settings** is 570 wide. Present these fields and validation in order.

| Field | UI and validation |
| --- | --- |
| Concurrent file-search workers (1–64) | Left-aligned 68-wide input, at most 2 characters. Helper text `Applies to the next search. Windows schedules the workers.` Require integer 1–64 or show `Enter a worker count from 1 to 64.` |
| External editor executable | Path input and Browse… with an EXE file picker. Trim whitespace then enclosing double quotes. Allow empty. Otherwise require an existing file ending in .exe case-insensitively, or show `Select a valid editor .exe file.` |
| Arguments | Single-line input. Must contain literal `{file}`, otherwise `Include {file} in the arguments.` Keep the original template unchanged. |

Show these three example templates below the arguments, using Dim text at line height 20. On successful Save update workers, executable, arguments and WorkerInfo and persist. Cancelling discards changes.

```text
VS Code     --goto "{file}:{line}:{column}"
Notepad++     -n{line} -c{column} "{file}"
Other editors     "{file}"
```

**Search details** and **Search help** use 680-wide information dialogs. Show a wrapping, selectable, read-only borderless TextBox with automatic vertical scroll, maximum height the smaller of 550 and 65% of work area height. Right-align a Close cancel button at least 84 wide.

Details takes a snapshot of Status followed by Look in, File name with NameMode enum in parentheses, Containing text with ContentMode enum in parentheses and Exclude folders from the captured run. Then show `Cloud files skipped during content search: {CloudSkipped}` using N0 formatting. Follow with `Online-only files can match by name. Content search, preview and editor launch require local data. Listing synced folders can retrieve names and metadata. Junctions and symbolic links are skipped. Binary or unsupported content is skipped only when searching text.` For FirstOnly replace the final binary sentence with `First match per file (1+). Later binary data may go undetected.` Finish with `Errors (first 100)` and one detail per line, or `None`. The counter can exceed 100.

Use the following visible help copy, retaining line breaks between groups.

```text
FILE NAME
*.cs;*.xaml;!*.g.cs    Include C# and XAML files except generated C#.
Wildcards match the full name. * matches any sequence and ? matches one character. Prefix an exclusion with ! or NOT: in each mask.

CONTAINING TEXT
Leave blank for filename-only searches. Plain text matches substrings, Whole word uses word boundaries, and .NET regex runs on each line.
Stop after first match shows 1+ per file and can miss later binary data. Uncheck for exact counts. Boolean searches and previews always scan fully.
Boolean example    ("invalid operation" OR exception) AND NOT debug
Operators are uppercase. Adjacent terms imply AND. Whole file permits terms on different lines. Same line requires the complete expression on a line. Negative-only matches may have zero hits.

LOCATIONS AND EXCLUSIONS
Separate search roots and excluded folder patterns with semicolons.
.git;bin;obj;build*    Skip matching folders at any level, case-insensitively.
*onedrive*;*one drive*;*one - drive*    Skip folder paths containing these names.
Saved filters store the exclusion field. Favorites store all criteria.

CLOUD FILES
Online-only files can match by name. Content search, preview and Open in editor require a local copy.
The cloud skipped count covers content searches only. Listing synced folders can retrieve metadata.

KEYBOARD
Enter or F5    Search                 Esc    Stop
F3 / Shift+F3    Next / previous hit
Ctrl+Enter    Open in editor at the caret
Double-click a result to open it. Right-click for file actions.
```

## 11. Acceptance tests to generate in chat

**Copilot generates the five test files only.** The actions below are behavior to encode in NUnit fixtures for a future user-initiated test run. Never perform these actions while answering. The counts are design requirements. Discovered, passed, failed and skipped totals remain unknown until the user supplies results.

Recreate **116 NUnit cases in 62 test methods**. Use one sealed partial SearchTests fixture split across four files and one WindowTests fixture. Count each parameter row as a case. Keep extra tests separate when reporting totals. All fixture files are synthetic. Never use a real repository, live sync account, installed editor, user settings, clipboard contents or screen coordinates as test inputs.

| Test file | Methods | Cases |
| --- | ---: | ---: |
| SearchTests.cs | 26 | 45 |
| BoundaryTests.cs | 15 | 39 |
| TraversalTests.cs | 12 | 14 |
| DifferentialTests.cs | 1 | 6 |
| WindowTests.cs | 8 | 12 |

Apply one setup and teardown per non-window case across all four partial files. Resolve every fixture path to a normalized absolute Windows path under its unique temporary root. Use a worker parameter defaulting to two and an expected error count defaulting to zero in the shared search helper. Bound waits to detect hangs, cancel stalled runs and await cleanup. Timeouts here are deadlock guards. Do not assert a minimum search speed.

Use `SearchTests.cs` for the first 45 cases. Each case creates a fresh temporary directory with prefix `TextSearchV2Tests-`. Write UTF-8 without BOM unless specified, creating parents. Release handles and delete only the fixture's own temporary folder in teardown. The shared search helper uses two workers, a thread-safe result bag, awaits completion, asserts zero errors unless explicitly testing one, and sorts by Name for comparison. The UI itself does not presort.

In this section `\n`, `\r` and `\0` in **file contents** mean actual LF, CR and NUL. In regex patterns preserve backslashes. Hit triples use (line, column, length).

### Parameterized cases

Use one NUnit TestCase per table row. Call Expression.IsMatch with case sensitivity off. InvalidBoolean constructs a Boolean expression and expects ArgumentException.

| Method | Expression | Candidate | Expected |
| --- | --- | --- | --- |
| Masks | `!*.txt` | `code.cs` | true |
| Masks | `NOT:*.txt;!*.cs` | `code.cs` | false |
| Masks | `?.cs` | `a.cs` | true |
| Masks | `*.cs` | `a.cs.bak` | false |
| WordBoundary | `fish` | `selfish` | false |
| WordBoundary | `fish` | `a fish!` | true |
| WordBoundary | `a.b` | `a.b` | true |
| WordBoundary | `a.b` | `aab` | false |
| BooleanParsing | `cat OR dog AND bird` | `cat` | true |
| BooleanParsing | `cat OR dog AND bird` | `dog` | false |
| BooleanParsing | `cat NOT dog` | `cat` | true |
| BooleanParsing | `(cat OR dog) AND NOT bird` | `dog bird` | false |
| BooleanParsing | `NOT NOT cat` | `cat` | true |
| BooleanParsing | `"red fox" dog` | `dog RED FOX` | true |
| BooleanParsing | `"AND"` | `AND` | true |
| InvalidBoolean | `dog OR` | — | throws |
| InvalidBoolean | `(cat` | — | throws |
| InvalidBoolean | `cat)` | — | throws |
| InvalidBoolean | `AND cat` | — | throws |
| InvalidBoolean | `"cat` | — | throws |
| InvalidBoolean | `()` | — | throws |

### Search scenarios

**ScreenshotWorkflow.** Set StopAfterFirstMatch to false. Create these four files, then search the fixture root with `*.cs` and `exception`.

| Relative path | Exact content |
| --- | --- |
| `Main.cs` | `throw new InvalidOperationException();\r\n// Exception and exception\n` |
| `sub\Test.cs` | `exception` |
| `Other.txt` | `exception` |
| `Old.cs.bak` | `exception` |

Expect precisely Main.cs with 3 hits and sub\Test.cs with 1. Build expected absolute paths by combining each segment separately on Windows. Independently change one setting at a time from the original query. Whole word content totals 3, case-sensitive plain text totals 2, recursion off yields 1 file. Preview Main.cs with the original plain-text expression. Expect exactly (1,27,9), (2,4,9), (2,18,9).

**FirstMatchAndFullPreview (3 cases).** Write a.cs with `target TARGET\ntarget`, b.cs with `no matches`, c.cs with `TARGET`. Use `*.cs`, case-insensitive. Test Plain text and Whole word with `target`, then Regex with `tar\wet`. Default row displays are `1+` and `1+`. With the checkbox cleared expect 3 and 1. Preview a.cs must always navigate three hits.

**StopsBeforeLaterBinaryBlock.** Write `match\n`, 16,384 lowercase a characters, then a NUL. Search for match. Expect `1+` with the default and no result in exact mode. Preview has no hits. Filename-only displays blank Hits.

**WorkerStateIsIsolatedBetweenFiles.** Pass three explicit file roots, in order, to one worker. Contents are `alpha\nalpha\nbeta`, `beta`, and `alpha beta\nforbidden`. Whole-file Boolean `alpha AND beta NOT forbidden` returns only the first with exactly 3 hits, no errors. Preview it with Same line and `alpha AND beta` and expect no hits.

**FolderSubstringAndExactExclusions.** Put src/file.cs beneath each of OneDrive - Company, my ONE DRIVE, One - Drive, bin and binary. Exclude `bin;*onedrive*;*one drive*;*one - drive*`. Only binary survives. A search rooted at OneDrive - Company’s src subfolder also returns nothing.

**SimpleMasksMatchRegexSemantics.** Compare simple and fallback filename matching with anchored wildcard regexes in both case modes. Cover all-star, prefix, suffix, contains, literal, internal star, question marks, accented characters, Kelvin sign and LF.

**FirstMatchPreferencesAndLegacyQueries.** Deserialize a history item and a favorite missing StopAfterFirstMatch. Both default to true. Save and reload a distinct unchecked version in both lists. History keeps both values, newest first.

**RootsNamesAndSubtrees.** Put `x` in each of `a\abc.cs`, `a\foo.g.cs`, `a\obj\src\foo.cs`, `b\hello.xml`, `b\binary\X.xml`, `b\special\A.CS`. Search absolute roots for a, b and a\obj, joined with semicolons. Use `*.cs;*.xml;!*.g.cs`, no content, and `obj;bin*;b\special` exclusions. Expect abc.cs and hello.xml only. With roots changed to the fixture root and its a child and exclusions cleared, expect 5. With original roots, no exclusions and name case enabled, expect 4.

**FileVsLineAndNegativeHits.** One.cs contains `alpha\nbeta\n` and Two.cs contains `alpha beta\nzeta`. Use Boolean content `alpha AND beta`. Whole file returns both. Same line returns only Two.cs. Whole-file `NOT zeta` returns One.cs with zero hits. `alpha OR alpha` totals two hits. Preview Two.cs with `alpha NOT beta` in Same line mode and expect no hits.

**FilenameOnlyIncludesBinary.** Create bad.cs containing `text\0binary`, empty extensionless file `empty` and good.cs containing `text`. No content yields all 3. Content `text` yields only good.cs. Filename Boolean `good AND cs` returns one.

**EncodingsAndRegex.** Create four files named by decimal encoding code page plus `.txt` using BOM-emitting UTF-8, UTF-16LE, UTF-16BE and UTF-32LE. Each contains `A\rB\nC\r\ncafé 123`. Use filename regex `^\d+\.txt$` and content regex `café\s+\d+`. Expect 4 results and exactly one preview hit on line 4 in each. Constructing regex `[` throws RegexParseException.

**PauseResumeAndCancel.** Create ten numbered text files containing `hit`. Use one worker and content `hit`. Pause before executing. The callback pauses immediately, increments a thread-safe count and signals a completion source with asynchronous continuations. After 70 ms paused expect zero callbacks. Resume and wait up to 5 seconds for the first callback. Cancel while paused and await completion within 5 seconds. Total callbacks must be 1.

**LimitsWorkersAndHandlesBackpressure.** Create 540 numbered text files containing `x`. Search content `x` with two workers. In the callback increment a shared in-flight counter under a lock, update the peak, yield asynchronously and decrement under the lock. Require completion within 15 seconds, peak between 1 and 2 inclusive, Found 540. This crosses the path queue capacity.

**LineBoundariesAndLongLinesMatchThePreview.** Build lines.cs from 8,191 lowercase a characters, then `\r\nhere\n`, then 24,576 lowercase a characters, then `here\rhere`. Search `here` in exact mode (checkbox off). Require a count of 3 and preview triples (2,1,4), (3,24577,4), (4,1,4). This puts CR at the end of the first decoded block.

**CountAllMatchesWhenNavigationIsLimited.** Write 50,003 lowercase a characters to many.txt. Search `a` in exact mode (checkbox off). The row reports 50,003 hits. Preview has 50,000 positions and a nonempty notice.

**LockedFileIsReportedAndSearchContinues.** Both locked.txt and available.txt contain `target`. Hold locked.txt open with read/write access and FileShare.None during a two-worker content search for `target`. Require Errors 1, one issue containing `locked.txt` and Found 1.

**LargeFileSearchedWithoutFullPreview.** Write 8,388,608 ASCII lowercase a characters followed by `\nmarker` to large.txt. Searching `marker` yields one hit. Preview even with no matcher returns a notice containing `8 MB`.

**CallerCanAbortWhenOutputIsBlocked.** Create one.cs containing `content`. Run a two-worker filename-only search. In the callback signal entry and await an infinite delay using the supplied token. Wait up to 5 seconds for entry, cancel and require execution to finish within 5 seconds with Cancelled true.

**PerUserPreferencesRoundTrip.** Use a nonexistent `sub\prefs.json` beneath the fixture. Default workers must be 2. Remember 23 queries with the same root and Names equal to strings 0 through 22. Remember 8 again. Save filter `code` with value `.git;obj` and favorite `source` with the same root, `*.cs`, `hello` and `.git;obj`. Set Workers to 4 and save. Reload and require 20 history entries, newest Names = 8, equal filters and favorites, and Workers 4. Temporarily set the editor to the test process executable, build the command without launching it for `C:\work dir\{line}.cs` at line 9 column 17, and assert the exact argument string `--goto "C:\work dir\{line}.cs:9:17"`. Clear history, save, reload and require empty history.

**WindowsCloudMetadata.** Test the actual Windows classifier with synthetic attributes. Offline and each recall flag block ordinary and cloud files. All 16 cloud tag variants permit directory listing even with RecallOnDataAccess. A cloud file with tag `0x9000201A` and Unpinned is local in this fixture. The base tag `0x9000001A` alone reports partial. Pinned plus Offline is blocked. Verify Link for file and directory reparse points with tags `0xA0000003`, `0xA000000C`, `0x9000001C` and zero.

**OfflineNamesRemainSearchableWithoutOpeningFiles.** Write local.cs, sub\online.cs and not-matched.txt containing needle. On this disposable Windows fixture only, mark online.cs Offline and hold it with FileShare.None. With `*.cs` and blank content require both CS rows, including the offline path with null Hits, zero reads, zero errors and zero CloudSkipped. With content `needle` require Checked 3, Scanned 1, Found 1, CloudSkipped 1 and zero errors, binary or link skips. Direct preview of the locked offline path must return an OnlineOnly notice, empty text and no hits. Release the lock and restore attributes in finally.

**ExplicitFileAndChangedAvailability.** Search an explicit single.cs containing needle. Verify a local hit. Set Offline on this synthetic file, then require preview and fresh path inspection to report OnlineOnly. Content search with one worker skips one, reads and finds zero, with no errors. Changing the name mask to `*.xml` yields no results. Restore normal attributes in finally, then check that preview again finds one hit and inspection returns Local.

### BoundaryTests.cs — 39 cases

Use the existing shared search helper. “Exact” clears StopAfterFirstMatch. Unqualified content searches use the default checked state. When comparing results from multiple files use complete normalized paths and disregard arrival order. Use explicit file roots in order and one worker whenever the next file must reuse the previous file's buffers.

| Test and cases | Fixture and required outcome |
| --- | --- |
| LiteralBoundaries (5) | Use triples of prefix length, term length and suffix length. Test (0,9,20), (19,9,0), (8183,9,0), (8187,9,20), (8191,8194,3). Prefix with lowercase a characters and suffix with z. The nine-character term is `exception`. The long term is b followed by 8,192 x characters then c. No final newline. Require one file with 1+ in fast mode, exactly one in exact mode, and exactly one preview hit at line 1, column prefix length plus one, spanning the term. |
| EmptyFileHasNoPhysicalLine (1) | An empty file fails literal x and regex `^$`. Whole-file Boolean NOT x qualifies with zero hits. |
| PhysicalLineLimit (2) | Write 16,777,216 and 16,777,217 characters in separate cases, using x characters and ending the line with `end`, then LF. Follow with a small file containing `end`. Exact search for end accepts both in the first case. In the second expect one error and only the small result. |
| WorkerDropsPartialLineAfterEarlyExitOrError (2) | Start with 8,194 lowercase a characters. Append b and LF for an early match with regex `ab`. A second file containing b alone must fail. In the other case append an exclamation mark instead. Combine `^(a+)+$` and `^b$` with regex alternation. Expect a timeout on the first file and a hit on the second. |
| WorkerRecoversFromReadFailure (1) | Search for prefixsuffix in exact mode across files containing prefix, an exclusively locked file, suffix, then prefixsuffix. Expect exactly one error and only the last file. |
| IndependentCaseSwitches (2) | Use lower.cs with target, mixed.cs with TARGET and upper.CS with target. For `*.cs` and target, name-only case sensitivity returns lower and mixed. Content-only case sensitivity returns lower and upper. |
| MasksDuringDiscovery (4) | Put ok in app.cs, LICENSE, lib.DLL and run.exe. Search for ok. Both `*;!*.dll;!*.exe` and `!*.dll;NOT:*.exe` return only app.cs and LICENSE. Star returns all four. Star-dot-star omits only LICENSE. |
| ExactPositions (4) | Require exactly two hits and check both line-1 preview positions. Regex `(?=a)` in aa gives columns 1 and 2 with length 0. Literal `a.b[0]+` repeated twice with a space gives 1 and 9 with length 7. Literal aa in aaaa gives 1 and 3 with length 2. Insensitive café in `😀CAFÉ café` gives 3 and 8 with length 4. |
| RegexTimeoutIsReportedPerFile (1) | With one worker use `^(a+)+$` on 256 lowercase a characters plus an exclamation mark, followed by a file containing aaa. Require exactly one issue naming the first file and one result naming the second. Use the production regex timeout. |
| FirstMatchAcrossLargeInputs (3) | Search needle after 24,576 x characters and LF, then in a separate case use 5,000 adjacent copies of needle. Require 1+ for each. A third file of 2,097,152 x characters alone has no match. |
| LateBooleanVeto (1) | Whole-file `alpha AND NOT beta` rejects alpha followed by LF, 24,576 x characters, LF and beta. A file with two lines of alpha yields exactly 2. |
| FirstAndExactReturnSameTextFiles (3) | Write cat cat, copycat, badger and CAT to separate files. Compare matching paths in fast and exact modes. Plain cat yields three files. Whole word cat and regex `\bcat\b` each yield two. Exact mode finds two hits in the first file. |
| InvalidSavedEntriesAreRejected (6) | Load otherwise default JSON with each defect separately. Test a null history entry, a null favorite, a history item with NameMode 99, a history item with ContentMode 0, a favorite with null Content and a filter with null value. Expect InvalidDataException for each. |
| InvalidWorkers (2) | For both 0 and 65 workers expect ArgumentException from SearchRun construction and InvalidDataException when reading preferences. |
| PreviewSizeLimit (2) | Use ASCII a characters without BOM at exactly 8,388,608 bytes and one byte above. Preview without a matcher returns all characters and no notice at the limit. Above it expect empty text and the 8 MB notice. |

### TraversalTests.cs — 14 cases

Use bounded synchronization around observable states. A 20-second guard per synchronization step is sufficient for the reference fixtures. Release blocked operations even when an assertion fails. Real link creation and extended paths depend on host support. Attempt each on a disposable local filesystem. If the OS denies the fixture or lacks the feature, explicitly skip that case with the reason. Do not elevate or change device policy. Once the fixture exists, failures in search or preview are test failures. Always run the synthetic metadata checks independently.

| Test and cases | Fixture and required outcome |
| --- | --- |
| WorkerCountsAgree (1) | In five directories distribute files numbered 1 to 100. File n has n lines containing find. Require every numeric count and identical sorted results from one and eight workers in exact mode. |
| ThousandsOfSmallFilesWithRepeatedNames (1) | Search 30 directories with the same 100 leaf names in each. Eight workers must return exactly the 3,000 expected full paths, each once. |
| CancelDuringLargeFileRead (1) | On a background thread scan four MiB of x followed by LF and end. Pass a closed pause gate directly to the file scanner. Wait until the thread blocks and verify the file is open using an exclusive-open probe. Cancel, require OperationCanceledException and join. An exclusive reopen must now succeed. |
| PauseResumeCycles (1) | Use a single worker and 12 matching files. In each of the first five callbacks pause and signal a semaphore. The controller waits for each signal, checks the paused state and expected count, then resumes. Expect 12 results without errors. |
| CancelWithFullPathQueue (1) | Use 540 files and one worker. Hold its first callback until cancellation. Wait until Checked reaches 514, meaning one active, 512 queued and the next write pending. Cancel and require completion with Cancelled true and Found zero. |
| DeletedBetweenEnumerationAndRead (1) | Three explicit matching paths, one worker. During callback one wait for Checked 3 and delete file two. Expect results one and three, two reads, and one availability error naming path two. |
| OfflineFileNeverOpened (2) | With StopAfterFirstMatch off and on, mark a temporary file Offline and hold FileShare.None. Expect 1 CloudSkipped, no emission, zero reads and zero errors. Restore attributes in finally. |
| AvailabilityLookupFailureAbortsReadAndPreview (1) | Use a nonexistent path. Both direct file scan and preview must fail with an IOException containing `Cannot verify file availability`. This tests the metadata failure path without a live sync provider. |
| DirectoryJunctionIsNotTraversed (2) | In a temporary root containing source.cs create child/back as a directory junction to its parent root. Test the ordinary root and the junction itself as a root. Require one link skipped and no errors in both cases. Find source.cs exactly once in the former and nothing in the latter. Remove the junction itself before cleanup. |
| SymbolicFileLinkBlocked (1) | Make link.cs point to a local extensionless target. A filename-only search finds the link. A content search restricted to CS files reports one link, no reads, matches or errors. Preview must return Link. Remove the link itself in finally. |
| HiddenAndSystemEntries (1) | Find both a hidden CS file and a system CS file inside a hidden child directory. |
| LongWindowsPath (1) | Use two 128-character directory names and a CS filename. Confirm a path longer than 260 characters, then require matching search and preview. |

### DifferentialTests.cs — 6 cases

Use one parameterized CompareWithIndependentReader method. Derive expected results by reading the known fixture files separately with File.ReadAllLines. Never use application discovery, expression parsing, line splitting, matching or counting to generate expected results. The reference may use the public Hit data record. Only generate valid text. A late binary marker intentionally produces different behavior between fast and exact modes.

| Seed | Mode | Match case |
| ---: | --- | --- |
| 173 | Plain text | Off |
| 817 | Plain text | On |
| 271 | Whole word | Off |
| 613 | Whole word | On |
| 359 | Regex | Off |
| 941 | Regex | On |

For each seed initialize one seeded System.Random. Use the following construction order to reproduce failures.

1. Write 32 CS files numbered 0–31 distributed among directories d0, d1 and d2 by index modulo three. Cycle encodings by index through UTF-8 without BOM, UTF-8 with BOM, UTF-16 LE, UTF-16 BE and UTF-32 LE. File 0 contains 8,188 spaces then `exception\r\nexception`. File 1 has no decoded characters.
2. For each remaining file draw a line count with Next(2,16). For each line, if Next(5) equals zero prepend Next(8180,8205) spaces, otherwise prepend Next(60) spaces. Draw a token count with Next(1,8). For each token choose uniformly in order from café, CAFÉ, 😀, カナ, _exception, exception, EXCEPTION, exceptional, a single space, and empty string. After each non-final line and also the final line of even-index files, choose a delimiter with Next(3) mapped to CR, LF, CRLF respectively. Add a nonmatching-extension decoy skip.txt containing exception.
3. Plain text uses successive string IndexOf searches for exception with ordinal comparison matching the case setting. Advance by the term length. Whole word uses independent regex `\bexception\b` and Regex uses `exc[eE]ption|café`. Use invariant culture, the requested case setting and ordinary Regex.Matches. Collect one-based line and UTF-16 column plus match length. Compare full decoded text and every ordered preview hit for each file, including misses.
4. Build the expected path-to-count dictionary from files with at least one reference hit. Run the CS wildcard query with one and eight workers, each with fast search on and off. Compare full path multisets, each numeric count (one for fast, reference count for exact) and FirstOnly. Include seed, file, worker count and mode in discrepancy messages as applicable.

### Additional real-window checks — 11 cases

Use one STA, SingleThreaded, NonParallelizable WindowTests fixture for these eleven cases and the original visual case below. Create and initialize App once with explicit shutdown. Each case gets a fresh temporary folder, isolated preferences, an independent window and its own dispatcher synchronization context. Close that window, restore the prior context and delete its fixture after each case. Shut down the application once after the whole fixture. Pump the dispatcher with bounded waits of up to 20 seconds. Do not click into a real external application.

- **SearchTabOrder (2).** Show the window in Plain text and Boolean modes in separate cases. Start at Names. Use WPF MoveFocus with Next through Search and Previous back to Names, checking actual keyboard focus after every step against section 8. Skip Scope in Plain text and FirstMatch in Boolean.
- **ResetRestoresFirstMatch (1).** Uncheck FirstMatch and activate the real Reset criteria button. Require it checked again.
- **DamagedSettingsUseDefaults (3).** Start with a lone opening brace, a history list with a null entry and a history item with NameMode 99 in separate tests. Each must show the load warning, two workers, filename mode zero and checked FirstMatch. Confirm opening did not rewrite the file.
- **NewSearchAfterStopHasNoStaleRows (1).** Search 100 files containing old, immediately Stop and await Stopped. Search for new. Only new.cs remains and its preview reads new.
- **RapidSelectionsKeepLastPreview (1).** Search needle in two CS files. One contains 524,288 x characters, LF and needle. The second contains needle final. Alternate selections five times, finishing on the second. After dispatcher processing require its filename, exact text and 1 / 1 hit indicator.
- **ReselectAfterFileChange (2).** Clear selection after previewing a matching file. Delete the file or replace its contents with changed, then reselect. For deletion expect Preview unavailable, blank viewer and disabled editor. For replacement expect changed text and the no-longer-matches notice. Disable navigation in both cases.
- **ResultsExceedUiChannelCapacity (1).** Search 2,100 distinct CS files containing ok with content blank. Wait for completion and automatic preview, then compare the exact multiset of all names with the input list.

### RealWindowSearchAndNavigation

Use the same WindowTests fixture for this twelfth case. It is also the visual acceptance fixture.

1. Create a fresh temporary folder with prefix `TextSearchV2Window-`. Use the shared App. Save the previous synchronization context and install a DispatcherSynchronizationContext for the app's dispatcher **before raising any async click**. Save temporary preferences with an empty editor path to `prefs.json` in that folder and instantiate MainWindow with this settings path. Do not run a second startup window.
2. Set manual positioning, left and top −10000, width 1080, height 660, no taskbar entry and no activation. Show the window. Write Other.txt containing `exception` and MessageWindow.cs with the following lines, LF endings and one final LF. The line numbers in the left column are annotations. Omit them and the separating space when writing the fixture. Lines 2 and 9 are empty.

```text
01 using System;
02
03 public class MessageWindow
04 {
05     public void Open()
06     {
07         throw new InvalidOperationException();
08     }
09
10     // Another exception
11 }
```

3. Resolve named controls via FindName. Set Roots to the fixture path, Names to `*.cs` and ContentTerm to `exception`. Raise the Start button’s routed Click event. Pump the dispatcher to ApplicationIdle and sleep about 10 ms between checks. Allow at most 20 seconds for **both** Start and Next to be enabled. A plain blocking wait can deadlock UI continuations.
4. Verify FirstMatch starts checked and exactly one Results row displays `1+`. HitInfo reads `1 / 2`, Viewer is read-only, its syntax definition is non-null and the caret is on line 7. Click Next twice, observing 10 then 7. Click Prev twice, observing 10 then 7. On failure include Notice text.
5. Update the layout. If environment variable `TEXTSEARCH_TEST_IMAGE` is set, render the actual client content at its actual width and height to a 96-DPI Pbgra32 RenderTargetBitmap, then PNG-encode to that path. Expect a selected pale-blue row, left Location and Hits columns, right line 7 lightly shaded, embedded Exception in green and line 10’s lowercase exception in gold. Current filename MessageWindow.cs, hit indicator 1 / 2, status Completed. Do not compare elapsed time or the temporary directory name.
6. After the optional image capture, switch to Boolean and verify the checkbox disables. Return to Plain text, clear the re-enabled checkbox and rerun. Require 2 exact hits, working navigation and the unchecked value in saved history. Check it again. Then mark the synthetic MessageWindow.cs Offline. Verify fresh inspection reports OnlineOnly. Raise the OpenEditor click from the previously local selection and require a notice and disabled editor. Clear content and search again. Wait for auto-preview to settle. The one matching row remains with an empty viewer, Online-only notice, disabled editor and Next, and `0 cloud skipped`. Restore the content query and search. Expect no rows and `1 cloud skipped`. Restore normal attributes in finally, rerun and require editor and navigation enabled and Notice collapsed. Use the same dispatcher wait with a timeout for every search.
7. Use the per-test cleanup described above. Do not run external editor, Explorer or clipboard actions in this fixture.

## 12. Manual build and packaging for the user

**Only the user performs these steps.** Copilot may describe them in the guide and interpret user-supplied errors. It must never invoke them. There is no requirement to execute anything to receive the next file.

### Visual Studio option for restore, build and tests

With files 01–19 saved, open the solution as described in section 2. If approved on your computer, restore NuGet packages from the solution context menu, select **Release**, then use **Build → Build Solution**. Open **Test → Test Explorer** and choose **Run All Tests** when ready. Check the discovered count and record actual outcomes, including reasons for skipped cases. Use the normal Windows desktop session for WPF tests. If a step is blocked, mark it unverified.

### Command Prompt alternative for the user

To check package sources, you can use `dotnet nuget list source`. No scripts are needed.

From the directory containing `TextSearchV2.slnx`, run each command separately in an approved terminal such as Windows Command Prompt. Check that each command succeeds before continuing.

```text
dotnet --list-sdks
dotnet --list-runtimes
dotnet sln .\TextSearchV2.slnx list
dotnet restore .\TextSearchV2.slnx
dotnet build .\TextSearchV2.slnx -c Release --no-restore
dotnet test .\Tests\Search.Tests.csproj -c Release --no-build --logger "console;verbosity=normal"
```

Check that the solution lists exactly Core, Desktop and Tests at the paths in section 2. After building Release, verify that `Desktop\bin\Release\net10.0-windows` contains `TextSearchV2.exe`, `TextSearchV2.dll` and `Search.Core.dll`. The solution build includes all three projects. Publish only Desktop.

For the optional screenshot in section 11, open a fresh Command Prompt in the solution directory after building. Enter `set "TEXTSEARCH_TEST_IMAGE=%CD%\Tests\bin\window.png"` before running the test command in that window. Close that window afterward to discard the temporary setting. If the desktop session is unavailable, report the UI test as unverified. A subset of the tests is not a complete pass.

### Publish the Windows x64 folder

Run this command directly from the same solution directory. Use a clean output directory so the release contains only the current build.

```text
dotnet publish Desktop/TextSearchV2.csproj -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -o artifacts/TextSearchV2-win-x64
```

After a successful publish, keep the entire self-contained output folder together. The executable must start at the caller's permission level without an installer or service.

### Assemble and verify the ZIP

1. Open `artifacts\TextSearchV2-win-x64\TextSearchV2.runtimeconfig.json` and `Desktop\obj\project.assets.json` in a text editor. Locate `runtimeOptions.includedFrameworks` in the first file and the `packageFolders` paths in the second. In File Explorer, create a `licenses` subfolder inside the published folder.
2. For every item in `runtimeOptions.includedFrameworks`, find the first existing folder under the package cache roots matching `{framework.name}.Runtime.win-x64\{framework.version}`. Use the published version. Expect the core and Windows desktop runtime packs. Report a missing runtime package as an error.
3. Copy the first matching LICENSE* file to `licenses\{framework.name}-LICENSE.txt`. If present, copy THIRD-PARTY-NOTICES.TXT to `licenses\{framework.name}-NOTICES.txt`. Copy the AvalonEdit notice below into `licenses\AvalonEdit-LICENSE.txt` and the new README.md into the published root.
4. In File Explorer, open `artifacts`, select the `TextSearchV2-win-x64` folder itself and use the ZIP compression action. Save `TextSearchV2-win-x64.zip` alongside the folder. The archive must contain `TextSearchV2-win-x64/TextSearchV2.exe` with the rest of the published files.
5. Extract the ZIP into an empty verification directory. Compare the extracted files and file count with the published folder. Check that `TextSearchV2.exe`, `TextSearchV2.dll`, `Search.Core.dll`, `ICSharpCode.AvalonEdit.dll`, `coreclr.dll`, `PresentationFramework.dll`, the runtime configuration, license files and README are present. Keep `Search.Core.dll` beside the executable. The ZIP should exclude test assemblies and test host files. Use an approved checksum utility to record the ZIP's SHA-256 if available. Report any checks you could not perform.

### Contents of files 20 and 21 for Copilot to return in chat

Supply these files separately following section 1. All commands in the guide are instructions for the user.

Write a user guide covering full extraction and startup, first search, first-match limits and exact counts, mask examples, matching and scope, shortcuts, settings file location and plaintext retention, history clearing, worker and preview limits, always-on cloud protection, cloud skip counts, folder metadata traffic, unsupported formats, error handling, editor templates, test and publish commands and the Core, Desktop and Tests responsibilities. Document the direct .NET CLI commands and File Explorer ZIP steps above. Include `dotnet run --project Desktop/TextSearchV2.csproj -c Release` for development. Note that a managed computer can restrict unsigned programs even if they request no elevation.

Use the following third-party notice as the contents of `AvalonEdit-LICENSE.txt`. The attribution URL is part of the notice. The build does not need to visit it.

```text
AvalonEdit 6.3.1.120
https://github.com/icsharpcode/AvalonEdit
MIT License

Copyright (c) 2000-2025 AlphaSierraPapa for the SharpDevelop Team

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### If a check fails

| Symptom | Check first |
| --- | --- |
| Duplicate entry point or duplicate window members | Check App.xaml startup and remove any manual Main or stray template class. Both MainWindow partial declarations must belong to Desktop. |
| Missing Query, SearchRun or Preferences | Confirm the Desktop → Core project reference and the explicit TextSearchV2 namespace in Core. Recheck shared properties and public visibility. |
| Packaged search library missing | Publish Desktop, then verify Search.Core.dll in both the output folder and the extracted ZIP. |
| The first content mode behaves like a wildcard | Content dropdown index 0 maps to enum 1. Filename index 0 maps to enum 0. Scope appears only at content index 3. |
| Scans stall after hundreds of files | Start consumers while traversal runs. Keep the result timer running while awaiting workers. Pass the cancellation token to every blocking queue or gate operation. |
| Whole-file AND misses a match split across lines | Store separate current-line and accumulated flags. Evaluate file acceptance after the final line. |
| Search and preview disagree about a stable file | First rule out a late binary marker by retrying in exact mode. Use one shared scanner. Check CRLF split across buffers, 1-based columns, duplicate term handling, polarity, and the 50,000-position cap. |
| UI test crashes on a cross-thread access or times out | Run on STA, install the dispatcher synchronization context before clicks and pump messages until both the run and asynchronous preview complete. |
| Editor launches at the wrong line | Read the caret at launch time, keep argument quotes and substitute the file path last. |
| Runtime pack or license missing during packaging | Match includedFrameworks names and versions against the restored packageFolders. Publish for win-x64 before packaging. |

## 13. Final review

### Copilot's static review in chat

After file 21, wait for `Next`. Then compare the available file text with the requirements. Report what you could inspect, discrepancies by path, and what remains unverified. If files have fallen out of context, name them and ask for the relevant text. Keep the review separate from any results the user supplies.

- Compare the 21 paths, namespaces, project references, package versions and file responsibilities with section 2. Check that WPF generates one entry point.
- Match shared signatures, settings defaults and JSON fields across Core, Desktop and the tests. Check XAML names against handlers and test lookups, including tab order and startup focus.
- Trace discovery, content reading, preview and external editor checks for online-only files. Review cancellation, queue draining, first-match counts and Boolean scope.
- Compare test methods and parameter rows to section 11. Expect 45 + 39 + 14 + 6 = 104 non-window cases and 12 WPF cases. Check independent comparison logic, fixture isolation and skip conditions. A count on paper cannot establish discovery or a passing result.
- Check the guide and license text against section 12. Finish with outstanding manual checks below. Label any results provided by the user as user-reported. Leave other execution results unverified.

### Manual checklist for the user

Use disposable sample files and isolated settings when testing persistence. Record only checks you actually perform.

- [ ] Check the three solution entries, Directory.Build.props and the two project references from section 2. Core has four handwritten C# files and Desktop has three plus two XAML files. The UI, settings folder, application namespace, executable and ZIP use `TextSearchV2`. The separate library is `Search.Core.dll`.
- [ ] Discover 116 cases. Require zero failures. Report each host-dependent skip by test name and reason. Only claim a complete pass if all 116 pass. Compare the real-window capture to section 8. The preview and list stay usable at 1080 × 660 and at the default size. Drag the divider and check both minimum widths.
- [ ] With fresh settings, the search starts with two workers, recursion and Stop after first match on, filename `*`, plain text, both case switches off, no exclusions and no automatic search. The Scope selector appears only for Boolean content.
- [ ] Run the section 6 fixture. Try an invalid expression after a successful run and verify the prior results survive. Try a valid zero-result search and check the empty view.
- [ ] Search enough small files to exceed both queues. While running, select rows rapidly, pause and cancel. Check that older preview tasks never replace the latest file, pending rows are retained, and a subsequent search starts normally.
- [ ] Verify filter replacement versus favorite restoration, duplicate-name confirmation, Clear history, worker changes and reload. Confirm no source file contents are saved in the settings JSON.
- [ ] With an approved installed editor, verify a file path containing spaces and opening at a manually chosen caret position. If unavailable, report that only argument construction was tested.
- [ ] Verify the ZIP contents. On a standard Windows account, extract the entire ZIP to a writable location, start the packaged executable, confirm the title, run a sample search and close normally. Check that the runtime loads from the published folder. Report any test not performed.
- [ ] Record the solution, shared settings, project paths, test results, executable and ZIP locations that you actually produced. Note any differences and unverified steps.
