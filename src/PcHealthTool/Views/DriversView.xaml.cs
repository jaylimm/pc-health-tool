using System.Windows;
using System.Windows.Controls;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class DriversView : UserControl
{
    private List<DriverInfo> _drivers = [];

    public DriversView() => InitializeComponent();

    private async void Scan_Click(object sender, RoutedEventArgs e) => await ScanAsync();

    private Task<IReadOnlyList<Finding>?>? _scan;

    /// <summary>Scans and shows the results here. Null when the scan failed (this page says why). A scan that is already running is shared.</summary>
    public Task<IReadOnlyList<Finding>?> ScanAsync() => _scan is { IsCompleted: false } ? _scan : _scan = RunScanAsync();

    private async Task<IReadOnlyList<Finding>?> RunScanAsync()
    {
        ScanButton.IsEnabled = false;
        StatusText.Text = L.T("Scanning drivers… (10–30 seconds)");
        try
        {
            var (drivers, problems) = await Task.Run(() => (DriverScanner.ScanDrivers(), DriverScanner.ScanProblemDevices()));
            _drivers = drivers;
            var findings = DriverScanner.ToFindings(drivers, problems);
            Findings.Findings = findings;
            FindingsStore.Set(AppPage.Drivers, findings);
            UpdateCategoryList();
            ApplyFilter();
            StatusText.Text = L.F("{0} drivers · {1} device problem(s) · {2} flagged as old", drivers.Count, problems.Count, drivers.Count(d => d.Flag.Length > 0));
            return findings;
        }
        catch (Exception ex)
        {
            StatusText.Text = L.F("Scan failed: {0}", ex.Message);
            return null;
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    public sealed class CategoryChip(string? category, string hint) : ObservableObject
    {
        private string _label = "";
        public string? Category { get; } = category;
        public string Hint { get; } = hint;
        public string Label { get => _label; set => Set(ref _label, value); }
        public override string ToString() => Label;
    }

    private List<CategoryChip> _chips = [];

    private void UpdateCategoryList()
    {
        var present = _drivers.Select(d => d.Category).ToHashSet();
        _chips = [new CategoryChip(null, L.T("Drivers in every category"))];
        foreach (var (category, classes) in DriverCategories.Map.Where(m => present.Contains(m.Category)))
            _chips.Add(new CategoryChip(category, L.F("Windows device classes: {0}", string.Join(", ", classes))));
        if (present.Contains(DriverCategories.Other))
            _chips.Add(new CategoryChip(DriverCategories.Other, L.T("Device classes that don't fit the other groups")));
        CategoryBox.ItemsSource = _chips;
        CategoryBox.SelectedIndex = 0;
        CategoryLabel.Visibility = _drivers.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyFilter()
    {
        var show = (DriverShow)Math.Max(0, ShowBox.SelectedIndex);
        var sort = (DriverSort)Math.Max(0, SortBox.SelectedIndex);
        var category = (CategoryBox.SelectedItem as CategoryChip)?.Category;
        var list = ListFilters.FilterDrivers(_drivers, show, category, SearchBox.Text, sort).ToList();
        DriversGrid.ItemsSource = list;
        DriverCountText.Text = _drivers.Count == 0 ? "" : L.F("Showing {0} of {1}", list.Count, _drivers.Count);

        // Chip counts follow the Show filter and search, so they match what clicking the chip would show.
        var counts = ListFilters.FilterDrivers(_drivers, show, null, SearchBox.Text, sort).GroupBy(d => d.Category).ToDictionary(g => g.Key, g => g.Count());
        foreach (var chip in _chips)
        {
            var n = chip.Category is null ? counts.Values.Sum() : counts.GetValueOrDefault(chip.Category);
            chip.Label = $"{(chip.Category is null ? L.T("All") : L.T(chip.Category))} ({n})";
        }
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (DriversGrid is not null) ApplyFilter();
    }
    private void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (DriversGrid is not null) ApplyFilter();
    }

    private async void WindowsUpdate_Click(object sender, RoutedEventArgs e)
    {
        WuButton.IsEnabled = false;
        WuHint.Text = L.T("Asking Windows Update… (can take a minute; nothing is downloaded or installed)");
        try
        {
            var updates = await Task.Run(DriverScanner.SearchWindowsUpdate);
            UpdatesGrid.ItemsSource = updates;
            WuHint.Text = updates.Count == 0
                ? L.T("Windows Update has no driver updates for this PC right now. For the newest drivers, also check your laptop maker's support page.")
                : L.F("{0} driver update(s) available. To install: Settings → Windows Update → Advanced options → Optional updates → Driver updates. Install one at a time and restart in between; important ones first (network, graphics, chipset).", updates.Count);
        }
        catch (Exception ex)
        {
            WuHint.Text = L.F("Windows Update check failed: {0}", ex.Message);
        }
        finally
        {
            WuButton.IsEnabled = true;
        }
    }

    private void OpenOptional_Click(object sender, RoutedEventArgs e) => Ui.Open("ms-settings:windowsupdate-optionalupdates");

    private void OpenDeviceManager_Click(object sender, RoutedEventArgs e) => Ui.Open("devmgmt.msc");
}
