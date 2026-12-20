using System.IO;
using NUnit.Framework;

namespace TextSearchV2.Tests;

public sealed partial class SearchTests
{
    private const int Block = 8192;
    private const int LineLimit = 16 * 1024 * 1024;

    [TestCase(0, 9, 20, TestName = "MatchAtStart")]
    [TestCase(19, 9, 0, TestName = "MatchAtUnterminatedEnd")]
    [TestCase(Block - 9, 9, 0, TestName = "ExactlyOneBlock")]
    [TestCase(Block - 5, 9, 20, TestName = "MatchAcrossBlocks")]
    [TestCase(Block - 1, Block + 2, 3, TestName = "MatchTouchesThreeBlocks")]
    public async Task LiteralBoundaries(int prefix, int length, int suffix)
    {
        string needle = length == 9 ? "exception" : "b" + new string('x', length - 2) + "c";
        string file = Write("edge.cs", new string('a', prefix) + needle + new string('z', suffix));
        var q = new Query(root, Content: needle);
        Assert.That(await Search(q), Is.EqualTo(new[] { new Result(file, 1, true) }));
        Assert.That(await Search(q with { StopAfterFirstMatch = false }), Is.EqualTo(new[] { new Result(file, 1) }));
        var preview = TextSearch.Load(file, new(needle, MatchMode.PlainText, false), false, default);
        Assert.That(preview.Hits, Is.EqualTo(new[] { new Hit(1, prefix + 1, length) }));
    }

    [Test]
    public async Task EmptyFileHasNoPhysicalLine()
    {
        Write("empty", "");
        Assert.That(await Search(new(root, Content: "x")), Is.Empty);
        Assert.That(await Search(new(root, Content: "^$", ContentMode: MatchMode.Regex)), Is.Empty);
        Assert.That((await Search(new(root, Content: "NOT x", ContentMode: MatchMode.Boolean))).Single().Hits, Is.Zero);
    }

    [TestCase(LineLimit)]
    [TestCase(LineLimit + 1)]
    public async Task PhysicalLineLimit(int length)
    {
        var file = Write("line.txt", new string('x', length - 3) + "end\n");
        var next = Write("next.txt", "end");
        var q = new Query($"{file};{next}", Content: "end", StopAfterFirstMatch: false);
        var rows = await Search(q, 1, length > LineLimit ? 1 : 0);
        var expected = length > LineLimit ? new[] { next } : new[] { file, next };
        Assert.That(rows, Is.EqualTo(expected.Select(p => new Result(p, 1))));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task WorkerDropsPartialLineAfterEarlyExitOrError(bool error)
    {
        // The first file leaves split-line scratch populated on return or regex timeout.
        var file = Write("first", new string('a', Block + 2) + (error ? "!" : "b\n"));
        var other = Write("other", "b");
        var q = new Query($"{file};{other}", Content: error ? @"^(a+)+$|^b$" : "ab",
            ContentMode: MatchMode.Regex);
        var rows = await Search(q, 1, error ? 1 : 0);
        Assert.That(rows, Is.EqualTo(new[] { new Result(error ? other : file, 1, true) }));
    }

    [Test]
    public async Task WorkerRecoversFromReadFailure()
    {
        var first = Write("first", "prefix");
        var locked = Write("locked", "prefix");
        var tail = Write("tail", "suffix");
        var good = Write("good", "prefixsuffix");
        using var held = File.Open(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var q = new Query($"{first};{locked};{tail};{good}", Content: "prefixsuffix", StopAfterFirstMatch: false);
        Assert.That(await Search(q, 1, 1), Is.EqualTo(new[] { new Result(good, 1) }));
    }

    [TestCase(true, false, "lower.cs", "mixed.cs")]
    [TestCase(false, true, "lower.cs", "upper.CS")]
    public async Task IndependentCaseSwitches(bool nameCase, bool contentCase, string first, string second)
    {
        Write("lower.cs", "target");
        Write("mixed.cs", "TARGET");
        Write("upper.CS", "target");
        var rows = await Search(new(root, "*.cs", "target", NameCase: nameCase, ContentCase: contentCase));
        Assert.That(rows.Select(r => r.Name), Is.EquivalentTo(new[] { first, second }));
    }

    [TestCase("*;!*.dll;!*.exe", "app.cs,LICENSE")]
    [TestCase("!*.dll;NOT:*.exe", "app.cs,LICENSE")]
    [TestCase("*", "app.cs,LICENSE,lib.DLL,run.exe")]
    [TestCase("*.*", "app.cs,lib.DLL,run.exe")]
    public async Task MasksDuringDiscovery(string mask, string expected)
    {
        foreach (var name in new[] { "app.cs", "LICENSE", "lib.DLL", "run.exe" }) Write(name, "ok");
        var rows = await Search(new(root, mask, "ok"));
        Assert.That(rows.Select(r => r.Name), Is.EquivalentTo(expected.Split(',')));
    }

    [TestCase("(?=a)", "aa", MatchMode.Regex, 1, 2, 0)]
    [TestCase(@"a.b[0]+", @"a.b[0]+ a.b[0]+", MatchMode.PlainText, 1, 9, 7)]
    [TestCase("aa", "aaaa", MatchMode.PlainText, 1, 3, 2)]
    [TestCase("café", "😀CAFÉ café", MatchMode.PlainText, 3, 8, 4)]
    public async Task ExactPositions(string needle, string text, MatchMode mode, int x, int y, int length)
    {
        var file = Write("input", text);
        var q = new Query(file, Content: needle, ContentMode: mode, StopAfterFirstMatch: false);
        Assert.That((await Search(q)).Single().Hits, Is.EqualTo(2));
        var preview = TextSearch.Load(file, new(needle, mode, false), false, default);
        Assert.That(preview.Hits, Is.EqualTo(new[] { new Hit(1, x, length), new Hit(1, y, length) }));
    }

    [Test]
    public async Task RegexTimeoutIsReportedPerFile()
    {
        var bad = Write("slow", new string('a', 256) + "!");
        var good = Write("good", "aaa");
        using var run = new SearchRun(new($"{bad};{good}", Content: "^(a+)+$", ContentMode: MatchMode.Regex), 1);
        var rows = new List<Result>();
        await run.ExecuteAsync((row, _) => { rows.Add(row); return ValueTask.CompletedTask; })
            .WaitAsync(TimeSpan.FromSeconds(15));
        Assert.That(run.Errors, Is.EqualTo(1));
        Assert.That(run.Issues.Single(), Does.Contain(bad));
        Assert.That(rows.Single().Path, Is.EqualTo(good));
    }

    [TestCase("final")]
    [TestCase("dense")]
    [TestCase("none")]
    public async Task FirstMatchAcrossLargeInputs(string shape)
    {
        var text = shape switch
        {
            "final" => new string('x', Block * 3) + "\nneedle",
            "dense" => string.Concat(Enumerable.Repeat("needle", 5000)),
            _ => new string('x', 2 * 1024 * 1024)
        };
        var file = Write("sample", text);
        var rows = await Search(new(root, Content: "needle"));
        if (shape == "none") Assert.That(rows, Is.Empty);
        else Assert.That(rows, Is.EqualTo(new[] { new Result(file, 1, true) }));
    }

    [Test]
    public async Task LateBooleanVeto()
    {
        Write("veto", "alpha\n" + new string('x', Block * 3) + "\nbeta");
        var ok = Write("ok", "alpha\nalpha");
        var q = new Query(root, Content: "alpha AND NOT beta", ContentMode: MatchMode.Boolean);
        Assert.That(await Search(q), Is.EqualTo(new[] { new Result(ok, 2) }));
    }

    [TestCase(MatchMode.PlainText, "cat")]
    [TestCase(MatchMode.WholeWord, "cat")]
    [TestCase(MatchMode.Regex, @"\bcat\b")]
    public async Task FirstAndExactReturnSameTextFiles(MatchMode mode, string term)
    {
        Write("one", "cat cat");
        Write("two", "copycat");
        Write("three", "badger");
        Write("four", "CAT");
        var q = new Query(root, Content: term, ContentMode: mode);
        var fast = await Search(q);
        var exact = await Search(q with { StopAfterFirstMatch = false });
        Assert.That(fast.Select(r => r.Path), Is.EqualTo(exact.Select(r => r.Path)));
        Assert.That(fast.Length, Is.EqualTo(mode == MatchMode.PlainText ? 3 : 2));
        Assert.That(exact.First(r => r.Name == "one").Hits, Is.EqualTo(2));
    }

    [TestCase("""{"History":[null]}""")]
    [TestCase("""{"Favorites":{"saved":null}}""")]
    [TestCase("""{"History":[{"NameMode":99}]}""")]
    [TestCase("""{"History":[{"ContentMode":0}]}""")]
    [TestCase("""{"Favorites":{"saved":{"Content":null}}}""")]
    [TestCase("""{"Filters":{"code":null}}""")]
    public void InvalidSavedEntriesAreRejected(string json)
    {
        var path = Write("invalid.json", json);
        Assert.Throws<InvalidDataException>(() => Preferences.Load(path));
    }

    [TestCase(0)]
    [TestCase(65)]
    public void InvalidWorkers(int n)
    {
        Assert.Throws<ArgumentException>(() => new SearchRun(new(root), n));
        var path = Write("prefs.json", "{\"Workers\":" + n + "}");
        Assert.Throws<InvalidDataException>(() => Preferences.Load(path));
    }

    [TestCase(TextSearch.PreviewBytes)]
    [TestCase(TextSearch.PreviewBytes + 1)]
    public void PreviewSizeLimit(int bytes)
    {
        var file = Write("sized", new string('a', bytes));
        var preview = TextSearch.Load(file, null, false, default);
        bool allowed = bytes == TextSearch.PreviewBytes;
        Assert.That(preview.Text.Length, Is.EqualTo(allowed ? bytes : 0));
        if (allowed) Assert.That(preview.Notice, Is.Empty);
        else Assert.That(preview.Notice, Does.Contain("8 MB"));
    }
}
