using System.ComponentModel;
using static PlainPaste.NativeMethods;

namespace PlainPaste;

/// <summary>The running app: tray icon, hotkey and windows.</summary>
internal sealed class TrayApp : ApplicationContext
{
    /// <summary>Sent by a second copy of the app to the first one.</summary>
    public static readonly uint ShowOptionsMessage = RegisterWindowMessageW("PlainPaste.ShowOptions");
    public static readonly uint ExitMessage = RegisterWindowMessageW("PlainPaste.Exit");

    private readonly SettingsStore _store;
    private readonly MessageWindow _window;
    private readonly HotkeyListener _listener;
    private readonly System.Windows.Forms.Timer _spinTimer = new() { Interval = 40 };
    private readonly NotifyIcon? _tray;
    private readonly Icon _icon = AppIcon.Load(SystemInformation.SmallIconSize);
    private readonly Icon[] _spin;
    private int _spinFrame;
    private Settings _settings;
    private OptionsForm? _options;
    private AboutForm? _about;
    private bool _working;

    public TrayApp(SettingsStore store, bool showIcon)
    {
        _store = store;
        _settings = store.Load();
        _spin = AppIcon.CreateSpin(_icon);
        _window = new MessageWindow(OnMessage);
        _listener = new HotkeyListener(_window.Handle);
        _spinTimer.Tick += (_, _) => ShowNextSpinFrame();

        if (showIcon)
        {
            _tray = new NotifyIcon { Icon = _icon, ContextMenuStrip = CreateMenu(), Visible = true };
            _tray.MouseClick += (_, e) =>
            {
                if (e.Button == MouseButtons.Left) _ = RunAsync(paste: false);
            };
        }

        try
        {
            StartListening();
        }
        catch (Win32Exception e)
        {
            // Still useful through the tray icon, and the options window can set another hotkey.
            Notify($"The hotkey {_settings.Hotkey} could not be set: {e.Message}");
        }

        if (showIcon && !_settings.WelcomeShown)
        {
            // Wait for the message loop, because the welcome window blocks until it is closed.
            SynchronizationContext.Current!.Post(_ => ShowWelcome(), null);
        }
    }

    private void StartListening()
    {
        _listener.Start(_settings.Hotkey);
        if (_tray is not null) _tray.Text = $"PlainPaste ({_settings.Hotkey})\nClick to convert the clipboard";
    }

    private bool OnMessage(Message message)
    {
        if (message.Msg == WM_HOTKEY) _ = RunAsync(_settings.Paste);
        else if (message.Msg == ShowOptionsMessage) ShowOptions();
        else if (message.Msg == ExitMessage) ExitThread();
        else return false;
        return true;
    }

    private async Task RunAsync(bool paste)
    {
        if (_working) return;
        _working = true;
        try
        {
            var target = GetForegroundWindow();
            var result = await Converter.ConvertAsync(_window.Handle);
            if (result == ConvertResult.Busy)
            {
                // Don't paste: the clipboard still holds the formatted text.
                Notify("Another app is using the clipboard. Please try again.");
                return;
            }

            _spinFrame = 0;
            _spinTimer.Start();
            if (paste) await Converter.PasteAsync(target, _settings.PasteTiming);
        }
        catch (Win32Exception e)
        {
            Notify($"The clipboard could not be converted: {e.Message}");
        }
        finally
        {
            _working = false;
        }
    }

    private void ShowNextSpinFrame()
    {
        var done = _spinFrame >= _spin.Length;
        if (_tray is not null) _tray.Icon = done ? _icon : _spin[_spinFrame];
        if (done) _spinTimer.Stop();
        _spinFrame++;
    }

    private void Notify(string text) => _tray?.ShowBalloonTip(4000, "PlainPaste", text, ToolTipIcon.Warning);

    private ContextMenuStrip CreateMenu()
    {
        var menu = new ContextMenuStrip();
        var convert = menu.Items.Add("&Convert to plain text", null, (_, _) => _ = RunAsync(paste: false));
        convert.Font = new Font(convert.Font, FontStyle.Bold);
        menu.Items.Add("&Options...", null, (_, _) => ShowOptions());
        menu.Items.Add("&About PlainPaste...", null, (_, _) => ShowAbout());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("E&xit", null, (_, _) => ExitThread());
        return menu;
    }

    private void ShowWelcome()
    {
        var options = new TaskDialogButton("&Options...");
        var close = TaskDialogButton.Close;
        var clicked = TaskDialog.ShowDialog(new TaskDialogPage
        {
            Caption = "PlainPaste",
            Heading = "PlainPaste is running",
            Text = $"Press {_settings.Hotkey} to turn what you copied into plain text"
                + (_settings.Paste ? " and paste it." : ".")
                + "\n\nYou can also click its icon in the system tray, near the clock. Windows may have put it"
                + " behind the small arrow. Right-click the icon for the options.",
            Icon = TaskDialogIcon.Information,
            Buttons = { options, close },
            DefaultButton = close,
        });

        _settings = _settings with { WelcomeShown = true };
        try
        {
            _store.Save(_settings);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notify($"The settings could not be saved: {e.Message}");
        }
        if (clicked == options) ShowOptions();
    }

    private void ShowOptions()
    {
        if (_options is null)
        {
            _options = new OptionsForm(_settings, _listener.IsFree, SuspendHotkey, Apply);
            _options.FormClosed += (_, _) => _options = null;
            _options.Show();
        }
        _options.Activate();
    }

    /// <summary>The hotkey must not fire while the user is choosing a new one.</summary>
    private void SuspendHotkey(bool suspend)
    {
        _listener.Stop();
        if (suspend) return;
        try
        {
            StartListening();
        }
        catch (Win32Exception)
        {
            // It was unavailable before as well; the options window says so.
        }
    }

    /// <summary>Called by the options window. Throws when the hotkey or the file is refused.</summary>
    private void Apply(Settings settings)
    {
        var previous = _settings;
        _settings = settings with { WelcomeShown = previous.WelcomeShown };
        try
        {
            StartListening();
            _store.Save(_settings);
        }
        catch
        {
            _settings = previous;
            SuspendHotkey(false);
            throw;
        }
    }

    private void ShowAbout()
    {
        if (_about is null)
        {
            _about = new AboutForm();
            _about.FormClosed += (_, _) => _about = null;
            _about.Show();
        }
        _about.Activate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _spinTimer.Dispose();
            _options?.Dispose();
            _about?.Dispose();
            _listener.Dispose();
            if (_tray is not null)
            {
                _tray.Visible = false; // Otherwise the icon stays until the mouse passes over it.
                _tray.ContextMenuStrip?.Dispose();
                _tray.Dispose();
            }
            foreach (var icon in _spin) icon.Dispose();
            _icon.Dispose();
            _window.DestroyHandle();
        }
        base.Dispose(disposing);
    }
}

/// <summary>An invisible window: it owns the clipboard data and receives the hotkey.</summary>
internal sealed class MessageWindow : NativeWindow
{
    private readonly Func<Message, bool>? _handle;

    /// <param name="handle">Returns true for the messages it has dealt with.</param>
    public MessageWindow(Func<Message, bool>? handle = null)
    {
        _handle = handle;
        // Top-level rather than message-only, because those don't receive broadcasts.
        CreateHandle(new CreateParams { Caption = "PlainPaste.MessageWindow" });
    }

    protected override void WndProc(ref Message m)
    {
        if (_handle?.Invoke(m) != true) base.WndProc(ref m);
    }
}
