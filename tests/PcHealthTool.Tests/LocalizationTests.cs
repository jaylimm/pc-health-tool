using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PcHealthTool.Services;

namespace PcHealthTool.Tests;

public class LocalizationTests
{
    private static readonly string SourceDir = FindSourceDir();

    private static string FindSourceDir()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PcHealthTool.slnx"))) dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "PcHealthTool");
    }

    private static readonly string[] XamlTextAttributes = ["Text", "Content", "ToolTip", "Header", "Title"];

    /// <summary>English text the user can see: literal XAML text plus every L.T/L.F/L.N string in code.</summary>
    private static IEnumerable<(string File, string Text)> EnglishTexts()
    {
        foreach (var file in Directory.EnumerateFiles(SourceDir, "*.xaml", SearchOption.AllDirectories).Where(NotBuildOutput))
        {
            foreach (var element in XDocument.Load(file).Descendants())
            {
                foreach (var attr in element.Attributes().Where(a => XamlTextAttributes.Contains(a.Name.LocalName)))
                    if (IsWords(attr.Value)) yield return (Path.GetFileName(file), attr.Value);
                if (element.Name.LocalName is "Run" or "TextBlock" && !element.HasElements && IsWords(element.Value))
                    yield return (Path.GetFileName(file), element.Value);
            }
        }

        var call = new Regex(@"\bL\.[TFN]\(\s*""((?:[^""\\]|\\.)*)""");
        foreach (var file in Directory.EnumerateFiles(SourceDir, "*.cs", SearchOption.AllDirectories).Where(NotBuildOutput))
            foreach (Match m in call.Matches(File.ReadAllText(file)))
                yield return (Path.GetFileName(file), Regex.Unescape(m.Groups[1].Value));
    }

    private static bool NotBuildOutput(string path) =>
        !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}");

    private static bool IsWords(string s) => !s.StartsWith('{') && s.Any(char.IsAsciiLetter);

    private static HashSet<string> Placeholders(string s) =>
        Regex.Matches(s, @"(?<!\{)\{(\d+)[^{}]*\}").Select(m => m.Groups[1].Value).ToHashSet();

    [Fact]
    public void EveryVisibleTextHasAChineseTranslation()
    {
        var zh = L.Strings(L.Chinese);
        var missing = EnglishTexts().Where(t => !zh.ContainsKey(t.Text)).Select(t => $"{t.File}: {t.Text}").Distinct().ToList();
        Assert.True(missing.Count == 0, $"{missing.Count} text(s) without a zh-CN translation:\n" + string.Join("\n", missing));
    }

    [Fact]
    public void TranslationsKeepTheSamePlaceholders()
    {
        var bad = L.Strings(L.Chinese)
            .Where(p => !Placeholders(p.Key).SetEquals(Placeholders(p.Value)) || !Formats(p.Value, Placeholders(p.Key).Count))
            .Select(p => $"{p.Key}  =>  {p.Value}").ToList();
        Assert.True(bad.Count == 0, "Placeholders differ:\n" + string.Join("\n", bad));
    }

    private static bool Formats(string format, int count)
    {
        try { _ = string.Format(format, Enumerable.Range(0, Math.Max(count, 10)).Cast<object>().ToArray()); return true; }
        catch (FormatException) { return false; }
    }

    [Fact]
    public void TranslationFilesDoNotContradictEachOther()
    {
        var seen = new Dictionary<string, (string File, string Value)>();
        var conflicts = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(SourceDir, "Localization"), "zh-CN.*.json"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                var value = p.Value.GetString()!;
                if (seen.TryGetValue(p.Name, out var other) && other.Value != value)
                    conflicts.Add($"\"{p.Name}\": {other.File} \"{other.Value}\" vs {Path.GetFileName(file)} \"{value}\"");
                seen[p.Name] = (Path.GetFileName(file), value);
            }
        }
        Assert.True(conflicts.Count == 0, string.Join("\n", conflicts));
    }

    [Theory]
    [InlineData("", "zh-CN", "zh-CN")]
    [InlineData("", "zh-TW", "zh-CN")]
    [InlineData("", "en-US", "en")]
    [InlineData("", "ms-MY", "en")]
    [InlineData("en", "zh-CN", "en")]
    [InlineData("zh-CN", "en-US", "zh-CN")]
    [InlineData("fr", "en-US", "en")]
    public void LanguageFollowsWindowsUnlessChosen(string setting, string windows, string expected) =>
        Assert.Equal(expected, L.Resolve(setting, CultureInfo.GetCultureInfo(windows)));
}

internal static class TestLanguage
{
    /// <summary>Tests check English text, whatever language the PC running them uses.</summary>
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void UseEnglish() => L.Use(L.English);
}
