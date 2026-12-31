using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;

namespace PcHealthTool.Services;

/// <summary>
/// UI translation. English text is the key; translations live in Localization\&lt;lang&gt;.*.json.
/// Text without a translation is shown in English, so a missing entry never breaks anything.
/// The language is fixed for the lifetime of the process (changing it restarts the app).
/// </summary>
public static class L
{
    public const string SystemLanguage = "";
    public const string English = "en";
    public const string Chinese = "zh-CN";

    public sealed record LanguageChoice(string Code, string Name)
    {
        /// <summary>Shown in the closed drop-down.</summary>
        public override string ToString() => Name;
    }

    /// <summary>Choices for Settings. Names are in their own language so anyone can find theirs.</summary>
    public static IReadOnlyList<LanguageChoice> Choices { get; } =
    [
        new(SystemLanguage, "Windows display language"),
        new(English, "English"),
        new(Chinese, "简体中文 (Chinese, Simplified)"),
    ];

    private static Dictionary<string, string> _strings = Load(Resolve(AppSettings.Current.Language));

    /// <summary>The language in use: "en" or "zh-CN".</summary>
    public static string Current { get; private set; } = Resolve(AppSettings.Current.Language);

    public static bool IsChinese => Current == Chinese;

    /// <summary>Turns a saved setting ("" = follow Windows) into the language to use.</summary>
    public static string Resolve(string? setting, CultureInfo? windowsUi = null)
    {
        if (setting == English || setting == Chinese) return setting;
        var culture = windowsUi ?? CultureInfo.CurrentUICulture;
        return culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? Chinese : English;
    }

    /// <summary>Switches language in-process. Used by tests; the app restarts instead.</summary>
    internal static void Use(string language)
    {
        Current = language == Chinese ? Chinese : English;
        _strings = Load(Current);
    }

    /// <summary>Translates fixed English text.</summary>
    public static string T(string english) =>
        _strings.TryGetValue(english, out var translated) ? translated : english;

    /// <summary>Marks English text in a data table as needing a translation. Translate it with <see cref="T"/> when it is shown.</summary>
    public static string N(string english) => english;

    /// <summary>Translates an English format string ("{0} apps"), then fills in the values.</summary>
    public static string F(string englishFormat, params object?[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(englishFormat), args);

    public static IReadOnlyDictionary<string, string> Strings(string language) => Load(language);

    private static Dictionary<string, string> Load(string language)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (language == English) return result;
        var assembly = typeof(L).Assembly;
        var prefix = $"Localization.{language}.";
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Order())
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var doc = JsonDocument.Parse(stream, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrEmpty(p.Value.GetString()))
                    result[p.Name] = p.Value.GetString()!;
        }
        return result;
    }

    /// <summary>
    /// Translates text written in XAML as each element appears (pages, templates, popups, tooltips).
    /// Data-bound text is left alone; text set from code is translated with <see cref="T"/>.
    /// </summary>
    public static void TranslateXamlText()
    {
        if (_strings.Count == 0) return;
        // Loaded only reaches elements that have their own handler; every element raises SizeChanged when it is first laid out.
        EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, _) => OnShown((FrameworkElement)s)), true);
        EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.ToolTipOpeningEvent, new ToolTipEventHandler((s, _) => TranslateToolTip((FrameworkElement)s)), true);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, object> Walked = [];

    private static void OnShown(FrameworkElement e)
    {
        // Pages and windows: translate everything declared in them, including hidden parts and closed drop-downs.
        if (e is UserControl or Window && Walked.TryAdd(e, Walked)) TranslateTree(e);
        else TranslateElement(e);
    }

    /// <summary>Translates an element and everything declared inside it.</summary>
    public static void TranslateTree(DependencyObject root)
    {
        if (_strings.Count == 0) return;
        if (root is FrameworkElement fe) TranslateElement(fe);
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()) TranslateTree(child);
    }

    private static void TranslateElement(FrameworkElement e)
    {
        TranslateToolTip(e);
        switch (e)
        {
            case TextBlock tb:
                if (tb.Inlines.Count > 1 || tb.Inlines.FirstInline is not Run)
                {
                    foreach (var run in tb.Inlines.OfType<Run>()) TranslateProperty(run, Run.TextProperty);
                    foreach (var link in tb.Inlines.OfType<Hyperlink>())
                        foreach (var run in link.Inlines.OfType<Run>()) TranslateProperty(run, Run.TextProperty);
                }
                else TranslateProperty(tb, TextBlock.TextProperty);
                break;
            case HeaderedContentControl hc:
                TranslateProperty(hc, HeaderedContentControl.HeaderProperty);
                TranslateProperty(hc, ContentControl.ContentProperty);
                break;
            case HeaderedItemsControl hi:
                TranslateProperty(hi, HeaderedItemsControl.HeaderProperty);
                break;
            case ContentControl cc:
                TranslateProperty(cc, ContentControl.ContentProperty);
                if (cc is Window w) TranslateProperty(w, Window.TitleProperty);
                break;
            case DataGrid grid:
                foreach (var column in grid.Columns)
                    if (column.Header is string h && BindingOperations.GetBindingBase(column, DataGridColumn.HeaderProperty) is null)
                        column.Header = T(h);
                break;
        }
    }

    private static void TranslateToolTip(FrameworkElement e) => TranslateProperty(e, FrameworkElement.ToolTipProperty);

    private static void TranslateProperty(DependencyObject d, DependencyProperty property)
    {
        if (d.GetValue(property) is not string text || text.Length == 0) return;
        if (BindingOperations.IsDataBound(d, property)) return;
        if (_strings.TryGetValue(text, out var translated)) d.SetCurrentValue(property, translated);
    }
}
