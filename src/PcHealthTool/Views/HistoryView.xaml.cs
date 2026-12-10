using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class HistoryView : UserControl
{
    private readonly ListCollectionView _view;

    public HistoryView()
    {
        InitializeComponent();
        _view = new ListCollectionView(ActionLog.Entries) { Filter = FilterItem };
        _view.SortDescriptions.Add(new SortDescription(nameof(ActionLogEntry.Time), ListSortDirection.Descending));
        _view.IsLiveFiltering = true;
        _view.LiveFilteringProperties.Add(nameof(ActionLogEntry.Undone));
        ActionLog.Entries.CollectionChanged += (_, _) => UpdateCount();
        Grid.ItemsSource = _view;
        IsVisibleChanged += (_, _) => { if (IsVisible) UpdateCount(); };
    }

    private bool FilterItem(object o) =>
        ListFilters.HistoryMatches((ActionLogEntry)o, (HistoryShow)Math.Max(0, ShowBox.SelectedIndex), SearchBox.Text);

    private void RefreshFilter()
    {
        if (_view is null) return;
        _view.Refresh();
        UpdateCount();
    }

    private void UpdateCount() =>
        CountText.Text = _view.Count == ActionLog.Entries.Count ? $"{ActionLog.Entries.Count} changes" : $"Showing {_view.Count} of {ActionLog.Entries.Count}";

    private void Filter_Changed(object sender, SelectionChangedEventArgs e) => RefreshFilter();

    private void Search_TextChanged(object sender, TextChangedEventArgs e) => RefreshFilter();

    private void Grid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UndoButton.IsEnabled = Grid.SelectedItem is ActionLogEntry { CanUndo: true };

    private async void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (Grid.SelectedItem is not ActionLogEntry { CanUndo: true } entry) return;
        if (!Ui.Confirm("Undo change", $"Undo: {entry.Description}?", RiskLevel.Low)) return;
        await Ui.RunAsync(() => ActionLog.UndoAsync(entry));
        UndoButton.IsEnabled = entry.CanUndo;
        UpdateCount();
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => Ui.Open(AppPaths.DataDir);
}
