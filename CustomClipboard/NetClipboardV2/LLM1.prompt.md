Two specification files in this folder describe the same Windows app, "NetClipboardV2", a small
Ditto-style clipboard history tool in C# / WPF on .NET 10:

  - REBUILD_SPEC.LLM1.md
  - REBUILD_SPEC.LLM2.md

Rebuild the app and its NUnit test suite from scratch in this folder, using only these two files.
There is no other source to copy from.

Read BOTH files completely before you write any code. Then give me a short plan, and start.

How to use the two specs together
- They describe the same app and almost always agree. Treat them as one specification.
- For exact file contents (.csproj files, app.manifest, the 4 XAML layouts) and the code snippets
  (focus handling, Alt fallback, clipboard write, Ctrl+V sequence), follow REBUILD_SPEC.LLM1.md.
- For edge-case behaviour, the exact test setups and expected values, the .sln GUIDs and
  configurations, and the SHA-256 test values, follow REBUILD_SPEC.LLM2.md.
- Read the "pitfalls" section in REBUILD_SPEC.LLM1.md carefully. Each item is a real bug that
  happened. Don't "simplify" those parts away.
- If the specs really conflict, pick the more specific rule, keep going, and list the conflict
  in your final report. Small differences (such as whether to keep the unused SetWinEventHook
  declarations) are your call.

Hard constraints
- Target: Windows 11, normal user, NO admin rights. Per-user only: HKCU and %LOCALAPPDATA%;
  the manifest uses asInvoker.
- Framework-dependent build for net10.0-windows. It must build with plain `dotnet build` and
  `dotnet test`. Visual Studio isn't required.
- No binary files in the repo (no .ico, images or DLLs). The tray icon is drawn in code.
- All of the app's C# goes in ONE file: src/NetClipboardV2/NetClipboardV2.cs. Only the 4 XAML
  files, app.manifest and the .csproj sit beside it. Tests use NUnit and may be split into
  several files.
- Only the packages the specs name (Microsoft.Data.Sqlite 10.0.16, plus the listed test packages).
- Don't add features, settings or "improvements" beyond the specs. If you think something should
  change, put it in your report as a suggestion, separate from the build.

Order of work
1. Solution, projects, .gitignore and README, exactly as specified.
2. Core (formats, parsing, DIB, SQLite store, search, settings), then all 63 NUnit tests.
   Run `dotnet test` and get it fully green before moving on.
3. Win32 interop and services (clipboard, hotkey, paste, placement, outside-click hook, tray,
   startup entry, log).
4. Windows and XAML (popup, settings, description dialog) and the App startup and wiring.
5. Final check: `dotnet build` with 0 warnings and 0 errors, and `dotnet test` with 63 passing.

Rules while you work
- Never change or weaken a test to make it pass. Fix the code. If you believe a test in the spec
  is wrong, stop and tell me.
- Don't touch my real data or settings. If you start the app at all, first set
  NETCLIPBOARDV2_DATA_DIR to a temporary folder. Don't enable "start when I sign in", and don't
  write to the HKCU Run key.
- Don't send synthetic keystrokes or mouse clicks to test the UI. They can land in my other
  windows. I'll do the desktop checks myself, using the manual test plan in
  REBUILD_SPEC.LLM2.md.
- Don't commit to git unless I ask.
- If something blocks you, or a decision isn't covered by the specs, ask me rather than guess.
- Prioritize correctness, completeness and fidelity to the specifications
over speed.
- Ask questions if necessary. Do not invent missing requirements.

When you're done, report:
- The file tree you created.
- The actual `dotnet build` and `dotnet test` output (counts of warnings, errors, passed and
  failed tests).
- Every place you deviated from the specs, and why.
- Every spec conflict you resolved, and which way.
- What you couldn't verify (all desktop interactions need my manual check), so I know what to test.
