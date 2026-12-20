using System.IO;
using System.Windows;
using System.Windows.Threading;
using NetClipboard.Core;
using NetClipboard.Services;
using NetClipboard.Views;
using Microsoft.Data.Sqlite;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard;

/// <summary>
/// Starts everything and connects it: clipboard capture, the hotkey, the tray icon, the history window and pasting.
/// The app has no main window; it lives in the notification area.
/// </summary>
public partial class App : Application
{
    private const string AppName = "NetClipboard";

    private readonly DispatcherTimer _captureTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly DispatcherTimer _retentionTimer = new() { Interval = TimeSpan.FromHours(1) };
    private Mutex? _singleInstance;
    private string _settingsPath = string.Empty;
    private MessageWindow? _messages;
    private ClipboardAccess? _clipboard;
    private TrayIcon? _tray;
    private PopupWindow? _popup;
    private SettingsWindow? _settingsWindow;
    private int _captureRetries;

    internal ClipStore Store { get; private set; } = null!;
    internal AppSettings Settings { get; private set; } = new();
    internal string DataDirectory { get; private set; } = string.Empty;
    internal bool IsExiting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandledException;

        _singleInstance = new Mutex(initiallyOwned: true, @"Local\NetClipboard-SingleInstance", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show("NetClipboard is already running. Look for its icon in the notification area.", AppName,
                MessageBoxButton.OK, MessageBoxImage.Information);
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown();
            return;
        }

        try
        {
            Start();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException or InvalidOperationException)
        {
            Log.Error("Startup failed", ex);
            MessageBox.Show($"NetClipboard couldn't start:\n\n{ex.Message}", AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            ExitApp();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Cleanup();
        base.OnExit(e);
    }

    private void Start()
    {
        // NETCLIPBOARD_DATA_DIR lets you keep the database somewhere else (handy for testing).
        var customDirectory = Environment.GetEnvironmentVariable("NETCLIPBOARD_DATA_DIR");
        string? migration = null;
        if (string.IsNullOrEmpty(customDirectory))
        {
            DataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);
            migration = LegacyMigration.MoveDataFolder(DataDirectory); // the app used to be called DittoByClaude
        }
        else
        {
            DataDirectory = customDirectory;
        }

        Directory.CreateDirectory(DataDirectory);
        Log.Initialize(DataDirectory);
        Log.Info($"Starting {AppName} {typeof(App).Assembly.GetName().Version} from {Environment.ProcessPath}");
        if (migration is not null)
        {
            Log.Info(migration);
        }

        _settingsPath = Path.Combine(DataDirectory, "settings.json");
        var firstRun = !File.Exists(_settingsPath);
        Settings = SettingsStore.Load(_settingsPath);
        if (firstRun)
        {
            SettingsStore.Save(_settingsPath, Settings);
        }

        Store = new ClipStore(Path.Combine(DataDirectory, "clips.db"));
        Store.Initialize();
        ApplyRetention();

        _messages = new MessageWindow();
        _messages.ClipboardUpdated += OnClipboardUpdated;
        _messages.HotkeyPressed += () => ShowHistory(fromHotkey: true);
        _clipboard = new ClipboardAccess(_messages.Handle);
        _popup = new PopupWindow(this);
        _popup.Prewarm();
        _tray = new TrayIcon(() => ShowHistory(fromHotkey: false), ShowSettings, ExitApp);

        _captureTimer.Tick += OnCaptureTick;
        _retentionTimer.Tick += (_, _) => ApplyRetention();
        _retentionTimer.Start();

        try
        {
            if (LegacyMigration.ReplaceStartupEntry())
            {
                Log.Info("Replaced the old DittoByClaude startup entry with a NetClipboard one.");
            }

            StartupRegistration.RefreshPathIfEnabled();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Log.Error("Couldn't check the startup entry", ex);
        }

        var hotkey = KeyNames.Describe(Settings.Hotkey);
        if (!_messages.RegisterHotkey(Settings.Hotkey))
        {
            Log.Error($"Hotkey {hotkey} is already in use.");
            _tray.ShowBalloon("Hotkey not available",
                $"{hotkey} is already used by another app. Right-click the tray icon > Settings to pick another one.", warning: true);
            return;
        }

        Log.Info($"Hotkey {hotkey} registered.");
        if (firstRun)
        {
            _tray.ShowBalloon("NetClipboard is running", $"Copy things as usual. Press {hotkey} to open your clipboard history.");
        }
    }

    /// <summary>Opens the history window, or closes it if the hotkey is pressed while it's already open.</summary>
    internal void ShowHistory(bool fromHotkey)
    {
        if (_popup is null)
        {
            return;
        }

        if (_popup.IsVisible)
        {
            if (fromHotkey && _popup.IsActive)
            {
                _popup.Hide();
            }
            else
            {
                Log.Info($"History already open; bringing it to the front: {_popup.TakeFocus()}.");
            }

            return;
        }

        // Paste only into the window that was in front when the hotkey was pressed. From the tray there is
        // none (the taskbar is in front), so the clip is just put on the clipboard.
        var target = fromHotkey ? PasteTarget.FromForegroundWindow() : IntPtr.Zero;
        var anchor = WindowPlacement.GetAnchor(fromHotkey ? GetForegroundWindow() : IntPtr.Zero);
        var activation = _popup.ShowFor(target, anchor);
        Log.Info($"Opened history ({(fromHotkey ? "hotkey" : "tray")}): {activation}; paste target {(target == IntPtr.Zero ? "none (clipboard only)" : "found")}.");
    }

    /// <summary>
    /// Puts the clip on the clipboard (all its formats, or only its plain text), moves it to the top
    /// of the history, then pastes it into <paramref name="target"/>.
    /// </summary>
    internal async Task PasteAsync(ClipSummary clip, bool plainText, IntPtr target)
    {
        if (_clipboard is null)
        {
            return;
        }

        var formats = Store.GetFormats(clip.Id);
        if (formats.Count == 0)
        {
            return;
        }

        bool written;
        if (plainText)
        {
            var text = ClipContent.GetPlainText(formats);
            if (text is null)
            {
                return;
            }

            _popup?.Hide();
            written = _clipboard.WriteText(text);
        }
        else
        {
            _popup?.Hide();
            written = _clipboard.Write(formats);
        }

        if (!written)
        {
            _tray?.ShowBalloon("Couldn't paste", "Another app is holding the clipboard. Try again.", warning: true);
            return;
        }

        Store.MoveToTop(clip.Id);
        await PasteSender.PasteIntoAsync(target);
    }

    /// <summary>Saves new settings and applies them. Returns an error message, or null when everything worked.</summary>
    internal string? ApplySettings(AppSettings newSettings, bool runAtStartup)
    {
        newSettings.Normalize();
        if (_messages is not null && !_messages.RegisterHotkey(newSettings.Hotkey))
        {
            _messages.RegisterHotkey(Settings.Hotkey);
            return $"{KeyNames.Describe(newSettings.Hotkey)} is already used by another app. Pick a different hotkey.";
        }

        Settings = newSettings;
        SettingsStore.Save(_settingsPath, Settings);
        ApplyRetention();
        _popup?.RefreshIfVisible();

        try
        {
            StartupRegistration.SetEnabled(runAtStartup);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Log.Error("Couldn't change the startup entry", ex);
            return "Settings were saved, but Windows didn't allow changing 'Run at startup'. Your organisation may block it.";
        }

        return null;
    }

    /// <summary>Turns the global hotkey off while the settings window is recording a new one.</summary>
    internal void SuspendHotkey() => _messages?.UnregisterHotkey();

    internal void ResumeHotkey() => _messages?.RegisterHotkey(Settings.Hotkey);

    private void ShowSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(this);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void OnClipboardUpdated()
    {
        if (_clipboard is null || ClipboardAccess.CurrentSequence == _clipboard.LastWriteSequence)
        {
            return; // this app's own paste
        }

        // Wait briefly: apps often update the clipboard several times in a row.
        _captureRetries = 0;
        _captureTimer.Stop();
        _captureTimer.Start();
    }

    private void OnCaptureTick(object? sender, EventArgs e)
    {
        _captureTimer.Stop();
        if (_clipboard is null || ClipboardAccess.CurrentSequence == _clipboard.LastWriteSequence)
        {
            return;
        }

        var status = _clipboard.TryRead(out var formats);
        if (status == ReadStatus.Busy)
        {
            if (++_captureRetries <= 5)
            {
                _captureTimer.Start();
            }
            else
            {
                Log.Error("Gave up reading the clipboard: another app kept it open.");
            }

            return;
        }

        if (status != ReadStatus.Ok)
        {
            return;
        }

        try
        {
            var thumbnail = ClipContent.GetKind(formats) == ClipKind.Image ? ThumbnailFactory.Create(formats) : null;
            var result = Store.Add(formats, thumbnail);
            Log.Info($"Captured clip {result.Id} ({(result.IsNew ? "new" : "already saved, moved to top")}; {string.Join(", ", formats.Select(f => f.Format))}).");
            if (result.IsNew)
            {
                ApplyRetention();
            }

            _popup?.RefreshIfVisible();
        }
        catch (SqliteException ex)
        {
            Log.Error("Couldn't save a clip", ex);
        }
    }

    private void ApplyRetention()
    {
        try
        {
            var deleted = Store.ApplyRetention(Settings.MaxEntries, Settings.EffectiveExpireDays);
            if (deleted > 0)
            {
                Log.Info($"Deleted {deleted} old clip(s).");
            }
        }
        catch (SqliteException ex)
        {
            Log.Error("Couldn't delete old clips", ex);
        }
    }

    private void ExitApp()
    {
        IsExiting = true;
        Cleanup();
        Shutdown();
    }

    private void Cleanup()
    {
        _captureTimer.Stop();
        _retentionTimer.Stop();
        _tray?.Dispose();
        _tray = null;
        _messages?.Dispose();
        _messages = null;
        if (_singleInstance is not null)
        {
            _singleInstance.ReleaseMutex();
            _singleInstance.Dispose();
            _singleInstance = null;
        }
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unexpected error", e.Exception);
        MessageBox.Show($"Something went wrong:\n\n{e.Exception.Message}\n\nDetails are in {Path.Combine(DataDirectory, "log.txt")}",
            AppName, MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
