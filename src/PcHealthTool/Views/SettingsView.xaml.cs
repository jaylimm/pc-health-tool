using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using PcHealthTool.Models;
using PcHealthTool.Services;

namespace PcHealthTool.Views;

public partial class SettingsView : UserControl
{
    public sealed record GroupChip(string? Group, string Label);
    public sealed record Shortcut(string Keys, string Action);

    /// <summary>One editable colour in the custom theme editor.</summary>
    public sealed class ColorRow(string key, string label, string help, string hex, Action changed) : ObservableObject
    {
        private string _hex = hex;

        public string Key { get; } = key;
        public string Label { get; } = label;
        public string Help { get; } = help;

        public string Hex
        {
            get => _hex;
            set
            {
                if (!Set(ref _hex, value)) return;
                OnPropertyChanged(nameof(IsValid));
                OnPropertyChanged(nameof(Brush));
                changed();
            }
        }

        public bool IsValid => ThemeManager.TryParseColor(_hex, out _);

        public Brush Brush => ThemeManager.TryParseColor(_hex, out var c) ? new SolidColorBrush(c) : Brushes.Transparent;
    }

    public static readonly double[] Scales = [0.9, 1.0, 1.1, 1.25, 1.4];

    private ListCollectionView _themes = null!;
    private bool _syncing;

    private CustomThemeData? _editing;
    private Theme? _beforeEdit;
    private List<ColorRow> _rows = [];

    public SettingsView()
    {
        InitializeComponent();

        RebuildGallery();

        ChineseFontRow.Visibility = L.IsChinese ? Visibility.Visible : Visibility.Collapsed;
        LanguageBox.ItemsSource = L.Choices.Select(c => c.Code == L.SystemLanguage
            ? c with { Name = L.F("Windows display language ({0})", L.Choices.First(x => x.Code == L.Resolve(L.SystemLanguage)).Name) }
            : c).ToList();

        ShortcutList.ItemsSource = new[]
        {
            new Shortcut("Ctrl+1 … 8", L.T("Go to a page (in sidebar order)")),
            new Shortcut("Ctrl+,", L.T("Open Settings")),
            new Shortcut("Ctrl+F", L.T("Search on the current page")),
            new Shortcut(L.T("F5 or Ctrl+R"), L.T("Refresh / run the scan on this page")),
            new Shortcut("Ctrl + / Ctrl −", L.T("Bigger / smaller text")),
            new Shortcut("Ctrl+0", L.T("Reset text size")),
        };

        var version = typeof(SettingsView).Assembly.GetName().Version;
        AboutText.Text = L.F("PC Health Tool {0} · report-first, no AI, no telemetry. Settings and logs stay on this PC.", version?.ToString(3));

        ThemeManager.Changed += SyncFromSettings;
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible) return;
            FontBox.ItemsSource ??= FontManager.Available;
            if (L.IsChinese) ChineseFontBox.ItemsSource ??= FontManager.AvailableChinese;
            SyncFromSettings();
        };
        SyncFromSettings();
    }

    private void RebuildGallery()
    {
        var was = _syncing;
        _syncing = true;
        var selectedGroup = (GroupBox.SelectedItem as GroupChip)?.Group;
        var all = ThemeManager.All;

        _themes = new ListCollectionView(all.ToList()) { Filter = FilterTheme };
        _themes.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Theme.GroupLabel)));
        Gallery.ItemsSource = _themes;

        var chips = new List<GroupChip> { new(null, L.F("All ({0})", all.Count)) };
        chips.AddRange(all.GroupBy(t => t.Group).Select(g => new GroupChip(g.Key, L.F("{0} ({1})", g.First().GroupName, g.Count()))));
        GroupBox.ItemsSource = chips;
        GroupBox.SelectedItem = chips.FirstOrDefault(c => c.Group == selectedGroup) ?? chips[0];
        _themes.Refresh();

        Gallery.SelectedItem = ThemeManager.Current;
        _syncing = was;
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
        var was = _syncing;
        _syncing = true;
        var s = AppSettings.Current;
        var current = ThemeManager.Current;
        Gallery.SelectedItem = current;
        CurrentThemeText.Text = current.DisplayName + (s.FollowWindowsTheme ? L.T(" · following Windows") : "");
        var customSelected = current.IsCustom && _editing is null;
        EditCustomButton.Visibility = DeleteCustomButton.Visibility = customSelected ? Visibility.Visible : Visibility.Collapsed;
        FollowWindowsBox.IsChecked = s.FollowWindowsTheme;
        HoverHelpBox.IsChecked = s.ShowHoverHelp;
        LanguageBox.SelectedItem = ((IEnumerable<L.LanguageChoice>)LanguageBox.ItemsSource).FirstOrDefault(c => c.Code == s.Language)
            ?? ((IEnumerable<L.LanguageChoice>)LanguageBox.ItemsSource).First();
        var i = Array.IndexOf(Scales, s.TextScale);
        ScaleBox.SelectedIndex = i >= 0 ? i : -1;
        var (font, chineseFont) = FontManager.InUse(s);
        FontBox.SelectedItem = FontBox.Items.OfType<FontManager.FontChoice>().FirstOrDefault(f => f.Name == font);
        ChineseFontBox.SelectedItem = ChineseFontBox.Items.OfType<FontManager.FontChoice>().FirstOrDefault(f => f.Name == chineseFont);
        CheckUpdatesBox.IsChecked = s.CheckForUpdates;
        PreviewInfo.Text = L.IsChinese
            ? $"{current.DisplayName} · {font} + {chineseFont} · {s.TextScale:P0}"
            : $"{current.DisplayName} · {font} · {s.TextScale:P0}";
        SyncInstall();
        _syncing = was;
    }

    private void SyncInstall()
    {
        var was = _syncing;
        _syncing = true;
        bool installed = AppInstaller.IsInstalled;
        InstallStatus.Text = installed
            ? (AppInstaller.IsRunningInstalled
                ? L.F("Installed for your account in {0}. Find it in the Start menu; remove it here or in Windows Settings → Apps.", AppInstaller.InstallDir)
                : L.F("Installed in {0}, but you're running another copy ({1}). Install again to update the installed app with this version.", AppInstaller.InstallDir, AppInstaller.CurrentExe))
            : AppInstaller.CanInstallFromHere
                ? L.F("Not installed. Running from {0}. Install to open it from the Start menu or a desktop shortcut.", AppInstaller.CurrentExe)
                : L.T("Developer build: install from the published PcHealthTool.exe.");
        InstallButton.Content = installed ? L.T("Update installed app") : L.T("Install as an app");
        InstallButton.Visibility = AppInstaller.CanInstallFromHere && !AppInstaller.IsRunningInstalled ? Visibility.Visible : Visibility.Collapsed;
        UninstallButton.Visibility = OpenInstallButton.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
        DesktopShortcutBox.IsChecked = AppInstaller.HasDesktopShortcut;
        _syncing = was;
    }

    /// <summary>Installs, then offers to switch to the installed copy. Returns true when this process is closing.</summary>
    public static bool InstallApp(bool desktopShortcut)
    {
        try
        {
            AppInstaller.Install(desktopShortcut || AppInstaller.HasDesktopShortcut);
        }
        catch (Exception ex)
        {
            Ui.Error(ex.Message, L.T("Couldn't install"));
            return false;
        }

        var answer = MessageBox.Show(
            (AppInstaller.HasDesktopShortcut
                ? L.T("PC Health Tool is installed. Open it from the Start menu or the desktop shortcut.")
                : L.T("PC Health Tool is installed. Open it from the Start menu.")) + Environment.NewLine + Environment.NewLine +
            L.T("Switch to the installed app now? This window closes and the installed app opens. The downloaded .exe is no longer needed, so you can delete it."),
            L.T("Installed"), MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (answer != MessageBoxResult.Yes) return false;

        // "--restarted" makes the new copy wait until this one has exited (only one copy runs at a time).
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AppInstaller.InstalledExe, "--restarted") { UseShellExecute = true });
        Application.Current.Shutdown();
        return true;
    }

    private void Install_Click(object sender, RoutedEventArgs e)
    {
        if (!InstallApp(desktopShortcut: true)) SyncInstall();
    }

    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        if (!App.ConfirmAndUninstall()) return;
        if (AppInstaller.IsRunningInstalled) Application.Current.Shutdown();
        else SyncInstall();
    }

    private void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || LanguageBox.SelectedItem is not L.LanguageChoice choice || choice.Code == AppSettings.Current.Language) return;
        AppSettings.Current.Language = choice.Code;
        AppSettings.Current.Save();
        if (L.Resolve(choice.Code) == L.Current) return;

        // Shown in the new language as well, since that's the one the user is looking for.
        var answer = MessageBox.Show(
            L.T("The new language is used after the app restarts. Restart now?") + "\n\n" + LanguageChangePrompt(L.Resolve(choice.Code)),
            L.T("Language"), MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes) App.Restart();
    }

    private static string LanguageChangePrompt(string language) =>
        language == L.Chinese ? "重新启动应用后将使用新的语言。现在重新启动吗？" : "The new language is used after the app restarts. Restart now?";

    private void OpenInstallFolder_Click(object sender, RoutedEventArgs e) => Ui.Open(AppInstaller.InstallDir);

    private void DesktopShortcut_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        try
        {
            AppInstaller.SetDesktopShortcut(DesktopShortcutBox.IsChecked == true);
        }
        catch (Exception ex)
        {
            Ui.Error(ex.Message);
        }
        SyncInstall();
    }

    private void GalleryFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_themes is null) return;
        // Filtering out the selected card clears the selection; that must not count as picking a theme.
        var was = _syncing;
        _syncing = true;
        _themes.Refresh();
        Gallery.SelectedItem = ThemeManager.Current;
        _syncing = was;
    }

    private void Gallery_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || Gallery.SelectedItem is not Theme theme) return;
        if (_editing is not null) CloseEditor();
        var s = AppSettings.Current;
        s.Theme = theme.Id;
        s.FollowWindowsTheme = false; // Picking a theme by hand overrides "follow Windows".
        s.Save();
        ThemeManager.Apply(theme);
    }

    private void NewCustom_Click(object sender, RoutedEventArgs e)
    {
        var data = ThemeManager.ToCustom(ThemeManager.Current, NextCustomName());
        data.Id = ThemeManager.CustomIdPrefix + Guid.NewGuid().ToString("N")[..8];
        OpenEditor(data, L.T("New theme"));
    }

    private void EditCustom_Click(object sender, RoutedEventArgs e)
    {
        var data = AppSettings.Current.CustomThemes.FirstOrDefault(c => c.Id == ThemeManager.Current.Id);
        if (data is not null) OpenEditor(data.Clone(), L.T("Edit theme"));
    }

    private void DeleteCustom_Click(object sender, RoutedEventArgs e)
    {
        var theme = ThemeManager.Current;
        if (!theme.IsCustom || !Ui.Confirm(L.T("Delete theme"), L.F("Delete your theme \"{0}\"?", theme.Name))) return;
        ThemeManager.DeleteCustom(theme.Id);
        var s = AppSettings.Current;
        s.Theme = ThemeManager.DefaultLightId;
        s.Save();
        ThemeManager.ApplyFromSettings();
        RebuildGallery();
        SyncFromSettings();
    }

    private string NextCustomName()
    {
        var names = ThemeManager.All.Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var n = 1;
        while (names.Contains(L.F("My theme {0}", n))) n++;
        return L.F("My theme {0}", n);
    }

    private void OpenEditor(CustomThemeData data, string title)
    {
        _beforeEdit ??= ThemeManager.Current;
        _editing = data;
        _rows = CustomThemeData.Fields.Select(f => new ColorRow(f.Key, f.Label, f.Help, data.Get(f.Key), PreviewEdit)).ToList();
        ColorRows.ItemsSource = _rows;
        CustomNameBox.Text = data.Name;
        EditorTitle.Text = title;
        EditorError.Visibility = Visibility.Collapsed;
        Editor.Visibility = Visibility.Visible;
        SyncFromSettings();
        Editor.BringIntoView();
        CustomNameBox.Focus();
        CustomNameBox.SelectAll();
    }

    private CustomThemeData EditedData()
    {
        var data = _editing!.Clone();
        data.Name = CustomNameBox.Text.Trim();
        foreach (var row in _rows) data.Set(row.Key, row.Hex.Trim());
        return data;
    }

    private void PreviewEdit()
    {
        if (_editing is null || _rows.Any(r => !r.IsValid)) return;
        ThemeManager.Apply(ThemeManager.FromCustom(EditedData()));
    }

    private void PickColor_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not ColorRow row) return;
        using var dialog = new System.Windows.Forms.ColorDialog { FullOpen = true, AnyColor = true };
        if (ThemeManager.TryParseColor(row.Hex, out var c)) dialog.Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B);
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            row.Hex = ThemeManager.ToHex(Color.FromRgb(dialog.Color.R, dialog.Color.G, dialog.Color.B));
    }

    private void SaveCustom_Click(object sender, RoutedEventArgs e)
    {
        if (_editing is null) return;
        var data = EditedData();
        string? error = data.Name.Length == 0 ? L.T("Give your theme a name.")
            : _rows.FirstOrDefault(r => !r.IsValid) is { } bad ? L.F("\"{0}\" isn't a valid colour. Use a hex code like #2F6B4F.", bad.Label)
            : null;
        if (error is not null)
        {
            EditorError.Text = error;
            EditorError.Visibility = Visibility.Visible;
            return;
        }

        ThemeManager.SaveCustom(data);
        var s = AppSettings.Current;
        s.Theme = data.Id;
        s.FollowWindowsTheme = false;
        s.Save();
        CloseEditor();
        ThemeManager.Apply(ThemeManager.Find(data.Id));
        RebuildGallery();
        SyncFromSettings();
    }

    private void CancelCustom_Click(object sender, RoutedEventArgs e)
    {
        var restore = _beforeEdit;
        CloseEditor();
        if (restore is not null) ThemeManager.Apply(restore);
    }

    private void CloseEditor()
    {
        _editing = null;
        _beforeEdit = null;
        _rows = [];
        ColorRows.ItemsSource = null;
        Editor.Visibility = Visibility.Collapsed;
    }

    private void Font_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || FontBox.SelectedItem is not FontManager.FontChoice font) return;
        var s = AppSettings.Current;
        s.FontFamily = font.Name;
        s.Save();
        FontManager.Apply(s.TextScale);
        SyncFromSettings();
    }

    private void ChineseFont_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || ChineseFontBox.SelectedItem is not FontManager.FontChoice font) return;
        var s = AppSettings.Current;
        s.ChineseFont = font.Name;
        s.Save();
        FontManager.Apply(s.TextScale);
        SyncFromSettings();
    }

    private void CheckUpdates_Changed(object sender, RoutedEventArgs e)
    {
        if (_syncing) return;
        AppSettings.Current.CheckForUpdates = CheckUpdatesBox.IsChecked == true;
        AppSettings.Current.Save();
        if (AppSettings.Current.CheckForUpdates) CheckNow_Click(sender, e);
        else UpdateStatus.Text = "";
    }

    private async void CheckNow_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not MainWindow main) return;
        CheckNowButton.IsEnabled = false;
        UpdateStatus.Text = L.T("Checking GitHub…");
        try
        {
            UpdateStatus.Text = await main.CheckForUpdatesAsync(manual: true);
        }
        finally
        {
            CheckNowButton.IsEnabled = true;
        }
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

    private void GetFonts_Click(object sender, RoutedEventArgs e) => Ui.Open("ms-settings:fonts");

    private void OpenData_Click(object sender, RoutedEventArgs e) => Ui.Open(AppPaths.DataDir);

    private void OpenGitHub_Click(object sender, RoutedEventArgs e) => Ui.Open("https://github.com/jaylimm/pc-health-tool");
}
