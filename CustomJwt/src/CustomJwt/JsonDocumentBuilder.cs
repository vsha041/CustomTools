using System.Text.RegularExpressions;
using System.Windows.Documents;

namespace CustomJwt;

/// <summary>Turns formatted JSON into coloured text. Colours are resource references, so they follow the theme.</summary>
internal static partial class JsonDocumentBuilder
{
    public static IEnumerable<Paragraph> Build(string json)
    {
        foreach (var line in json.ReplaceLineEndings("\n").Split('\n'))
        {
            var paragraph = new Paragraph();
            var position = 0;
            foreach (Match match in JsonToken().Matches(line))
            {
                paragraph.Inlines.Add(new Run(line[position..match.Index]));
                paragraph.Inlines.Add(Colored(match.Value, match switch
                {
                    _ when match.Groups["name"].Success => "JsonNameBrush",
                    _ when match.Groups["string"].Success => "JsonStringBrush",
                    _ when match.Groups["literal"].Success => "JsonLiteralBrush",
                    _ => "JsonNumberBrush",
                }));
                position = match.Index + match.Length;
            }

            paragraph.Inlines.Add(new Run(line[position..]));
            yield return paragraph;
        }
    }

    public static Run Colored(string text, string brushKey)
    {
        var run = new Run(text);
        run.SetResourceReference(TextElement.ForegroundProperty, brushKey);
        return run;
    }

    [GeneratedRegex("""(?<name>"(?:\\.|[^"\\])*"(?=:))|(?<string>"(?:\\.|[^"\\])*")|(?<literal>\b(?:true|false|null)\b)|-?\d[\d.eE+-]*""")]
    private static partial Regex JsonToken();
}
