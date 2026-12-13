using System.Runtime.InteropServices;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace GorgonNexus.App.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Drawing.Icon _icon;
    private readonly IntPtr _iconHandle;

    public TrayService()
    {
        (_icon, _iconHandle) = CreateIcon();
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open Gorgon Nexus", null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Refresh exports", null, (_, _) => RefreshRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add("Update game data", null, (_, _) => UpdateRequested?.Invoke(this, EventArgs.Empty));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "Gorgon Nexus",
            Visible = true,
            ContextMenuStrip = menu
        };

        _notifyIcon.DoubleClick += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? OpenRequested;
    public event EventHandler? RefreshRequested;
    public event EventHandler? UpdateRequested;
    public event EventHandler? ExitRequested;

    public void SetStatus(string text)
    {
        _notifyIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    public void Show()
    {
        _notifyIcon.Visible = true;
    }

    public void ShowBalloon(string title, string message)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = message;
        _notifyIcon.BalloonTipIcon = Forms.ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(10000);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
        DestroyIcon(_iconHandle);
    }

    private static (Drawing.Icon Icon, IntPtr Handle) CreateIcon()
    {
        var bitmap = new Drawing.Bitmap(64, 64);
        using (var graphics = Drawing.Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.Clear(Drawing.Color.Transparent);
            using var background = new Drawing.SolidBrush(Drawing.Color.FromArgb(22, 30, 39));
            using var ring = new Drawing.Pen(Drawing.Color.FromArgb(224, 180, 92), 4f);
            using var text = new Drawing.Font("Segoe UI", 34f, Drawing.FontStyle.Bold, Drawing.GraphicsUnit.Pixel);
            using var textBrush = new Drawing.SolidBrush(Drawing.Color.FromArgb(224, 180, 92));
            graphics.FillEllipse(background, 4, 4, 56, 56);
            graphics.DrawEllipse(ring, 5, 5, 54, 54);
            graphics.DrawString("G", text, textBrush, 17, 9);
        }

        var handle = bitmap.GetHicon();
        var icon = Drawing.Icon.FromHandle(handle);
        bitmap.Dispose();
        return (icon, handle);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr handle);
}
