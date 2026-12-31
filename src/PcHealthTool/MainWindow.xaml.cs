using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool;

public partial class MainWindow : Window
{
    private readonly ProcessMonitor _usageMonitor = new();
    private readonly GpuMonitor _gpuMonitor = new();
    private readonly DispatcherTimer _usageTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(1.8) };
    private bool _gpuBusy;
    private bool _trayHintShown;

    public MainWindow()
    {
        InitializeComponent();
        VersionBadge.Text = $"v{UpdateChecker.CurrentVersion.Major}.{UpdateChecker.CurrentVersion.Minor}";
        RestoreWindowPlacement();
        if (AdminHelper.IsAdmin)
        {
            AdminText.Text = L.T("Administrator");
            AdminSubText.Text = L.T("All fixes available");
            AdminDot.SetResourceReference(Shape.FillProperty, "DotOn");
            RestartAdminButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            AdminText.Text = L.T("Standard user");
            AdminSubText.Text = L.T("Some fixes need administrator rights");
        }

        HomePage.SetParts(
        [
            new(AppPage.Health, HealthPage.ScanAsync),
            new(AppPage.Network, NetworkPage.ScanAsync),
            new(AppPage.Drivers, DriversPage.ScanAsync),
        ]);
        GoToPage(AppPage.Home);
        ApplyTextScale(AppSettings.Current.TextScale);
        FontManager.Changed += UpdateSidebarWidth;
        UpdateSidebarWidth();
        UpdateInstallBanner();
        // Runs even when started hidden in the tray (Loaded only fires once the window is shown).
        Dispatcher.BeginInvoke(StartUpdateChecks, DispatcherPriority.ApplicationIdle);

        // Keyboard shortcuts need focus inside the window; start on the sidebar.
        Loaded += (_, _) => GoToPage(_page);

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); Toast.Visibility = Visibility.Collapsed; };

        GpuBox.ToolTip = L.F("{0} — busiest GPU engine, like Task Manager", GpuMonitor.Names);
        _usageMonitor.SampleSystem();
        _usageTimer.Tick += (_, _) =>
        {
            var u = _usageMonitor.SampleSystem();
            CpuValue.Text = $"{u.CpuPercent:0}%";
            CpuBar.Value = u.CpuPercent;
            MemValue.Text = $"{u.MemoryUsedGb:0.0} / {u.MemoryTotalGb:0} GB";
            MemBar.Value = u.MemoryPercent;
            _ = UpdateGpuAsync();
        };
        _usageTimer.Start();
        _ = UpdateGpuAsync();
    }

    private readonly DispatcherTimer _placementTimer = new() { Interval = TimeSpan.FromSeconds(1) };

    /// <summary>Reopens at the last size; the first time, small (laptop) screens start maximized.</summary>
    private void RestoreWindowPlacement()
    {
        var s = AppSettings.Current;
        var work = SystemParameters.WorkArea;
        if (s.WindowWidth > 0 && s.WindowHeight > 0)
        {
            Width = s.WindowWidth;
            Height = s.WindowHeight;
        }
        Width = Math.Min(Width, work.Width * 0.94);
        Height = Math.Min(Height, work.Height * 0.94);
        MinWidth = Math.Min(MinWidth, Width);
        MinHeight = Math.Min(MinHeight, Height);
        if (s.WindowMaximized ?? (work.Width < 1500 || work.Height < 900)) WindowState = WindowState.Maximized;

        _placementTimer.Tick += (_, _) =>
        {
            _placementTimer.Stop();
            if (WindowState == WindowState.Minimized) return;
            s.WindowMaximized = WindowState == WindowState.Maximized;
            if (WindowState == WindowState.Normal)
            {
                s.WindowWidth = Math.Round(Width);
                s.WindowHeight = Math.Round(Height);
            }
            s.Save();
        };
        SizeChanged += (_, _) => { if (IsLoaded) { _placementTimer.Stop(); _placementTimer.Start(); } };
        StateChanged += (_, _) => { _placementTimer.Stop(); _placementTimer.Start(); };
    }

    private async Task UpdateGpuAsync()
    {
        if (_gpuBusy) return;
        _gpuBusy = true;
        try
        {
            var gpu = await Task.Run(_gpuMonitor.Sample);
            if (gpu is { } g)
            {
                GpuValue.Text = $"{g:0}%";
                GpuBar.Value = g;
            }
        }
        finally
        {
            _gpuBusy = false;
        }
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
        Root.LayoutTransform = Math.Abs(scale - 1) >= 0.001 ? new ScaleTransform(scale, scale) : Transform.Identity;
        UpdateTextRendering();
        FontManager.Apply(scale);
    }

    /// <summary>
    /// "Display" text is snapped to whole pixels: the sharpest option for small text on a 100% screen.
    /// When zoomed or on a scaled (high-DPI) laptop screen it turns jagged, so "Ideal" is used there.
    /// </summary>
    private void UpdateTextRendering()
    {
        bool zoomed = Math.Abs(AppSettings.Current.TextScale - 1) >= 0.001;
        bool highDpi = VisualTreeHelper.GetDpi(this).DpiScaleX > 1.01;
        TextOptions.SetTextFormattingMode(this, zoomed || highDpi ? TextFormattingMode.Ideal : TextFormattingMode.Display);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        UpdateTextRendering();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        UpdateTextRendering();
    }

    /// <summary>Widens the sidebar when the chosen font makes the longest page name (in bold, when selected) too wide.</summary>
    private void UpdateSidebarWidth()
    {
        var font = (FontFamily)Application.Current.Resources["AppFont"];
        var typeface = new Typeface(font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        double widest = 0;
        foreach (ListBoxItem item in Nav.Items)
        {
            var label = ((Panel)item.Content).Children.OfType<TextBlock>().Last().Text;
            var text = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, typeface, FontSize, Brushes.Black, 1.0);
            widest = Math.Max(widest, text.WidthIncludingTrailingWhitespace);
        }
        // Item margin 12 + padding 12 + icon 28 … padding 12 + margin 12, plus a little breathing room.
        SidebarColumn.Width = new GridLength(Math.Max(248, Math.Ceiling(widest + 28 + 48 + 16)));
        Dispatcher.BeginInvoke(UpdateHeaderLayout, DispatcherPriority.Loaded);
    }

    private void UpdateInstallBanner() =>
        InstallBanner.Visibility = !AppInstaller.IsInstalled && AppInstaller.CanInstallFromHere && !AppSettings.Current.InstallPromptDismissed
            ? Visibility.Visible : Visibility.Collapsed;

    private void InstallBanner_Install(object sender, RoutedEventArgs e)
    {
        if (Views.SettingsView.InstallApp(desktopShortcut: true)) return;
        UpdateInstallBanner();
    }

    private void InstallBanner_Dismiss(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.InstallPromptDismissed = true;
        AppSettings.Current.Save();
        UpdateInstallBanner();
        ShowToast(L.T("You can install anytime from Settings → App"));
    }

    private readonly DispatcherTimer _updateTimer = new() { Interval = TimeSpan.FromMinutes(15) };
    private UpdateChecker.UpdateInfo? _update;
    private bool _checkingUpdate;
    private bool _updatesStarted;

    private void StartUpdateChecks()
    {
        if (_updatesStarted) return;
        _updatesStarted = true;
        if (App.JustUpdated)
        {
            ShowToast(L.F("Updated to version {0}", UpdateChecker.CurrentVersion));
            // The updater that started this copy may still be closing.
            Task.Delay(TimeSpan.FromSeconds(5)).ContinueWith(_ => UpdateChecker.CleanUp());
        }
        else Task.Run(UpdateChecker.CleanUp);

        // The app can stay in the tray for days, and the first check fails if the PC is still connecting, so keep asking when one is due.
        _updateTimer.Tick += (_, _) => CheckForUpdatesIfDue();
        _updateTimer.Start();
        Task.Delay(TimeSpan.FromSeconds(5)).ContinueWith(_ => Dispatcher.BeginInvoke(CheckForUpdatesIfDue));
    }

    private void CheckForUpdatesIfDue()
    {
        if (UpdateChecker.CheckIsDue(AppSettings.Current.CheckForUpdates, UpdateChecker.LastCheck, DateTime.Now)) _ = CheckForUpdatesAsync(manual: false);
    }

    /// <summary>Asks GitHub for a newer release and shows the banner. Returns a short status for Settings.</summary>
    public async Task<string> CheckForUpdatesAsync(bool manual)
    {
        if (_checkingUpdate) return L.T("Already checking…");
        _checkingUpdate = true;
        try
        {
            var info = await UpdateChecker.CheckAsync();
            if (info is null) return L.T("No releases published yet.");
            if (!UpdateChecker.IsNewer(info)) return L.F("You have the latest version ({0}).", UpdateChecker.CurrentVersion);
            bool alreadyShown = UpdateBanner.Visibility == Visibility.Visible && _update?.Version == info.Version;
            if (!alreadyShown && (manual || AppSettings.Current.SkippedUpdateVersion != info.Version.ToString()))
            {
                ShowUpdateBanner(info);
                if (!IsVisible) App.Tray?.ShowInfo(UpdateTitle.Text, L.T("Click here to open the app and update."));
            }
            return L.F("Version {0} is available.", info.Version);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            return manual ? L.F("Couldn't reach GitHub: {0}", ex.Message) : "";
        }
        finally
        {
            _checkingUpdate = false;
        }
    }

    private void ShowUpdateBanner(UpdateChecker.UpdateInfo info)
    {
        _update = info;
        UpdateTitle.Text = L.F("PC Health Tool {0} is available", info.Version);
        UpdateText.Text = L.F("You have version {0}. Updating keeps your settings, logs and change history.", UpdateChecker.CurrentVersion);
        UpdateNowButton.Content = L.T("Download & update");
        UpdateNowButton.IsEnabled = UpdateLaterButton.IsEnabled = true;
        UpdateBanner.Visibility = Visibility.Visible;
    }

    private async void UpdateBanner_Update(object sender, RoutedEventArgs e)
    {
        if (_update is not { } info) return;
        if (info.DownloadUrl is null || !AppInstaller.CanInstallFromHere)
        {
            // Developer builds can't replace themselves with a single exe; send them to the release page instead.
            Views.Ui.Open(info.PageUrl);
            return;
        }
        var size = info.Size > 0 ? $" ({info.Size / 1024d / 1024d:0} MB)" : "";
        if (MessageBox.Show(L.F("Download PC Health Tool {0}{1} from GitHub and update now?\n\nThe app closes, updates itself and opens again. Your settings, logs and change history are kept.", info.Version, size),
                L.T("Update PC Health Tool"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

        UpdateNowButton.IsEnabled = UpdateLaterButton.IsEnabled = false;
        try
        {
            var progress = new Progress<double>(p => UpdateNowButton.Content = L.F("Downloading… {0:0}%", p * 100));
            var exe = await UpdateChecker.DownloadAsync(info, progress);
            UpdateNowButton.Content = L.T("Restarting…");
            UpdateChecker.StartUpdate(exe);
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            Views.Ui.Error(L.F("The update couldn't be downloaded: {0}", ex.Message), L.T("Update failed"));
            ShowUpdateBanner(info);
        }
    }

    private void UpdateBanner_Notes(object sender, RoutedEventArgs e)
    {
        if (_update is { } info) Views.Ui.Open(info.PageUrl);
    }

    private void UpdateBanner_Dismiss(object sender, RoutedEventArgs e)
    {
        if (_update is { } info)
        {
            AppSettings.Current.SkippedUpdateVersion = info.Version.ToString();
            AppSettings.Current.Save();
        }
        UpdateBanner.Visibility = Visibility.Collapsed;
        ShowToast(L.T("You can update anytime from Settings → App"));
    }

    public void ShowToast(string message)
    {
        ToastText.Text = message;
        Toast.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void StepTextScale(int direction)
    {
        var scales = Views.SettingsView.Scales;
        var i = Array.FindIndex(scales, s => s >= AppSettings.Current.TextScale - 0.001);
        if (i < 0) i = Array.IndexOf(scales, 1.0);
        var next = scales[Math.Clamp(i + direction, 0, scales.Length - 1)];
        SetTextScale(next);
        ShowToast(next == scales[^1] && direction > 0 ? L.F("Text size {0:P0} (largest)", next)
            : next == scales[0] && direction < 0 ? L.F("Text size {0:P0} (smallest)", next)
            : L.F("Text size {0:P0}", next));
    }

    /// <summary>The key actually pressed, also when an input method (e.g. Chinese Pinyin) or Alt wraps it.</summary>
    public static Key RealKey(KeyEventArgs e) => e.Key switch
    {
        Key.ImeProcessed => e.ImeProcessedKey,
        Key.System => e.SystemKey,
        Key.DeadCharProcessed => e.DeadCharProcessedKey,
        _ => e.Key,
    };

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        var key = RealKey(e);
        bool ctrl = Keyboard.Modifiers == ModifierKeys.Control;
        bool none = Keyboard.Modifiers == ModifierKeys.None;

        if (ctrl && PageFor(key) is { } page)
        {
            GoToPage(page);
            ShowToast(page.Title());
        }
        else if (ctrl && key is Key.OemPlus or Key.Add) StepTextScale(+1);
        else if (ctrl && key is Key.OemMinus or Key.Subtract) StepTextScale(-1);
        else if (ctrl && key is Key.D0 or Key.NumPad0)
        {
            SetTextScale(1.0);
            ShowToast(L.T("Text size reset to 100%"));
        }
        else if (ctrl && key == Key.F) FocusSearch();
        else if ((none && key == Key.F5) || (ctrl && key == Key.R)) RefreshPage();
        else return;
        e.Handled = true;
    }

    /// <summary>The page for Ctrl + this key.</summary>
    private static AppPage? PageFor(Key key) => key switch
    {
        >= Key.D1 and <= Key.D8 => (AppPage)(key - Key.D1),
        >= Key.NumPad1 and <= Key.NumPad8 => (AppPage)(key - Key.NumPad1),
        Key.OemComma => AppPage.Settings,
        _ => null,
    };

    private AppPage _page = AppPage.Home;

    private FrameworkElement CurrentView => (FrameworkElement)Pages.Children[(int)_page];

    /// <summary>The only way code changes page.</summary>
    public void GoToPage(AppPage page)
    {
        Nav.SelectedIndex = (int)page;
        (Nav.ItemContainerGenerator.ContainerFromIndex((int)page) as UIElement)?.Focus();
    }

    private void FocusSearch()
    {
        if (CurrentView.FindName("SearchBox") is TextBox { IsVisible: true } box)
        {
            box.Focus();
            box.SelectAll();
        }
        else if (CurrentView.FindName("SearchBox") is TextBox)
            ShowToast(L.T("Run the scan first, then search the results"));
        else
            ShowToast(L.F("{0} has no search box", _page.Title()));
    }

    private void RefreshPage()
    {
        var buttons = new[] { "RefreshButton", "DiagnoseButton", "ScanButton" }.Select(CurrentView.FindName).OfType<Button>().ToList();
        if (buttons.FirstOrDefault(b => b.IsEnabled && b.IsVisible) is { } button)
        {
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            ShowToast(button.Content is string s ? s : L.T("Refreshing…"));
        }
        else
            ShowToast(_page == AppPage.Processes ? L.T("Processes refresh by themselves every 2 seconds")
                : buttons.Count > 0 ? L.T("Already checking…")
                : L.F("Nothing to refresh on {0}", _page.Title()));
    }

    private const double MinPageHeight = 600;

    /// <summary>Pages fill the window, but table pages never get shorter than <see cref="MinPageHeight"/>; below that the whole page scrolls so tables keep several rows.</summary>
    private void PageScroller_SizeChanged(object sender, SizeChangedEventArgs e) => UpdatePageHeight();

    private void UpdatePageHeight()
    {
        // Pages with their own scrolling (Home, Network, Drivers, Health check, Settings) just fill the window.
        bool tablePage = _page is AppPage.Processes or AppPage.Startup or AppPage.History;
        var available = PageScroller.ActualHeight - Pages.Margin.Bottom;
        if (available > 0) Pages.Height = tablePage ? Math.Max(available, MinPageHeight) : available;
    }

    private void Header_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged) UpdateHeaderLayout();
    }

    /// <summary>Puts the CPU/GPU/Memory boxes under the page title when both don't fit on one line (big text, wide fonts, small windows).</summary>
    private void UpdateHeaderLayout()
    {
        if (HeaderPanel.ActualWidth <= 0) return;
        var infinite = new Size(double.PositiveInfinity, double.PositiveInfinity);
        StatsPanel.Measure(infinite);
        PageTitle.Measure(infinite);
        PageSubtitle.Measure(infinite);
        double title = Math.Max(PageTitle.DesiredSize.Width, PageSubtitle.DesiredSize.Width);
        bool stack = HeaderPanel.ActualWidth - StatsPanel.DesiredSize.Width < title + 24;
        var dock = stack ? Dock.Bottom : Dock.Right;
        if (DockPanel.GetDock(StatsPanel) == dock) return;
        DockPanel.SetDock(StatsPanel, dock);
        StatsPanel.HorizontalAlignment = stack ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        StatsPanel.Margin = stack ? new Thickness(0, 12, 0, 0) : new Thickness(0);
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedIndex < 0) return;
        CurrentView.Visibility = Visibility.Collapsed;
        _page = (AppPage)Nav.SelectedIndex;
        CurrentView.Visibility = Visibility.Visible;
        PageTitle.Text = _page.Title();
        PageSubtitle.Text = _page.Subtitle();
        UpdateHeaderLayout();
        UpdatePageHeight();
        PageScroller.ScrollToTop();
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
                App.Tray?.ShowInfo(L.T("Still running in the tray"), L.T("The Ethernet drop logger keeps running. Right-click the tray icon to exit."));
                _trayHintShown = true;
            }
            return;
        }
        Application.Current.Shutdown();
        base.OnClosing(e);
    }
}
