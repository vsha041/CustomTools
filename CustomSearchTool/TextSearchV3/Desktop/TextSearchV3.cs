using System.Buffers;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Enumeration;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Rendering;
using Microsoft.Win32;

namespace TextSearchV3;

#region Application

public partial class App : System.Windows.Application { }

#endregion

#region Search criteria and expressions

public enum MatchMode { Wildcards, PlainText, WholeWord, Regex, Boolean }

public sealed record Query(
    string Roots = "", string Names = "*", string Content = "", string Exclusions = "",
    MatchMode NameMode = MatchMode.Wildcards, MatchMode ContentMode = MatchMode.PlainText,
    bool NameCase = false, bool ContentCase = false, bool Recursive = true, bool SameLine = false,
    bool StopAfterFirstMatch = true);

public readonly record struct Hit(int Line, int Column, int Length);

public sealed class Expression
{
    private readonly List<Term> terms = [];
    private readonly Func<bool[], bool> evaluate;
    private readonly HashSet<int> positive = [];
    private readonly bool sensitive;
    public int Count => terms.Count;

    private readonly bool wildcard;

    private sealed class Term(string value, bool sensitive, Regex? regex, bool mask = false)
    {
        private readonly StringComparison comparison = sensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        // Only edge stars can be reduced to literal comparisons. Preserve invariant
        // regex case folding for non-ASCII names and the dot/newline rule.
        private readonly string? literal = mask ? SimpleLiteral(value) : null;
        private static string? SimpleLiteral(string pattern)
        {
            var part = pattern.Trim('*');
            return part.AsSpan().IndexOfAny('*', '?') < 0 && Ascii.IsValid(part) ? part : null;
        }

        public bool Matches(ReadOnlySpan<char> text)
        {
            if (regex is null) return text.Contains(value, comparison);
            if (literal is null || text.Contains('\n') ||
                (comparison == StringComparison.OrdinalIgnoreCase && !Ascii.IsValid(text)))
                return regex.IsMatch(text);
            if (value[0] == '*')
                return value[^1] == '*' ? text.Contains(literal, comparison) : text.EndsWith(literal, comparison);
            return value[^1] == '*' ? text.StartsWith(literal, comparison) : text.Equals(literal, comparison);
        }

        public long Collect(ReadOnlySpan<char> line, int number, List<Hit>? hits, CancellationToken token)
        {
            long count = 0;
            if (regex is not null)
            {
                foreach (var match in regex.EnumerateMatches(line))
                {
                    token.ThrowIfCancellationRequested();
                    if (hits?.Count < TextSearch.HitLimit) hits.Add(new(number, match.Index + 1, match.Length));
                    count++;
                }
            }
            else
            {
                int at = 0;
                while (at < line.Length)
                {
                    int offset = line[at..].IndexOf(value, comparison);
                    if (offset < 0) break;
                    at += offset;
                    token.ThrowIfCancellationRequested();
                    if (hits?.Count < TextSearch.HitLimit) hits.Add(new(number, at + 1, value.Length));
                    at += value.Length;
                    count++;
                }
            }
            return count;
        }
    }

    public static Regex Pattern(string pattern, bool sensitive) => new(pattern,
        RegexOptions.CultureInvariant | (sensitive ? RegexOptions.None : RegexOptions.IgnoreCase),
        TimeSpan.FromMilliseconds(500));

    public static string Glob(string mask) => Regex.Escape(mask).Replace(@"\*", ".*").Replace(@"\?", ".");
    public static string[] Parts(string list) => list.Split([';', '\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public Expression(string value, MatchMode mode, bool sensitive)
    {
        this.sensitive = sensitive;
        if (value.Length == 0) throw new ArgumentException("Please enter a search term.");
        if (mode == MatchMode.Boolean)
        {
            var parser = new BooleanParser(value, this);
            evaluate = parser.Parse();
        }
        else if (mode == MatchMode.Wildcards)
        {
            wildcard = true;
            var patterns = Parts(value);
            if (patterns.Length == 0) throw new ArgumentException("Enter a filename pattern.");
            foreach (var part in patterns)
            {
                int prefix = part.StartsWith('!') ? 1 : part.StartsWith("NOT:", StringComparison.OrdinalIgnoreCase) ? 4 : 0;
                var mask = part[prefix..];
                if (mask.Length == 0) throw new ArgumentException("Enter a pattern after the exclusion prefix.");
                Add(mask, prefix == 0, Pattern(@"\A" + Glob(mask) + @"\z", sensitive));
            }
            evaluate = flags =>
            {
                bool included = positive.Count == 0;
                for (int i = 0; i < flags.Length; i++)
                    if (flags[i])
                    {
                        if (!positive.Contains(i)) return false;
                        included = true;
                    }
                return included;
            };
        }
        else
        {
            var regex = mode switch
            {
                MatchMode.Regex => Pattern(value, sensitive),
                MatchMode.WholeWord => Pattern(@"(?<!\w)" + Regex.Escape(value) + @"(?!\w)", sensitive),
                _ => null
            };
            evaluate = Add(value, true, regex);
        }
    }

    private Func<bool[], bool> Add(string value, bool include, Regex? regex = null)
    {
        int index = terms.Count;
        terms.Add(new Term(value, sensitive, regex, wildcard));
        if (include) positive.Add(index);
        return flags => flags[index];
    }

    public bool IsMatch(ReadOnlySpan<char> text) => IsMatch(text, null);

    internal bool IsMatch(ReadOnlySpan<char> text, bool[]? scratch)
    {
        if (Count == 1 && positive.Count == 1) return terms[0].Matches(text);
        var flags = scratch ?? new bool[Count];
        Check(text, flags);
        return evaluate(flags);
    }

    public void Check(ReadOnlySpan<char> text, bool[] flags)
    {
        for (int i = 0; i < Count; i++) flags[i] = terms[i].Matches(text);
    }

    public bool Accepts(bool[] flags) => evaluate(flags);

    public long Collect(ReadOnlySpan<char> text, int line, bool[] flags, List<Hit>? hits, CancellationToken token)
    {
        long count = 0;
        for (int i = 0; i < Count; i++)
        {
            if (!positive.Contains(i))
            {
                flags[i] = terms[i].Matches(text);
                continue;
            }
            long found = terms[i].Collect(text, line, hits, token);
            flags[i] = found != 0;
            count += found;
        }
        return count;
    }

    // NOT binds tighter than AND (including adjacent terms), then OR.
    private sealed class BooleanParser
    {
        private readonly List<(string Kind, string Value)> tokens = [];
        private readonly Expression owner;
        private readonly Dictionary<string, int> indices;
        private int position;
        private string Current => tokens[position].Kind;

        public BooleanParser(string input, Expression owner)
        {
            this.owner = owner;
            indices = new(owner.sensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase);
            int i = 0;
            while (i < input.Length)
            {
                if (char.IsWhiteSpace(input[i])) { i++; continue; }
                if (tokens.Count >= 256) throw new ArgumentException("Use at most 256 Boolean tokens.");
                if (input[i] is '(' or ')') tokens.Add((input[i++].ToString(), ""));
                else if (input[i] == '"')
                {
                    var word = new StringBuilder();
                    i++;
                    while (i < input.Length && input[i] != '"')
                    {
                        if (input[i] == '\\' && i + 1 < input.Length && input[i + 1] == '"') i++;
                        word.Append(input[i++]);
                    }
                    if (i == input.Length || word.Length == 0) throw new ArgumentException("Check the quotes in the Boolean expression.");
                    i++;
                    tokens.Add(("term", word.ToString()));
                }
                else
                {
                    int start = i++;
                    while (i < input.Length && !char.IsWhiteSpace(input[i]) && input[i] is not ('(' or ')' or '"')) i++;
                    var word = input[start..i];
                    tokens.Add((word is "AND" or "OR" or "NOT" ? word : "term", word));
                }
            }
            tokens.Add(("end", ""));
        }

        public Func<bool[], bool> Parse()
        {
            var result = Or(false);
            if (Current != "end") throw new ArgumentException("Unexpected closing parenthesis.");
            return result;
        }

        private Func<bool[], bool> Or(bool negative)
        {
            var result = And(negative);
            while (Current == "OR")
            {
                position++;
                var left = result;
                var right = And(negative);
                result = f => left(f) || right(f);
            }
            return result;
        }

        private Func<bool[], bool> And(bool negative)
        {
            var result = Factor(negative);
            while (Current is "AND" or "term" or "NOT" or "(")
            {
                if (Current == "AND") position++;
                var left = result;
                var right = Factor(negative);
                result = f => left(f) && right(f);
            }
            return result;
        }

        private Func<bool[], bool> Factor(bool negative)
        {
            if (Current == "NOT")
            {
                position++;
                var inner = Factor(!negative);
                return f => !inner(f);
            }
            if (Current == "(")
            {
                position++;
                var inner = Or(negative);
                if (Current != ")") throw new ArgumentException("Missing closing parenthesis.");
                position++;
                return inner;
            }
            if (Current != "term") throw new ArgumentException("Expected a word or phrase in the Boolean expression.");
            var word = tokens[position++].Value;
            if (!indices.TryGetValue(word, out int index))
            {
                indices.Add(word, owner.Count);
                return owner.Add(word, !negative);
            }
            if (!negative) owner.positive.Add(index);
            return flags => flags[index];
        }
    }
}

#endregion

#region Text scanning and preview

public enum FileAvailability { Local, OnlineOnly, Link }

public static class FileAccessPolicy
{
    // IO_REPARSE_TAG_CLOUD and CLOUD_1 through CLOUD_F. A reparse point
    // alone is not evidence that this is a sync folder or needs a download.
    private const uint CloudTag = 0x9000001A, CloudVariantMask = 0x0000F000;
    private const FileAttributes RecallOnOpen = (FileAttributes)0x00040000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x00400000;
    private const uint Partial = 0x10, PartiallyOnDisk = 0x20;

    public static bool IsCloudTag(uint tag) => (tag & ~CloudVariantMask) == CloudTag;

    public static FileAvailability Classify(FileAttributes attributes, uint tag)
    {
        bool reparse = (attributes & FileAttributes.ReparsePoint) != 0;
        if (reparse && !IsCloudTag(tag)) return FileAvailability.Link;
        // Listing a cloud directory can fetch names and metadata. Never infer
        // the availability of a child file from the state of its parent.
        if ((attributes & FileAttributes.Directory) != 0) return FileAvailability.Local;
        if ((attributes & (FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess)) != 0)
            return FileAvailability.OnlineOnly;
        if (!reparse) return FileAvailability.Local;

        uint state;
        try { state = CfGetPlaceholderStateFromAttributeTag(attributes, tag); }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            throw new IOException("Windows cloud file status is unavailable.", ex);
        }
        if (state == uint.MaxValue || (state & 1) == 0)
            throw new IOException("Windows could not confirm cloud file availability.");
        return (state & (Partial | PartiallyOnDisk)) != 0 ? FileAvailability.OnlineOnly : FileAvailability.Local;
    }

    public static FileAvailability Inspect(string path)
    {
        // FindFirstFile returns metadata about the entry itself, without opening
        // its data stream or following a final symbolic link.
        var full = Path.GetFullPath(path);
        if (Path.GetPathRoot(full) == full) return FileAvailability.Local;
        if (full.Length >= 260 && !full.StartsWith(@"\\?\") && !full.StartsWith(@"\\.\"))
            full = full.StartsWith(@"\\") ? @"\\?\UNC\" + full[2..] : @"\\?\" + full;
        var handle = FindFirstFileW(full, out var entry);
        if (handle == -1) throw MetadataError();
        FindClose(handle);
        return Classify(entry.Attributes, entry.Tag);
    }

    internal static FileAvailability Inspect(Microsoft.Win32.SafeHandles.SafeFileHandle handle)
    {
        // Check the actual handle as well, in case the path changed since enumeration.
        if (!GetFileInformationByHandleEx(handle, 9 /* FileAttributeTagInfo */, out var info, 8))
            throw MetadataError();
        // Outside directory enumeration RecallOnOpen shares a bit with FILE_ATTRIBUTE_EA.
        return Classify(info.Attributes & ~RecallOnOpen, info.Tag);
    }

    public static string Notice(FileAvailability state) => state switch
    {
        FileAvailability.OnlineOnly => "Online-only or partially downloaded. Make this file available locally, then select it again.",
        FileAvailability.Link => "This link cannot be opened here. Select the original local file instead.",
        _ => ""
    };

    private static IOException MetadataError()
    {
        var error = new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        return new IOException("Cannot verify file availability. " + error.Message, error);
    }

    // Only the attributes and dwReserved0 (reparse tag) of WIN32_FIND_DATAW are used.
    [StructLayout(LayoutKind.Explicit, Size = 592)]
    private struct FindData
    {
        [FieldOffset(0)] public FileAttributes Attributes;
        [FieldOffset(36)] public uint Tag;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AttributeTag
    {
        public FileAttributes Attributes;
        public uint Tag;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint FindFirstFileW(string path, out FindData data);

    [DllImport("kernel32.dll")]
    private static extern bool FindClose(nint handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetFileInformationByHandleEx(Microsoft.Win32.SafeHandles.SafeFileHandle handle,
        int kind, out AttributeTag info, uint size);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("CldApi.dll", ExactSpelling = true)]
    private static extern uint CfGetPlaceholderStateFromAttributeTag(FileAttributes attributes, uint tag);
}

public record Scan(bool Matches, long Count, bool Binary = false, FileAvailability Availability = FileAvailability.Local);
public record Preview(string Text, List<Hit> Hits, string Notice, FileAvailability Availability = FileAvailability.Local);

public static class TextSearch
{
    public const int HitLimit = 50_000;
    public const int PreviewBytes = 8 * 1024 * 1024;

    private static FileStream? OpenLocal(string path, out FileAvailability state)
    {
        state = FileAccessPolicy.Inspect(path);
        if (state != FileAvailability.Local) return null;
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
        try
        {
            state = FileAccessPolicy.Inspect(stream.SafeFileHandle);
            if (state == FileAvailability.Local) return stream;
        }
        catch { stream.Dispose(); throw; }
        stream.Dispose();
        return null;
    }

    // One buffer set per worker, never shared between concurrent reads.
    internal sealed class Buffers(int terms)
    {
        public readonly char[] Block = new char[8192];
        public readonly bool[] Flags = new bool[terms];
        public readonly bool[] Seen = new bool[terms];
        public ArrayBufferWriter<char>? Partial;
    }

    public static Scan File(string path, Expression expr, bool sameLine,
        ManualResetEventSlim gate, CancellationToken token) =>
        File(path, expr, sameLine, gate, token, new Buffers(expr.Count), false);

    internal static Scan File(string path, Expression expr, bool sameLine,
        ManualResetEventSlim gate, CancellationToken token, Buffers buffers, bool firstOnly)
    {
        token.ThrowIfCancellationRequested();
        using var stream = OpenLocal(path, out var state);
        if (stream is null) return new(false, 0, Availability: state);
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 4096);
        return Read(reader, expr, sameLine, null, gate, token, buffers, firstOnly);
    }

    public static Preview Load(string path, Expression? expr, bool sameLine, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var stream = OpenLocal(path, out var state);
        if (stream is null) return new("", [], FileAccessPolicy.Notice(state), state);
        if (stream.Length > PreviewBytes) return new("", [], "Over 8 MB. Open in your external editor to view this file.");
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 16 * 1024);
        var text = reader.ReadToEnd();
        token.ThrowIfCancellationRequested();
        var hits = new List<Hit>();
        using var source = new StringReader(text);
        var result = Read(source, expr, sameLine, hits, null, token, new Buffers(expr?.Count ?? 0), false);
        if (result.Binary) return new("", [], "Binary or unsupported encoding. No text preview.");
        if (!result.Matches) return new(text, [], "This file no longer matches the search.");
        hits.Sort((a, b) => a.Line == b.Line ? a.Column.CompareTo(b.Column) : a.Line.CompareTo(b.Line));
        return new(text, hits, result.Count > HitLimit ? $"Navigation limited to {HitLimit:N0} hits." : "");
    }

    private static Scan Read(TextReader reader, Expression? expr, bool sameLine, List<Hit>? hits,
        ManualResetEventSlim? gate, CancellationToken token, Buffers buffers, bool firstOnly)
    {
        var flags = buffers.Flags;
        var seen = buffers.Seen;
        Array.Clear(seen);
        bool anyLine = false;
        long count = 0;
        int lineNo = 0;
        const int maxLineChars = 16 * 1024 * 1024;
        var buffer = buffers.Block;
        // Keep small scratch space across files, but release unusually long lines.
        if (buffers.Partial is { Capacity: > 65536 }) buffers.Partial = null;
        var partial = buffers.Partial;
        partial?.ResetWrittenCount();
        bool previousCr = false;
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            token.ThrowIfCancellationRequested();
            gate?.Wait(token);
            var block = buffer.AsSpan(0, read);
            if (block.IndexOfAnyInRange('\0', '\b') >= 0 || block.Contains('\uFFFD'))
                return new(false, 0, true);
            if (expr is null) continue;
            if (previousCr && block[0] == '\n') block = block[1..];
            previousCr = buffer[read - 1] == '\r';
            while (!block.IsEmpty)
            {
                int end = block.IndexOfAny('\r', '\n');
                int length = end < 0 ? block.Length : end;
                if ((partial?.WrittenCount ?? 0) + length > maxLineChars)
                    throw new IOException("A text line exceeded the 16 million character limit.");

                // Complete lines are views into the worker buffer. Copy only split lines.
                ReadOnlySpan<char> line = block[..length];
                if (end < 0 || partial is { WrittenCount: > 0 })
                {
                    partial ??= buffers.Partial = new ArrayBufferWriter<char>(buffer.Length);
                    partial.Write(line);
                    if (end < 0) break;
                    line = partial.WrittenSpan;
                }
                if (Process(line)) return new(true, 1);
                partial?.ResetWrittenCount();
                bool crlf = block[end] == '\r' && end + 1 < block.Length && block[end + 1] == '\n';
                block = block[(end + (crlf ? 2 : 1))..];
            }
        }
        if (partial is { WrittenCount: > 0 } && Process(partial.WrittenSpan)) return new(true, 1);
        return new(expr is null || (sameLine ? anyLine : expr.Accepts(seen)), count);

        bool Process(ReadOnlySpan<char> line)
        {
            token.ThrowIfCancellationRequested();
            gate?.Wait(token);
            lineNo++;
            if (firstOnly) return expr!.IsMatch(line);

            int savedHits = hits?.Count ?? 0;
            long lineCount = expr!.Collect(line, lineNo, flags, hits, token);
            if (sameLine)
            {
                if (!expr.Accepts(flags))
                {
                    // Only accepted lines contribute to the Boolean preview.
                    if (hits is not null) hits.RemoveRange(savedHits, hits.Count - savedHits);
                    return false;
                }
                anyLine = true;
            }
            else
            {
                for (int i = 0; i < flags.Length; i++) seen[i] |= flags[i];
            }
            count += lineCount;
            return false;
        }
    }
}

#endregion

#region Search workers and directory traversal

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

#endregion

#region Preferences and history

public sealed class Preferences
{
    public int Workers { get; set; } = 2;
    public string Editor { get; set; } = FindCode();
    public string Arguments { get; set; } = "--goto \"{file}:{line}:{column}\"";
    public List<Query> History { get; set; } = [];
    public SortedDictionary<string, Query> Favorites { get; set; } = [];
    public SortedDictionary<string, string> Filters { get; set; } = [];

    private static string FindCode()
    {
        foreach (string path in new[] {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code", "Code.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Microsoft VS Code", "Code.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft VS Code", "Code.exe") })
            if (File.Exists(path)) return path;
        return "";
    }

    public ProcessStartInfo EditorCommand(string file, int line, int column)
    {
        if (!File.Exists(Editor)) throw new ArgumentException("Choose an editor executable in Settings.");
        if (!Arguments.Contains("{file}")) throw new ArgumentException("Editor arguments must include {file}.");
        return new ProcessStartInfo(Editor, Arguments.Replace("{line}", line.ToString())
            .Replace("{column}", column.ToString()).Replace("{file}", file)) { UseShellExecute = false };
    }

    public void Remember(Query item)
    {
        History.RemoveAll(q => q == item);
        History.Insert(0, item);
        if (History.Count > 20) History.RemoveRange(20, History.Count - 20);
    }

    public static Preferences Load(string file)
    {
        if (!File.Exists(file)) return new();
        var data = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(file));
        if (data is null || data.Workers is < 1 or > 64 || data.History is null ||
            data.Filters is null || data.Favorites is null || data.Arguments is null || data.Editor is null ||
            data.History.Any(InvalidQuery) || data.Favorites.Values.Any(InvalidQuery) ||
            data.Filters.Values.Any(value => value is null))
            throw new InvalidDataException("Invalid settings.");
        return data;

        // JSON can supply null entries and out-of-range numeric enum values.
        static bool InvalidQuery(Query? q) => q is null || q.Roots is null || q.Names is null ||
            q.Content is null || q.Exclusions is null || !Enum.IsDefined(q.NameMode) ||
            !Enum.IsDefined(q.ContentMode) || q.ContentMode == MatchMode.Wildcards;
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, file, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

#endregion

#region Main window and match highlighting

public partial class MainWindow : Window
{
    private readonly string settingsPath;
    private Preferences prefs;
    private readonly ObservableCollection<Result> rows = [];
    private readonly DispatcherTimer pump = new() { Interval = TimeSpan.FromMilliseconds(60) };
    private readonly Stopwatch watch = new();
    private SearchRun? run;
    private Channel<Result>? pending;
    private bool active;
    private bool closing;
    private string state = "Ready";
    private CancellationTokenSource? previewStop;
    private readonly HitColorizer colors = new();
    private int current = -1;
    private List<Hit> hits = [];

    public MainWindow() : this(Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "TextSearchV3", "settings.json")) { }

    public MainWindow(string settingsFile)
    {
        settingsPath = settingsFile;
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        try { prefs = Preferences.Load(settingsPath); }
        catch (Exception e)
        {
            prefs = new();
            Status.Text = "Settings could not be loaded. " + e.Message;
        }
        NameMode.ItemsSource = new[] { "Wildcards", "Plain text", "Whole word", "Regex", "Boolean" };
        ContentMode.ItemsSource = new[] { "Plain text", "Whole word", "Regex", "Boolean" };
        Apply(prefs.History.FirstOrDefault() ?? new Query());
        Results.ItemsSource = rows;
        Viewer.TextArea.TextView.LineTransformers.Add(colors);
        Viewer.Options.EnableHyperlinks = false;
        Viewer.Options.EnableEmailHyperlinks = false;
        pump.Tick += (_, _) => Flush();
        UpdateWorkers();
        Loaded += (_, _) => { if (Roots.Text.Length == 0) Roots.Focus(); else ContentTerm.Focus(); };
    }

    private Query ReadCriteria() => new(Roots.Text, Names.Text, ContentTerm.Text, Exclusions.Text,
        (MatchMode)NameMode.SelectedIndex, (MatchMode)(ContentMode.SelectedIndex + 1),
        NameCase.IsChecked == true, ContentCase.IsChecked == true,
        Recursive.IsChecked == true, Scope.SelectedIndex == 1, FirstMatch.IsChecked == true);

    private void Apply(Query q)
    {
        Roots.Text = q.Roots;
        Names.Text = q.Names;
        ContentTerm.Text = q.Content;
        Exclusions.Text = q.Exclusions;
        NameMode.SelectedIndex = (int)q.NameMode;
        ContentMode.SelectedIndex = (int)q.ContentMode - 1;
        NameCase.IsChecked = q.NameCase;
        ContentCase.IsChecked = q.ContentCase;
        Recursive.IsChecked = q.Recursive;
        Scope.SelectedIndex = q.SameLine ? 1 : 0;
        FirstMatch.IsChecked = q.StopAfterFirstMatch;
    }

    private void ModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Scope != null) Scope.Visibility = ContentMode.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed;
        if (FirstMatch != null) FirstMatch.IsEnabled = ContentMode.SelectedIndex != 3;
    }

    private void UpdateWorkers() => WorkerInfo.Text = prefs.Workers == 1 ? "1 worker" : $"{prefs.Workers} workers";
    private void Alert(string message) => MessageBox.Show(this, message, "TextSearchV3", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Save()
    {
        try { prefs.Save(settingsPath); }
        catch (Exception e) { Alert("Could not save settings. " + e.Message); }
    }

    private void SetActive(bool running)
    {
        active = running;
        Criteria.IsEnabled = Start.IsEnabled = !running;
        Pause.IsEnabled = Stop.IsEnabled = running;
        Pause.Content = "Pause";
        Details.IsEnabled = true;
        StatusLight.Fill = running ? Brushes.DodgerBlue : Brushes.SeaGreen;
    }

    private async void StartClick(object sender, RoutedEventArgs e)
    {
        if (active) return;
        SearchRun next;
        try { next = new SearchRun(ReadCriteria(), prefs.Workers); }
        catch (Exception ex) { Alert(ex.Message); return; }
        run?.Dispose();
        run = next;
        prefs.Remember(run.Query);
        Save();
        rows.Clear();
        Results.SelectedItem = null;
        EmptyResults.Visibility = Visibility.Visible;
        EmptyTitle.Text = "Searching…";
        EmptyHint.Text = "Results appear as files are found.";
        state = "Searching";
        SetActive(true);
        watch.Restart();
        // Backpressure keeps discovery from queuing an entire drive for the UI.
        pending = Channel.CreateBounded<Result>(new BoundedChannelOptions(2048) { SingleReader = true });
        pump.Start();
        Flush();
        try
        {
            await run.ExecuteAsync(pending.Writer.WriteAsync);
            while (pending.Reader.TryPeek(out _) && !closing)
            {
                Flush();
                await Dispatcher.Yield(DispatcherPriority.Background);
            }
            state = run.Cancelled ? "Stopped" : "Completed";
        }
        catch (Exception ex)
        {
            state = "Failed";
            if (!closing) Alert(ex.Message);
        }
        finally
        {
            pump.Stop();
            watch.Stop();
            if (closing) run.Dispose();
            else
            {
                SetActive(false);
                if (state != "Completed" || run.Errors > 0) StatusLight.Fill = Brushes.DarkOrange;
                EmptyTitle.Text = state == "Completed" ? "No matching files" : state;
                EmptyHint.Text = run.Errors == 0 && run.CloudSkipped == 0
                    ? "Check your criteria or search another folder." : "Some items were unavailable. See Details.";
                Flush();
                if (rows.Count > 0 && Results.SelectedItem is null) Results.SelectedIndex = 0;
            }
        }
    }

    private void Flush()
    {
        if (run is null || pending is null) return;
        for (int i = 0; i < 500 && pending.Reader.TryRead(out var item); i++) rows.Add(item);
        if (rows.Count != 0) EmptyResults.Visibility = Visibility.Collapsed;
        ResultsTitle.Text = $"Results   {rows.Count:N0}";
        Status.Text = $"{state}   •   {run.Checked:N0} checked   •   {run.Scanned:N0} read   •   {run.CloudSkipped:N0} cloud skipped   •   {run.Binary:N0} binary / unsupported   •   {run.Excluded:N0} excluded folders   •   {run.Links:N0} links skipped   •   {run.Errors:N0} errors";
        Status.ToolTip = Status.Text;
        Elapsed.Text = $"{watch.Elapsed.TotalSeconds:N2} s";
    }

    private void PauseClick(object sender, RoutedEventArgs e)
    {
        if (!active || run is null) return;
        if (run.Paused) { run.Resume(); state = "Searching"; Pause.Content = "Pause"; }
        else { run.Pause(); state = "Paused"; Pause.Content = "Resume"; }
        Flush();
    }

    private void StopClick(object sender, RoutedEventArgs e)
    {
        if (!active) return;
        Stop.IsEnabled = Pause.IsEnabled = false;
        state = "Stopping";
        run!.Cancel();
        Flush();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        closing = true;
        pump.Stop();
        previewStop?.Cancel();
        if (active) run?.Cancel(); else run?.Dispose();
    }

    private async void SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        previewStop?.Cancel();
        var row = Results.SelectedItem as Result;
        Copy.IsEnabled = row != null;
        OpenEditor.IsEnabled = false;
        Prev.IsEnabled = Next.IsEnabled = false;
        FileTitle.Text = row?.Name ?? "Preview";
        FileTitle.ToolTip = row?.Path;
        Notice.Visibility = Visibility.Collapsed;
        HitInfo.Text = "";
        current = -1;
        hits = [];
        colors.Reset(hits);
        Viewer.SyntaxHighlighting = null;
        Viewer.Text = "";
        EmptyViewer.Visibility = Visibility.Visible;
        PreviewHint.Text = row is null ? "Select a file to preview its contents." : "Loading…";
        if (row is null || run is null) return;
        var query = run.Content;
        var sameLine = run.SameLine;
        using var source = new CancellationTokenSource();
        previewStop = source;
        try
        {
            var preview = await Task.Run(() => TextSearch.Load(row.Path, query, sameLine, source.Token));
            if (source.IsCancellationRequested) return;
            EmptyViewer.Visibility = Visibility.Collapsed;
            OpenEditor.IsEnabled = preview.Availability == FileAvailability.Local;
            if (preview.Notice.Length > 0)
            {
                Notice.Text = preview.Notice;
                Notice.Visibility = Visibility.Visible;
            }
            if (preview.Availability != FileAvailability.Local) return;
            hits = preview.Hits;
            colors.Reset(hits);
            Viewer.SyntaxHighlighting = HighlightingManager.Instance.GetDefinitionByExtension(Path.GetExtension(row.Name).ToLowerInvariant());
            Viewer.Text = preview.Text;
            Viewer.ScrollToHome();
            if (hits.Count > 0)
            {
                Prev.IsEnabled = Next.IsEnabled = true;
                Navigate(1);
            }
            else HitInfo.Text = query == null ? "" : "0 hits";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!source.IsCancellationRequested)
            {
                PreviewHint.Text = "Preview unavailable";
                Notice.Text = ex.Message;
                Notice.Visibility = Visibility.Visible;
            }
        }
        finally { if (previewStop == source) previewStop = null; }
    }

    private void Navigate(int direction)
    {
        if (hits.Count == 0) return;
        current = (current + direction + hits.Count) % hits.Count;
        var target = hits[current];
        colors.Active = target;
        Viewer.TextArea.Caret.Offset = Viewer.Document.GetOffset(target.Line, target.Column);
        Viewer.TextArea.TextView.Redraw();
        Viewer.ScrollTo(target.Line, target.Column);
        HitInfo.Text = $"{current + 1:N0} / {hits.Count:N0}";
    }

    private void NextClick(object sender, RoutedEventArgs e) => Navigate(1);
    private void PrevClick(object sender, RoutedEventArgs e) => Navigate(-1);

    private void CopyClick(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not Result row) return;
        try { Clipboard.SetText(row.Path); }
        catch (Exception ex) { Alert(ex.Message); }
    }

    private void ResultDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is DataGridRow)
            EditorClick(sender, e);
    }

    private void EditorClick(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not Result row) return;
        try
        {
            if (!File.Exists(row.Path)) throw new FileNotFoundException("File is no longer available.");
            if (!CanOpenSelectedFile(row)) return;
            if (!File.Exists(prefs.Editor))
            {
                if (!EditSettings() || !CanOpenSelectedFile(row)) return;
            }
            var caret = Viewer.TextArea.Caret;
            Process.Start(prefs.EditorCommand(row.Path, caret.Line, caret.Column))?.Dispose();
        }
        catch (Exception ex) { Alert(ex.Message); }
    }

    private bool CanOpenSelectedFile(Result row)
    {
        // Covers double-click, the menu and Ctrl+Enter even if the preview is still loading.
        var availability = FileAccessPolicy.Inspect(row.Path);
        if (availability == FileAvailability.Local) return true;
        OpenEditor.IsEnabled = false;
        Notice.Text = FileAccessPolicy.Notice(availability);
        Notice.Visibility = Visibility.Visible;
        return false;
    }

    private void ExploreClick(object sender, RoutedEventArgs e)
    {
        if (Results.SelectedItem is not Result row) return;
        try { Process.Start("explorer.exe", $"/select,\"{row.Path}\"")?.Dispose(); }
        catch (Exception ex) { Alert(ex.Message); }
    }

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F3) Navigate(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1);
        else if (e.Key == Key.Escape && active) StopClick(sender, e);
        else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) EditorClick(sender, e);
        else if (e.Key == Key.F1) HelpClick(sender, e);
        else if (e.Key == Key.F5 || (e.Key == Key.Enter && Keyboard.FocusedElement is TextBox && Criteria.IsKeyboardFocusWithin))
            StartClick(sender, e);
        else return;
        e.Handled = true;
    }
}

internal sealed class HitColorizer : DocumentColorizingTransformer
{
    private ILookup<int, Hit> lines = Array.Empty<Hit>().ToLookup(h => h.Line);
    public Hit Active { get; set; }
    public void Reset(IEnumerable<Hit> hits)
    {
        lines = hits.ToLookup(h => h.Line);
        Active = default;
    }
    protected override void ColorizeLine(DocumentLine line)
    {
        if (Active.Line == line.LineNumber && line.Length != 0)
            ChangeLinePart(line.Offset, line.EndOffset, el => el.TextRunProperties.SetBackgroundBrush(Brushes.LemonChiffon));
        foreach (var hit in lines[line.LineNumber])
        {
            int start = line.Offset + hit.Column - 1;
            if (hit.Length == 0 || start + hit.Length > line.EndOffset) continue;
            ChangeLinePart(start, start + hit.Length, el =>
            {
                el.TextRunProperties.SetBackgroundBrush(hit == Active ? Brushes.Aquamarine : Brushes.Gold);
                el.TextRunProperties.SetForegroundBrush(Brushes.Black);
            });
        }
    }
}

#endregion

#region Dialogs and menus

public partial class MainWindow
{
    private void BrowseClick(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFolderDialog { Multiselect = true, Title = "Choose one or more search folders" };
        var first = Expression.Parts(Roots.Text).FirstOrDefault();
        if (Directory.Exists(first)) picker.InitialDirectory = first;
        if (picker.ShowDialog(this) == true) Roots.Text = string.Join("; ", picker.FolderNames);
    }

    private void ResetClick(object sender, RoutedEventArgs e) => Apply(new Query());

    private static MenuItem Item(string label, Action click, bool enabled = true)
    {
        var item = new MenuItem { Header = new TextBlock { Text = label, MaxWidth = 620, TextTrimming = TextTrimming.CharacterEllipsis },
            IsEnabled = enabled, ToolTip = label };
        item.Click += (_, _) => click();
        return item;
    }

    private static ContextMenu Menu(object sender) => new()
    {
        PlacementTarget = (UIElement)sender, Placement = PlacementMode.Bottom
    };

    private void HistoryClick(object sender, RoutedEventArgs e)
    {
        var menu = Menu(sender);
        foreach (var q in prefs.History)
            menu.Items.Add(Item($"{q.Names}   {q.Content}   —   {q.Roots}", () => Apply(q), !active));
        if (prefs.History.Count > 0) menu.Items.Add(new Separator());
        menu.Items.Add(Item("Clear history", () => { prefs.History.Clear(); Save(); }, prefs.History.Count != 0));
        menu.IsOpen = true;
    }

    private void FavoritesClick(object sender, RoutedEventArgs e) =>
        SavedMenu(sender, prefs.Favorites, "favorite", ReadCriteria(), Apply);

    private void FiltersClick(object sender, RoutedEventArgs e) =>
        SavedMenu(sender, prefs.Filters, "filter", Exclusions.Text, text => Exclusions.Text = text);

    private void SavedMenu<T>(object sender, SortedDictionary<string, T> saved, string kind, T value, Action<T> apply)
    {
        var menu = Menu(sender);
        menu.Items.Add(Item($"Save current {kind}…", () =>
        {
            var name = new TextBox { MaxLength = 80 };
            var panel = new StackPanel();
            panel.Children.Add(LabelFor("Name"));
            panel.Children.Add(name);
            var dialog = Dialog("Save " + kind, panel, 400);
            dialog.Loaded += (_, _) => name.Focus();
            Buttons(panel, dialog, () =>
            {
                var key = name.Text.Trim();
                if (key.Length == 0) return "Enter a name.";
                if (saved.ContainsKey(key) && MessageBox.Show(dialog, $"Replace “{key}”?", "Confirm",
                    MessageBoxButton.YesNo) != MessageBoxResult.Yes) return "";
                saved[key] = value;
                Save();
                return null;
            });
            dialog.ShowDialog();
        }, !active && (value is not string str || !string.IsNullOrWhiteSpace(str))));
        if (saved.Count > 0)
        {
            menu.Items.Add(new Separator());
            var remove = new MenuItem { Header = "Remove…" };
            foreach (var (key, entry) in saved)
            {
                var item = Item(key, () => apply(entry), !active);
                item.ToolTip = entry?.ToString();
                menu.Items.Add(item);
                remove.Items.Add(Item(key, () => { saved.Remove(key); Save(); }));
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(remove);
        }
        menu.IsOpen = true;
    }

    private Window Dialog(string title, StackPanel panel, int width)
    {
        panel.Margin = new Thickness(20, 12, 20, 18);
        return new Window { Owner = this, Title = title, Width = width, WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.Height, Content = panel,
            Background = Brushes.White, FontSize = 13, Foreground = Foreground, ShowInTaskbar = false };
    }

    private static TextBlock LabelFor(string label) => new() { Text = label, FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 9, 0, 6), TextWrapping = TextWrapping.Wrap };

    private void Buttons(StackPanel panel, Window window, Func<string?> validate)
    {
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 16, 0, 0) };
        var save = new Button { Content = "Save", Style = (Style)FindResource("Primary"), IsDefault = true,
            Margin = new Thickness(8, 0, 0, 0), MinWidth = 80 };
        save.Click += (_, _) =>
        {
            var message = validate();
            if (message == null) window.DialogResult = true;
            else if (message.Length > 0) MessageBox.Show(window, message, window.Title);
        };
        footer.Children.Add(new Button { Content = "Cancel", IsCancel = true });
        footer.Children.Add(save);
        panel.Children.Add(footer);
    }

    private void SettingsClick(object sender, RoutedEventArgs e) => EditSettings();

    private bool EditSettings()
    {
        var panel = new StackPanel();
        var dialog = Dialog("Settings", panel, 570);
        var workers = new TextBox { Text = prefs.Workers.ToString(), MaxLength = 2, Width = 68, HorizontalAlignment = HorizontalAlignment.Left };
        var editor = new TextBox { Text = prefs.Editor };
        var args = new TextBox { Text = prefs.Arguments };
        var browse = new Button { Content = "Browse…", Margin = new Thickness(8, 0, 0, 0) };
        var path = new DockPanel();
        DockPanel.SetDock(browse, Dock.Right);
        path.Children.Add(browse);
        path.Children.Add(editor);
        browse.Click += (_, _) =>
        {
            var picker = new OpenFileDialog { Filter = "Applications (*.exe)|*.exe" };
            if (picker.ShowDialog(dialog) == true) editor.Text = picker.FileName;
        };
        panel.Children.Add(LabelFor("Concurrent file-search workers (1–64)"));
        panel.Children.Add(workers);
        panel.Children.Add(new TextBlock { Text = "Applies to the next search. Windows schedules the workers.", Margin = new Thickness(0, 5, 0, 4) });
        panel.Children.Add(LabelFor("External editor executable"));
        panel.Children.Add(path);
        panel.Children.Add(LabelFor("Arguments"));
        panel.Children.Add(args);
        panel.Children.Add(new TextBlock { Text = "VS Code     --goto \"{file}:{line}:{column}\"\nNotepad++     -n{line} -c{column} \"{file}\"\nOther editors     \"{file}\"",
            Margin = new Thickness(0, 8, 0, 0), LineHeight = 20, Foreground = (Brush)FindResource("Dim") });
        Buttons(panel, dialog, () =>
        {
            if (!int.TryParse(workers.Text, out int n) || n is < 1 or > 64) return "Enter a worker count from 1 to 64.";
            var exe = editor.Text.Trim().Trim('"');
            if (exe.Length > 0 && (!File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                return "Select a valid editor .exe file.";
            if (!args.Text.Contains("{file}")) return "Include {file} in the arguments.";
            prefs.Workers = n;
            prefs.Editor = exe;
            prefs.Arguments = args.Text;
            UpdateWorkers();
            Save();
            return null;
        });
        return dialog.ShowDialog() == true;
    }

    private void Info(string title, string text)
    {
        var panel = new StackPanel();
        var dialog = Dialog(title, panel, 680);
        panel.Children.Add(new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            BorderThickness = new Thickness(0), MaxHeight = Math.Min(SystemParameters.WorkArea.Height * .65, 550),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 6, 4, 10) });
        panel.Children.Add(new Button { Content = "Close", IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 84 });
        dialog.ShowDialog();
    }

    private void DetailsClick(object sender, RoutedEventArgs e)
    {
        if (run == null) return;
        var q = run.Query;
        Info("Search details", $"{Status.Text}\n\nLook in     {q.Roots}\nFile name     {q.Names}  ({q.NameMode})\nContaining text     {q.Content}  ({q.ContentMode})\nExclude folders     {q.Exclusions}\n\n" +
            $"Cloud files skipped during content search: {run.CloudSkipped:N0}\n" +
            "Online-only files can match by name. Content search, preview and editor launch require local data. " +
            "Listing synced folders can retrieve names and metadata. Junctions and symbolic links are skipped. " +
              (run.FirstOnly ? "First match per file (1+). Later binary data may go undetected." :
                  "Binary or unsupported content is skipped only when searching text.") + "\n\nErrors (first 100)\n" +
            (run.Errors == 0 ? "None" : string.Join("\n", run.Issues)));
    }

    private void HelpClick(object sender, RoutedEventArgs e) => Info("Search help", """
        FILE NAME
        *.cs;*.xaml;!*.g.cs    Include C# and XAML files except generated C#.
        Wildcards match the full name. * matches any sequence and ? matches one character. Prefix an exclusion with ! or NOT: in each mask.

        CONTAINING TEXT
        Leave blank for filename-only searches. Plain text matches substrings, Whole word uses word boundaries, and .NET regex runs on each line.
        Stop after first match shows 1+ per file and can miss later binary data. Uncheck for exact counts. Boolean searches and previews always scan fully.
        Boolean example    ("invalid operation" OR exception) AND NOT debug
        Operators are uppercase. Adjacent terms imply AND. Whole file permits terms on different lines. Same line requires the complete expression on a line. Negative-only matches may have zero hits.

        LOCATIONS AND EXCLUSIONS
        Separate search roots and excluded folder patterns with semicolons.
        .git;bin;obj;build*    Skip matching folders at any level, case-insensitively.
        *onedrive*;*one drive*;*one - drive*    Skip folder paths containing these names.
        Saved filters store the exclusion field. Favorites store all criteria.

        CLOUD FILES
        Online-only files can match by name. Content search, preview and Open in editor require a local copy.
        The cloud skipped count covers content searches only. Listing synced folders can retrieve metadata.

        KEYBOARD
        Enter or F5    Search                 Esc    Stop
        F3 / Shift+F3    Next / previous hit
        Ctrl+Enter    Open in editor at the caret
        Double-click a result to open it. Right-click for file actions.
        """);
}

#endregion
