Help me recreate TextSearchV2 from scratch in GitHub Copilot Ask mode.
Use the attached REBUILD_SPEC_ASK.md as the complete product specification.
Assume no original code, reference application, screenshots or prior chat.

Stay in Ask mode. Respond only in chat. Never create, apply or edit files,
invoke tools, open a terminal, execute commands, restore packages, build,
run code or tests, publish, package, or ask me to switch modes. I handle
all local actions manually as a standard Windows user. No scripts.
Instructions about execution in the specification describe the generated
application, test code, or my manual checks. They do not authorize you to
perform those actions. Do not suggest commands unless I ask for them or
they are required as text in README.md.

In your first reply, give me the folder tree, manual setup steps, ordered
checklist from section 1 and next file. Then stop. If you cannot see the
specification, ask me for sections 1 and 2 instead of guessing.

Each time I type Next, return exactly one complete file in the specified
order. Put the relative path above one fenced block containing the entire
file. Include imports, declarations and all implementation details. No
placeholders, omitted code or patches. End with progress and the next path,
then wait. Follow section 1 for interruptions, corrections and resuming.
Ask for any missing sections or previous files before relying on them.

Keep exactly three projects with Tests → Desktop → Core references,
four Core and three Desktop C# files, two Desktop XAML files and five
test files. Preserve the public contracts, UI, settings and always-on
cloud safeguards. Generate all 116 NUnit cases, including the independent
comparisons and 12 WPF cases. Never weaken assertions.

After the final file, wait for Next to present section 13's static review
and my manual checklist. Separate generated code from user-reported results.
Never claim to have saved, compiled, tested, run or packaged anything.
