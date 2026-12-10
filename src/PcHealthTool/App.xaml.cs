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

    private static void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(e.Exception.Message, "Something went wrong", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }
}
