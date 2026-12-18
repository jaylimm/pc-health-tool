using System.Windows;
using System.Windows.Media;

namespace PcHealthTool.Services;

/// <summary>The app-wide UI font. Only fonts installed on this PC are offered.</summary>
public static class FontManager
{
    public const string DefaultFont = "Segoe UI";

    /// <summary>Base text size of the window before the Text size zoom.</summary>
    public const double BaseFontSize = 14;

    public sealed record FontChoice(string Name, string Note)
    {
        public FontFamily Family { get; } = new(Name);
    }

    public static readonly FontChoice[] Candidates =
    [
        new(DefaultFont, L.T("Windows standard · default")),
        new("Segoe UI Variable Text", L.T("Windows 11 · smooth and modern")),
        new("Aptos", L.T("New Office font · friendly")),
        new("Calibri", L.T("Office classic · compact")),
        new("Arial", L.T("Neutral and familiar")),
        new("Verdana", L.T("Wide letters · very readable on screens")),
        new("Tahoma", L.T("Narrow and crisp")),
        new("Trebuchet MS", L.T("Humanist · relaxed")),
        new("Bahnschrift", L.T("Geometric · clean")),
        new("Corbel", L.T("Soft and open")),
        new("Candara", L.T("Rounded and gentle")),
        new("Georgia", L.T("Serif · bookish")),
        new("Sitka Text", L.T("Serif · designed for screens")),
        new("Microsoft YaHei UI", L.T("Good for Chinese text")),
    ];

    private static IReadOnlyList<FontChoice>? _available;

    public const string DefaultChineseFont = "Microsoft YaHei UI";

    /// <summary>Fonts for Chinese characters. Windows includes most of these; Noto Sans SC is an optional download.</summary>
    public static readonly FontChoice[] ChineseCandidates =
    [
        new(DefaultChineseFont, L.T("Microsoft YaHei · Windows standard · default")),
        new("DengXian", L.T("DengXian · modern and light")),
        new("Noto Sans SC", L.T("Noto Sans SC · clean, by Google and Adobe")),
        new("SimHei", L.T("SimHei · bold and plain")),
        new("KaiTi", L.T("KaiTi · brush-style handwriting")),
        new("SimSun", L.T("SimSun · classic print style")),
        new("FangSong", L.T("FangSong · elegant print style")),
    ];

    private static IReadOnlyList<FontChoice>? _availableChinese;

    public static IReadOnlyList<FontChoice> AvailableChinese => _availableChinese ??= FilterChinese(Fonts.SystemFontFamilies.Select(f => f.Source));

    public static IReadOnlyList<FontChoice> FilterChinese(IEnumerable<string> installed)
    {
        var set = new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase);
        return ChineseCandidates.Where(c => c.Name == DefaultChineseFont || set.Contains(c.Name)).ToList();
    }

    public static string ResolveChinese(string? name, IReadOnlyList<FontChoice> available) =>
        available.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))?.Name ?? DefaultChineseFont;

    /// <summary>
    /// The font list for the whole app. In Chinese the Latin font comes first and Chinese characters fall through
    /// to the Chinese font, so both scripts get a font designed for them.
    /// </summary>
    public static string Compose(string latin, string chinese, bool isChinese) => isChinese ? $"{latin}, {chinese}" : latin;

    public static IReadOnlyList<FontChoice> Available => _available ??= Filter(Fonts.SystemFontFamilies.Select(f => f.Source));

    /// <summary>Candidates that are installed, in display order.</summary>
    public static IReadOnlyList<FontChoice> Filter(IEnumerable<string> installed)
    {
        var set = new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase);
        return Candidates.Where(c => c.Name == DefaultFont || set.Contains(c.Name)).ToList();
    }

    /// <summary>The saved font if it is still offered, otherwise the default.</summary>
    public static string Resolve(string? name, IReadOnlyList<FontChoice> available) =>
        available.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))?.Name ?? DefaultFont;

    public static event Action? Changed;

    /// <summary>Sets the font and tooltip size resources used across the app.</summary>
    public static void Apply(string? name, double scale)
    {
        var resources = Application.Current.Resources;
        resources["AppFont"] = new FontFamily(Compose(Resolve(name, Available), ResolveChinese(AppSettings.Current.ChineseFont, AvailableChinese), L.IsChinese));
        // Tooltips open in their own popup window, so the page zoom doesn't reach them.
        resources["ToolTipFontSize"] = Math.Round(13 * scale, 1);
        Changed?.Invoke();
    }
}
