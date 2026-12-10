using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace PcHealthTool.Services;

/// <summary>A named colour palette. Every theme defines every key in <see cref="ThemeManager.Keys"/>.</summary>
public sealed class Theme
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Subtitle { get; init; }
    public required string Group { get; init; }
    public bool IsDark { get; init; }
    public required IReadOnlyDictionary<string, Color> Colors { get; init; }

    public string GroupLabel => Group.ToUpperInvariant();

    public override string ToString() => Name;

    // Brushes for the little preview card in Settings.
    public Brush SidebarBrush => Brush("AppBackground");
    public Brush ContentBrush => Brush("ContentBackground");
    public Brush SurfaceBrush => Brush("Surface");
    public Brush ChipBrush => Brush("ChipBackground");
    public Brush BorderBrush => Brush("BorderBrushLight");
    public Brush AccentBrush => Brush("Accent");
    public Brush AccentSoftBrush => Brush("AccentSoft");
    public Brush MutedBrush => Brush("ProgressTrack");

    private Brush Brush(string key)
    {
        var b = new SolidColorBrush(Colors[key]);
        b.Freeze();
        return b;
    }
}

public static class ThemeManager
{
    public const string DefaultLightId = "matcha";
    public const string DefaultDarkId = "matcha-night";

    public static readonly string[] Keys =
    [
        "AppBackground", "ContentBackground", "Surface", "SurfaceAlt", "ChipBackground", "ChipHover", "BorderBrushLight", "BorderStrong",
        "TextPrimary", "TextMuted", "TextSecondary", "Placeholder", "NavText", "NavHover", "NavSelected",
        "Accent", "AccentHover", "AccentSoft", "AccentText", "OnAccent", "Danger", "DangerHover",
        "SwitchOff", "GridLine", "RowSelected", "ScrollThumbBrush", "ScrollThumbHoverBrush", "ProgressTrack",
        "ToolTipBackground", "ToolTipText", "WarnBackground", "WarnBorder", "WarnText", "DotOn", "DotOff",
    ];

    public static IReadOnlyList<Theme> All { get; } =
    [
        Make("matcha", "Matcha & Washi", "Botanical · default", "Calm & natural", false,
            sidebar: "#F1EFE9", content: "#FAF9F6", surface: "#FFFFFF", alt: "#F6F4EF", chip: "#EEEBE3", border: "#E8E4DB", strong: "#D9D4C8",
            text: "#2B2A26", muted: "#7A766B", accent: "#2F6B4F",
            overrides: new()
            {
                ["AccentHover"] = "#265A42", ["AccentSoft"] = "#DCEBE1", ["AccentText"] = "#1F4D38", ["ChipHover"] = "#E5E1D7",
                ["NavHover"] = "#E8E5DD", ["NavSelected"] = "#E2DED4", ["NavText"] = "#4A473F", ["SwitchOff"] = "#D6D1C5",
                ["GridLine"] = "#F0EDE6", ["RowSelected"] = "#E6F0EA", ["ScrollThumbBrush"] = "#D3CEC2", ["ScrollThumbHoverBrush"] = "#B9B3A5",
                ["Placeholder"] = "#A29D90", ["ProgressTrack"] = "#E6E2D8",
            }),
        Make("espresso", "Espresso & Linen", "Warm editorial", "Calm & natural", false,
            sidebar: "#F3EEE8", content: "#FBF8F4", surface: "#FFFFFF", alt: "#F7F2EC", chip: "#EFE7DD", border: "#E9E0D5", strong: "#DACDBE",
            text: "#2E2622", muted: "#7D6F66", accent: "#9A4E2A"),
        Make("rose", "Rosé Dawn", "Sunlit rose", "Calm & natural", false,
            sidebar: "#F5EEEE", content: "#FCF8F7", surface: "#FFFFFF", alt: "#F8F1F0", chip: "#F1E6E5", border: "#EADDDC", strong: "#DCCACA",
            text: "#2F2528", muted: "#7E6A6F", accent: "#9C4A64"),
        Make("matcha-night", "Matcha Night", "Botanical · dark", "Calm & natural", true,
            sidebar: "#151916", content: "#1A1F1B", surface: "#212722", alt: "#252C26", chip: "#2C342E", border: "#303932", strong: "#3E4840",
            text: "#E6EAE4", muted: "#98A39A", accent: "#4E9A72"),
        Make("daylight", "Daylight Blue", "Clean office", "Office", false,
            sidebar: "#EEF1F6", content: "#F8FAFC", surface: "#FFFFFF", alt: "#F4F6FA", chip: "#E9EDF3", border: "#E2E8F0", strong: "#CBD5E1",
            text: "#1E293B", muted: "#64748B", accent: "#2563EB"),
        Make("nordic", "Nordic Frost", "Polar mist", "Office", false,
            sidebar: "#ECEFF4", content: "#F6F8FA", surface: "#FFFFFF", alt: "#F2F4F7", chip: "#E5E9F0", border: "#DFE4EB", strong: "#C9D1DC",
            text: "#2E3440", muted: "#66738A", accent: "#3B6E8F"),
        Make("graphite", "Graphite", "Neutral dark", "Office", true,
            sidebar: "#0F0F11", content: "#151517", surface: "#1B1B1E", alt: "#202024", chip: "#27272C", border: "#2B2B30", strong: "#3A3A41",
            text: "#EDEDF0", muted: "#9A9AA3", accent: "#3B82F6"),
        Make("nord", "Nord Polar Night", "Arctic slate", "Programmer classics", true,
            sidebar: "#242933", content: "#2A2F3A", surface: "#2E3440", alt: "#333A47", chip: "#3B4252", border: "#3B4252", strong: "#4C566A",
            text: "#ECEFF4", muted: "#A3ACBC", accent: "#5E81AC"),
        Make("tokyo", "Tokyo Night", "Cyber indigo", "Programmer classics", true,
            sidebar: "#16161E", content: "#1A1B26", surface: "#1F2335", alt: "#24283B", chip: "#292E42", border: "#2A2F45", strong: "#3B4261",
            text: "#C8D1F5", muted: "#7F88B5", accent: "#6272E0"),
    ];

    public static Theme Current { get; private set; } = All[0];

    public static event Action? Changed;

    public static Theme Find(string? id) => All.FirstOrDefault(t => t.Id == id) ?? All[0];

    /// <summary>Replaces the app's brush resources; every DynamicResource reference updates immediately.</summary>
    public static void Apply(Theme theme)
    {
        var resources = Application.Current.Resources;
        foreach (var (key, color) in theme.Colors)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            resources[key] = brush;
        }
        Current = theme;
        Changed?.Invoke();
    }

    /// <summary>Applies the theme from settings, or the Windows light/dark choice when "follow Windows" is on.</summary>
    public static void ApplyFromSettings()
    {
        var s = AppSettings.Current;
        Apply(s.FollowWindowsTheme ? Find(IsWindowsDark() ? DefaultDarkId : DefaultLightId) : Find(s.Theme));
    }

    public static bool IsWindowsDark()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
    }

    public static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)Math.Round(a.R + (b.R - a.R) * t),
        (byte)Math.Round(a.G + (b.G - a.G) * t),
        (byte)Math.Round(a.B + (b.B - a.B) * t));

    private static Theme Make(string id, string name, string subtitle, string group, bool dark,
        string sidebar, string content, string surface, string alt, string chip, string border, string strong,
        string text, string muted, string accent, Dictionary<string, string>? overrides = null)
    {
        Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        var s = C(surface);
        var t = C(text);
        var a = C(accent);
        var sb = C(sidebar);
        var white = System.Windows.Media.Colors.White;
        var black = System.Windows.Media.Colors.Black;
        var warn = C("#E0A526");
        var danger = dark ? C("#D9534F") : C("#B23A33");

        var colors = new Dictionary<string, Color>
        {
            ["AppBackground"] = sb,
            ["ContentBackground"] = C(content),
            ["Surface"] = s,
            ["SurfaceAlt"] = C(alt),
            ["ChipBackground"] = C(chip),
            ["ChipHover"] = Mix(C(chip), t, 0.07),
            ["BorderBrushLight"] = C(border),
            ["BorderStrong"] = C(strong),
            ["TextPrimary"] = t,
            ["TextMuted"] = C(muted),
            ["TextSecondary"] = Mix(t, s, 0.25),
            ["Placeholder"] = Mix(C(muted), s, 0.3),
            ["NavText"] = Mix(t, sb, 0.2),
            ["NavHover"] = Mix(sb, t, 0.05),
            ["NavSelected"] = Mix(sb, t, 0.09),
            ["Accent"] = a,
            ["AccentHover"] = dark ? Mix(a, white, 0.12) : Mix(a, black, 0.15),
            ["AccentSoft"] = Mix(s, a, dark ? 0.24 : 0.16),
            ["AccentText"] = dark ? Mix(a, white, 0.55) : Mix(a, black, 0.3),
            ["OnAccent"] = white,
            ["Danger"] = danger,
            ["DangerHover"] = dark ? Mix(danger, white, 0.12) : Mix(danger, black, 0.15),
            ["SwitchOff"] = Mix(C(chip), t, 0.2),
            ["GridLine"] = Mix(s, C(border), 0.6),
            ["RowSelected"] = Mix(s, a, dark ? 0.18 : 0.1),
            ["ScrollThumbBrush"] = Mix(s, t, 0.2),
            ["ScrollThumbHoverBrush"] = Mix(s, t, 0.35),
            ["ProgressTrack"] = Mix(s, t, 0.1),
            ["ToolTipBackground"] = dark ? C("#ECEAE4") : t,
            ["ToolTipText"] = dark ? C("#1E1E1E") : white,
            ["WarnBackground"] = Mix(s, warn, 0.14),
            ["WarnBorder"] = Mix(s, warn, 0.45),
            ["WarnText"] = dark ? C("#F0C674") : C("#7A5200"),
            ["DotOn"] = dark ? C("#5FBF8A") : C("#3C8D63"),
            ["DotOff"] = Mix(s, t, 0.3),
        };
        if (overrides is not null)
            foreach (var (k, v) in overrides) colors[k] = C(v);

        return new Theme { Id = id, Name = name, Subtitle = subtitle, Group = group, IsDark = dark, Colors = colors };
    }
}
