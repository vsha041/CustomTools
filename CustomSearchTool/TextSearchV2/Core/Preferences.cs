using System.Diagnostics;
using System.Text.Json;

namespace TextSearchV2;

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
