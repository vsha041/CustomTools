using System.Diagnostics;
using System.IO;
using NUnit.Framework;

namespace TextSearchV2.Tests;

public sealed partial class SearchTests
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(20);

    [Test]
    public async Task WorkerCountsAgree()
    {
        for (int i = 1; i <= 100; ++i)
            Write($"{i % 5}/{i}.cs", string.Concat(Enumerable.Repeat("find\n", i)));
        var q = new Query(root, "*.cs", "find", StopAfterFirstMatch: false);
        var single = await Search(q, 1);
        Assert.That(single, Has.Length.EqualTo(100));
        foreach (var row in single)
            Assert.That(row.Hits, Is.EqualTo(long.Parse(Path.GetFileNameWithoutExtension(row.Name))));
        Assert.That(await Search(q, 8), Is.EqualTo(single));
    }

    [Test]
    public async Task ThousandsOfSmallFilesWithRepeatedNames()
    {
        var expected = new List<string>();
        for (int i = 0; i < 3000; ++i)
            expected.Add(Write($"{i / 100}/{i % 100}.cs", "find"));
        var rows = await Search(new(root, "*.cs", "find"), 8);
        Assert.That(rows.Select(r => r.Path), Is.EquivalentTo(expected));
    }

    [Test]
    public void CancelDuringLargeFileRead()
    {
        var file = Write("large", new string('x', 4 * 1024 * 1024) + "\nend");
        using var stop = new CancellationTokenSource();
        using var gate = new ManualResetEventSlim(false);
        Exception? error = null;
        // TextSearch.File checks this gate after reading its first block.
        var thread = new Thread(() =>
        {
            try { TextSearch.File(file, new("end", MatchMode.PlainText, false), false, gate, stop.Token); }
            catch (Exception e) { error = e; }
        }) { IsBackground = true };
        thread.Start();
        try
        {
            Assert.That(SpinWait.SpinUntil(() =>
                thread.ThreadState.HasFlag(System.Threading.ThreadState.WaitSleepJoin), Deadline), Is.True);
            Assert.Throws<IOException>(() => { using var probe = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None); });
        }
        finally { stop.Cancel(); Assert.That(thread.Join(Deadline), Is.True); }
        Assert.That(error, Is.InstanceOf<OperationCanceledException>());
        using var reopened = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);
    }

    [Test]
    public async Task PauseResumeCycles()
    {
        for (int i = 0; i < 12; i++) Write($"{i}", "yes");
        using var run = new SearchRun(new(root, Content: "yes"), 1);
        using var paused = new SemaphoreSlim(0);
        int count = 0;
        var task = run.ExecuteAsync((_, _) =>
        {
            if (Interlocked.Increment(ref count) <= 5) { run.Pause(); paused.Release(); }
            return ValueTask.CompletedTask;
        });
        try
        {
            for (int i = 1; i <= 5; i++)
            {
                Assert.That(await paused.WaitAsync(Deadline), Is.True);
                Assert.That(run.Paused, Is.True);
                Assert.That(Volatile.Read(ref count), Is.EqualTo(i));
                run.Resume();
            }
            await task.WaitAsync(Deadline);
            Assert.That(run.Found, Is.EqualTo(12));
            Assert.That(run.Errors, Is.Zero);
        }
        finally { run.Cancel(); await task.WaitAsync(Deadline); }
    }

    [Test]
    public async Task CancelWithFullPathQueue()
    {
        for (int i = 0; i < 540; i++) Write($"{i}", "");
        using var run = new SearchRun(new(root), 1);
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = run.ExecuteAsync(async (_, ct) =>
        {
            waiting.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
        });
        try
        {
            await waiting.Task.WaitAsync(Deadline);
            // One in the callback, 512 queued and one blocked on the next write.
            Assert.That(SpinWait.SpinUntil(() => run.Checked == 514, Deadline), Is.True);
        }
        finally { run.Cancel(); await task.WaitAsync(Deadline); }
        Assert.That(run.Found, Is.Zero);
        Assert.That(run.Cancelled, Is.True);
    }

    [Test]
    public async Task DeletedBetweenEnumerationAndRead()
    {
        var first = Write("first", "match");
        var missing = Write("missing", "match");
        var last = Write("last", "match");
        using var run = new SearchRun(new($"{first};{missing};{last}", Content: "match"), 1);
        var rows = new List<string>();
        await run.ExecuteAsync((row, _) =>
        {
            rows.Add(row.Path);
            if (row.Path == first)
            {
                Assert.That(SpinWait.SpinUntil(() => run.Checked == 3, Deadline), Is.True);
                File.Delete(missing);
            }
            return ValueTask.CompletedTask;
        }).WaitAsync(Deadline + Deadline);
        Assert.That(rows, Is.EqualTo(new[] { first, last }));
        Assert.That(run.Errors, Is.EqualTo(1));
        Assert.That(run.Issues.Single(), Does.Contain(missing).And.Contain("Cannot verify file availability"));
        Assert.That(run.Scanned, Is.EqualTo(2));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task OfflineFileNeverOpened(bool firstOnly)
    {
        var file = Write("offline", "needle");
        File.SetAttributes(file, FileAttributes.Offline);
        try
        {
            using var locked = File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            using var run = new SearchRun(new(root, Content: "needle", StopAfterFirstMatch: firstOnly), 1);
            await run.ExecuteAsync((_, _) => throw new AssertionException("Emitted an offline file"));
            Assert.That(run.CloudSkipped, Is.EqualTo(1));
            Assert.That(run.Scanned + run.Errors, Is.Zero);
        }
        finally { File.SetAttributes(file, FileAttributes.Normal); }
    }

    [Test]
    public void AvailabilityLookupFailureAbortsReadAndPreview()
    {
        var missing = Path.Combine(root, "gone.cs");
        using var gate = new ManualResetEventSlim(true);
        var term = new Expression("x", MatchMode.PlainText, false);
        Assert.That(() => TextSearch.File(missing, term, false, gate, default),
            Throws.TypeOf<IOException>().With.Message.Contains("Cannot verify file availability"));
        Assert.That(() => TextSearch.Load(missing, term, false, default),
            Throws.TypeOf<IOException>().With.Message.Contains("Cannot verify file availability"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task DirectoryJunctionIsNotTraversed(bool explicitRoot)
    {
        var local = Write("source.cs", "needle");
        var child = Directory.CreateDirectory(Path.Combine(root, "child")).FullName;
        var link = Path.Combine(child, "back");
        // Constant, fixture-relative operands. Remove the junction itself before fixture cleanup.
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"),
            "/d /c mklink /J back ..") { WorkingDirectory = child, UseShellExecute = false,
            CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
        try
        {
            using var process = new Process { StartInfo = start };
            try { process.Start(); }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode is 5 or 1260)
            {
                Assert.Ignore("Junction fixture creation blocked by host policy: " + e.Message);
            }
            await process.WaitForExitAsync().WaitAsync(Deadline);
            if (process.ExitCode != 0)
                Assert.Ignore("Cannot create a directory junction on this host: " + process.StandardError.ReadToEnd());
            Assert.That(FileAccessPolicy.Inspect(link), Is.EqualTo(FileAvailability.Link));
            using var run = new SearchRun(new(explicitRoot ? link : root, "*.cs", "needle"), 1);
            var paths = new List<string>();
            await run.ExecuteAsync((r, _) => { paths.Add(r.Path); return ValueTask.CompletedTask; }).WaitAsync(Deadline);
            Assert.That(paths, Is.EqualTo(explicitRoot ? Array.Empty<string>() : new[] { local }));
            Assert.That(run.Links, Is.EqualTo(1));
            Assert.That(run.Errors, Is.Zero);
        }
        finally { if (Directory.Exists(link)) Directory.Delete(link); }
    }

    [Test]
    public async Task SymbolicFileLinkBlocked()
    {
        var target = Write("target", "needle");
        var link = Path.Combine(root, "link.cs");
        try { File.CreateSymbolicLink(link, target); }
        catch (Exception e) when (e is UnauthorizedAccessException or PlatformNotSupportedException ||
            e is IOException && (e.HResult & 0xffff) is 1 or 5 or 50 or 1314)
        {
            Assert.Ignore("Cannot create file symlinks on this host: " + e.Message);
        }
        try
        {
            Assert.That((await Search(new(root, "*.cs"))).Single().Path, Is.EqualTo(link));
            using var run = new SearchRun(new(root, "*.cs", "needle"), 1);
            await run.ExecuteAsync((_, _) => throw new AssertionException("Followed a file link"));
            Assert.That(run.Links, Is.EqualTo(1));
            Assert.That(run.Scanned + run.Errors, Is.Zero);
            Assert.That(TextSearch.Load(link, null, false, default).Availability, Is.EqualTo(FileAvailability.Link));
        }
        finally { File.Delete(link); }
    }

    [Test]
    public async Task HiddenAndSystemEntries()
    {
        var hidden = Write("hidden.cs", "match");
        var system = Write("sub/system.cs", "match");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        File.SetAttributes(system, FileAttributes.System);
        File.SetAttributes(Path.GetDirectoryName(system)!, FileAttributes.Hidden);
        var rows = await Search(new(root, "*.cs", "match"));
        Assert.That(rows.Select(r => r.Path), Is.EquivalentTo(new[] { hidden, system }));
    }

    [Test]
    public async Task LongWindowsPath()
    {
        string file;
        try { file = Write(Path.Combine(new string('a', 128), new string('b', 128), "long.cs"), "target"); }
        catch (PathTooLongException e) { Assert.Ignore("Long path fixture not supported: " + e.Message); return; }
        Assert.That(file.Length, Is.GreaterThan(260));
        Assert.That((await Search(new(root, "*.cs", "target"))).Single().Path, Is.EqualTo(file));
        Assert.That(TextSearch.Load(file, null, false, default).Text, Is.EqualTo("target"));
    }
}
