using System.ComponentModel;

namespace PlainPaste;

internal sealed class OptionsForm : Form
{
    private const string CaptureText = "Press a &hotkey...";

    private readonly Settings _settings;
    private readonly StartupEntry _startup;
    private readonly HotkeyListener _listener;
    private readonly Action<Settings> _apply;
    private KeyboardHook? _capture;

    private readonly CheckBox _ctrl = Check("&Ctrl");
    private readonly CheckBox _alt = Check("&Alt");
    private readonly CheckBox _shift = Check("&Shift");
    private readonly CheckBox _win = Check("&Windows");
    private readonly ComboBox _key = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly Button _captureButton = new() { AutoSize = true, Text = CaptureText };
    private readonly Label _info = new() { Dock = DockStyle.Fill };
    private readonly CheckBox _paste = Check("&Paste the plain text into the active window");
    private readonly CheckBox _sound = Check("P&lay a sound");
    private readonly RadioButton _reliable = new()
    {
        AutoSize = true, Text = "&Reliable: if the hotkey uses the Windows key, paste once you let go of it",
    };
    private readonly RadioButton _immediate = new()
    {
        AutoSize = true, Text = "&Immediate: paste while the keys are still held down",
    };
    private readonly CheckBox _resetHook =
        Check("Re&new hotkey detection every 3 seconds (only if the hotkey sometimes stops working)");
    private readonly CheckBox _startAtSignIn = Check("Start PlainPaste when I si&gn in");

    /// <param name="apply">Makes the settings active and saves them; throws when that fails.</param>
    public OptionsForm(Settings settings, StartupEntry startup, HotkeyListener listener, Action<Settings> apply)
    {
        _settings = settings;
        _startup = startup;
        _listener = listener;
        _apply = apply;

        SuspendLayout();
        Text = "PlainPaste options";
        Icon = AppIcon.Load(SystemInformation.SmallIconSize);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        _key.Items.AddRange([.. KeyNames.All.Select(k => k.Name)]);

        var ok = new Button { AutoSize = true, Text = "OK" };
        var cancel = new Button { AutoSize = true, Text = "Cancel" };
        ok.Click += (_, _) => Save();
        cancel.Click += (_, _) => Close();
        AcceptButton = ok;
        CancelButton = cancel;

        var infoBox = new Panel { Width = 540, Height = 72, Margin = new Padding(3, 8, 3, 0) };
        infoBox.Controls.Add(_info);
        var buttons = Row(ok, cancel);
        buttons.Anchor = AnchorStyles.Right;

        var content = Column(
            Group("Hotkey", Row(_ctrl, _alt, _shift, _win, _key, _captureButton), infoBox),
            Group("When the hotkey is pressed", _paste, _sound),
            Group("When to paste", _reliable, _immediate),
            _resetHook,
            _startAtSignIn,
            buttons);
        content.Padding = new Padding(12);
        Controls.Add(content);
        ResumeLayout(performLayout: true);

        ShowHotkey(settings.Hotkey);
        _paste.Checked = settings.Paste;
        _sound.Checked = settings.Sound;
        _immediate.Checked = settings.PasteTiming == PasteTiming.Immediate;
        _reliable.Checked = !_immediate.Checked;
        _resetHook.Checked = settings.ResetHook;
        _startAtSignIn.Checked = startup.IsEnabled;

        foreach (var box in new[] { _ctrl, _alt, _shift, _win, _paste }) box.CheckedChanged += (_, _) => ShowInfo();
        _key.SelectedIndexChanged += (_, _) => ShowInfo();
        _captureButton.Click += (_, _) => ToggleCapture();
        Deactivate += (_, _) => StopCapture();
        FormClosed += (_, _) => StopCapture();
        ShowInfo();
    }

    private Hotkey SelectedHotkey => new(
        (_ctrl.Checked ? Modifiers.Ctrl : 0) | (_alt.Checked ? Modifiers.Alt : 0)
        | (_shift.Checked ? Modifiers.Shift : 0) | (_win.Checked ? Modifiers.Win : 0),
        KeyNames.KeyOf(_key.Text) ?? Keys.None);

    private void ShowHotkey(Hotkey hotkey)
    {
        _ctrl.Checked = hotkey.Modifiers.HasFlag(Modifiers.Ctrl);
        _alt.Checked = hotkey.Modifiers.HasFlag(Modifiers.Alt);
        _shift.Checked = hotkey.Modifiers.HasFlag(Modifiers.Shift);
        _win.Checked = hotkey.Modifiers.HasFlag(Modifiers.Win);
        _key.SelectedItem = KeyNames.NameOf(hotkey.Key);
    }

    private void ShowInfo()
    {
        var hotkey = SelectedHotkey;
        if (HotkeyRules.BlockReason(hotkey) is { } reason)
        {
            _info.Text = reason;
            return;
        }

        var lines = HotkeyRules.Warnings(hotkey, _paste.Checked).ToList();
        if (!_listener.IsFree(hotkey))
            lines.Add("Windows or another app already uses it. PlainPaste will take it over while it runs.");
        _info.Text = lines.Count == 0 ? $"{hotkey} is free to use." : string.Join(Environment.NewLine, lines);
    }

    private void ToggleCapture()
    {
        if (_capture is not null)
        {
            StopCapture();
            return;
        }

        try
        {
            // Runs on the hook's thread, so hand the result over to this window's thread.
            _capture = new KeyboardHook(pressed =>
            {
                BeginInvoke(() => OnCaptured(pressed));
                return true;
            });
        }
        catch (Win32Exception e)
        {
            ShowError($"The keyboard can't be read: {e.Message}");
            return;
        }
        _captureButton.Text = "Cancel (Esc)";
        _info.Text = "Press the keys you want to use.";
    }

    private void OnCaptured(Hotkey pressed)
    {
        if (_capture is null) return;
        StopCapture();
        if (pressed == new Hotkey(Modifiers.None, Keys.Escape)) return;
        if (KeyNames.NameOf(pressed.Key) is null) _info.Text = "That key can't be used in a hotkey.";
        else ShowHotkey(pressed);
    }

    private void StopCapture()
    {
        if (_capture is null) return;
        _capture.Dispose();
        _capture = null;
        _captureButton.Text = CaptureText;
        ShowInfo();
    }

    private void Save()
    {
        var hotkey = SelectedHotkey;
        if (HotkeyRules.BlockReason(hotkey) is { } reason)
        {
            ShowError(reason);
            return;
        }

        try
        {
            _apply(_settings with
            {
                Hotkey = hotkey,
                Paste = _paste.Checked,
                Sound = _sound.Checked,
                PasteTiming = _immediate.Checked ? PasteTiming.Immediate : PasteTiming.Reliable,
                ResetHook = _resetHook.Checked,
            });
            if (_startAtSignIn.Checked != _startup.IsEnabled && !SaveStartup()) return;
        }
        catch (Exception e) when (e is Win32Exception or IOException or UnauthorizedAccessException)
        {
            ShowError($"The options could not be saved: {e.Message}");
            return;
        }
        Close();
    }

    private bool SaveStartup()
    {
        if (!_startAtSignIn.Checked)
        {
            _startup.Disable();
            return true;
        }

        _startup.Enable();
        if (!_startup.IsTurnedOffInWindows) return true;
        ShowError("PlainPaste is switched off in Windows' own list of startup apps. Switch it on there:"
            + " open Task Manager (Ctrl+Shift+Esc) and go to Startup apps.");
        _startAtSignIn.Checked = false;
        return false;
    }

    private void ShowError(string text) =>
        MessageBox.Show(this, text, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    private static CheckBox Check(string text) => new() { AutoSize = true, Text = text };

    private static GroupBox Group(string title, params Control[] rows)
    {
        var group = new GroupBox
        {
            Text = title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 6, 10, 10),
            Margin = new Padding(3, 3, 3, 10),
        };
        var column = Column(rows);
        column.Dock = DockStyle.Fill;
        group.Controls.Add(column);
        return group;
    }

    private static TableLayoutPanel Column(params Control[] rows)
    {
        var column = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
        };
        foreach (var row in rows) column.Controls.Add(row);
        return column;
    }

    private static FlowLayoutPanel Row(params Control[] items)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty,
        };
        foreach (var item in items)
        {
            item.Anchor = AnchorStyles.Left; // Centres the items vertically in the row.
            row.Controls.Add(item);
        }
        return row;
    }
}
