namespace PlainPaste;

internal sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "About PlainPaste";
        Icon = AppIcon.Load(SystemInformation.SmallIconSize);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var close = new Button { AutoSize = true, Text = "Close", Anchor = AnchorStyles.Right };
        close.Click += (_, _) => Close();
        AcceptButton = CancelButton = close;

        var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 1, Padding = new Padding(16) };
        layout.Controls.Add(new Label
        {
            AutoSize = true, Text = "PlainPaste", Font = new Font(Font.FontFamily, 16, FontStyle.Bold),
        });
        layout.Controls.Add(new Label
        {
            AutoSize = true,
            Margin = new Padding(3, 6, 3, 12),
            Text = $"Version {Application.ProductVersion}\n\n"
                + "Turns the clipboard into plain text, and pastes it, with one hotkey.\n"
                + "Inspired by PureText by Steve Miller; not affiliated with it.",
        });
        layout.Controls.Add(close);
        Controls.Add(layout);
    }
}
