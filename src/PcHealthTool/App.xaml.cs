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

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, @"Local\PcHealthTool.SingleInstance", out _ownsMutex);
        if (!_ownsMutex && e.Args.Contains("--restarted"))
        {
            // The previous (non-admin) instance is closing; wait for it to let go.
            try { _ownsMutex = _singleInstance.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { _ownsMutex = true; }
        }
        if (!_ownsMutex)
        {
            MessageBox.Show("PC Health Tool is already running. Look for its icon in the system tray.", "PC Health Tool");
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnUnhandledException;

        ThemeManager.ApplyFromSettings();
        FontManager.Apply(AppSettings.Current.FontFamily, AppSettings.Current.TextScale);
        Resources["HoverHelp"] = AppSettings.Current.ShowHoverHelp;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, args) =>
        {
            if (args.Category == Microsoft.Win32.UserPreferenceCategory.General && AppSettings.Current.FollowWindowsTheme)
                Dispatcher.BeginInvoke(ThemeManager.ApplyFromSettings);
        };

        var window = new MainWindow();
        MainWindow = window;
        Tray = new TrayIcon(window);

        if (AppSettings.Current.DropLoggerEnabled) DropLogger.Start();
        if (!e.Args.Contains("--tray")) window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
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
        try { MessageBox.Show(e.Exception.Message, "Something went wrong", MessageBoxButton.OK, MessageBoxImage.Warning); }
        finally { _showingError = false; }
    }
}
