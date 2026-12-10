using System.Windows;
using System.Windows.Controls;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class DriversView : UserControl
{
    private List<DriverInfo> _drivers = [];

    public DriversView() => InitializeComponent();

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        StatusText.Text = "Scanning drivers… (10–30 seconds)";
        try
        {
            var (drivers, problems) = await Task.Run(() => (DriverScanner.ScanDrivers(), DriverScanner.ScanProblemDevices()));
            _drivers = drivers;
            var findings = DriverScanner.ToFindings(drivers, problems);
            Findings.Findings = findings;
            FindingsStore.Set("Drivers", findings);
            UpdateClassList();
            ApplyFilter();
            StatusText.Text = $"{drivers.Count} drivers · {problems.Count} device problem(s) · {drivers.Count(d => d.Flag.Length > 0)} flagged as old";
        }
        catch (Exception ex)
        {
            StatusText.Text = "Scan failed: " + ex.Message;
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private const string AllClasses = "All classes";
    private bool _updatingClasses;

    private void UpdateClassList()
    {
        _updatingClasses = true;
        var previous = ClassBox.SelectedItem as string;
        var classes = _drivers.Select(d => d.DeviceClass).Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList();
        classes.Insert(0, AllClasses);
        ClassBox.ItemsSource = classes;
        ClassBox.SelectedItem = previous is not null && classes.Contains(previous) ? previous : AllClasses;
        _updatingClasses = false;
    }

    private void ApplyFilter()
    {
        var cls = ClassBox.SelectedItem as string;
        var list = ListFilters.FilterDrivers(_drivers, (DriverShow)Math.Max(0, ShowBox.SelectedIndex),
            cls == AllClasses ? null : cls, SearchBox.Text, (DriverSort)Math.Max(0, SortBox.SelectedIndex)).ToList();
        DriversGrid.ItemsSource = list;
        DriverCountText.Text = _drivers.Count == 0 ? "" : $"Showing {list.Count} of {_drivers.Count}";
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (DriversGrid is not null && !_updatingClasses) ApplyFilter();
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (DriversGrid is not null) ApplyFilter();
    }

    private async void WindowsUpdate_Click(object sender, RoutedEventArgs e)
    {
        WuButton.IsEnabled = false;
        WuHint.Text = "Asking Windows Update… (can take a minute; nothing is downloaded or installed)";
        try
        {
            var updates = await Task.Run(DriverScanner.SearchWindowsUpdate);
            UpdatesGrid.ItemsSource = updates;
            WuHint.Text = updates.Count == 0
                ? "Windows Update has no driver updates for this PC right now. For the newest drivers, also check your laptop maker's support page."
                : $"{updates.Count} driver update(s) available. To install: Settings → Windows Update → Advanced options → Optional updates → Driver updates. Install one at a time and restart in between; important ones first (network, graphics, chipset).";
        }
        catch (Exception ex)
        {
            WuHint.Text = "Windows Update check failed: " + ex.Message;
        }
        finally
        {
            WuButton.IsEnabled = true;
        }
    }

    private void OpenOptional_Click(object sender, RoutedEventArgs e) => Ui.Open("ms-settings:windowsupdate-optionalupdates");

    private void OpenDeviceManager_Click(object sender, RoutedEventArgs e) => Ui.Open("devmgmt.msc");
}
