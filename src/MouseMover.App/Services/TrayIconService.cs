using System.Drawing;
using System.Windows.Forms;
using MouseMover.Core.Lifecycle;

namespace MouseMover.App.Services;

/// <summary>
/// Built-in System.Windows.Forms.NotifyIcon wrapper (zero third-party NuGet dependencies).
/// Provides instant status via icon + tooltip, left-click restore, and 4 concise menu items.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    public const string CloseToTrayTipRunningTitle = "Mouse Mover is still running in the corner";
    public const string CloseToTrayTipRunningBody =
        "Closing this window tucks it into your system tray so your computer stays awake. Look near the clock (or click the ^ arrow) to bring it back, or right-click its icon and choose Quit to close completely.";

    public const string CloseToTrayTipStoppedTitle = "Mouse Mover is tucked away";
    public const string CloseToTrayTipStoppedBody =
        "Mouse Mover is tucked away in the corner, ready whenever you need it. Look near the clock (or click the ^ arrow) to bring it back, or right-click its icon and choose Quit to close completely.";

    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _toggleItem;
    private Icon _currentIcon;
    private bool _disposed;

    public TrayIconService()
    {
        _toggleItem = new ToolStripMenuItem("Start");
        _toggleItem.Click += (_, _) => ToggleRequested?.Invoke(this, EventArgs.Empty);

        ToolStripMenuItem openItem = new("Open");
        openItem.Click += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);

        ToolStripMenuItem tutorialItem = new("Tutorial");
        tutorialItem.Click += (_, _) => TutorialRequested?.Invoke(this, EventArgs.Empty);

        ToolStripMenuItem checkUpdatesItem = new("Check for updates");
        checkUpdatesItem.Click += (_, _) => CheckForUpdatesRequested?.Invoke(this, EventArgs.Empty);

        ToolStripMenuItem quitItem = new("Quit");
        quitItem.Click += (_, _) => QuitRequested?.Invoke(this, EventArgs.Empty);

        _menu = new ContextMenuStrip();
        _menu.Items.Add(_toggleItem);
        _menu.Items.Add(openItem);
        _menu.Items.Add(tutorialItem);
        _menu.Items.Add(checkUpdatesItem);
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(quitItem);

        _currentIcon = IconFactory.CreateTrayIcon(AppLifecycleState.Idle);
        _notifyIcon = new NotifyIcon
        {
            Icon = _currentIcon,
            Text = "Mouse Mover — Stopped",
            ContextMenuStrip = _menu,
            Visible = true,
        };
        _notifyIcon.MouseClick += OnTrayMouseClick;
    }

    public event EventHandler? ToggleRequested;
    public event EventHandler? OpenRequested;
    public event EventHandler? TutorialRequested;
    public event EventHandler? CheckForUpdatesRequested;
    public event EventHandler? QuitRequested;

    public void UpdateState(AppLifecycleState state)
    {
        if (_disposed)
        {
            return;
        }

        _toggleItem.Text = state switch
        {
            AppLifecycleState.Active or AppLifecycleState.YieldingToUser => "Pause",
            AppLifecycleState.Paused => "Resume",
            _ => "Start",
        };

        string tooltip = state switch
        {
            AppLifecycleState.Active => "Mouse Mover — Running",
            AppLifecycleState.YieldingToUser => "Mouse Mover — Waiting while you work",
            AppLifecycleState.Paused => "Mouse Mover — Paused",
            AppLifecycleState.Tutorial => "Mouse Mover — Tutorial",
            _ => "Mouse Mover — Stopped",
        };

        // NotifyIcon.Text enforces a 63-character limit on Windows.
        _notifyIcon.Text = tooltip.Length <= 63 ? tooltip : tooltip[..63];

        Icon nextIcon = IconFactory.CreateTrayIcon(state);
        Icon oldIcon = _currentIcon;
        _currentIcon = nextIcon;
        _notifyIcon.Icon = nextIcon;
        oldIcon.Dispose();
    }

    public void ShowOneTimeCloseTip(bool isActive)
    {
        if (_disposed)
        {
            return;
        }

        string title = isActive ? CloseToTrayTipRunningTitle : CloseToTrayTipStoppedTitle;
        string body = isActive ? CloseToTrayTipRunningBody : CloseToTrayTipStoppedBody;
        _notifyIcon.ShowBalloonTip(timeout: 6000, title, body, ToolTipIcon.Info);
    }

    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.MouseClick -= OnTrayMouseClick;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _currentIcon.Dispose();
    }
}
