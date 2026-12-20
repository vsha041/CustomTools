using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using NetClipboard.Core;
using NetClipboard.Services;

namespace NetClipboard.Views;

public partial class SettingsWindow : Window
{
    private readonly App _app;
    private HotkeyBinding _hotkey;

    internal SettingsWindow(App app)
    {
        _app = app;
        InitializeComponent();

        var settings = app.Settings;
        _hotkey = settings.Hotkey;
        HotkeyBox.Text = KeyNames.Describe(_hotkey);
        MaxEntriesBox.Text = settings.MaxEntries.ToString();
        ExpireCheck.IsChecked = settings.ExpireEnabled;
        ExpireDaysBox.Text = settings.ExpireAfterDays.ToString();
        SearchModeBox.SelectedIndex = (int)settings.SearchMode;
        StartupCheck.IsChecked = StartupRegistration.IsEnabled();
        DataFolderText.Text = app.DataDirectory;
    }

    private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = ToHotkeyModifiers(Keyboard.Modifiers);

        // Let Tab and Esc work normally when pressed on their own.
        if (modifiers == HotkeyModifiers.None && key is Key.Tab or Key.Escape)
        {
            return;
        }

        e.Handled = true;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt
            or Key.LWin or Key.RWin)
        {
            return; // wait for the main key
        }

        if (modifiers == HotkeyModifiers.None && key is not (>= Key.F1 and <= Key.F24))
        {
            ShowError("Use at least one of Ctrl, Alt, Shift or Win with the key (or a function key on its own).");
            return;
        }

        _hotkey = new HotkeyBinding(modifiers, KeyInterop.VirtualKeyFromKey(key));
        HotkeyBox.Text = KeyNames.Describe(_hotkey);
        ShowError(null);
    }

    // While recording, turn the current hotkey off so pressing it here doesn't open the history.
    private void OnHotkeyFocus(object sender, KeyboardFocusChangedEventArgs e) => _app.SuspendHotkey();

    private void OnHotkeyBlur(object sender, KeyboardFocusChangedEventArgs e) => _app.ResumeHotkey();

    protected override void OnClosed(EventArgs e)
    {
        _app.ResumeHotkey();
        base.OnClosed(e);
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(MaxEntriesBox.Text.Trim(), out var maxEntries)
            || maxEntries < AppSettings.MinMaxEntries || maxEntries > AppSettings.MaxMaxEntries)
        {
            ShowError($"Number of clips must be between {AppSettings.MinMaxEntries} and {AppSettings.MaxMaxEntries:N0}.");
            return;
        }

        if (!int.TryParse(ExpireDaysBox.Text.Trim(), out var days)
            || days < AppSettings.MinExpireDays || days > AppSettings.MaxExpireDays)
        {
            ShowError($"Days must be between {AppSettings.MinExpireDays} and {AppSettings.MaxExpireDays}.");
            return;
        }

        var settings = new AppSettings
        {
            Hotkey = _hotkey,
            MaxEntries = maxEntries,
            ExpireEnabled = ExpireCheck.IsChecked == true,
            ExpireAfterDays = days,
            SearchMode = (SearchMode)Math.Max(0, SearchModeBox.SelectedIndex),
        };

        var error = _app.ApplySettings(settings, StartupCheck.IsChecked == true);
        if (error is not null)
        {
            ShowError(error);
            return;
        }

        Close();
    }

    private void OnOpenDataFolder(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo { FileName = _app.DataDirectory, UseShellExecute = true });

    private void ShowError(string? message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = message is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static HotkeyModifiers ToHotkeyModifiers(ModifierKeys keys)
    {
        var result = HotkeyModifiers.None;
        if (keys.HasFlag(ModifierKeys.Control)) result |= HotkeyModifiers.Control;
        if (keys.HasFlag(ModifierKeys.Shift)) result |= HotkeyModifiers.Shift;
        if (keys.HasFlag(ModifierKeys.Alt)) result |= HotkeyModifiers.Alt;
        if (keys.HasFlag(ModifierKeys.Windows)) result |= HotkeyModifiers.Windows;
        return result;
    }
}
