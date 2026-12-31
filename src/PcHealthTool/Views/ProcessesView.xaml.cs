using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class ProcessesView : UserControl
{
    private readonly ProcessMonitor _monitor = new();
    private readonly ObservableCollection<ProcessGroup> _groups = [];
    private readonly ListCollectionView _view;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly Dictionary<string, DateTime> _recentlyEnded = new(StringComparer.OrdinalIgnoreCase);
    private bool _busy;

    public ProcessesView()
    {
        InitializeComponent();
        _view = (ListCollectionView)CollectionViewSource.GetDefaultView(_groups);
        ApplySort(ProcessSort.CpuHighToLow);
        _view.IsLiveSorting = true;
        _view.IsLiveFiltering = true;
        _view.LiveFilteringProperties.Add(nameof(ProcessGroup.CpuPercent));
        _view.Filter = FilterItem;
        Grid.ItemsSource = _view;

        QuietList.ItemsSource = AppSettings.Current.QuietModeProcesses.ToList();

        _timer.Tick += async (_, _) => await RefreshAsync();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) { _timer.Start(); _ = RefreshAsync(); }
            else _timer.Stop();
        };
    }

    private bool FilterItem(object o) =>
        ListFilters.ProcessMatches((ProcessGroup)o, (ProcessShow)Math.Max(0, ShowBox.SelectedIndex), SearchBox.Text, AppSettings.Current.QuietModeProcesses,
            SafetyBox.SelectedIndex > 0 ? (SafetyLevel)(SafetyBox.SelectedIndex - 1) : null);

    private void ApplySort(ProcessSort sort)
    {
        // Clear any column-header sort so the chosen order wins.
        foreach (var c in Grid.Columns) c.SortDirection = null;
        using (_view.DeferRefresh())
        {
            _view.SortDescriptions.Clear();
            foreach (var d in ListFilters.ProcessSortDescriptions(sort)) _view.SortDescriptions.Add(d);
        }
    }

    private void UpdateCount()
    {
        var apps = _groups.Count;
        var shown = _view.Count;
        var mem = _groups.Sum(g => g.MemoryMb) / 1024;
        CountText.Text = (shown == apps ? L.F("{0} apps", apps) : L.F("Showing {0} of {1} apps", shown, apps)) +
                         " · " + L.F("{0} processes", _groups.Sum(g => g.Count)) + " · " + L.F("{0:0.0} GB in use", mem) + " · " + L.T("refreshed every 2 s") +
                         (_timer.IsEnabled ? "" : " " + L.T("(paused)"));
    }

    private void SetStatus(string text)
    {
        StatusText.Text = text;
        StatusBanner.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void DismissStatus_Click(object sender, RoutedEventArgs e) => SetStatus("");

    private void Sort_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_view is not null) ApplySort((ProcessSort)Math.Max(0, SortBox.SelectedIndex));
    }

    private async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var samples = await Task.Run(_monitor.Sample);
            Merge(samples);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    private void Merge(List<ProcessGroupSample> samples)
    {
        var byName = _groups.ToDictionary(g => g.Name, StringComparer.OrdinalIgnoreCase);
        var current = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in samples)
        {
            current.Add(s.Name);
            if (!byName.TryGetValue(s.Name, out var g))
            {
                g = new ProcessGroup { Name = s.Name };
                _groups.Add(g);
                if (_recentlyEnded.TryGetValue(s.Name, out var endedAt) && DateTime.Now - endedAt < TimeSpan.FromSeconds(30))
                {
                    SetStatus(L.F("\"{0}\" started again {1:0} s after you ended it. Something is relaunching it — look for it in the \"Startup & background\" tab (scheduled tasks, services or store app startup), or turn off its own \"keep running in background\" setting.", s.Name, (DateTime.Now - endedAt).TotalSeconds));
                    _recentlyEnded.Remove(s.Name);
                }
            }
            g.Pids = s.Pids;
            g.Count = s.Count;
            g.CpuPercent = Math.Round(s.CpuPercent, 1);
            g.MemoryMb = Math.Round(s.MemoryMb);
            if (string.IsNullOrEmpty(g.Path))
            {
                g.Path = s.Path;
                if (g.Path.Length > 0) _ = LoadIconAsync(g);
            }
            if (string.IsNullOrEmpty(g.Description)) g.Description = s.Description;
        }
        foreach (var gone in _groups.Where(g => !current.Contains(g.Name)).ToList())
            _groups.Remove(gone);
        UpdateCount();
    }

    private static async Task LoadIconAsync(ProcessGroup g)
    {
        var path = g.Path;
        g.Icon = await Task.Run(() => IconCache.Get(path));
    }

    private ProcessGroup? Selected => Grid.SelectedItem as ProcessGroup;

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        EndTaskButton.IsEnabled = Selected is { IsProtected: false };
        AddQuietButton.IsEnabled = Selected is { IsProtected: false };
        if (Selected is { IsProtected: true } p) SetStatus(L.F("{0} is protected: {1}", p.Name, p.ProtectedReason));
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e) => RefreshFilter();

    private void Filter_Changed(object sender, SelectionChangedEventArgs e) => RefreshFilter();

    private void Show_Changed(object sender, SelectionChangedEventArgs e)
    {
        RefreshFilter();
        if (_view is null) return;
        bool emptyList = (ProcessShow)ShowBox.SelectedIndex == ProcessShow.QuietList && AppSettings.Current.QuietModeProcesses.Count == 0;
        SetStatus(emptyList ? L.T("Your Quiet mode list is empty. Show all apps, select one, then click \"Add to Quiet mode\".") : "");
    }

    private void RefreshFilter()
    {
        if (_view is null) return;
        _view.Refresh();
        UpdateCount();
    }

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        if (_timer.IsEnabled) { _timer.Stop(); PauseButton.Content = L.T("Resume"); }
        else { _timer.Start(); PauseButton.Content = L.T("Pause"); }
        UpdateCount();
    }

    private async void EndTask_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { IsProtected: false } g) return;
        var safety = g.Safety;
        var msg = (g.Count == 1 ? L.F("End \"{0}\" ({1} process)?", g.Name, g.Count) : L.F("End \"{0}\" ({1} processes)?", g.Name, g.Count)) + Environment.NewLine + Environment.NewLine +
                  L.F("Safety: {0} — {1}", safety.Label, safety.Reason) + Environment.NewLine + Environment.NewLine + L.T("Any unsaved work in this app will be lost.");
        if (!Ui.Confirm(L.T("End task"), msg, safety.Risk)) return;
        await EndAsync([g]);
    }

    private async Task EndAsync(IReadOnlyList<ProcessGroup> groups)
    {
        var errors = new List<string>();
        int ended = 0;
        foreach (var g in groups)
        {
            var (n, errs) = await Task.Run(() => ProcessMonitor.EndGroup(g.Name, g.Pids.ToList()));
            ended += n;
            errors.AddRange(errs.Select(x => $"{g.Name} — {x}"));
            if (n > 0) _recentlyEnded[g.Name] = DateTime.Now;
        }
        SetStatus(L.F("Ended {0} process(es).", ended));
        if (errors.Count > 0)
        {
            var hint = AdminHelper.IsAdmin ? "" : Environment.NewLine + Environment.NewLine + L.T("Some processes belong to the system or another user — \"Restart as administrator\" may allow ending them.");
            Ui.Error(string.Join(Environment.NewLine, errors.Take(10)) + hint);
        }
        await RefreshAsync();
    }

    private void AddQuiet_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { IsProtected: false } g) return;
        var list = AppSettings.Current.QuietModeProcesses;
        if (!list.Contains(g.Name, StringComparer.OrdinalIgnoreCase))
        {
            list.Add(g.Name);
            AppSettings.Current.Save();
            QuietList.ItemsSource = list.ToList();
            RefreshFilter();
        }
        SetStatus(L.F("\"{0}\" added to the Quiet mode list (bottom of this tab).", g.Name));
    }

    private void RemoveQuiet_Click(object sender, RoutedEventArgs e)
    {
        if (QuietList.SelectedItem is not string name) return;
        AppSettings.Current.QuietModeProcesses.RemoveAll(n => n.Equals(name, StringComparison.OrdinalIgnoreCase));
        AppSettings.Current.Save();
        QuietList.ItemsSource = AppSettings.Current.QuietModeProcesses.ToList();
        RefreshFilter();
    }

    private async void RunQuiet_Click(object sender, RoutedEventArgs e)
    {
        var names = AppSettings.Current.QuietModeProcesses;
        var targets = _groups.Where(g => !g.IsProtected && names.Contains(g.Name, StringComparer.OrdinalIgnoreCase)).ToList();
        if (targets.Count == 0)
        {
            Ui.Info(names.Count == 0 ? L.T("The Quiet mode list is empty. Select an app above and click \"Add to Quiet mode list\".") : L.T("None of the apps in your Quiet mode list are running."));
            return;
        }
        var list = string.Join(Environment.NewLine, targets.Select(t => t.Count == 1 ? L.F("• {0} ({1} process, {2:N0} MB)", t.Name, t.Count, t.MemoryMb) : L.F("• {0} ({1} processes, {2:N0} MB)", t.Name, t.Count, t.MemoryMb)));
        if (!Ui.Confirm(L.T("Quiet mode"), L.T("These apps will be ended:") + Environment.NewLine + list + Environment.NewLine + Environment.NewLine + L.T("Unsaved work in them will be lost."), RiskLevel.Low)) return;
        await EndAsync(targets);
    }
}
