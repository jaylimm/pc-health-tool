using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class NetworkView : UserControl
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "PcHealthTool";

    private readonly ObservableCollection<DropLogEntry> _log = [];
    private CancellationTokenSource? _qualityCts;
    private bool _syncing;

    public NetworkView()
    {
        InitializeComponent();
        LogGrid.ItemsSource = _log;
        foreach (var entry in EthernetDropLogger.ReadRecent(200)) _log.Add(entry);

        App.DropLogger.Logged += entry => Dispatcher.BeginInvoke(() => _log.Insert(0, entry));
        IsVisibleChanged += (_, _) => { if (IsVisible) SyncCheckboxes(); };
        SyncCheckboxes();
    }

    private void SyncCheckboxes()
    {
        _syncing = true;
        LoggerBox.IsChecked = App.DropLogger.IsRunning;
        AutoEnableBox.IsChecked = AppSettings.Current.AutoReEnableAdapter;
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            StartWithWindowsBox.IsChecked = key?.GetValue(RunValue) is not null;
        _syncing = false;
    }

    private async void Diagnose_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private Task<IReadOnlyList<Finding>?>? _scan;

    /// <summary>Scans and shows the results here. Null when the scan failed (this page says why). A scan that is already running is shared.</summary>
    public Task<IReadOnlyList<Finding>?> ScanAsync() => _scan is { IsCompleted: false } ? _scan : _scan = RunScanAsync();

    private async Task<IReadOnlyList<Finding>?> RunScanAsync()
    {
        DiagnoseButton.IsEnabled = false;
        DiagStatus.Text = L.T("Diagnosing… (about 10–20 seconds)");
        try
        {
            var (adapters, findings, events) = await NetworkDiagnostics.DiagnoseAsync();
            AdaptersGrid.ItemsSource = adapters;
            var ordered = findings.OrderByDescending(f => f.Severity).ToList();
            Findings.Findings = ordered;
            FindingsStore.Set(AppPage.Network, ordered);
            EventsGrid.ItemsSource = events;
            ApplyEventFilter();
            NoFindingsText.Visibility = Visibility.Collapsed;
            DiagStatus.Text = L.F("Finished at {0:HH:mm:ss}", DateTime.Now) + (AdminHelper.IsAdmin ? "" : L.T(" · some settings can only be read/changed as administrator"));
            return ordered;
        }
        catch (Exception ex)
        {
            DiagStatus.Text = L.F("Diagnosis failed: {0}", ex.Message);
            return null;
        }
        finally
        {
            DiagnoseButton.IsEnabled = true;
        }
    }

    private async void FlushDns_Click(object sender, RoutedEventArgs e)
    {
        if (Ui.Confirm(L.T("Flush DNS cache"), L.T("Clears Windows' saved list of website addresses so they're looked up fresh. Harmless; websites may load slightly slower for a moment."), RiskLevel.Low))
            await Ui.RunAsync(NetworkDiagnostics.FlushDnsAsync);
    }

    private async void RenewIp_Click(object sender, RoutedEventArgs e)
    {
        if (!Ui.EnsureAdmin(L.T("Renewing the IP address"))) return;
        if (Ui.Confirm(L.T("Renew IP address"), L.T("Asks your router for a fresh IP address. Your connection drops for a few seconds; calls/downloads may be interrupted."), RiskLevel.Low))
            await Ui.RunAsync(NetworkDiagnostics.RenewIpAsync);
    }

    private void OpenAdapters_Click(object sender, RoutedEventArgs e) => Ui.Open("ncpa.cpl");

    private void EventSearch_TextChanged(object sender, TextChangedEventArgs e) => ApplyEventFilter();

    private void ApplyEventFilter()
    {
        if (EventsGrid?.ItemsSource is null) return;
        var view = System.Windows.Data.CollectionViewSource.GetDefaultView(EventsGrid.ItemsSource);
        var q = EventSearchBox.Text;
        view.Filter = o => o is LinkEvent ev && ListFilters.TextMatches(q, ev.Source, ev.Message, ev.EventId.ToString());
    }

    private async void Quality_Click(object sender, RoutedEventArgs e)
    {
        if (_qualityCts is not null)
        {
            _qualityCts.Cancel();
            return;
        }

        var adapters = await Task.Run(NetworkDiagnostics.GetAdapters);
        var active = adapters.Where(a => a.Status == "Connected" && a.Gateway.Length > 0).OrderByDescending(a => a.IsEthernet).FirstOrDefault();
        if (active is null)
        {
            Ui.Error(L.T("No connected network with a router was found. Connect first, then run the test."));
            return;
        }

        var gateway = active.Gateway.Split(", ")[0];
        var seconds = int.Parse((string)((ComboBoxItem)DurationBox.SelectedItem).Tag);
        var gw = new PingStats { Target = gateway };
        var net = new PingStats { Target = ConnectionQualityTester.InternetTarget };
        _qualityCts = new CancellationTokenSource();
        QualityButton.Content = L.T("Stop");
        QualityProgress.Maximum = seconds;
        QualityProgress.Value = 0;
        VerdictText.Text = L.F("Testing via {0} ({1})…", active.Name, active.TypeText);

        void Update()
        {
            GatewayStatsText.Text = L.F("Router   {0,-15} {1}", gateway, gw.Summary);
            InternetStatsText.Text = L.F("Internet {0,-15} {1}", net.Target, net.Summary);
            QualityProgress.Value = gw.Sent;
        }

        try
        {
            await ConnectionQualityTester.RunAsync(gateway, TimeSpan.FromSeconds(seconds), gw, net, () => Dispatcher.Invoke(Update), _qualityCts.Token);
            Update();
            VerdictText.Text = ConnectionQualityTester.Verdict(gw, net);
        }
        finally
        {
            _qualityCts.Dispose();
            _qualityCts = null;
            QualityButton.Content = L.T("Start test");
        }
    }

    private void Logger_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        if (LoggerBox.IsChecked == true) App.DropLogger.Start();
        else App.DropLogger.Stop();
        AppSettings.Current.DropLoggerEnabled = App.DropLogger.IsRunning;
        AppSettings.Current.Save();
    }

    private void AutoEnable_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        if (AutoEnableBox.IsChecked == true && !AdminHelper.IsAdmin)
            Ui.Info(L.T("Saved. Auto re-enable only works while PC Health Tool runs as administrator; otherwise drops are still logged."));
        AppSettings.Current.AutoReEnableAdapter = AutoEnableBox.IsChecked == true;
        AppSettings.Current.Save();
    }

    private void StartWithWindows_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (StartWithWindowsBox.IsChecked == true) key.SetValue(RunValue, $"\"{(AppInstaller.IsInstalled ? AppInstaller.InstalledExe : Environment.ProcessPath)}\" --tray");
        else key.DeleteValue(RunValue, throwOnMissingValue: false);
    }

    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(AppPaths.EthernetLogFile))
        {
            Ui.Info(L.T("No drops logged yet. Turn on the logger first."));
            return;
        }
        Ui.Open(AppPaths.EthernetLogFile);
    }
}
