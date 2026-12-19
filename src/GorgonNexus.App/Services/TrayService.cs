using System.IO;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace GorgonNexus.App.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Drawing.Icon _icon;
    private readonly MemoryStream _iconStream;

    public TrayService()
    {
        (_icon, _iconStream) = LoadIcon();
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
        _iconStream.Dispose();
    }

    private static (Drawing.Icon Icon, MemoryStream Stream) LoadIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/GorgonNexus;component/Assets/GorgonNexus.ico"));
        if (resource is null)
        {
            throw new InvalidOperationException("Application icon resource is missing.");
        }

        var stream = new MemoryStream();
        using (var source = resource.Stream)
        {
            source.CopyTo(stream);
        }

        stream.Position = 0;
        var icon = new Drawing.Icon(stream, 32, 32);
        return (icon, stream);
    }
}
