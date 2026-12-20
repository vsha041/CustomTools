using System.Collections.Concurrent;
using System.IO.Enumeration;
using System.Text.RegularExpressions;
using System.Threading.Channels;

namespace TextSearchV2;

public record Result(string Path, long? Hits, bool FirstOnly = false)
{
    public string HitsDisplay => FirstOnly ? "1+" : Hits?.ToString("N0") ?? "";
    public string Name => System.IO.Path.GetFileName(Path);
    public string Folder => System.IO.Path.GetDirectoryName(Path)!;
}

public sealed class SearchRun : IDisposable
{
    private readonly string[] roots;
    private readonly Expression? names;
    private readonly Regex[] folders;
    private readonly ManualResetEventSlim gate = new(true);
    private readonly CancellationTokenSource stop = new();
    private readonly int workers;
    private readonly ConcurrentQueue<string> issues = new();
    private int checkedFiles, scanned, binary, excluded, errors, links, found, cloudSkipped;
    public int Checked => Volatile.Read(ref checkedFiles);
    public int Scanned => Volatile.Read(ref scanned);
    public int Binary => Volatile.Read(ref binary);
    public int CloudSkipped => Volatile.Read(ref cloudSkipped);
    public int Excluded => Volatile.Read(ref excluded);
    public int Errors => Volatile.Read(ref errors);
    public int Links => Volatile.Read(ref links);
    public int Found => Volatile.Read(ref found);
    public string[] Issues => issues.ToArray();
    public Query Query { get; }
    public Expression? Content { get; }
    public bool SameLine => Query.ContentMode == MatchMode.Boolean && Query.SameLine;
    public bool FirstOnly => Content is not null && Query.StopAfterFirstMatch &&
        Query.ContentMode is MatchMode.PlainText or MatchMode.WholeWord or MatchMode.Regex;
    public bool Paused => !gate.IsSet;
    public bool Cancelled => stop.IsCancellationRequested;

    public SearchRun(Query query, int workers)
    {
        if (workers is < 1 or > 64) throw new ArgumentException("Choose between 1 and 64 workers.");
        this.workers = workers;
        Query = query;
        roots = Expression.Parts(query.Roots).Select(r => Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(Environment.ExpandEnvironmentVariables(r.Trim('"'))))).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (roots.Length == 0) throw new ArgumentException("Choose a folder to search.");
        foreach (var root in roots)
            if (!Directory.Exists(root) && !File.Exists(root))
                throw new ArgumentException($"Cannot access this location: {root}");
        names = string.IsNullOrWhiteSpace(query.Names) ? null : new(query.Names, query.NameMode, query.NameCase);
        Content = query.Content.Length == 0 ? null : new(query.Content, query.ContentMode, query.ContentCase);
        folders = Expression.Parts(query.Exclusions).Select(mask => Expression.Pattern(
            @"(?:\A|\\)" + Expression.Glob(mask.Replace('/', '\\').TrimEnd('\\')) + @"\z", false)).ToArray();
    }

    public void Pause() => gate.Reset();
    public void Resume() => gate.Set();
    public void Cancel() => stop.Cancel();

    private void Report(string path, Exception ex)
    {
        if (Interlocked.Increment(ref errors) <= 100)
            issues.Enqueue($"{path} — {ex.Message}");
    }

    private static bool Skippable(Exception ex) => ex is IOException or UnauthorizedAccessException
        or RegexMatchTimeoutException or System.Security.SecurityException;

    public async Task ExecuteAsync(Func<Result, CancellationToken, ValueTask> emit)
    {
        var token = stop.Token;
        var queue = Channel.CreateBounded<string>(new BoundedChannelOptions(512) { SingleWriter = true });
        async Task Produce()
        {
            var nameFlags = names is null ? null : new bool[names.Count];
            try
            {
                var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var pending = new Stack<string>(roots.Reverse());
                var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false };
                while (pending.TryPop(out var dir))
                {
                    gate.Wait(token);
                    if (!visited.Add(dir)) continue;
                    try
                    {
                        if (!Directory.Exists(dir))
                        {
                            if (!File.Exists(dir)) throw new DirectoryNotFoundException("Folder unavailable.");
                            if (MatchesName(Path.GetFileName(dir.AsSpan())))
                                await queue.Writer.WriteAsync(dir, token);
                            continue;
                        }
                        if (FileAccessPolicy.Inspect(dir) == FileAvailability.Link)
                        {
                            Interlocked.Increment(ref links);
                            continue;
                        }
                        if (folders.Any(mask => mask.IsMatch(dir))) { Interlocked.Increment(ref excluded); continue; }
                        var entries = new FileSystemEnumerable<(string Path, bool Directory)>(dir,
                            static (ref FileSystemEntry entry) => (entry.ToFullPath(), entry.IsDirectory), options)
                        {
                            ShouldIncludePredicate = Include
                        };
                        foreach (var item in entries)
                        {
                            if (item.Directory) pending.Push(item.Path);
                            else await queue.Writer.WriteAsync(item.Path, token);
                        }
                    }
                    catch (Exception ex) when (Skippable(ex)) { Report(dir, ex); }
                }
            }
            finally { queue.Writer.TryComplete(); }

            bool Include(ref FileSystemEntry entry)
            {
                gate.Wait(token);
                if (entry.IsDirectory) return Query.Recursive;
                try { return MatchesName(entry.FileName); }
                catch (RegexMatchTimeoutException ex) { Report(entry.ToFullPath(), ex); return false; }
            }

            bool MatchesName(ReadOnlySpan<char> name)
            {
                Interlocked.Increment(ref checkedFiles);
                return names is null || names.IsMatch(name, nameFlags);
            }
        }

        async Task Consume()
        {
            var buffers = Content is null ? null : new TextSearch.Buffers(Content.Count);
            await foreach (var path in queue.Reader.ReadAllAsync(token))
            {
                gate.Wait(token);
                Scan? scan = null;
                if (Content is not null)
                {
                    try { scan = TextSearch.File(path, Content, SameLine, gate, token, buffers!, FirstOnly); }
                    catch (Exception ex) when (Skippable(ex)) { Report(path, ex); continue; }
                    if (scan.Availability == FileAvailability.OnlineOnly)
                    {
                        Interlocked.Increment(ref cloudSkipped);
                        continue;
                    }
                    if (scan.Availability == FileAvailability.Link)
                    {
                        Interlocked.Increment(ref links);
                        continue;
                    }
                    Interlocked.Increment(ref scanned);
                    if (scan.Binary) Interlocked.Increment(ref binary);
                    if (!scan.Matches) continue;
                }
                gate.Wait(token);
                await emit(new Result(path, scan?.Count, FirstOnly), token);
                Interlocked.Increment(ref found);
            }
        }

        async Task Guard(Func<Task> action)
        {
            try { await action(); }
            catch (OperationCanceledException) when (Cancelled) { }
            catch { Cancel(); throw; }
        }
        var tasks = Enumerable.Range(0, workers).Select(_ => Task.Run(() => Guard(Consume))).ToList();
        tasks.Add(Task.Run(() => Guard(Produce)));
        await Task.WhenAll(tasks);
    }

    public void Dispose()
    {
        gate.Dispose();
        stop.Dispose();
    }
}
