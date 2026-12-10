using System.Windows;
using System.Windows.Controls;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class HealthView : UserControl
{
    public HealthView() => InitializeComponent();

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        try
        {
            var findings = await HealthScanner.ScanAsync(new Progress<string>(s => StatusText.Text = s));
            var ordered = findings.OrderByDescending(f => f.Severity).ToList();
            Findings.Findings = ordered;
            FindingsStore.Set("Health", ordered);

            var (boots, slow, error) = await Task.Run(() => HealthScanner.ReadBootReport());
            BootGrid.ItemsSource = boots;
            SlowGrid.ItemsSource = slow;
            BootHint.Text = error ?? (boots.Count == 0
                ? "Windows hasn't recorded boot timings yet."
                : $"Latest boot took {boots[0].TotalSec:0} s. Under ~30 s is good on an SSD. \"After desktop\" is time spent loading startup apps — reduce it in the Startup & background tab.");
            StatusText.Text = $"Finished at {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Health check failed: " + ex.Message;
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
            Ui.Info("Run the health check (and optionally the network diagnosis and driver scan) first, then export.");
            return;
        }
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), $"PC-Health-Report-{DateTime.Now:yyyyMMdd-HHmm}.html");
        File.WriteAllText(path, ReportExporter.BuildHtml(all, DateTime.Now));
        Ui.Open(path);
    }

    private async void Dism_Click(object sender, RoutedEventArgs e) =>
        await RunCheckAsync(DismButton, "Windows image check", HealthScanner.RunDismCheckAsync);

    private async void Sfc_Click(object sender, RoutedEventArgs e) =>
        await RunCheckAsync(SfcButton, "System file check", HealthScanner.RunSfcVerifyAsync);

    private async Task RunCheckAsync(Button button, string name, Func<Task<string>> run)
    {
        if (!Ui.EnsureAdmin(name)) return;
        button.IsEnabled = false;
        CheckOutput.Text = $"{name} running… (read-only)";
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
