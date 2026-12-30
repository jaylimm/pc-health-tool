using System.Collections;
using System.Windows;
using System.Windows.Controls;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class FindingsList : UserControl
{
    public static readonly DependencyProperty FindingsProperty =
        DependencyProperty.Register(nameof(Findings), typeof(IEnumerable), typeof(FindingsList),
            new PropertyMetadata(null, (d, _) => ((FindingsList)d).OnFindingsChanged()));

    public IEnumerable? Findings
    {
        get => (IEnumerable?)GetValue(FindingsProperty);
        set => SetValue(FindingsProperty, value);
    }

    /// <summary>Shows an "Open {page}" button on each finding. For lists that are not on the finding's own page.</summary>
    public static readonly DependencyProperty ShowPageButtonProperty =
        DependencyProperty.Register(nameof(ShowPageButton), typeof(bool), typeof(FindingsList));

    public bool ShowPageButton
    {
        get => (bool)GetValue(ShowPageButtonProperty);
        set => SetValue(ShowPageButtonProperty, value);
    }

    private Severity? _severity;

    public FindingsList() => InitializeComponent();

    private List<Finding> All => Findings?.OfType<Finding>().ToList() ?? [];

    private void OnFindingsChanged()
    {
        var all = All;
        ChipsPanel.Visibility = all.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        AllChip.Content = L.F("All ({0})", all.Count);
        SetChip(CriticalChip, L.T("Critical"), all.Count(f => f.Severity == Severity.Critical));
        SetChip(WarningChip, L.T("Warning"), all.Count(f => f.Severity == Severity.Warning));
        SetChip(InfoChip, L.T("Info"), all.Count(f => f.Severity == Severity.Info));
        SetChip(OkChip, L.T("OK"), all.Count(f => f.Severity == Severity.Ok));

        // Keep the chosen filter unless it no longer matches anything.
        if (_severity is { } s && all.All(f => f.Severity != s)) AllChip.IsChecked = true;
        else ApplyFilter();
    }

    private static void SetChip(RadioButton chip, string label, int count)
    {
        chip.Content = L.F("{0} ({1})", label, count);
        chip.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Chip_Checked(object sender, RoutedEventArgs e)
    {
        _severity = sender is RadioButton { Tag: string tag } && Enum.TryParse<Severity>(tag, out var s) ? s : null;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (Items is not null) Items.ItemsSource = ListFilters.FilterFindings(All, _severity).ToList();
    }

    private void OpenPage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: Finding { Page: { } page } }) (Window.GetWindow(this) as MainWindow)?.GoToPage(page);
    }

    private async void Action_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Finding { Action: { } action } finding }) return;
        if (action.NeedsAdmin && !Ui.EnsureAdmin($"\"{action.Label}\"")) return;

        var message = $"{action.Label}{Environment.NewLine}{Environment.NewLine}{finding.Title}";
        if (!string.IsNullOrEmpty(action.ConfirmText)) message += Environment.NewLine + Environment.NewLine + action.ConfirmText;
        message += Environment.NewLine + L.T("You can undo it from the Change history tab where possible.");
        if (!Ui.Confirm(action.Label, message, action.Risk)) return;

        action.State = FixState.Running;
        action.State = await Ui.RunAsync(action.Execute) ? FixState.Applied : FixState.Ready;
    }
}
