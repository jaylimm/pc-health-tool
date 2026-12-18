using System.Windows;
using System.Windows.Threading;
using PcHealthTool.Services;

namespace PcHealthTool;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private bool _ownsMutex;

    public static EthernetDropLogger DropLogger { get; } = new();
    internal static TrayIcon? Tray { get; private set; }
    /// <summary>Started by the updater right after replacing the exe.</summary>
    public static bool JustUpdated { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--uninstall"))
        {
            RunUninstall();
            return;
        }

        // Started from the downloaded update: replace the old exe once it has closed, then start it.
        var apply = Array.IndexOf(e.Args, "--apply-update");
        if (apply >= 0 && e.Args.Length > apply + 3 && int.TryParse(e.Args[apply + 1], out var oldPid))
        {
            if (UpdateChecker.ApplyUpdate(oldPid, e.Args[apply + 2], e.Args[apply + 3]) is { } error)
                MessageBox.Show(L.F("The update couldn't be installed: {0}\n\nThe previous version is unchanged. You can download the update from {1}.", error, UpdateChecker.ReleasesPage),
                    L.T("Update failed"), MessageBoxButton.OK, MessageBoxImage.Warning);
            Shutdown();
            return;
        }

        _singleInstance = new Mutex(true, @"Local\PcHealthTool.SingleInstance", out _ownsMutex);
        JustUpdated = e.Args.Contains("--updated");
        if (!_ownsMutex && (e.Args.Contains("--restarted") || JustUpdated))
        {
            // The previous (non-admin) instance is closing; wait for it to let go.
            try { _ownsMutex = _singleInstance.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { _ownsMutex = true; }
        }
        if (!_ownsMutex)
        {
            // Already running (maybe hidden in the tray): ask it to show its window instead.
            if (!e.Args.Contains("--tray") && EventWaitHandle.TryOpenExisting(ShowEventName, out var show))
            {
                using (show) show.Set();
            }
            Shutdown();
            return;
        }
        ListenForShowRequests();

        DispatcherUnhandledException += OnUnhandledException;

        // Tells WPF which language the text is in, so Chinese uses Chinese (not Japanese) glyph shapes.
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(System.Windows.Markup.XmlLanguage.GetLanguage(L.IsChinese ? "zh-CN" : "en-US")));
        L.TranslateXamlText();

        ThemeManager.ApplyFromSettings();
        FontManager.Apply(AppSettings.Current.FontFamily, AppSettings.Current.TextScale);
        Resources["HoverHelp"] = AppSettings.Current.ShowHoverHelp;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, args) =>
        {
            if (args.Category == Microsoft.Win32.UserPreferenceCategory.General && AppSettings.Current.FollowWindowsTheme)
                Dispatcher.BeginInvoke(ThemeManager.ApplyFromSettings);
        };

        var window = new MainWindow();
        L.TranslateTree(window);
        MainWindow = window;
        Tray = new TrayIcon(window);

        if (AppSettings.Current.DropLoggerEnabled) DropLogger.Start();
        if (!e.Args.Contains("--tray")) window.Show();
    }

    private const string ShowEventName = @"Local\PcHealthTool.Show";
    private EventWaitHandle? _showEvent;

    private void ListenForShowRequests()
    {
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var thread = new Thread(() =>
        {
            try
            {
                while (_showEvent.WaitOne()) Dispatcher.BeginInvoke(ShowMainWindow);
            }
            catch (ObjectDisposedException) { /* app is closing */ }
        }) { IsBackground = true, Name = "Show requests" };
        thread.Start();
    }

    /// <summary>Shows, restores and brings the main window to the front (from the tray or another launch).</summary>
    public static void ShowMainWindow()
    {
        if (Current?.MainWindow is not { } window) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        // Windows only lets the foreground app take focus; briefly going topmost brings the window up anyway.
        window.Topmost = true;
        window.Topmost = false;
        window.Focus();
    }

    /// <summary>Closes and reopens the app (keeps administrator rights if it has them).</summary>
    public static void Restart()
    {
        // "--restarted" makes the new copy wait until this one has exited (only one copy runs at a time).
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--restarted") { UseShellExecute = true });
        Current.Shutdown();
    }

    private void RunUninstall()
    {
        ConfirmAndUninstall();
        Shutdown();
    }

    /// <summary>Asks, then uninstalls. Returns true when the app was removed (the caller should exit).</summary>
    public static bool ConfirmAndUninstall()
    {
        var answer = MessageBox.Show(
            L.T("Uninstall PC Health Tool?\n\nThis removes the app, its Start menu and desktop shortcuts and its \"Start with Windows\" entry. Changes you made with the app stay as they are.\n\nAlso delete its settings, change history and Ethernet log?\n\nYes = remove app and data\nNo = remove app, keep data\nCancel = don't uninstall"),
            L.T("Uninstall PC Health Tool"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.No);
        if (answer == MessageBoxResult.Cancel) return false;
        try
        {
            // A running copy (e.g. the tray logger) would keep the files locked.
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("PcHealthTool"))
            {
                using (p)
                {
                    try
                    {
                        if (p.Id != Environment.ProcessId && AppInstaller.PathsEqual(p.MainModule?.FileName ?? "", AppInstaller.InstalledExe)) p.Kill();
                    }
                    catch (Exception) { /* elevated or already gone */ }
                }
            }
            AppInstaller.Uninstall(deleteData: answer == MessageBoxResult.Yes);
            MessageBox.Show(L.T("PC Health Tool has been uninstalled."), L.T("Uninstall PC Health Tool"), MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, L.T("Uninstall failed"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showEvent?.Dispose();
        DropLogger.Dispose();
        Tray?.Dispose();
        if (_ownsMutex) _singleInstance?.ReleaseMutex();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private static bool _showingError;

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        try { File.AppendAllText(Path.Combine(AppPaths.DataDir, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {e.Exception}{Environment.NewLine}{Environment.NewLine}"); }
        catch { /* logging must never throw */ }

        // A layout error repeats while the message box pumps messages; never stack dialogs on top of each other.
        if (_showingError) return;
        _showingError = true;
        try { MessageBox.Show(e.Exception.Message, L.T("Something went wrong"), MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { _showingError = false; }
    }
}
