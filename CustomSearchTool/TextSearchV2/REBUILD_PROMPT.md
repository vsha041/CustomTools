Read REBUILD_SPEC.md completely before starting implementation. It is the
sole specification for TextSearchV2. Assume you have no original source,
reference application, screenshots or prior conversation.

Build the complete TextSearchV2 application from scratch in the assigned
writable folder. Follow stages A through F in section 1 in order.

1. Implement every documented feature and preserve the stated behavior.
2. Create TextSearchV2.slnx and Directory.Build.props at the solution root.
   Use exactly three projects with these direct references in order.
   Tests/Search.Tests.csproj → Desktop/TextSearchV2.csproj → Core/Search.Core.csproj.
3. Follow the file map in section 2. Keep four application C# files in
   Core and three in Desktop, plus both XAML files. Use namespace
   TextSearchV2 in both application projects and TextSearchV2.Tests in tests.
4. Recreate all 116 NUnit cases in section 11, including the independent
   reference comparisons, 104 non-window cases in total and 12 WPF cases.
5. Compile and run the applicable tests after each stage. Fix defects at
   their source. Preserve every expected result and assertion.
6. Keep all OneDrive safeguards for discovery, scanning, preview and editor
   launch. Use isolated synthetic test data and temporary settings.
7. Work as a standard Windows user. Use the direct .NET CLI commands and
   File Explorer steps in section 12. Do not create or run PowerShell
   scripts or other build and packaging scripts.
8. Keep a checklist of completed and outstanding requirements. Reread the
   relevant sections when needed. If context runs low, record the last
   completed stage and resume with the next unfinished step.
9. Publish Desktop as the self-contained Windows x64 folder. Verify that
   the extracted ZIP includes Search.Core.dll beside TextSearchV2.exe,
   the supporting libraries, the runtime, the guide and the licenses.
10. Complete section 13. Report output paths, actual test totals, failures,
    skips with reasons, and any unverified requirements or remaining
    differences. Claim a full pass only if all 116 cases passed.

Continue through implementation, testing, verification and packaging.
If an environmental restriction blocks one step, record it and complete
the other steps that are possible.
