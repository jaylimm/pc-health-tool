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

    public bool IsCustom => Group == ThemeManager.CustomGroup;

    public string GroupName => L.T(Group);

    public string GroupLabel => GroupName.ToUpperInvariant();

    /// <summary>Name shown in the UI. Built-in names are translated; the user's own names never are.</summary>
    public string DisplayName => IsCustom ? Name : L.T(Name);

    public string DisplaySubtitle => L.T(Subtitle);

    public override string ToString() => DisplayName;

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

/// <summary>A user-made theme as saved in settings.json: six base colours (hex); everything else is derived.</summary>
public sealed class CustomThemeData
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Sidebar { get; set; } = "";
    public string Content { get; set; } = "";
    public string Surface { get; set; } = "";
    public string Text { get; set; } = "";
    public string Muted { get; set; } = "";
    public string Accent { get; set; } = "";

    /// <summary>Editable base colours in display order: (property name, label, help).</summary>
    public static readonly (string Key, string Label, string Help)[] Fields =
    [
        (nameof(Sidebar), L.T("Sidebar"), L.T("Background behind the navigation on the left")),
        (nameof(Content), L.T("Page background"), L.T("Main page area; decides whether the theme counts as light or dark")),
        (nameof(Surface), L.T("Cards"), L.T("Cards, tables and input boxes")),
        (nameof(Text), L.T("Text"), L.T("Main text colour")),
        (nameof(Muted), L.T("Secondary text"), L.T("Hints, labels and less important text")),
        (nameof(Accent), L.T("Accent"), L.T("Buttons, selected items and highlights")),
    ];

    public string Get(string key) => (string)typeof(CustomThemeData).GetProperty(key)!.GetValue(this)!;

    public void Set(string key, string value) => typeof(CustomThemeData).GetProperty(key)!.SetValue(this, value);

    public CustomThemeData Clone() => (CustomThemeData)MemberwiseClone();
}

public static class ThemeManager
{
    public const string DefaultLightId = "matcha";
    public const string DefaultDarkId = "matcha-night";
    public const string CustomGroup = "My themes";
    public const string CustomIdPrefix = "custom-";

    public static readonly string[] Keys =
    [
        "AppBackground", "ContentBackground", "Surface", "SurfaceAlt", "ChipBackground", "ChipHover", "BorderBrushLight", "BorderStrong",
        "TextPrimary", "TextMuted", "TextSecondary", "Placeholder", "NavText", "NavHover", "NavSelected",
        "Accent", "AccentHover", "AccentSoft", "AccentText", "OnAccent", "Danger", "DangerHover",
        "SwitchOff", "GridLine", "RowSelected", "ScrollThumbBrush", "ScrollThumbHoverBrush", "ProgressTrack",
        "ToolTipBackground", "ToolTipText", "ToolTipBorder", "WarnBackground", "WarnBorder", "WarnText", "DotOn", "DotOff",
    ];

    public static IReadOnlyList<Theme> BuiltIn { get; } =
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

        Simple("sakura", "Sakura Mochi", "Cherry blossom", "Calm & natural", "#F6EEF0", "#FDF8F9", "#FFFFFF", "#33262B", "#85707A", "#B84D72"),
        Simple("lavender", "Lavender Fields", "Gentle violet", "Calm & natural", "#F1EEF6", "#FAF8FD", "#FFFFFF", "#2B2635", "#756C86", "#6E56A8"),
        Simple("sandstone", "Sandstone", "Desert warmth", "Calm & natural", "#F2ECE2", "#FAF6EF", "#FFFFFF", "#30291F", "#7F7360", "#A8631F"),
        Simple("ocean", "Ocean Breeze", "Sea glass", "Calm & natural", "#EAF2F3", "#F6FAFB", "#FFFFFF", "#1F2D33", "#5F7880", "#0E7480"),
        Simple("forest-night", "Forest Night", "Deep pine · dark", "Calm & natural", "#101613", "#141C18", "#1A241F", "#DDE7E0", "#8FA398", "#4E9F70"),
        Simple("paper", "Paper White", "Crisp, high clarity", "Office", "#F3F3F3", "#FFFFFF", "#FFFFFF", "#111111", "#555555", "#0067C0"),
        Simple("slate", "Slate Night", "Cool dark", "Office", "#111827", "#161F2E", "#1E293B", "#E5E9F0", "#94A3B8", "#2B8FD6"),
        Simple("solarized-light", "Solarized Light", "Classic warm light", "Programmer classics", "#EEE8D5", "#FDF6E3", "#FFFDF5", "#073642", "#657B83", "#1F7BC0"),
        Simple("solarized-dark", "Solarized Dark", "Classic teal dark", "Programmer classics", "#00212B", "#002B36", "#073642", "#EEE8D5", "#93A1A1", "#2AA198"),
        Simple("github-light", "GitHub Light", "Familiar & clean", "Programmer classics", "#F6F8FA", "#FFFFFF", "#FFFFFF", "#1F2328", "#59636E", "#0969DA"),
        Simple("github-dark", "GitHub Dark", "Familiar dark", "Programmer classics", "#010409", "#0D1117", "#161B22", "#E6EDF3", "#9198A1", "#2F81F7"),
        Simple("catppuccin-latte", "Catppuccin Latte", "Pastel light", "Programmer classics", "#E6E9EF", "#EFF1F5", "#FFFFFF", "#4C4F69", "#6C6F85", "#8839EF"),
        Simple("catppuccin-mocha", "Catppuccin Mocha", "Pastel dark", "Programmer classics", "#181825", "#1E1E2E", "#252537", "#CDD6F4", "#A6ADC8", "#CBA6F7"),
        Simple("dracula", "Dracula", "Vampire purple", "Programmer classics", "#21222C", "#282A36", "#2F3241", "#F8F8F2", "#A4A8C8", "#BD93F9"),
        Simple("one-dark", "One Dark", "Atom classic", "Programmer classics", "#21252B", "#282C34", "#2F343E", "#DCDFE4", "#9DA5B4", "#61AFEF"),
        Simple("gruvbox", "Gruvbox Dark", "Retro groove", "Programmer classics", "#1D2021", "#282828", "#32302F", "#EBDBB2", "#A89984", "#D79921"),
        Simple("hc-light", "High Contrast Light", "Maximum readability", "Accessibility", "#FFFFFF", "#FFFFFF", "#FFFFFF", "#000000", "#333333", "#0000C0",
            new() { ["BorderBrushLight"] = "#8A8A8A", ["BorderStrong"] = "#000000", ["GridLine"] = "#B0B0B0", ["NavSelected"] = "#D6D6FF", ["ChipBackground"] = "#EDEDED" }),
        Simple("hc-dark", "High Contrast Dark", "Maximum readability", "Accessibility", "#000000", "#000000", "#0A0A0A", "#FFFFFF", "#D6D6D6", "#FFD400",
            new() { ["BorderBrushLight"] = "#8A8A8A", ["BorderStrong"] = "#FFFFFF", ["GridLine"] = "#555555", ["NavSelected"] = "#3A3300", ["ChipBackground"] = "#1C1C1C" }),
    ];

    private static List<Theme> _custom = [];

    /// <summary>Built-in themes followed by the user's own themes.</summary>
    public static IReadOnlyList<Theme> All => [.. BuiltIn, .. _custom];

    public static Theme Current { get; private set; } = BuiltIn[0];

    public static event Action? Changed;

    public static Theme Find(string? id) => All.FirstOrDefault(t => t.Id == id) ?? BuiltIn[0];

    public static void LoadCustom(IEnumerable<CustomThemeData> themes) => _custom = themes.Select(FromCustom).ToList();

    /// <summary>Builds a theme from six base colours. Invalid colours fall back to Matcha &amp; Washi's.</summary>
    public static Theme FromCustom(CustomThemeData d)
    {
        var fallback = ToCustom(BuiltIn[0], "");
        string Pick(string key) => TryParseColor(d.Get(key), out _) ? d.Get(key) : fallback.Get(key);
        return Simple(d.Id, string.IsNullOrWhiteSpace(d.Name) ? L.T("My theme") : d.Name.Trim(), "", CustomGroup,
            Pick(nameof(d.Sidebar)), Pick(nameof(d.Content)), Pick(nameof(d.Surface)), Pick(nameof(d.Text)), Pick(nameof(d.Muted)), Pick(nameof(d.Accent)));
    }

    /// <summary>Copies a theme's base colours into an editable custom theme.</summary>
    public static CustomThemeData ToCustom(Theme t, string name) => new()
    {
        Id = t.IsCustom ? t.Id : CustomIdPrefix + Guid.NewGuid().ToString("N")[..8],
        Name = name,
        Sidebar = ToHex(t.Colors["AppBackground"]),
        Content = ToHex(t.Colors["ContentBackground"]),
        Surface = ToHex(t.Colors["Surface"]),
        Text = ToHex(t.Colors["TextPrimary"]),
        Muted = ToHex(t.Colors["TextMuted"]),
        Accent = ToHex(t.Colors["Accent"]),
    };

    /// <summary>Adds or replaces a custom theme in settings and saves.</summary>
    public static void SaveCustom(CustomThemeData data)
    {
        var list = AppSettings.Current.CustomThemes;
        var i = list.FindIndex(c => c.Id == data.Id);
        if (i >= 0) list[i] = data; else list.Add(data);
        AppSettings.Current.Save();
        LoadCustom(list);
    }

    public static void DeleteCustom(string id)
    {
        AppSettings.Current.CustomThemes.RemoveAll(c => c.Id == id);
        AppSettings.Current.Save();
        LoadCustom(AppSettings.Current.CustomThemes);
    }

    public static bool TryParseColor(string? text, out Color color)
    {
        color = default;
        text = text?.Trim();
        if (string.IsNullOrEmpty(text)) return false;
        if (!text.StartsWith('#')) text = "#" + text;
        if (text.Length is not (4 or 7)) return false;
        try
        {
            color = (Color)ColorConverter.ConvertFromString(text);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Perceived brightness from 0 (black) to 1 (white).</summary>
    public static double Luminance(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;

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
        LoadCustom(s.CustomThemes);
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

    /// <summary>A theme from six base colours; light/dark and the in-between shades are worked out automatically.</summary>
    private static Theme Simple(string id, string name, string subtitle, string group,
        string sidebar, string content, string surface, string text, string muted, string accent, Dictionary<string, string>? overrides = null)
    {
        Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        var c = C(content);
        var t = C(text);
        bool dark = Luminance(c) < 0.45;
        string Shade(double light, double darkAmount) => ToHex(Mix(c, t, dark ? darkAmount : light));
        if (subtitle.Length == 0) subtitle = dark ? "Custom · dark" : "Custom · light";
        return Make(id, name, subtitle, group, dark, sidebar, content, surface,
            alt: Shade(0.025, 0.04), chip: Shade(0.06, 0.09), border: Shade(0.085, 0.11), strong: Shade(0.16, 0.2),
            text, muted, accent, overrides);
    }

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
            ["OnAccent"] = Luminance(a) > 0.55 ? C("#1A1A1A") : white,
            ["Danger"] = danger,
            ["DangerHover"] = dark ? Mix(danger, white, 0.12) : Mix(danger, black, 0.15),
            ["SwitchOff"] = Mix(C(chip), t, 0.2),
            ["GridLine"] = Mix(s, C(border), 0.6),
            ["RowSelected"] = Mix(s, a, dark ? 0.18 : 0.1),
            ["ScrollThumbBrush"] = Mix(s, t, 0.2),
            ["ScrollThumbHoverBrush"] = Mix(s, t, 0.35),
            ["ProgressTrack"] = Mix(s, t, 0.1),
            // Hover help is always dark text on a white box, which is easiest to read.
            ["ToolTipBackground"] = white,
            ["ToolTipText"] = C("#1E1E1E"),
            ["ToolTipBorder"] = dark ? C("#5A5A5A") : C("#D4D4D4"),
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
