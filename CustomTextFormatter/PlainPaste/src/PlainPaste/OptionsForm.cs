using System.ComponentModel;

namespace PlainPaste;

internal sealed class OptionsForm : Form
{
    private const string CaptureText = "Press a &hotkey...";

    private readonly Settings _settings;
    private readonly Func<Hotkey, bool> _isFree;
    private readonly Action<bool> _suspendHotkey;
    private readonly Action<Settings> _apply;

    private readonly CheckBox _ctrl = Check("&Ctrl");
    private readonly CheckBox _alt = Check("&Alt");
    private readonly CheckBox _shift = Check("&Shift");
    private readonly CheckBox _win = Check("&Windows");
    private readonly ComboBox _key = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130 };
    private readonly Button _captureButton = new() { AutoSize = true, Text = CaptureText };
    private readonly Label _info = new() { Dock = DockStyle.Fill };
    private readonly CheckBox _paste = Check("&Paste the plain text into the active window");
    private readonly RadioButton _reliable = new()
    {
        AutoSize = true, Text = "&Reliable: if the hotkey uses the Windows key, paste once you let go of it",
    };
    private readonly RadioButton _immediate = new()
    {
        AutoSize = true, Text = "&Immediate: paste while the keys are still held down",
    };

    /// <param name="suspendHotkey">True switches the current hotkey off, false switches it on again.</param>
    /// <param name="apply">Makes the settings active and saves them; throws when that fails.</param>
    public OptionsForm(Settings settings, Func<Hotkey, bool> isFree, Action<bool> suspendHotkey, Action<Settings> apply)
    {
        _settings = settings;
        _isFree = isFree;
        _suspendHotkey = suspendHotkey;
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
            Group("When the hotkey is pressed", _paste),
            Group("When to paste", _reliable, _immediate),
            buttons);
        content.Padding = new Padding(12);
        Controls.Add(content);
        ResumeLayout(performLayout: true);

        ShowHotkey(settings.Hotkey);
        _paste.Checked = settings.Paste;
        _immediate.Checked = settings.PasteTiming == PasteTiming.Immediate;
        _reliable.Checked = !_immediate.Checked;

        foreach (var box in new[] { _ctrl, _alt, _shift, _win, _paste }) box.CheckedChanged += (_, _) => ShowInfo();
        _key.SelectedIndexChanged += (_, _) => ShowInfo();
        _captureButton.Click += (_, _) => ToggleCapture();
        Deactivate += (_, _) => StopCapture();
        FormClosed += (_, _) => StopCapture();
        ShowInfo();
    }

    internal bool IsCapturing { get; private set; }

    internal string InfoText => _info.Text;

    internal Settings SelectedSettings => _settings with
    {
        Hotkey = new Hotkey(
            (_ctrl.Checked ? Modifiers.Ctrl : 0) | (_alt.Checked ? Modifiers.Alt : 0)
            | (_shift.Checked ? Modifiers.Shift : 0) | (_win.Checked ? Modifiers.Win : 0),
            KeyNames.KeyOf(_key.Text) ?? Keys.None),
        Paste = _paste.Checked,
        PasteTiming = _immediate.Checked ? PasteTiming.Immediate : PasteTiming.Reliable,
    };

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
        if (IsCapturing) return;
        var selected = SelectedSettings;
        if (HotkeyRules.BlockReason(selected.Hotkey) is { } reason)
        {
            _info.Text = reason;
            return;
        }

        var lines = HotkeyRules.Warnings(selected.Hotkey, selected.Paste).ToList();
        lines.Add(_isFree(selected.Hotkey)
            ? $"{selected.Hotkey} is available."
            : $"Windows or another app already uses {selected.Hotkey}. Choose another one.");
        _info.Text = string.Join(Environment.NewLine, lines);
    }

    internal void ToggleCapture()
    {
        if (IsCapturing)
        {
            StopCapture();
            return;
        }
        IsCapturing = true;
        _suspendHotkey(true);
        _captureButton.Text = "Cancel (Esc)";
        _info.Text = "Press the keys you want to use. For a hotkey with the Windows key, use the boxes above.";
    }

    private void StopCapture()
    {
        if (!IsCapturing) return;
        IsCapturing = false;
        _suspendHotkey(false);
        _captureButton.Text = CaptureText;
        ShowInfo();
    }

    /// <summary>Sees keys such as Tab and Enter before the controls do, but only while this window is active.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) =>
        CaptureKey(keyData) || base.ProcessCmdKey(ref msg, keyData);

    internal bool CaptureKey(Keys keyData)
    {
        if (!IsCapturing) return false;
        var key = keyData & Keys.KeyCode;
        if (Keyboard.IsModifier(key)) return true;

        var modifiers = (keyData.HasFlag(Keys.Control) ? Modifiers.Ctrl : 0)
            | (keyData.HasFlag(Keys.Alt) ? Modifiers.Alt : 0)
            | (keyData.HasFlag(Keys.Shift) ? Modifiers.Shift : 0);
        StopCapture();
        if (key == Keys.Escape && modifiers == 0) return true;
        if (KeyNames.NameOf(key) is null) _info.Text = "That key can't be used in a hotkey.";
        else ShowHotkey(new Hotkey(modifiers, key));
        return true;
    }

    private void Save()
    {
        var selected = SelectedSettings;
        if (HotkeyRules.BlockReason(selected.Hotkey) is { } reason)
        {
            ShowError(reason);
            return;
        }

        try
        {
            _apply(selected);
        }
        catch (Exception e) when (e is Win32Exception or IOException or UnauthorizedAccessException)
        {
            ShowError($"The options could not be saved: {e.Message}");
            return;
        }
        Close();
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
