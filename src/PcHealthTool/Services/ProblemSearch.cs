using System.Text.RegularExpressions;

namespace PcHealthTool.Services;

/// <summary>Finds catalog entries from everyday words, in English or Chinese or both. Works offline.</summary>
public static partial class ProblemSearch
{
    private const int MaxResults = 5;
    private const double StrongWeight = 3, WeakWeight = 1.2;
    private const double PrefixMatch = 0.8, TypoMatch = 0.6, UnfinishedMatch = 0.6;
    /// <summary>Per character of a Chinese keyword, so a longer one beats a shorter one inside it (磁盘管理 over 磁盘).</summary>
    private const double LengthBonus = 0.1;
    /// <summary>Lower scores are only a guess, such as a typo of a weak keyword.</summary>
    private const double MinScore = 0.8;
    /// <summary>Results below this share of the best score are noise next to it.</summary>
    private const double MinShareOfBest = 0.35;

    /// <summary>Words that say nothing about which problem it is.</summary>
    private static readonly HashSet<string> Filler =
    [
        .. ("a an the this that my your me i it its is are am was be been to of on in off at for from and or with so too very really just all any some " +
            "no not cannot cant can could dont doesnt didnt wont isnt never nothing anymore again always keeps keep stopped " +
            "work works working worked broken bad wrong problem problems issue issues trouble fix repair solve help please " +
            "how what why when where who do does did want need get got have has had make show find see change take takes " +
            "pc computer laptop desktop machine").Split(' ')
    ];

    private sealed record Keyword(string Text, double Weight);

    private sealed record Entry(Problem Problem, IReadOnlyList<Keyword> LongestFirst);

    private static readonly List<Entry> Index = ProblemCatalog.All.Select(p => new Entry(p,
    [
        .. p.Strong.Split(' ').Select(k => new Keyword(k, StrongWeight))
            .Concat(p.Weak.Split(' ').Concat(Words(p.Title)).Select(k => new Keyword(k, WeakWeight)))
            .OrderByDescending(k => k.Text.Length),
    ])).ToList();

    /// <summary>The best matches, best first. Empty when nothing fits.</summary>
    public static IReadOnlyList<Problem> Find(string query)
    {
        var words = Words(query);
        var useful = words.Where(w => !Filler.Contains(w)).ToList();
        if (useful.Count == 0) useful = words;

        var hits = Index
            .Select(e => (e.Problem, Score: useful.Sum(w => IsChinese(w[0]) ? ScoreChinese(e, w) : ScoreLatin(e, w))))
            .Where(h => h.Score >= MinScore)
            .OrderByDescending(h => h.Score)
            .Take(MaxResults).ToList();
        return hits.Where(h => h.Score >= hits[0].Score * MinShareOfBest).Select(h => h.Problem).ToList();
    }

    [GeneratedRegex(@"\bwi[\s-]fi")]
    private static partial Regex WiFi();

    [GeneratedRegex(@"\p{IsCJKUnifiedIdeographs}+|[\p{L}\p{N}-[\p{IsCJKUnifiedIdeographs}]]+")]
    private static partial Regex Word();

    /// <summary>Latin words and runs of Chinese characters, in lower case.</summary>
    private static List<string> Words(string text)
    {
        text = WiFi().Replace(text.ToLowerInvariant(), "wifi").Replace("'", "").Replace("’", "");
        return Word().Matches(text).Select(m => m.Value).ToList();
    }

    private static bool IsChinese(char c) => c is >= '\u4E00' and <= '\u9FFF';

    private static double ScoreLatin(Entry entry, string word) =>
        entry.LongestFirst.Max(k => k.Weight * Similarity(word, k.Text));

    private static double Similarity(string word, string keyword)
    {
        if (word == keyword) return 1;
        if (word.Length >= 2 && keyword.StartsWith(word, StringComparison.Ordinal)) return PrefixMatch;
        if (word.Length < 4 || keyword.Length < 4) return 0;
        if (word.StartsWith(keyword, StringComparison.Ordinal) && word.Length <= keyword.Length + 3) return PrefixMatch; // "crashing", "printers"
        return IsOneTypoApart(word, keyword) ? TypoMatch : 0;
    }

    /// <summary>One letter added, missing or changed, or two neighbours swapped.</summary>
    private static bool IsOneTypoApart(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1) return false;
        int shorter = Math.Min(a.Length, b.Length), start = 0, end = 0;
        while (start < shorter && a[start] == b[start]) start++;
        while (end < shorter - start && a[^(end + 1)] == b[^(end + 1)]) end++;
        int different = Math.Max(a.Length, b.Length) - start - end;
        return different == 1 || (different == 2 && a.Length == b.Length && a[start] == b[start + 1] && a[start + 1] == b[start]);
    }

    /// <summary>Chinese has no spaces, so keywords are looked up inside the run. Each character counts once.</summary>
    private static double ScoreChinese(Entry entry, string run)
    {
        double score = 0;
        var left = run;
        foreach (var k in entry.LongestFirst)
        {
            int at = left.IndexOf(k.Text, StringComparison.Ordinal);
            if (at < 0) continue;
            score += k.Weight + LengthBonus * k.Text.Length;
            left = left.Remove(at, k.Text.Length).Insert(at, new string(' ', k.Text.Length));
        }

        // The end of the run may be a keyword that is still being typed. One character is only enough when it is all there is.
        var tail = left[(left.LastIndexOf(' ') + 1)..];
        for (int length = tail.Length; length >= Math.Min(2, run.Length); length--)
        {
            var typed = tail[^length..];
            var unfinished = entry.LongestFirst.Where(k => k.Text.StartsWith(typed, StringComparison.Ordinal)).ToList();
            if (unfinished.Count > 0) return score + unfinished.Max(k => k.Weight) * UnfinishedMatch;
        }
        return score;
    }
}
