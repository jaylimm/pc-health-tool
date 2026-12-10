using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PcHealthTool.Services;

namespace PcHealthTool;

public partial class MainWindow : Window
{
    private readonly ProcessMonitor _usageMonitor = new();
    private readonly DispatcherTimer _usageTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _trayHintShown;

    public MainWindow()
    {
        InitializeComponent();
        var work = SystemParameters.WorkArea;
        Width = Math.Min(Width, work.Width * 0.94);
        Height = Math.Min(Height, work.Height * 0.94);
        MinWidth = Math.Min(MinWidth, Width);
        MinHeight = Math.Min(MinHeight, Height);
        if (AdminHelper.IsAdmin)
        {
            AdminText.Text = "Administrator";
            AdminSubText.Text = "All fixes available";
            AdminDot.Fill = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x3C, 0x8D, 0x63));
            RestartAdminButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            AdminText.Text = "Standard user";
            AdminSubText.Text = "Some fixes need administrator rights";
        }

        Nav.SelectedIndex = 0;

        _usageMonitor.SampleSystem();
        _usageTimer.Tick += (_, _) =>
        {
            var u = _usageMonitor.SampleSystem();
            CpuValue.Text = $"{u.CpuPercent:0}%";
            CpuBar.Value = u.CpuPercent;
            MemValue.Text = $"{u.MemoryUsedGb:0.0} / {u.MemoryTotalGb:0} GB";
            MemBar.Value = u.MemoryPercent;
        };
        _usageTimer.Start();
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedIndex < 0) return;
        for (int i = 0; i < Pages.Children.Count; i++)
            Pages.Children[i].Visibility = i == Nav.SelectedIndex ? Visibility.Visible : Visibility.Collapsed;
        var parts = ((string)((ListBoxItem)Nav.SelectedItem).Tag).Split('|');
        PageTitle.Text = parts[0];
        PageSubtitle.Text = parts.Length > 1 ? parts[1] : "";
    }

    private void RestartAdmin_Click(object sender, RoutedEventArgs e)
    {
        if (AdminHelper.RestartAsAdmin()) Application.Current.Shutdown();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (App.DropLogger.IsRunning)
        {
            // Keep logging Ethernet drops from the tray.
            e.Cancel = true;
            Hide();
            if (!_trayHintShown)
            {
                App.Tray?.ShowInfo("Still running in the tray", "The Ethernet drop logger keeps running. Right-click the tray icon to exit.");
                _trayHintShown = true;
            }
            return;
        }
        Application.Current.Shutdown();
        base.OnClosing(e);
    }
}
