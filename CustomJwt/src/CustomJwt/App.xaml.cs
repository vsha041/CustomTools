using System.Windows;
using Microsoft.Win32;

namespace CustomJwt;

public partial class App : Application
{
    private ResourceDictionary? _palette;

    public bool IsDark { get; private set; }

    /// <summary>Switches WPF's built-in light/dark theme together with this app's own text colours.</summary>
    public void SetTheme(bool dark)
    {
        IsDark = dark;
        ThemeMode = dark ? ThemeMode.Dark : ThemeMode.Light;

        var palette = new ResourceDictionary
        {
            Source = new Uri($"/CustomJwt;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative),
        };
        Resources.MergedDictionaries.Add(palette);
        if (_palette is not null)
        {
            Resources.MergedDictionaries.Remove(_palette);
        }

        _palette = palette;
    }

    private void OnStartup(object sender, StartupEventArgs e)
    {
        SetTheme(WindowsUsesDarkTheme());
        new MainWindow().Show();
    }

    /// <summary>Only reads the setting. The app never writes to the registry.</summary>
    private static bool WindowsUsesDarkTheme()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is 0;
    }
}
