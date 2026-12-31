using System.Windows;
using System.Windows.Media;

namespace PcHealthTool.Services;

/// <summary>The app-wide UI font. Offers the fonts installed on this PC: picked ones first, then the rest.</summary>
public static class FontManager
{
    public const string DefaultFont = "Segoe UI";
    public const string DefaultChineseFont = "Microsoft YaHei UI";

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
        new("Atkinson Hyperlegible", L.T("Made for low vision")),
        new("OpenDyslexic", L.T("Made for readers with dyslexia")),
        new("Inter", L.T("Popular in modern apps")),
        new("Roboto", L.T("Android standard")),
        new("Open Sans", L.T("Popular on websites")),
        new("Noto Sans", L.T("By Google · plain and clear")),
        new("Century Gothic", L.T("Round letters · airy")),
        new("Gill Sans MT", L.T("British classic")),
        new("Tw Cen MT", L.T("Geometric · compact")),
        new("Franklin Gothic Book", L.T("Newspaper style · sturdy")),
        new("Lucida Sans", L.T("Large and clear")),
        new("Comic Sans MS", L.T("Playful handwriting")),
        new("Segoe Print", L.T("Neat handwriting")),
        new("Georgia", L.T("Serif · bookish")),
        new("Sitka Text", L.T("Serif · designed for screens")),
        new("Cambria", L.T("Serif · sturdy")),
        new("Constantia", L.T("Serif · soft")),
        new("Palatino Linotype", L.T("Serif · elegant")),
        new("Garamond", L.T("Serif · light and classic")),
        new("Times New Roman", L.T("Serif · newspaper classic")),
        new("Rockwell", L.T("Slab serif · bold character")),
        new("Cascadia Mono", L.T("Equal-width letters · modern")),
        new("Consolas", L.T("Equal-width letters · classic")),
        new(DefaultChineseFont, L.T("Good for Chinese text")),
    ];

    /// <summary>Fonts for Chinese characters. Windows and Office include most of these; the last ones are free downloads.</summary>
    public static readonly FontChoice[] ChineseCandidates =
    [
        new(DefaultChineseFont, L.T("Microsoft YaHei · Windows standard · default")),
        new("DengXian", L.T("DengXian · modern and light")),
        new("Noto Sans SC", L.T("Noto Sans SC · clean, by Google and Adobe")),
        new("Noto Serif SC", L.T("Noto Serif SC · clear print style")),
        new("SimHei", L.T("SimHei · bold and plain")),
        new("Microsoft JhengHei UI", L.T("Microsoft JhengHei · Traditional Chinese style")),
        new("KaiTi", L.T("KaiTi · brush-style handwriting")),
        new("SimSun", L.T("SimSun · classic print style")),
        new("NSimSun", L.T("NSimSun · classic print style, equal-width letters")),
        new("FangSong", L.T("FangSong · elegant print style")),
        new("YouYuan", L.T("YouYuan · round and friendly")),
        new("LiSu", L.T("LiSu · ancient clerical script")),
        new("STXihei", L.T("STXihei · thin and light")),
        new("STKaiti", L.T("STKaiti · graceful handwriting")),
        new("STSong", L.T("STSong · light print style")),
        new("STZhongsong", L.T("STZhongsong · heavier print style")),
        new("LXGW WenKai", L.T("LXGW WenKai · warm handwriting")),
        new("HarmonyOS Sans SC", L.T("HarmonyOS Sans · by Huawei")),
        new("MiSans", L.T("MiSans · by Xiaomi")),
    ];

    /// <summary>Installed fonts that are no use here: maths, emoji, rare characters, and twins of the "UI" fonts above.</summary>
    private static readonly string[] Skipped = ["Microsoft YaHei", "Microsoft JhengHei", "Cambria Math", "Segoe UI Emoji", "Segoe UI Historic", "Segoe UI Symbol", "Sans Serif Collection", "ExtB", "ExtG"];

    private static readonly Lazy<string[]> InstalledNames = new(() => Fonts.SystemFontFamilies.Select(f => f.Source).ToArray());

    private static readonly Lazy<IReadOnlyList<FontChoice>> LatinChoices = new(() => WithTheRest(Filter(Candidates, DefaultFont, InstalledNames.Value), "Ag"));
    private static readonly Lazy<IReadOnlyList<FontChoice>> ChineseChoices = new(() => WithTheRest(Filter(ChineseCandidates, DefaultChineseFont, InstalledNames.Value), "的这国"));

    /// <summary>Looks inside every installed font, so ask only when the list is shown.</summary>
    public static IReadOnlyList<FontChoice> Available => LatinChoices.Value;

    /// <inheritdoc cref="Available"/>
    public static IReadOnlyList<FontChoice> AvailableChinese => ChineseChoices.Value;

    /// <summary>Candidates that are installed, in display order.</summary>
    public static IReadOnlyList<FontChoice> Filter(IEnumerable<FontChoice> candidates, string defaultFont, IEnumerable<string> installed)
    {
        var set = new HashSet<string>(installed, StringComparer.OrdinalIgnoreCase);
        return candidates.Where(c => c.Name == defaultFont || set.Contains(c.Name)).ToList();
    }

    /// <summary>Adds the other installed fonts that contain <paramref name="sample"/>, by name.</summary>
    private static List<FontChoice> WithTheRest(IReadOnlyList<FontChoice> picked, string sample)
    {
        var known = picked.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var rest = Fonts.SystemFontFamilies
            .Where(f => !known.Contains(f.Source) && !Skipped.Any(f.Source.EndsWith) && Contains(f, sample))
            .OrderBy(f => f.Source, StringComparer.OrdinalIgnoreCase)
            .Select(f => new FontChoice(f.Source, L.T("Also on this PC")));
        return [.. picked, .. rest];
    }

    private static bool Contains(FontFamily family, string sample)
    {
        try
        {
            return new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var glyphs)
                && !glyphs.Symbol && sample.All(c => glyphs.CharacterToGlyphMap.ContainsKey(c));
        }
        catch (Exception)
        {
            return false; // a damaged font file must not break Settings
        }
    }

    /// <summary>The saved font if it is still installed, otherwise the default.</summary>
    public static string Resolve(string? name, string defaultFont, IEnumerable<string> installed) =>
        installed.FirstOrDefault(i => string.Equals(i, name, StringComparison.OrdinalIgnoreCase)) ?? defaultFont;

    /// <summary>The Latin and Chinese fonts in use.</summary>
    public static (string Latin, string Chinese) InUse(AppSettings s) =>
        (Resolve(s.FontFamily, DefaultFont, InstalledNames.Value), Resolve(s.ChineseFont, DefaultChineseFont, InstalledNames.Value));

    /// <summary>
    /// The font list for the whole app. In Chinese the Latin font comes first and Chinese characters fall through
    /// to the Chinese font, so both scripts get a font designed for them.
    /// </summary>
    public static string Compose(string latin, string chinese, bool isChinese) => isChinese ? $"{latin}, {chinese}" : latin;

    public static event Action? Changed;

    /// <summary>Sets the font and tooltip size resources used across the app.</summary>
    public static void Apply(double scale)
    {
        var resources = Application.Current.Resources;
        var (latin, chinese) = InUse(AppSettings.Current);
        resources["AppFont"] = new FontFamily(Compose(latin, chinese, L.IsChinese));
        // Tooltips open in their own popup window, so the page zoom doesn't reach them.
        resources["ToolTipFontSize"] = Math.Round(13 * scale, 1);
        Changed?.Invoke();
    }
}
