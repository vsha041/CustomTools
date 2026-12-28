# Prompts for building PlainPaste with GitHub Copilot in Ask mode

Use these prompts together with `REBUILD_SPEC_ASK.md`. Before you start, do section 1.1 of that document once (SDK check, folders, Ask mode).

| When | Use |
| --- | --- |
| You start with step 1 | Prompt 1 |
| The file is saved and its command shows 0 errors | Type `Next` |
| The build shows errors | Prompt 2 |
| A test fails | Prompt 3 |
| You start a new chat, about every 5 steps | Prompt 4 |
| Copilot shortens the code, skips a step or gives two files | Prompt 5 |
| Copilot says it can't see a step, or keeps ignoring the document | Prompt 6 |

Copy only the text inside the boxes. Replace everything in `<angle brackets>`.

---

## Prompt 1: start

Attach `REBUILD_SPEC_ASK.md` to the chat first: type `#` and choose the file, or use the attach button. Then send:

```text
You are helping me build a small Windows app called PlainPaste. It is a C# WinForms app on .NET 10. The attached file REBUILD_SPEC_ASK.md describes the whole app in 35 steps, one file per step.

You are in Ask mode. You can't create files or run commands. You show me one file, and I save it and run the command. I am not an administrator on this computer, so never suggest anything that needs admin rights.

Before you answer, read section 2 (your rules) and section 3 (the list of steps) in the attached file. Then follow these rules in every answer:

1. Give me exactly ONE step per answer, in the order of the list in section 3. Never give two files in one answer and never skip a step.
2. After each step, stop and wait. When I type "Next", give me the next step. When I type anything else, stay on the current step.
3. Always write the COMPLETE file in one code block. Never write "...", "rest of the code", "same as before" or "TODO".
4. If the step is marked EXACT, copy the content from the document without changing anything.
5. For all other steps, write the code from the description in that step. Use exactly the names, signatures, using lines and texts that it gives, because other files depend on them.
6. Before you show the code, check it against every numbered point and every line under "Avoid these mistakes" in that step.
7. Don't add anything that the step doesn't describe: no extra features, files, packages, settings or logging.
8. If you can't see the full text of a step, write "I can't see step N" and stop. Never guess what a step says.
9. If I paste errors, find the cause, tell me in one sentence what was wrong, and give me the complete corrected file again. Stay on the same step.
10. Never change a test's expected value and never remove a check to make a test pass.

Write every answer in this form and add nothing else:

Step N of 35: the file's path
One code block with the complete file
After saving: the text from the step, with the command I must run and the result I should expect
Type Next for step N+1: the next file's path

Start now. Give me step 1 only.
```

Copilot must answer with step 1, `src/PlainPaste/PlainPaste.csproj`. If it answers with something else, start a new chat and send the prompt again.

---

## After every step

1. Save the file in the folder that Copilot names. If the file already exists, replace everything in it.
2. Run the command under **After saving**, if there is one.
3. With 0 errors, send:

```text
Next
```

Don't type `Next` while there are errors. Each step builds on the ones before it.

---

## Prompt 2: the build shows errors

```text
Step <number> doesn't build. Stay on this step.

These are the errors:

<paste the error lines>

Compare your file with every point of step <number> in REBUILD_SPEC_ASK.md. Tell me in one sentence what was wrong. Then give me the complete corrected file in one code block.

If the cause is in a file from an earlier step, tell me which step, and give me that complete file instead. Don't add packages, don't change the project file, and don't switch off warnings.
```

---

## Prompt 3: a test fails

```text
The build works, but a test fails in step <number>. Stay on this step.

This is the test output:

<paste the name of the failed test and its message>

First compare the test with its description in step <number> of REBUILD_SPEC_ASK.md. If the test doesn't match the description, correct the test. If it does match, the app file is wrong: find the step that describes this app file and compare the file with it.

Never change an expected value and never remove a check to make the test pass. Tell me in one sentence what was wrong. Then give me the one complete corrected file.
```

If Copilot needs to see the app file, paste your current version of it into the chat.

---

## Prompt 4: continue in a new chat

Basic models forget the start of a long chat, so start a new one about every 5 steps. Attach `REBUILD_SPEC_ASK.md` again and send:

```text
We are building a small Windows app called PlainPaste (C# WinForms, .NET 10). The attached file REBUILD_SPEC_ASK.md describes it in 35 steps, one file per step.

All steps before step <number> are done, and those files are saved. Don't show them again.

You are in Ask mode: you show me one file, and I save it and run the command. I am not an administrator on this computer.

Read section 2 (your rules) and section 3 (the list of steps) in the attached file, and follow the rules exactly:
- Give me exactly one step per answer. Then wait until I type "Next".
- Always write the complete file in one code block. Never shorten it.
- If the step is marked EXACT, copy it without changes. Otherwise write the code from the description, with exactly the names, signatures, using lines and texts that it gives.
- Don't add anything that isn't described.
- If you can't see the full text of a step, write "I can't see step N" and stop. Never guess.
- If I paste errors, stay on the same step and give me the complete corrected file.
- End every answer with the text under "After saving" and with "Type Next for step N+1: the next file's path".

Give me step <number> only.
```

---

## Prompt 5: Copilot broke the rules

```text
That answer doesn't follow section 2 of REBUILD_SPEC_ASK.md. Give me step <number> again: only this step, as one complete file in one code block, with nothing shortened or left out.
```

If it happens twice, start a new chat with prompt 4.

---

## Prompt 6: without the attached document

Some models only read parts of a long attachment. In that case, start a new chat **without** attaching anything. Copy the text from `REBUILD_SPEC_ASK.md` into this prompt yourself. Every step contains everything it needs.

```text
Write one file for a small Windows app called PlainPaste (C# WinForms, .NET 10). You are in Ask mode: you show me the file, and I save it and run the command.

Follow the rules and the step below exactly. Always write the complete file in one code block and never shorten it. Use exactly the names, signatures, using lines and texts from the step. Don't add anything that isn't described. The other files that the step mentions already exist, so don't show them.

RULES:

<paste all of section 2>

STEP:

<paste the whole step, from its "### Step" heading to the end of its "After saving" part>
```

Do the same for the next step, in the same chat: paste the text of that step instead of typing `Next`.
