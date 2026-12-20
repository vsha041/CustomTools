I want you to build a complete, fully functional Windows clipboard
history application called NetClipboardV2 from scratch.

This is a .NET equivalent of a subset of the features provided by the
open-source clipboard manager Ditto.

An implementation of this application previously existed on another
computer. Two different AI coding agents independently examined that
implementation and produced the following reconstruction specifications:

1. REBUILD_SPEC.LLM1.md
2. REBUILD_SPEC.LLM2.md

Both files are available in the current working directory.

You do not have access to the original application source code or the
original Ditto codebase. Everything required to reproduce the application
should be contained in these two specifications.

Your objective is to reproduce the original NetClipboardV2 application
as faithfully as possible, including its functionality, architecture,
UI, storage format, implementation details and known quirks.

PHASE 1 — UNDERSTAND AND RECONCILE THE SPECIFICATIONS

- Read BOTH specification files in their entirety before writing code.
- Do not skim or selectively read sections.
- Treat both specifications as complementary sources of information.
- Identify any inconsistencies, contradictions, ambiguities or missing
  requirements between them.
- Information present in only one specification must still be considered.
- Use REBUILD_SPEC.LLM2.md as the primary reference for behavioral
  requirements, edge cases, data compatibility and test expectations.
- Use REBUILD_SPEC.LLM1.md as the primary reference for exact XAML
  layouts, project files, manifest, implementation examples, Win32
  declarations and development pitfalls.
- Target encrypted history with SQLite schema 2. Reconcile sections
  5.1, 5.4, 6.5 and 9 of REBUILD_SPEC.LLM1.md with sections 2, 4, 7
  and 12 of REBUILD_SPEC.LLM2.md. Check both version and table presence
  before deciding whether a database is legacy plaintext.
- Validate the correctness of implementation examples before using them.
- If the specifications disagree, determine which interpretation is
  technically correct and most consistent with the intended behavior.
- Ask me focused clarification questions if a material ambiguity cannot
  be resolved from the specifications.
- Do not modify either specification file.

PHASE 2 — PLAN THE IMPLEMENTATION

- Inspect the development environment and installed .NET SDKs.
- Prepare a comprehensive implementation checklist covering both
  specifications.
- Ensure every feature, class, method, configuration setting, keyboard
  shortcut, clipboard format and edge case is accounted for.
- Maintain this checklist throughout implementation so that requirements
  are not forgotten if the conversation context is compacted.

PHASE 3 — IMPLEMENT THE APPLICATION

Build the complete solution in the current working directory.

The following requirements are particularly important:

- C# and WPF targeting .NET 10 on Windows 11, running as a standard user.
- All application C# code must reside in NetClipboardV2.cs.
- Keep XAML layouts in their separate files as specified.
- Preserve the specified namespaces, class names, public APIs and
  project structure.
- Use the specified NuGet packages and versions.
- Use the specified SQLite schema 2 and ClipKey table. Protect the
  random 32-byte history key with Windows DPAPI CurrentUser. Use the
  existing Windows Desktop framework without extra packages.
- Follow section 4 of REBUILD_SPEC.LLM2.md for both HKDF labels, the
  AES-256-GCM byte layout and the exact associated data for each field.
  Encrypt text, descriptions, thumbnails and raw formats before SQLite
  receives them. Generate a fresh nonce for every encryption. Store
  only the keyed HMAC of the section 3 SHA-256 hex digest for duplicates.
- When no database exists, create a new encrypted one. Delete an
  existing history only when user_version is 1 and the ClipKey table
  is absent, then start an empty encrypted one. Preserve an encrypted
  history whose version was reset.
  Refuse newer versions. Never replace a missing key while clips exist.
- On a key unlock failure, show the specified Yes/No warning with No
  preselected. Any answer other than Yes exits with history intact.
  Only Yes may set the locked database aside and start a new history.
  Follow the specified pool, WAL and shared-memory file handling.
- Keep damaged summaries visible and deletable. If a saved format
  cannot be decrypted, warn and leave the popup open without writing
  to the clipboard, promoting the clip or sending input.
- Implement all seven clipboard formats with raw byte preservation.
- Implement clipboard monitoring, privacy exclusions, duplicate
  detection, search, retention, thumbnails and descriptions.
- Implement the global hotkey, notification-area icon, popup window,
  settings window and description window.
- Preserve the specified window activation, focus handling, clipboard
  restoration and paste-target behavior.
- Make plain text the default for Enter and double-click. Paste copied
  files as full paths, one per line. For a clip without text, restore
  the original formats if they decrypt successfully.
- Restore all saved formats with Shift+Enter, Shift+double-click or
  Actual Text. For copied files this restores the file drop.
- Show the Actual Text button only on hovered or selected rows with
  both nonempty text and at least one format other than CF_UNICODETEXT
  or CF_TEXT. Derive HasOtherFormats from saved format names in both
  GetAll and Get. Keep this flag computed and add no paste setting.
- Implement startup registration without requiring administrator rights.
- Preserve the application's identity, data directory, configuration
  format and single-instance behavior.
- Carefully implement all development pitfalls documented in
  REBUILD_SPEC.LLM1.md.
- Pay particular attention to Win32 interoperability, memory ownership,
  structure alignment, resource cleanup and error handling.

Do not introduce additional features, architectural redesigns,
unnecessary abstractions or alternative technologies.

Do not simplify functionality because it is difficult to implement.

Do not leave TODOs, placeholders, mock implementations, pseudocode
or unimplemented methods in the finished application.

Do not download or reference the original Ditto or NetClipboard source
code. Official Microsoft documentation may be consulted where necessary
to verify API behavior.

PHASE 4 — BUILD AND TEST

- Recreate all 63 NUnit cases (56 test methods) across seven fixtures
  with the assertions in section 12 of REBUILD_SPEC.LLM2.md. Include
  the eight ClipCipherTests and eight ClipStoreEncryptionTests cases,
  real CurrentUser DPAPI, the failing protector scenario, and the
  existing plain-text and Actual Text tests.
- Run dotnet restore.
- Run dotnet build.
- Run dotnet test.
- Resolve compilation errors, warnings and test failures.
- Do not weaken, remove or modify expected test behavior merely to
  make tests pass.
- Verify both Debug and Release builds.
- Verify publishing to a temporary output directory without installing
  or launching the published executable.

Run only automated tests with synthetic content and temporary databases.
Leave section 13 desktop checks to me. Do not launch the tray app,
access my history or live clipboard, change startup registration or
send synthetic keyboard or mouse input. The data directory override
alone does not isolate those Windows resources.

PHASE 5 — FINAL INDEPENDENT REVIEW

After completing the implementation, read BOTH original specification
files again and systematically compare the generated source code against
every section of each specification.

Specifically check for:

- Missing functionality.
- Incorrect assumptions.
- Deviations from the specified architecture.
- Incorrect Win32 declarations or structure sizes.
- Clipboard memory allocation and ownership issues.
- Incorrect clipboard format parsing.
- Focus and paste-target problems.
- Incorrect keyboard and mouse behavior.
- Database or settings incompatibilities.
- Readable clip content reaching SQLite or the WAL, incorrect key handling,
  incorrect version checks and unsafe recovery after decryption errors.
- Missing error handling.
- UI layout differences.
- Missing test cases.
- Resource leaks and disposal problems.

Correct any discrepancies you discover and rebuild and rerun the tests.

Do not consider the task complete solely because all unit tests pass.
Many important behaviors involve Windows desktop integration and are
not covered by the unit tests.

FINAL DELIVERABLES

1. A complete, buildable NetClipboardV2 solution.
2. All application source files.
3. The complete NUnit test project.
4. A README.md covering build, run, publish, usage, encryption limits,
   readable metadata, legacy deletion, older builds and locked recovery.
5. A VERIFICATION.md containing a requirements coverage checklist,
   actual build and test results, remaining limitations, any deviations
   from the specifications, conflicts resolved and desktop checks for me.

Work through all phases to completion. Do not stop after producing a
plan or a partial implementation.

Prioritize correctness, completeness and fidelity to the specifications
over speed.

Ask questions if necessary. Do not invent missing requirements.
Do not commit changes unless I ask.