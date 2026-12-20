using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace TextSearchV3.Tests;

public sealed partial class SearchTests
{
    // Reference implementation owns the input list, line splitting, counting and coordinates.
    // It deliberately does not use the application's parser, scanner or filename matcher.
    private static List<Hit> Reference(string path, string term, MatchMode mode, bool sensitive)
    {
        var comparison = sensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var regex = mode == MatchMode.PlainText ? null : new Regex(
            mode == MatchMode.WholeWord ? @"\b" + Regex.Escape(term) + @"\b" : term,
            RegexOptions.CultureInvariant | (sensitive ? RegexOptions.None : RegexOptions.IgnoreCase));
        var expected = new List<Hit>();
        var lines = File.ReadAllLines(path);
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (regex is not null)
            {
                foreach (Match match in regex.Matches(line))
                    expected.Add(new(i + 1, match.Index + 1, match.Length));
            }
            else
            {
                int offset = 0;
                while (true)
                {
                    int index = line.IndexOf(term, offset, comparison);
                    if (index < 0) break;
                    expected.Add(new(i + 1, index + 1, term.Length));
                    offset = index + term.Length;
                }
            }
        }
        return expected;
    }

    [TestCase(173, MatchMode.PlainText, false)]
    [TestCase(817, MatchMode.PlainText, true)]
    [TestCase(271, MatchMode.WholeWord, false)]
    [TestCase(613, MatchMode.WholeWord, true)]
    [TestCase(359, MatchMode.Regex, false)]
    [TestCase(941, MatchMode.Regex, true)]
    public async Task CompareWithIndependentReader(int seed, MatchMode mode, bool sensitive)
    {
        var random = new Random(seed);
        string[] tokens = ["café", "CAFÉ", "😀", "カナ", "_exception", "exception", "EXCEPTION", "exceptional", " ", ""];
        string[] endings = ["\r", "\n", "\r\n"];
        Encoding[] encodings = [new UTF8Encoding(false), Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32];
        var term = mode == MatchMode.Regex ? "exc[eE]ption|café" : "exception";
        var expected = new Dictionary<string, int>();
        for (int i = 0; i < 32; i++)
        {
            var text = new StringBuilder();
            if (i == 0) text.Append(' ', 8188).Append("exception\r\nexception");
            if (i > 1)
            {
                int lines = random.Next(2, 16);
                for (int j = 0; j < lines; j++)
                {
                    text.Append(' ', random.Next(5) == 0 ? random.Next(8180, 8205) : random.Next(60));
                    int parts = random.Next(1, 8);
                    for (int k = 0; k < parts; k++) text.Append(tokens[random.Next(tokens.Length)]);
                    if (j < lines - 1 || i % 2 == 0) text.Append(endings[random.Next(3)]);
                }
            }
            var path = Write($"d{i % 3}/file{i}.cs", text.ToString(), encodings[i % encodings.Length]);
            var hits = Reference(path, term, mode, sensitive);
            if (hits.Count != 0) expected.Add(path, hits.Count);
            var preview = TextSearch.Load(path, new(term, mode, sensitive), false, default);
            Assert.That(preview.Text, Is.EqualTo(text.ToString()), $"seed {seed}, {path}");
            Assert.That(preview.Hits, Is.EqualTo(hits), $"seed {seed}, {path}");
        }
        Write("skip.txt", "exception");
        foreach (int workers in new[] { 1, 8 })
        foreach (bool first in new[] { true, false })
        {
            string context = $"seed {seed}, workers {workers}, first {first}";
            var q = new Query(root, "*.cs", term, ContentMode: mode, ContentCase: sensitive, StopAfterFirstMatch: first);
            var rows = await Search(q, workers);
            Assert.That(rows.Select(r => r.Path), Is.EquivalentTo(expected.Keys), context);
            foreach (var row in rows)
            {
                Assert.That(row.Hits, Is.EqualTo(first ? 1 : expected[row.Path]), $"{context}, {row.Path}");
                Assert.That(row.FirstOnly, Is.EqualTo(first), context);
            }
        }
    }
}
