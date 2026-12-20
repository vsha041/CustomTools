using System.IO;
using Microsoft.Win32;

namespace NetClipboard.Services;

/// <summary>
/// One-time move from the app's old name, DittoByClaude: carries over the data folder (history and
/// settings) and replaces the old "start when I sign in" entry. Does nothing once done.
/// </summary>
internal static class LegacyMigration
{
    private const string LegacyName = "DittoByClaude";
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>
    /// Moves %LOCALAPPDATA%\DittoByClaude to <paramref name="newDirectory"/> if the new folder doesn't exist yet.
    /// Returns a message for the log, or null when there was nothing to move.
    /// </summary>
    public static string? MoveDataFolder(string newDirectory)
    {
        var oldDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LegacyName);
        if (Directory.Exists(newDirectory) || !Directory.Exists(oldDirectory))
        {
            return null;
        }

        try
        {
            Directory.Move(oldDirectory, newDirectory);
            return $"Moved the data folder from {oldDirectory} to {newDirectory}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Usually DittoByClaude is still running and has the database open. Start empty; the old folder stays as it was.
            return $"Couldn't move the old data folder {oldDirectory} (is DittoByClaude still running?): {ex.Message}";
        }
    }

    /// <summary>
    /// If the old DittoByClaude startup entry exists, removes it and turns startup on for this app instead.
    /// Returns true when an entry was replaced.
    /// </summary>
    public static bool ReplaceStartupEntry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        if (key?.GetValue(LegacyName) is null)
        {
            return false;
        }

        key.DeleteValue(LegacyName, throwOnMissingValue: false);
        StartupRegistration.SetEnabled(true);
        return true;
    }
}
