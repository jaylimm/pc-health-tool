using System.Windows;
using PcHealthTool.Services;
using Forms = System.Windows.Forms;

namespace PcHealthTool;

/// <summary>System tray icon so the Ethernet drop logger can keep running when the window is closed.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ToolStripMenuItem _loggerItem;
    private readonly Window _window;

    public TrayIcon(Window window)
    {
        _window = window;
        _loggerItem = new Forms.ToolStripMenuItem(L.T("Ethernet drop logger"), null, (_, _) => ToggleLogger());
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(L.T("Open PC Health Tool"), null, (_, _) => ShowWindow());
        menu.Items.Add(_loggerItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(L.T("Exit"), null, (_, _) => Application.Current.Shutdown());
        menu.Opening += (_, _) => _loggerItem.Checked = App.DropLogger.IsRunning;

        _icon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application,
            Text = "PC Health Tool",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => ShowWindow();
        _icon.BalloonTipClicked += (_, _) => ShowWindow();

        App.DropLogger.Logged += entry =>
        {
            if (entry.Event.StartsWith("No link") || entry.Event == "Adapter disabled")
            {
                if (!entry.Details.Contains("initial state"))
                {
                    Application.Current?.Dispatcher.BeginInvoke(() =>
                        _icon.ShowBalloonTip(5000, L.T("Ethernet dropped"), L.F("{0}: {1} ({2:HH:mm:ss}). Logged for diagnosis.", entry.Adapter, entry.EventText, entry.Time), Forms.ToolTipIcon.Warning));
                }
            }
        };
    }

    public void ShowInfo(string title, string text) => _icon.ShowBalloonTip(4000, title, text, Forms.ToolTipIcon.Info);

    private static void ShowWindow() => App.ShowMainWindow();

    private static void ToggleLogger()
    {
        if (App.DropLogger.IsRunning) App.DropLogger.Stop();
        else App.DropLogger.Start();
        AppSettings.Current.DropLoggerEnabled = App.DropLogger.IsRunning;
        AppSettings.Current.Save();
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
