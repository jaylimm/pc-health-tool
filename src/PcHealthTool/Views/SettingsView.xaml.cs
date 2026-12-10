using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class SettingsView : UserControl
{
    public sealed record GroupChip(string? Group, string Label);
    public sealed record Shortcut(string Keys, string Action);

    public static readonly double[] Scales = [0.9, 1.0, 1.1, 1.25, 1.4];

    private readonly ListCollectionView _themes;
    private bool _syncing;

    public SettingsView()
    {
        InitializeComponent();

        _themes = new ListCollectionView(ThemeManager.All.ToList()) { Filter = FilterTheme };
        _themes.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Theme.GroupLabel)));
        Gallery.ItemsSource = _themes;

        var chips = new List<GroupChip> { new(null, $"All ({ThemeManager.All.Count})") };
        chips.AddRange(ThemeManager.All.GroupBy(t => t.Group).Select(g => new GroupChip(g.Key, $"{g.Key} ({g.Count()})")));
        GroupBox.ItemsSource = chips;
        GroupBox.SelectedIndex = 0;

        ShortcutList.ItemsSource = new[]
        {
            new Shortcut("Ctrl+1 … 7", "Go to a page (in sidebar order)"),
            new Shortcut("Ctrl+,", "Open Settings"),
            new Shortcut("Ctrl+F", "Search on the current page"),
            new Shortcut("F5", "Refresh / run the scan on this page"),
            new Shortcut("Ctrl + / Ctrl −", "Bigger / smaller text"),
            new Shortcut("Ctrl+0", "Reset text size"),
        };

        var version = typeof(SettingsView).Assembly.GetName().Version;
        AboutText.Text = $"PC Health Tool {version?.ToString(3)} · report-first, no AI, no telemetry. Settings and logs stay on this PC.";

        ThemeManager.Changed += SyncFromSettings;
        IsVisibleChanged += (_, _) => { if (IsVisible) SyncFromSettings(); };
        SyncFromSettings();
    }

    private bool FilterTheme(object o)
    {
        var t = (Theme)o;
        if (GroupBox?.SelectedItem is GroupChip { Group: { } g } && t.Group != g) return false;
        return ModeBox?.SelectedIndex switch
        {
            1 => !t.IsDark,
            2 => t.IsDark,
            _ => true,
        };
    }

    private void SyncFromSettings()
    {
        _syncing = true;
        var s = AppSettings.Current;
        Gallery.SelectedItem = ThemeManager.Current;
        CurrentThemeText.Text = ThemeManager.Current.Name + (s.FollowWindowsTheme ? " · following Windows" : "");
        FollowWindowsBox.IsChecked = s.FollowWindowsTheme;
        HoverHelpBox.IsChecked = s.ShowHoverHelp;
        var i = Array.IndexOf(Scales, s.TextScale);
        ScaleBox.SelectedIndex = i >= 0 ? i : -1;
        PreviewInfo.Text = $"{ThemeManager.Current.Name} · {s.TextScale:P0}";
        _syncing = false;
    }

    private void GalleryFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_themes is null) return;
        _themes.Refresh();
        _syncing = true;
        Gallery.SelectedItem = ThemeManager.Current;
        _syncing = false;
    }

    private void Gallery_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || Gallery.SelectedItem is not Theme theme) return;
        var s = AppSettings.Current;
        s.Theme = theme.Id;
        s.FollowWindowsTheme = false; // Picking a theme by hand overrides "follow Windows".
        s.Save();
        ThemeManager.Apply(theme);
    }

    private void Scale_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || ScaleBox.SelectedIndex < 0) return;
        (Window.GetWindow(this) as MainWindow)?.SetTextScale(Scales[ScaleBox.SelectedIndex]);
        SyncFromSettings();
    }

    private void FollowWindows_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        AppSettings.Current.FollowWindowsTheme = FollowWindowsBox.IsChecked == true;
        AppSettings.Current.Save();
        ThemeManager.ApplyFromSettings();
    }

    private void HoverHelp_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        AppSettings.Current.ShowHoverHelp = HoverHelpBox.IsChecked == true;
        AppSettings.Current.Save();
        Application.Current.Resources["HoverHelp"] = AppSettings.Current.ShowHoverHelp;
    }

    private void OpenData_Click(object sender, RoutedEventArgs e) => Ui.Open(AppPaths.DataDir);

    private void OpenGitHub_Click(object sender, RoutedEventArgs e) => Ui.Open("https://github.com/jaylimm/pc-health-tool");
}
