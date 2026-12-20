using System.Collections.Concurrent;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TextSearchV2.Tests;

public sealed partial class SearchTests
{
    private string root = null!;
    private string Write(string relative, string value, Encoding? encoding = null)
    {
        var path = Path.GetFullPath(relative, root);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, value, encoding ?? new UTF8Encoding(false));
        return path;
    }

    [SetUp]
    public void Create() => root = Directory.CreateTempSubdirectory("TextSearchV2Tests-").FullName;

    [TearDown]
    public void Cleanup() => Directory.Delete(root, true);

    private static async Task<Result[]> Search(Query q, int workers = 2, int expectedErrors = 0)
    {
        using var run = new SearchRun(q, workers);
        var results = new ConcurrentBag<Result>();
        var task = run.ExecuteAsync((result, _) => { results.Add(result); return ValueTask.CompletedTask; });
        try { await task.WaitAsync(TimeSpan.FromSeconds(60)); }
        catch (TimeoutException) { run.Cancel(); await task.WaitAsync(TimeSpan.FromSeconds(5)); throw; }
        Assert.That(run.Errors, Is.EqualTo(expectedErrors), string.Join("\n", run.Issues));
        return results.OrderBy(r => r.Name).ToArray();
    }

    [Test]
    public async Task ScreenshotWorkflow()
    {
        var file = Write("Main.cs", "throw new InvalidOperationException();\r\n// Exception and exception\n");
        Write("sub/Test.cs", "exception");
        Write("Other.txt", "exception");
        Write("Old.cs.bak", "exception");
        var query = new Query(root, "*.cs", "exception", StopAfterFirstMatch: false);
        Assert.That(await Search(query), Is.EqualTo(new[] { new Result(file, 3), new Result(Path.Combine(root, "sub", "Test.cs"), 1) }));
        Assert.That((await Search(query with { ContentMode = MatchMode.WholeWord })).Sum(r => r.Hits), Is.EqualTo(3));
        Assert.That((await Search(query with { ContentCase = true })).Sum(r => r.Hits), Is.EqualTo(2));
        Assert.That((await Search(query with { Recursive = false })).Length, Is.EqualTo(1));
        var preview = TextSearch.Load(file, new("exception", MatchMode.PlainText, false), false, default);
        Assert.That(preview.Hits, Is.EqualTo(new Hit[] { new(1, 27, 9), new(2, 4, 9), new(2, 18, 9) }));
    }

    [Test]
    public async Task RootsNamesAndSubtrees()
    {
        Write("a/abc.cs", "x"); Write("a/foo.g.cs", "x"); Write("a/obj/src/foo.cs", "x");
        Write("b/hello.xml", "x"); Write("b/binary/X.xml", "x"); Write("b/special/A.CS", "x");
        var q = new Query($@"{root}\a;{root}\b;{root}\a\obj", "*.cs;*.xml;!*.g.cs", "", @"obj;bin*;b\special");
        Assert.That((await Search(q)).Select(r => r.Name), Is.EqualTo(new[] { "abc.cs", "hello.xml" }));
        Assert.That((await Search(q with { Roots = $@"{root};{root}\a", Exclusions = "" })).Length, Is.EqualTo(5));
        Assert.That((await Search(q with { NameCase = true, Exclusions = "" })).Length, Is.EqualTo(4));
    }

    [TestCase(MatchMode.PlainText, "target")]
    [TestCase(MatchMode.WholeWord, "target")]
    [TestCase(MatchMode.Regex, @"tar\wet")]
    public async Task FirstMatchAndFullPreview(MatchMode mode, string pattern)
    {
        var path = Write("a.cs", "target TARGET\ntarget");
        Write("b.cs", "no matches");
        Write("c.cs", "TARGET");
        var query = new Query(root, "*.cs", pattern, ContentMode: mode);
        var first = await Search(query);
        Assert.That(first.Select(r => r.HitsDisplay), Is.EqualTo(new[] { "1+", "1+" }));
        var full = await Search(query with { StopAfterFirstMatch = false });
        Assert.That(full.Select(r => r.HitsDisplay), Is.EqualTo(new[] { "3", "1" }));
        var preview = TextSearch.Load(path, new(pattern, mode, false), false, default);
        Assert.That(preview.Hits, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task StopsBeforeLaterBinaryBlock()
    {
        var file = Write("late.cs", "match\n" + new string('a', 16384) + "\0");
        var query = new Query(root, Content: "match");
        Assert.That((await Search(query)).Single().HitsDisplay, Is.EqualTo("1+"));
        Assert.That(await Search(query with { StopAfterFirstMatch = false }), Is.Empty);
        Assert.That(TextSearch.Load(file, new("match", MatchMode.PlainText, false), false, default).Hits, Is.Empty);
        Assert.That((await Search(new(root))).Single().HitsDisplay, Is.Empty);
    }

    [Test]
    public async Task WorkerStateIsIsolatedBetweenFiles()
    {
        var first = Write("first.txt", "alpha\nalpha\nbeta");
        var second = Write("second.txt", "beta");
        var third = Write("third.txt", "alpha beta\nforbidden");
        var query = new Query($"{first};{second};{third}", Content: "alpha AND beta NOT forbidden",
            ContentMode: MatchMode.Boolean);
        using var run = new SearchRun(query, 1);
        var rows = new List<Result>();
        await run.ExecuteAsync((r, _) => { rows.Add(r); return ValueTask.CompletedTask; });
        Assert.That(run.Errors, Is.Zero);
        Assert.That(rows, Is.EqualTo(new[] { new Result(first, 3) }));
        var preview = TextSearch.Load(first, new("alpha AND beta", MatchMode.Boolean, false), true, default);
        Assert.That(preview.Hits, Is.Empty);
    }

    [Test]
    public async Task FolderSubstringAndExactExclusions()
    {
        foreach (string folder in new[] { "OneDrive - Company", "my ONE DRIVE", "One - Drive", "bin", "binary" })
            Write(folder + "/src/file.cs", "x");
        var q = new Query(root, "*.cs", Exclusions: "bin;*onedrive*;*one drive*;*one - drive*");
        Assert.That((await Search(q)).Single().Path, Is.EqualTo(Path.Combine(root, "binary", "src", "file.cs")));
        Assert.That(await Search(q with { Roots = Path.Combine(root, "OneDrive - Company", "src") }), Is.Empty);
    }

    [Test]
    public void SimpleMasksMatchRegexSemantics()
    {
        foreach (bool sensitive in new[] { false, true })
        foreach (string mask in new[] { "*", "**", "*.cs", "App*", "*test*", "APP.cs", "a*b*", "*.??", "*é*", "k*" })
        {
            var expression = new Expression(mask, MatchMode.Wildcards, sensitive);
            var reference = Expression.Pattern(@"\A" + Expression.Glob(mask) + @"\z", sensitive);
            foreach (string name in new[] { "APP.CS", "test.cs", "ab.cs", "AppTest", "a", "Café", "Kelvin", "App\n" })
                Assert.That(expression.IsMatch(name), Is.EqualTo(reference.IsMatch(name)), $"{mask} / {name}");
        }
    }

    [Test]
    public void FirstMatchPreferencesAndLegacyQueries()
    {
        var path = Path.Combine(root, "settings.json");
        File.WriteAllText(path, """{"History":[{"Roots":"test"}],"Favorites":{"old":{"Names":"*.cs"}}}""");
        var prefs = Preferences.Load(path);
        Assert.That(prefs.History.Single().StopAfterFirstMatch, Is.True);
        Assert.That(prefs.Favorites["old"].StopAfterFirstMatch, Is.True);
        var exact = prefs.History.Single() with { StopAfterFirstMatch = false };
        prefs.Remember(exact);
        prefs.Favorites["exact"] = exact;
        prefs.Save(path);
        prefs = Preferences.Load(path);
        Assert.That(prefs.History.Select(q => q.StopAfterFirstMatch), Is.EqualTo(new[] { false, true }));
        Assert.That(prefs.Favorites["exact"], Is.EqualTo(exact));
    }

    [TestCase("!*.txt", "code.cs", true)]
    [TestCase("NOT:*.txt;!*.cs", "code.cs", false)]
    [TestCase("?.cs", "a.cs", true)]
    [TestCase("*.cs", "a.cs.bak", false)]
    public void Masks(string mask, string name, bool matches) =>
        Assert.That(new Expression(mask, MatchMode.Wildcards, false).IsMatch(name), Is.EqualTo(matches));

    [TestCase("fish", "selfish", false)]
    [TestCase("fish", "a fish!", true)]
    [TestCase("a.b", "a.b", true)]
    [TestCase("a.b", "aab", false)]
    public void WordBoundary(string term, string line, bool expected) =>
        Assert.That(new Expression(term, MatchMode.WholeWord, false).IsMatch(line), Is.EqualTo(expected));

    [TestCase("cat OR dog AND bird", "cat", true)]
    [TestCase("cat OR dog AND bird", "dog", false)]
    [TestCase("cat NOT dog", "cat", true)]
    [TestCase("(cat OR dog) AND NOT bird", "dog bird", false)]
    [TestCase("NOT NOT cat", "cat", true)]
    [TestCase("\"red fox\" dog", "dog RED FOX", true)]
    [TestCase("\"AND\"", "AND", true)]
    public void BooleanParsing(string term, string line, bool expected) =>
        Assert.That(new Expression(term, MatchMode.Boolean, false).IsMatch(line), Is.EqualTo(expected));

    [TestCase("dog OR")]
    [TestCase("(cat")]
    [TestCase("cat)")]
    [TestCase("AND cat")]
    [TestCase("\"cat")]
    [TestCase("()")]
    public void InvalidBoolean(string term) =>
        Assert.Throws<ArgumentException>(() => new Expression(term, MatchMode.Boolean, false));

    [Test]
    public async Task FileVsLineAndNegativeHits()
    {
        Write("One.cs", "alpha\nbeta\n");
        Write("Two.cs", "alpha beta\nzeta");
        var q = new Query(root, "*", "alpha AND beta", ContentMode: MatchMode.Boolean);
        Assert.That((await Search(q)).Length, Is.EqualTo(2));
        Assert.That((await Search(q with { SameLine = true })).Single().Name, Is.EqualTo("Two.cs"));
        Assert.That((await Search(q with { Content = "NOT zeta" })).Single().Hits, Is.Zero);
        Assert.That((await Search(q with { Content = "alpha OR alpha" })).Sum(r => r.Hits), Is.EqualTo(2));
        var preview = TextSearch.Load(Path.Combine(root, "Two.cs"), new("alpha NOT beta", MatchMode.Boolean, false), true, default);
        Assert.That(preview.Hits, Is.Empty);
    }

    [Test]
    public async Task FilenameOnlyIncludesBinary()
    {
        Write("bad.cs", "text\0binary");
        Write("empty", "");
        Write("good.cs", "text");
        Assert.That((await Search(new(root))).Length, Is.EqualTo(3));
        Assert.That((await Search(new(root, Content: "text"))).Single().Name, Is.EqualTo("good.cs"));
        Assert.That((await Search(new(root, "good AND cs", NameMode: MatchMode.Boolean))).Length, Is.EqualTo(1));
    }

    [Test]
    public async Task EncodingsAndRegex()
    {
        foreach (var enc in new[] { Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32 })
            Write($"{enc.CodePage}.txt", "A\rB\nC\r\ncafé 123", enc);
        var q = new Query(root, @"^\d+\.txt$", @"café\s+\d+", NameMode: MatchMode.Regex, ContentMode: MatchMode.Regex);
        var rows = await Search(q);
        Assert.That(rows, Has.Length.EqualTo(4));
        foreach (var row in rows)
            Assert.That(TextSearch.Load(row.Path, new(q.Content, q.ContentMode, false), false, default).Hits.Single().Line, Is.EqualTo(4));
        Assert.Throws<RegexParseException>(() => new Expression("[", MatchMode.Regex, false));
    }

    [Test]
    public async Task PauseResumeAndCancel()
    {
        for (int i = 0; i < 10; i++) Write($"{i}.txt", "hit");
        using var run = new SearchRun(new(root, Content: "hit"), 1);
        run.Pause();
        int count = 0;
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = run.ExecuteAsync((_, _) =>
        {
            run.Pause();
            Interlocked.Increment(ref count);
            first.SetResult();
            return ValueTask.CompletedTask;
        });
        await Task.Delay(70);
        Assert.That(count, Is.Zero);
        run.Resume();
        await first.Task.WaitAsync(TimeSpan.FromSeconds(5));
        run.Cancel();
        await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(count, Is.EqualTo(1));
    }

    [Test]
    public async Task LimitsWorkersAndHandlesBackpressure()
    {
        for (int i = 0; i < 540; i++) Write($"{i}.txt", "x");
        using var run = new SearchRun(new(root, Content: "x"), 2);
        int concurrent = 0, max = 0;
        var sync = new object();
        await run.ExecuteAsync(async (_, ct) =>
        {
            lock (sync) max = Math.Max(max, ++concurrent);
            await Task.Yield();
            lock (sync) concurrent--;
        }).WaitAsync(TimeSpan.FromSeconds(15));
        Assert.That(max, Is.InRange(1, 2));
        Assert.That(run.Found, Is.EqualTo(540));
    }

    [Test]
    public async Task LineBoundariesAndLongLinesMatchThePreview()
    {
        var path = Write("lines.cs", new string('a', 8191) + "\r\nhere\n" + new string('a', 24576) + "here\rhere");
        var results = await Search(new(root, Content: "here", StopAfterFirstMatch: false));
        Assert.That(results.Single().Hits, Is.EqualTo(3));
        var preview = TextSearch.Load(path, new("here", MatchMode.PlainText, false), false, default);
        Assert.That(preview.Hits, Is.EqualTo(new Hit[] { new(2, 1, 4), new(3, 24577, 4), new(4, 1, 4) }));
    }

    [Test]
    public async Task CountAllMatchesWhenNavigationIsLimited()
    {
        var path = Write("many.txt", new string('a', TextSearch.HitLimit + 3));
        Assert.That((await Search(new(root, Content: "a", StopAfterFirstMatch: false))).Single().Hits, Is.EqualTo(TextSearch.HitLimit + 3));
        var preview = TextSearch.Load(path, new("a", MatchMode.PlainText, false), false, default);
        Assert.That(preview.Notice, Is.Not.Empty);
        Assert.That(preview.Hits.Count, Is.EqualTo(TextSearch.HitLimit));
    }

    [Test]
    public async Task LockedFileIsReportedAndSearchContinues()
    {
        var path = Write("locked.txt", "target");
        Write("available.txt", "target");
        using var locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        using var run = new SearchRun(new(root, Content: "target"), 2);
        await run.ExecuteAsync((_, _) => ValueTask.CompletedTask);
        Assert.That(run.Errors, Is.EqualTo(1));
        Assert.That(run.Issues.Single(), Does.Contain("locked.txt"));
        Assert.That(run.Found, Is.EqualTo(1));
    }

    [Test]
    public async Task LargeFileSearchedWithoutFullPreview()
    {
        var path = Write("large.txt", new string('a', TextSearch.PreviewBytes) + "\nmarker");
        Assert.That((await Search(new(root, Content: "marker"))).Single().Hits, Is.EqualTo(1));
        Assert.That(TextSearch.Load(path, null, false, default).Notice, Does.Contain("8 MB"));
    }

    [Test]
    public async Task CallerCanAbortWhenOutputIsBlocked()
    {
        Write("one.cs", "content");
        using var run = new SearchRun(new(root), 2);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = run.ExecuteAsync(async (_, token) =>
        {
            ready.TrySetResult();
            await Task.Delay(Timeout.Infinite, token);
        });
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
        run.Cancel();
        await task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(run.Cancelled, Is.True);
    }

    [Test]
    public void WindowsCloudMetadata()
    {
        const FileAttributes reparse = FileAttributes.ReparsePoint;
        const uint cloud = 0x9000001A;
        foreach (var flag in new[] { FileAttributes.Offline, (FileAttributes)0x40000, (FileAttributes)0x400000 })
        {
            Assert.That(FileAccessPolicy.Classify(flag, 0), Is.EqualTo(FileAvailability.OnlineOnly));
            Assert.That(FileAccessPolicy.Classify(reparse | flag, cloud), Is.EqualTo(FileAvailability.OnlineOnly));
        }
        foreach (uint variant in Enumerable.Range(0, 16).Select(i => (uint)i << 12))
        {
            var folder = reparse | FileAttributes.Directory | (FileAttributes)0x400000;
            Assert.That(FileAccessPolicy.Classify(folder, cloud | variant), Is.EqualTo(FileAvailability.Local));
        }
        // Pinning is a preference, not a measurement of local data.
        const uint hydrated = 0x9000201A;
        Assert.That(FileAccessPolicy.Classify(reparse | (FileAttributes)0x100000, hydrated), Is.EqualTo(FileAvailability.Local));
        Assert.That(FileAccessPolicy.Classify(reparse, cloud), Is.EqualTo(FileAvailability.OnlineOnly));
        Assert.That(FileAccessPolicy.Classify(reparse | (FileAttributes)0x80000 | FileAttributes.Offline, cloud),
            Is.EqualTo(FileAvailability.OnlineOnly));
        foreach (uint tag in new uint[] { 0xA0000003, 0xA000000C, 0x9000001C, 0 })
        {
            Assert.That(FileAccessPolicy.Classify(reparse | FileAttributes.Directory, tag), Is.EqualTo(FileAvailability.Link));
            Assert.That(FileAccessPolicy.Classify(reparse, tag), Is.EqualTo(FileAvailability.Link));
        }
    }

    [Test]
    public async Task OfflineNamesRemainSearchableWithoutOpeningFiles()
    {
        var remote = Write(Path.Combine("sub", "online.cs"), "needle");
        Write("local.cs", "needle");
        Write("not-matched.txt", "needle");
        File.SetAttributes(remote, FileAttributes.Offline);
        try
        {
            // A mistaken content or preview open would fail with a sharing violation.
            using var locked = File.Open(remote, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var query = new Query(root, "*.cs");
            using var names = new SearchRun(query, 2);
            var results = new ConcurrentBag<Result>();
            await names.ExecuteAsync((item, _) => { results.Add(item); return ValueTask.CompletedTask; });
            Assert.That(results, Has.Count.EqualTo(2));
            Assert.That(results, Does.Contain(new Result(remote, null)));
            Assert.That(names.Scanned + names.CloudSkipped + names.Errors, Is.Zero);
            using var content = new SearchRun(query with { Content = "needle" }, 2);
            await content.ExecuteAsync((_, _) => ValueTask.CompletedTask);
            Assert.That(content.Checked, Is.EqualTo(3));
            Assert.That(content.Scanned, Is.EqualTo(1));
            Assert.That(content.Found, Is.EqualTo(1));
            Assert.That(content.CloudSkipped, Is.EqualTo(1));
            Assert.That(content.Errors + content.Binary + content.Links, Is.Zero);
            var preview = TextSearch.Load(remote, null, false, default);
            Assert.That(preview.Availability, Is.EqualTo(FileAvailability.OnlineOnly));
            Assert.That(preview.Text, Is.Empty);
            Assert.That(preview.Hits, Is.Empty);
            Assert.That(preview.Notice, Does.Contain("Online-only"));
        }
        finally { File.SetAttributes(remote, FileAttributes.Normal); }
    }

    [Test]
    public async Task ExplicitFileAndChangedAvailability()
    {
        var file = Write("single.cs", "needle");
        var query = new Query(file, "*.cs", "needle");
        Assert.That((await Search(query)).Single().Hits, Is.EqualTo(1));
        var expr = new Expression("needle", MatchMode.PlainText, false);
        File.SetAttributes(file, FileAttributes.Offline);
        try
        {
            Assert.That(TextSearch.Load(file, expr, false, default).Availability, Is.EqualTo(FileAvailability.OnlineOnly));
            Assert.That(FileAccessPolicy.Inspect(file), Is.EqualTo(FileAvailability.OnlineOnly));
            using var run = new SearchRun(query, 1);
            await run.ExecuteAsync((_, _) => ValueTask.CompletedTask);
            Assert.That(run.CloudSkipped, Is.EqualTo(1));
            Assert.That(run.Found + run.Errors + run.Scanned, Is.Zero);
            Assert.That(await Search(query with { Names = "*.xml" }), Is.Empty);
        }
        finally { File.SetAttributes(file, FileAttributes.Normal); }
        Assert.That(TextSearch.Load(file, expr, false, default).Hits, Has.Count.EqualTo(1));
        Assert.That(FileAccessPolicy.Inspect(file), Is.EqualTo(FileAvailability.Local));
    }

    [Test]
    public void PerUserPreferencesRoundTrip()
    {
        var path = Path.Combine(root, "sub", "prefs.json");
        var prefs = Preferences.Load(path);
        Assert.That(prefs.Workers, Is.EqualTo(2));
        for (int i = 0; i < 23; i++) prefs.Remember(new Query(root, $"{i}"));
        prefs.Remember(new Query(root, "8"));
        prefs.Filters["code"] = ".git;obj";
        prefs.Favorites["source"] = new Query(root, "*.cs", "hello", ".git;obj");
        prefs.Workers = 4;
        prefs.Save(path);
        var other = Preferences.Load(path);
        Assert.That(other.History, Has.Count.EqualTo(20));
        Assert.That(other.History[0].Names, Is.EqualTo("8"));
        Assert.That(other.Favorites, Is.EqualTo(prefs.Favorites));
        Assert.That(other.Filters, Is.EqualTo(prefs.Filters));
        Assert.That(other.Workers, Is.EqualTo(4));
        other.Editor = Environment.ProcessPath!;
        var command = other.EditorCommand(@"C:\work dir\{line}.cs", 9, 17);
        Assert.That(command.Arguments, Is.EqualTo("--goto \"C:\\work dir\\{line}.cs:9:17\""));
        other.History.Clear();
        other.Save(path);
        Assert.That(Preferences.Load(path).History, Is.Empty);
    }
}
