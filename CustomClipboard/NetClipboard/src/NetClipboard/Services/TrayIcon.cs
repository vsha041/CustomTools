using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using static NetClipboard.Interop.NativeMethods;

namespace NetClipboard.Services;

/// <summary>The notification-area icon with its menu. The icon is drawn in code, so the source has no image files.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly IntPtr _iconHandle;

    public TrayIcon(Action showHistory, Action showSettings, Action exit)
    {
        var size = SystemInformation.SmallIconSize.Width;
        using var bitmap = DrawIcon(Math.Max(16, size));
        _iconHandle = bitmap.GetHicon();

        var menu = new ContextMenuStrip();
        menu.Items.Add("Show history", null, (_, _) => showHistory());
        menu.Items.Add("Settings…", null, (_, _) => showSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => exit());

        _icon = new NotifyIcon
        {
            Icon = Icon.FromHandle(_iconHandle),
            Text = "NetClipboard",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                showHistory();
            }
        };
    }

    public void ShowBalloon(string title, string text, bool warning = false) =>
        _icon.ShowBalloonTip(5000, title, text, warning ? ToolTipIcon.Warning : ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.ContextMenuStrip?.Dispose();
        _icon.Dispose();
        DestroyIcon(_iconHandle);
    }

    private static Bitmap DrawIcon(int size)
    {
        var bitmap = new Bitmap(size, size);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        graphics.Clear(Color.Transparent);

        using var background = new SolidBrush(Color.FromArgb(0, 103, 192));
        var radius = size / 4f;
        using var path = new GraphicsPath();
        path.AddArc(0, 0, radius * 2, radius * 2, 180, 90);
        path.AddArc(size - 1 - radius * 2, 0, radius * 2, radius * 2, 270, 90);
        path.AddArc(size - 1 - radius * 2, size - 1 - radius * 2, radius * 2, radius * 2, 0, 90);
        path.AddArc(0, size - 1 - radius * 2, radius * 2, radius * 2, 90, 90);
        path.CloseFigure();
        graphics.FillPath(background, path);

        using var font = new Font("Segoe UI", size * 0.62f, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        graphics.DrawString("N", font, Brushes.White, new RectangleF(0, 0, size, size + 1), format);
        return bitmap;
    }
}
