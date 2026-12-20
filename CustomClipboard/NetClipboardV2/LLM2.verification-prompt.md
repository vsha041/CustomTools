Perform an independent technical audit of the NetClipboardV2
implementation in this working directory.

The application was reconstructed from these two specifications:

- REBUILD_SPEC.LLM1.md
- REBUILD_SPEC.LLM2.md

Read both specifications completely and independently inspect all
generated source code, project files, XAML layouts and tests.

Do not rely on the previous agent's verification report or claims
of completeness.

Compare the actual implementation against every requirement in both
specifications.

Pay particular attention to subtle behavioral differences, missing
features, Win32 interoperability, unmanaged memory management,
clipboard handling, focus management, paste targets, database
compatibility and edge cases.

Audit encrypted history against sections 5.1, 5.4, 6.5 and 9 of
REBUILD_SPEC.LLM1.md and sections 2, 4, 7, 11 and 12 of REBUILD_SPEC.LLM2.md.

- Verify schema 2, the single protected ClipKey row, CurrentUser DPAPI,
  both HKDF labels and the exact AES-256-GCM layout. Check fresh nonces
  on every write, including description edits. Verify that each value
  authenticates its clip ID and field or exact format name.
- Trace inserts through ID allocation, encryption and commit. Check
  HMAC-SHA256 over the UTF-8 hex digest, the compatibility examples in
  sections 3 and 4 of REBUILD_SPEC.LLM2.md, and duplicate detection
  after reopening. Verify the tests scan the database and any WAL for
  readable clip contents and the unkeyed digest before and after
  clearing pools, with a visible format name as a positive control.
- Check the deletion condition requires version 1 AND no ClipKey table.
  Cover version rollback with ClipKey present, refusal of newer versions,
  and missing, malformed or unavailable keys. Check that No is the
  default and preserves history. Yes must keep the locked file and
  any remaining WAL before creating a fresh history.
- Verify one damaged summary remains visible and deletable. If any
  format fails authentication, both paste modes must warn and stop
  before hiding the popup, changing the clipboard, promoting the clip
  or sending input. Verify unaffected clips still work.
- Check the README explains visible metadata, account protection limits,
  automatic legacy deletion, downgrade risks and locked-key recovery.

Trace paste behavior through the summary query, row bindings and
event handlers for plain text, rich text, copied files and images.
Check the following against sections 4, 7 and 9 of REBUILD_SPEC.LLM2.md.

- Enter and double-click use plain text or one full path per line.
  A clip without text falls back to its original formats.
- Shift+Enter, Shift+double-click and Actual Text restore all saved
  formats. A single click on the row body only selects the row.
- GetAll and Get decrypt summary fields and derive HasOtherFormats
  from format names without loading raw format data. OfferActualText
  requires both CanPastePlainText and HasOtherFormats.
- The Actual Text button requires OfferActualText and a hovered or
  selected row. The plain-text menu item requires CanPastePlainText.
  The actual-text menu item stays enabled even when the button is hidden.

Inspect the test setup for isolation before running it. Build the
solution and run the automated tests yourself using synthetic data
and temporary databases. Compare the discovered tests and assertions
with all 63 NUnit cases (56 test methods) in section 12 of
REBUILD_SPEC.LLM2.md, including eight cases each in ClipCipherTests
and ClipStoreEncryptionTests.
Report actual totals, missing, skipped or failing cases, and any
checks verified only by source inspection.

Leave the section 13 desktop checks to me and list them as unverified.
Do not launch the tray app, access real clipboard history or the live
clipboard, change startup registration or send synthetic desktop input.

Produce a detailed findings report grouped by severity, including
the relevant specification sections, source file names and line
numbers, expected behavior, actual behavior and recommended corrections.

Clearly distinguish confirmed defects from potential concerns.

Report findings in chat. Leave source, tests, specifications and
other project files unchanged. Do not commit anything.