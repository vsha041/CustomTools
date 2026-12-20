using System.IO;

namespace NetClipboard.Services;

/// <summary>A small text log in the data folder. Never logs clip contents, only what happened.</summary>
internal static class Log
{
    private const long MaxSize = 1024 * 1024;
    private static readonly object Gate = new();
    private static string? _path;

    public static void Initialize(string directory)
    {
        _path = Path.Combine(directory, "log.txt");
        try
        {
            if (File.Exists(_path) && new FileInfo(_path).Length > MaxSize)
            {
                File.Move(_path, _path + ".old", overwrite: true);
            }
        }
        catch (IOException)
        {
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message}: {ex}");

    private static void Write(string level, string message)
    {
        if (_path is null)
        {
            return;
        }

        lock (Gate)
        {
            try
            {
                File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {message}{Environment.NewLine}");
            }
            catch (IOException)
            {
            }
        }
    }
}
