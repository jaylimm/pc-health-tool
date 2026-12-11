using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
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
            AdminDot.SetResourceReference(Shape.FillProperty, "DotOn");
            RestartAdminButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            AdminText.Text = "Standard user";
            AdminSubText.Text = "Some fixes need administrator rights";
        }

        Nav.SelectedIndex = 0;
        ApplyTextScale(AppSettings.Current.TextScale);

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

    public void SetTextScale(double scale)
    {
        scale = Math.Clamp(scale, Views.SettingsView.Scales[0], Views.SettingsView.Scales[^1]);
        AppSettings.Current.TextScale = scale;
        AppSettings.Current.Save();
        ApplyTextScale(scale);
    }

    private void ApplyTextScale(double scale)
    {
        bool scaled = Math.Abs(scale - 1) >= 0.001;
        Root.LayoutTransform = scaled ? new ScaleTransform(scale, scale) : Transform.Identity;
        // "Display" text is snapped to pixels at its unscaled size, so it turns blurry under a zoom; "Ideal" stays sharp.
        TextOptions.SetTextFormattingMode(this, scaled ? TextFormattingMode.Ideal : TextFormattingMode.Display);
        FontManager.Apply(AppSettings.Current.FontFamily, scale);
    }

    private void StepTextScale(int direction)
    {
        var scales = Views.SettingsView.Scales;
        var i = Array.FindIndex(scales, s => s >= AppSettings.Current.TextScale - 0.001);
        if (i < 0) i = Array.IndexOf(scales, 1.0);
        SetTextScale(scales[Math.Clamp(i + direction, 0, scales.Length - 1)]);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        var page = Nav.SelectedIndex >= 0 ? Pages.Children[Nav.SelectedIndex] as FrameworkElement : null;

        if (ctrl && e.Key is >= Key.D1 and <= Key.D7) Nav.SelectedIndex = e.Key - Key.D1;
        else if (ctrl && e.Key is >= Key.NumPad1 and <= Key.NumPad7) Nav.SelectedIndex = e.Key - Key.NumPad1;
        else if (ctrl && e.Key == Key.OemComma) Nav.SelectedIndex = Nav.Items.Count - 1;
        else if (ctrl && e.Key is Key.OemPlus or Key.Add) StepTextScale(+1);
        else if (ctrl && e.Key is Key.OemMinus or Key.Subtract) StepTextScale(-1);
        else if (ctrl && e.Key is Key.D0 or Key.NumPad0) SetTextScale(1.0);
        else if (ctrl && e.Key == Key.F && page?.FindName("SearchBox") is TextBox { IsVisible: true } box) { box.Focus(); box.SelectAll(); }
        else if (e.Key == Key.F5 && page is not null && FindPrimaryButton(page) is { } button) button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        else return;
        e.Handled = true;
    }

    private static Button? FindPrimaryButton(FrameworkElement page) =>
        new[] { "RefreshButton", "DiagnoseButton", "ScanButton" }
            .Select(page.FindName).OfType<Button>().FirstOrDefault(b => b.IsEnabled && b.IsVisible);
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
