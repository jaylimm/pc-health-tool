using System.Text.Json;

namespace PcHealthTool.Services;

public static class AppPaths
{
    public static string DataDir { get; } = CreateDataDir();
    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string ActionLogFile => Path.Combine(DataDir, "actions.json");
    public static string EthernetLogFile => Path.Combine(DataDir, "ethernet-log.csv");

    private static string CreateDataDir()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PcHealthTool");
        Directory.CreateDirectory(dir);
        return dir;
    }
}

public sealed class AppSettings
{
    public List<string> QuietModeProcesses { get; set; } = [];
    public bool DropLoggerEnabled { get; set; }
    public bool AutoReEnableAdapter { get; set; }
    public string Theme { get; set; } = ThemeManager.DefaultLightId;
    public bool FollowWindowsTheme { get; set; }
    public double TextScale { get; set; } = 1.0;
    public string FontFamily { get; set; } = FontManager.DefaultFont;
    public bool ShowHoverHelp { get; set; } = true;
    /// <summary>"" follows the Windows display language; otherwise "en" or "zh-CN".</summary>
    public string Language { get; set; } = L.SystemLanguage;
    /// <summary>Font for Chinese characters when the app is in Chinese (Latin text keeps <see cref="FontFamily"/>).</summary>
    public string ChineseFont { get; set; } = FontManager.DefaultChineseFont;
    public bool CheckForUpdates { get; set; }
    public DateTime? LastUpdateCheck { get; set; }
    /// <summary>Release the user chose "Not now" for; the banner stays hidden until a newer one appears.</summary>
    public string? SkippedUpdateVersion { get; set; }
    public bool InstallPromptDismissed { get; set; }
    public double WindowWidth { get; set; }
    public double WindowHeight { get; set; }
    public bool? WindowMaximized { get; set; }
    public List<CustomThemeData> CustomThemes { get; set; } = [];

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppSettings Current { get; } = Load();

    private static AppSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile)) ?? new();
        }
        catch
        {
            // Corrupt settings fall back to defaults.
        }
        return new();
    }

    public void Save() => File.WriteAllText(AppPaths.SettingsFile, JsonSerializer.Serialize(this, JsonOptions));
}
