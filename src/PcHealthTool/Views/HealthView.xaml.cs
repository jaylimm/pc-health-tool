using System.Windows;
using System.Windows.Controls;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class HealthView : UserControl
{
    public HealthView() => InitializeComponent();

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private Task<IReadOnlyList<Finding>?>? _scan;

    /// <summary>Scans and shows the results here. Null when the scan failed (this page says why). A scan that is already running is shared.</summary>
    public Task<IReadOnlyList<Finding>?> ScanAsync() => _scan is { IsCompleted: false } ? _scan : _scan = RunScanAsync();

    private async Task<IReadOnlyList<Finding>?> RunScanAsync()
    {
        ScanButton.IsEnabled = false;
        try
        {
            var findings = await HealthScanner.ScanAsync(new Progress<string>(s => StatusText.Text = s));
            var ordered = findings.OrderByDescending(f => f.Severity).ToList();
            Findings.Findings = ordered;
            FindingsStore.Set(AppPage.Health, ordered);

            var (boots, slow, error) = await Task.Run(() => HealthScanner.ReadBootReport());
            BootGrid.ItemsSource = boots;
            SlowGrid.ItemsSource = slow;
            BootHint.Text = error ?? (boots.Count == 0
                ? L.T("Windows hasn't recorded boot timings yet.")
                : L.F("Latest boot took {0:0} s. Under ~30 s is good on an SSD. \"After desktop\" is time spent loading startup apps — reduce it in the Startup & background tab.", boots[0].TotalSec));
            StatusText.Text = L.F("Finished at {0:HH:mm:ss}", DateTime.Now);
            return ordered;
        }
        catch (Exception ex)
        {
            StatusText.Text = L.F("Health check failed: {0}", ex.Message);
            return null;
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var all = FindingsStore.All();
        if (all.Count == 0)
        {
            Ui.Info(L.T("Run the health check (and optionally the network diagnosis and driver scan) first, then export."));
            return;
        }
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), $"PC-Health-Report-{DateTime.Now:yyyyMMdd-HHmm}.html");
        File.WriteAllText(path, ReportExporter.BuildHtml(all, DateTime.Now), new System.Text.UTF8Encoding(true));
        Ui.Open(path);
    }

    private async void Dism_Click(object sender, RoutedEventArgs e) =>
        await RunCheckAsync(DismButton, L.T("Windows image check"), HealthScanner.RunDismCheckAsync);

    private async void Sfc_Click(object sender, RoutedEventArgs e) =>
        await RunCheckAsync(SfcButton, L.T("System file check"), HealthScanner.RunSfcVerifyAsync);

    private async Task RunCheckAsync(Button button, string name, Func<Task<string>> run)
    {
        if (!Ui.EnsureAdmin(name)) return;
        button.IsEnabled = false;
        CheckOutput.Text = L.F("{0} running… (read-only)", name);
        try
        {
            CheckOutput.Text = await run();
        }
        catch (Exception ex)
        {
            CheckOutput.Text = ex.Message;
        }
        finally
        {
            button.IsEnabled = true;
        }
    }
}
