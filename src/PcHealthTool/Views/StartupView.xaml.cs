using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class StartupView : UserControl
{
    private readonly ObservableCollection<StartupItem> _items = [];
    private readonly ListCollectionView _view;
    private bool _loaded;
    private bool _scanning;

    public StartupView()
    {
        InitializeComponent();
        _view = (ListCollectionView)CollectionViewSource.GetDefaultView(_items);
        _view.Filter = FilterItem;
        ApplySort(StartupSort.TypeThenName);
        _view.IsLiveFiltering = true;
        _view.LiveFilteringProperties.Add(nameof(StartupItem.Enabled));
        _view.IsLiveSorting = true;
        _view.LiveSortingProperties.Add(nameof(StartupItem.Enabled));
        Grid.ItemsSource = _view;
        IsVisibleChanged += async (_, _) =>
        {
            if (IsVisible && !_loaded) await LoadAsync();
        };
    }

    private async Task LoadAsync()
    {
        _loaded = true;
        StatusText.Text = "Scanning…";
        _scanning = true;
        bool includeMs = ShowMicrosoftBox.IsChecked == true;
        try
        {
            var items = await Task.Run(() => StartupManager.Scan(includeMs));
            _items.Clear();
            foreach (var i in items) _items.Add(i);
            _scanning = false;
            UpdateTypeCounts();
            _ = LoadIconsAsync(items);
            UpdateSummary();
        }
        catch (Exception ex)
        {
            _scanning = false;
            StatusText.Text = ex.Message;
        }
    }

    private static readonly string[] TypeLabels = ["All", "Startup apps", "Startup folder", "Store apps", "Scheduled tasks", "Services"];

    private static readonly StartupSource?[] TypeSources = [null, StartupSource.Registry, StartupSource.StartupFolder, StartupSource.StoreApp, StartupSource.ScheduledTask, StartupSource.Service];

    private void UpdateTypeCounts()
    {
        for (int i = 0; i < TypeLabels.Length; i++)
        {
            var n = TypeSources[i] is { } s ? _items.Count(x => x.Source == s) : _items.Count;
            ((ListBoxItem)SourceFilter.Items[i]).Content = $"{TypeLabels[i]} ({n})";
        }
    }

    private static async Task LoadIconsAsync(List<StartupItem> items)
    {
        foreach (var item in items)
        {
            var exe = item.IconPath.Length > 0 ? item.IconPath : StartupManager.ExtractExePath(item.Command);
            if (exe.Length > 0) item.Icon = await Task.Run(() => IconCache.Get(exe));
        }
    }

    private void UpdateSummary()
    {
        if (_scanning) return;
        var enabledThirdParty = _items.Count(i => i.Enabled && !i.IsMicrosoft);
        var shown = _view.Count;
        StatusText.Text = (shown == _items.Count ? $"{_items.Count} items" : $"Showing {shown} of {_items.Count} items") +
                          $" · {enabledThirdParty} non-Microsoft items enabled";
    }

    private void ApplySort(StartupSort sort)
    {
        foreach (var c in Grid.Columns) c.SortDirection = null;
        using (_view.DeferRefresh())
        {
            _view.SortDescriptions.Clear();
            foreach (var d in ListFilters.StartupSortDescriptions(sort)) _view.SortDescriptions.Add(d);
        }
    }

    private bool FilterItem(object o) =>
        ListFilters.StartupMatches((StartupItem)o, TypeSources[Math.Max(0, SourceFilter.SelectedIndex)],
            (StatusFilter)Math.Max(0, StatusFilterBox.SelectedIndex), SearchBox.Text,
            SafetyBox.SelectedIndex > 0 ? (SafetyLevel)(SafetyBox.SelectedIndex - 1) : null);

    private StartupItem? Selected => Grid.SelectedItem as StartupItem;

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateButtons();

    private void UpdateButtons()
    {
        var s = Selected;
        bool toggleable = s is not null && !s.IsLocked;
        bool service = s?.Source == StartupSource.Service;
        DisableButton.IsEnabled = toggleable && s!.Enabled;
        EnableButton.IsEnabled = toggleable && !s!.Enabled;
        DisableButton.Content = service ? "Disable (set to Manual)" : "Disable";
        EnableButton.Content = service ? "Enable (set to Automatic)" : "Enable";
        if (s is { Source: StartupSource.Service, IsLocked: true })
            StatusText.Text = "Microsoft/Windows services are protected and can't be changed here.";
        else if (s is { IsLocked: true })
            StatusText.Text = "This item is controlled by a policy and can't be changed.";
        else if (s is not null)
            StatusText.Text = $"{s.Safety.Label}: {s.Safety.Reason}" + (s.Enabled ? "" : " · Already disabled; use Enable to undo.");
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e) => RefreshFilter();

    private void RefreshFilter()
    {
        if (_view is null) return;
        _view.Refresh();
        UpdateSummary();
    }

    private void Sort_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_view is not null) ApplySort((StartupSort)Math.Max(0, SortBox.SelectedIndex));
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e) => RefreshFilter();

    private async void ShowMicrosoft_Changed(object sender, RoutedEventArgs e)
    {
        if (_loaded) await LoadAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Disable_Click(object sender, RoutedEventArgs e) => await SetEnabledAsync(false);

    private async void Enable_Click(object sender, RoutedEventArgs e) => await SetEnabledAsync(true);

    private async Task SetEnabledAsync(bool enable)
    {
        if (Selected is not { } item) return;
        if (item.Source == StartupSource.Service)
        {
            await SetServiceAsync(item, enable);
            return;
        }
        if (item.NeedsAdmin && !Ui.EnsureAdmin($"Changing \"{item.Name}\" (it applies to all users)")) return;

        var risk = (RiskLevel)Math.Max((int)(item.Source == StartupSource.ScheduledTask ? RiskLevel.Medium : RiskLevel.Low), enable ? (int)RiskLevel.Low : (int)item.Safety.Risk);
        var what = enable ? "Enable" : "Disable";
        var effect = item.Source switch
        {
            StartupSource.ScheduledTask => enable ? "The task will run on its schedule again." : "The task won't run anymore. If it's an updater, that app may stop updating itself until you re-enable it.",
            StartupSource.StoreApp => enable ? "The app will start when you sign in." : "The app won't start when you sign in (you can still open it normally).",
            _ => enable ? "The app will start when you sign in." : "The app won't start when you sign in (you can still open it normally).",
        };
        if (!Ui.Confirm($"{what} {item.SourceText.ToLowerInvariant()}", $"{what} \"{item.Name}\"?{Environment.NewLine}{Environment.NewLine}{effect}{Environment.NewLine}" + (enable ? "" : $"{Environment.NewLine}Safety: {item.Safety.Label} — {item.Safety.Reason}{Environment.NewLine}") + "Undo anytime in Change history.", risk)) return;

        await Ui.RunAsync(() => Task.Run(() =>
        {
            var result = item.Source switch
            {
                StartupSource.Registry or StartupSource.StartupFolder => StartupManager.SetRegistryItemEnabled(item, enable),
                StartupSource.StoreApp => StartupManager.SetStoreAppState(item.StoreKey, enable ? 2 : 1),
                StartupSource.ScheduledTask => StartupManager.SetTaskEnabled(item.TaskPath, enable),
                _ => throw new InvalidOperationException("Not supported for this item."),
            };
            if (item.Source != StartupSource.Registry && item.Source != StartupSource.StartupFolder)
            {
                Application.Current.Dispatcher.Invoke(() =>
                {
                    item.Enabled = enable;
                    if (item.Source == StartupSource.StoreApp) item.State = enable ? "" : "turned off by you";
                });
            }
            return result;
        }));
        UpdateButtons();
    }

    private async Task SetServiceAsync(StartupItem item, bool enable)
    {
        if (item.IsLocked) return;
        if (!Ui.EnsureAdmin("Changing a service")) return;
        string msg;
        RiskLevel risk;
        if (enable)
        {
            msg = $"Set \"{item.Name}\" to Automatic?{Environment.NewLine}{Environment.NewLine}It will start with Windows again. Undo anytime in Change history.";
            risk = RiskLevel.Low;
        }
        else
        {
            msg = $"Set \"{item.Name}\" to Manual?{Environment.NewLine}{Environment.NewLine}" +
                  "It won't start automatically with Windows anymore; apps can still start it when they need it. " +
                  "Some apps (VPN, antivirus, printer, audio or hardware tools) may stop working properly until it's started. " +
                  "Nothing is uninstalled. Undo anytime in Change history." +
                  $"{Environment.NewLine}{Environment.NewLine}Safety: {item.Safety.Label} — {item.Safety.Reason}";
            risk = item.Safety.Level == SafetyLevel.Avoid ? RiskLevel.High : RiskLevel.Medium;
        }
        if (!Ui.Confirm(enable ? "Set service to Automatic" : "Set service to Manual", msg, risk)) return;
        if (await Ui.RunAsync(() => Task.Run(() => StartupManager.ChangeServiceStartMode(item.ServiceName, enable ? "Automatic" : "Manual"))))
            await LoadAsync();
    }
}
