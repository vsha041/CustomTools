using Microsoft.Win32;

namespace NetClipboard.Services;

/// <summary>
/// "Run at startup" through HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// This is per-user and needs no admin rights.
/// </summary>
internal static class StartupRegistration
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "NetClipboard";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(ValueName) is string;
    }

    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
        if (enabled)
        {
            key.SetValue(ValueName, Command);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }

    /// <summary>If startup is on but points at an older copy (e.g. after a rebuild elsewhere), point it at this one.</summary>
    public static void RefreshPathIfEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
        if (key?.GetValue(ValueName) is string current && !string.Equals(current, Command, StringComparison.OrdinalIgnoreCase))
        {
            key.SetValue(ValueName, Command);
            Log.Info("Updated the startup entry to this copy of the app.");
        }
    }

    private static string Command => $"\"{Environment.ProcessPath}\"";
}
