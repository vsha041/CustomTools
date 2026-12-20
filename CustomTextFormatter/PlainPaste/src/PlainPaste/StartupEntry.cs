using Microsoft.Win32;

namespace PlainPaste;

/// <summary>
/// The "start when I sign in" entry. It lives under HKEY_CURRENT_USER, so it needs no admin rights and
/// only affects this user.
/// </summary>
internal sealed class StartupEntry(string command, string root = @"Software\Microsoft\Windows\CurrentVersion")
{
    private const string Name = "PlainPaste";

    private string RunKey => $@"{root}\Run";
    private string ApprovedKey => $@"{root}\Explorer\StartupApproved\Run";

    public static StartupEntry ForThisApp() => new($"\"{Environment.ProcessPath}\"");

    public bool IsEnabled => Read(RunKey) is string value
        && string.Equals(value, command, StringComparison.OrdinalIgnoreCase) && !IsTurnedOffInWindows;

    /// <summary>
    /// True when the user switched the entry off in Task Manager or Settings. Windows then ignores it, and
    /// only the user should turn it back on there.
    /// </summary>
    public bool IsTurnedOffInWindows => Read(ApprovedKey) is byte[] { Length: > 0 } state && (state[0] & 1) == 1;

    public void Enable()
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        key.SetValue(Name, command);
    }

    public void Disable()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(Name, throwOnMissingValue: false);
    }

    private static object? Read(string path)
    {
        using var key = Registry.CurrentUser.OpenSubKey(path);
        return key?.GetValue(Name);
    }
}
