using System.Globalization;
using System.Text.RegularExpressions;

namespace DryClean.Core;

/// <summary>
/// A missing count found in a line's notes: the price was typed higher than the counts add up to, and the notes name the
/// item that makes up the difference ("tallis", "ציצית", "2 sweaters"). Nothing changes until the fix is applied.
/// </summary>
public class NoteFix
{
    public Week Week { get; init; }
    public OrderRow Row { get; init; }
    /// <summary>Pieces to add, per garment id.</summary>
    public Dictionary<long, int> Add { get; init; } = new();
    /// <summary>Typed price minus what the counts came to before the fix.</summary>
    public decimal Gap { get; init; }
    /// <summary>What the added pieces cost.</summary>
    public decimal Adds { get; init; }
    /// <summary>The added pieces explain the whole gap, so the typed price can go.</summary>
    public bool AddsUp => Adds == Gap;
    /// <summary>The words in the notes that named the items.</summary>
    public List<string> Words { get; init; } = new();

    public string Items(IReadOnlyList<Garment> garments) =>
        string.Join(", ", Add.Select(a => $"+{a.Value} {garments.FirstOrDefault(g => g.Id == a.Key)?.Name ?? "?"}"));
}

public static class NoteFixes
{
    // what people write for each item, in English, Yiddish-English and Hebrew (garment names from the price list are added too)
    static readonly (string garment, string[] words)[] Words =
    {
        ("suits", new[] { "suit", "suits", "חליפה", "חליפות" }),
        ("jackets", new[] { "jacket", "jackets", "blazer", "ג׳קט", "ג'קט", "גקט", "ג׳קטים", "ג'קטים" }),
        ("shirts", new[] { "shirt", "shirts", "חולצה", "חולצות" }),
        ("pants", new[] { "pants", "pant", "trousers", "slacks", "מכנס", "מכנסיים", "מכנסים" }),
        ("ties", new[] { "tie", "ties", "עניבה", "עניבות" }),
        ("tallit", new[] { "tallit", "talit", "tallis", "talis", "tallith", "talles", "tales", "taleisim", "טלית", "טליתות", "טלית׳" }),
        ("tzitzit", new[] { "tzitzit", "tzitzis", "tzizit", "tzizis", "tzitzes", "tsitsit", "tsitsis", "zizit", "ציצית", "ציציות" }),
        ("sweater", new[] { "sweater", "sweaters", "jumper", "סוודר", "סוודרים", "סוועטער" }),
        ("vest", new[] { "vest", "vests", "וסט", "וסטים", "ווסט" }),
        ("beck/coat", new[] { "coat", "coats", "beckishe", "bekishe", "bekeshe", "bekitche", "בעקיטשא", "בעקיטשע", "בעקעשע", "מעיל" }),
    };

    static readonly Regex Token = new(@"\d+|[\p{L}׳'״""]+", RegexOptions.Compiled);

    /// <summary>Lowercase, with ' as ׳ and without surrounding quote marks.</summary>
    static string Clean(string w) => w.ToLowerInvariant().Replace("'", "׳").Trim('"', '״');

    /// <summary>Which garments the notes name, with a count when a number is written right before the word ("2 tallis").</summary>
    public static List<(Garment garment, int? count, string word)> Mentions(string notes, IReadOnlyList<Garment> garments)
    {
        var found = new List<(Garment, int?, string)>();
        if (string.IsNullOrWhiteSpace(notes)) return found;
        var lookup = new Dictionary<string, Garment>();
        void Add(string word, Garment g) { if (!string.IsNullOrWhiteSpace(word)) lookup.TryAdd(Clean(word.Trim()), g); }
        foreach (var g in garments)
        {
            Add(g.Name, g); Add(g.HeSingular, g); Add(g.HePlural, g);
            if (g.Name.EndsWith("s", StringComparison.OrdinalIgnoreCase)) Add(g.Name[..^1], g);
            var key = g.Name.ToLowerInvariant();
            foreach (var (name, words) in Words)
                if (name == key || name.Split('/').Contains(key)) foreach (var w in words) Add(w, g);
        }
        var tokens = Token.Matches(notes).Select(m => m.Value).ToList();
        for (int i = 0; i < tokens.Count; i++)
        {
            var t = Clean(tokens[i]);
            if (!lookup.TryGetValue(t, out var g))
            {
                // Hebrew "and" / "the" glued to the word: וטלית, הציצית
                if (t.Length > 2 && (t[0] == 'ו' || t[0] == 'ה') && lookup.TryGetValue(t[1..], out var g2)) g = g2;
                else continue;
            }
            int? n = i > 0 && int.TryParse(tokens[i - 1], NumberStyles.None, CultureInfo.InvariantCulture, out var k) && k is > 0 and < 20 ? k : null;
            n ??= i + 1 < tokens.Count && tokens[i + 1].StartsWith("x", StringComparison.OrdinalIgnoreCase) && int.TryParse(tokens[i + 1][1..], out var k2) && k2 is > 0 and < 20 ? k2 : null;
            int at = found.FindIndex(f => f.Item1.Id == g.Id);
            if (at >= 0) { if (n.HasValue) found[at] = (g, (found[at].Item2 ?? 0) + n, found[at].Item3); }
            else found.Add((g, n, tokens[i]));
        }
        return found;
    }

    /// <summary>
    /// Proposals for every line of these weeks whose typed price is above its counts and whose notes name an item.
    /// garmentsFor gives the prices of a week (dated prices).
    /// </summary>
    public static List<NoteFix> Find(IEnumerable<Week> weeks, Func<Week, IReadOnlyList<Garment>> garmentsFor)
    {
        var list = new List<NoteFix>();
        foreach (var w in weeks)
        {
            var garments = garmentsFor(w);
            foreach (var r in w.Rows.Where(r => r.Section != Section.Responsible && r.PriceOverride is decimal).OrderBy(r => r.Section).ThenBy(r => r.Position))
            {
                decimal calc = Calc.Calculated(r, garments);
                decimal gap = r.PriceOverride!.Value - calc;
                if (gap <= 0) continue;
                var mentions = Mentions(r.Notes, garments).Where(m => m.garment.PriceFor(r.Section) > 0).ToList();
                if (mentions.Count == 0) continue;
                var best = Solve(mentions, r.Section, gap);
                decimal adds = best.Sum(b => b.Value * mentions.First(m => m.garment.Id == b.Key).garment.PriceFor(r.Section));
                list.Add(new NoteFix { Week = w, Row = r, Add = best, Gap = gap, Adds = adds, Words = mentions.Select(m => m.word).ToList() });
            }
        }
        return list;
    }

    /// <summary>Lines whose typed price differs from their counts and that no proposal covers: listed, left as they are.</summary>
    public static List<(Week week, OrderRow row, decimal gap)> Unexplained(IEnumerable<Week> weeks, Func<Week, IReadOnlyList<Garment>> garmentsFor, IEnumerable<NoteFix> fixes)
    {
        var covered = fixes.Select(f => f.Row).ToHashSet();
        var list = new List<(Week, OrderRow, decimal)>();
        foreach (var w in weeks)
        {
            var garments = garmentsFor(w);
            foreach (var r in w.Rows.Where(r => r.Section != Section.Responsible && r.PriceOverride is decimal && !covered.Contains(r)).OrderBy(r => r.Section).ThenBy(r => r.Position))
            {
                decimal gap = r.PriceOverride!.Value - Calc.Calculated(r, garments);
                if (gap != 0) list.Add((w, r, gap));
            }
        }
        return list;
    }

    /// <summary>"Suits 1, Ties 2" for a line's counts, optionally with pieces added.</summary>
    public static string Counts(OrderRow r, IReadOnlyList<Garment> garments, IReadOnlyDictionary<long, int> add = null)
    {
        var parts = garments.Select(g => (g, n: r.Count(g.Id) + (add != null && add.TryGetValue(g.Id, out var a) ? a : 0))).Where(x => x.n > 0)
            .Select(x => $"{x.g.Name} {x.n}").ToList();
        return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
    }

    // Counts for the named items that make up the gap exactly: written counts are kept, others try 1 to 4.
    // With no exact match, one of each named item (or the written count).
    static Dictionary<long, int> Solve(List<(Garment garment, int? count, string word)> m, Section s, decimal gap)
    {
        var free = m.Where(x => x.count == null).ToList();
        decimal fixedPart = m.Where(x => x.count != null).Sum(x => x.count!.Value * x.garment.PriceFor(s));
        Dictionary<long, int> exact = null;
        int bestPieces = int.MaxValue;
        var counts = new int[free.Count];
        void Try(int i, decimal sum)
        {
            if (sum > gap) return;
            if (i == free.Count)
            {
                int pieces = counts.Sum();
                if (sum == gap && pieces < bestPieces)
                {
                    bestPieces = pieces;
                    exact = m.Where(x => x.count != null).ToDictionary(x => x.garment.Id, x => x.count!.Value);
                    for (int k = 0; k < free.Count; k++) exact[free[k].garment.Id] = counts[k];
                }
                return;
            }
            for (int n = 1; n <= 4; n++) { counts[i] = n; Try(i + 1, sum + n * free[i].garment.PriceFor(s)); }
        }
        Try(0, fixedPart);
        return exact ?? m.ToDictionary(x => x.garment.Id, x => x.count ?? 1);
    }

    /// <summary>Adds the pieces. When they explain the whole gap the typed price goes (the counts now give it), and the week's
    /// justified discrepancy drops by what was explained.</summary>
    public static void Apply(NoteFix f)
    {
        foreach (var (id, n) in f.Add) f.Row.Counts[id] = f.Row.Count(id) + n;
        if (f.AddsUp) f.Row.PriceOverride = null;
        if (f.Week.JustifiedDiscrepancy > 0)
            f.Week.JustifiedDiscrepancy = Math.Max(0, f.Week.JustifiedDiscrepancy - Math.Min(f.Adds, f.Gap));
    }
}

/// <summary>How many tags go on each A4 page: at most perPage, the fewest pages, split evenly (31 → 16 + 15).</summary>
public static class TagPages
{
    public const int MaxPerPage = 30;

    public static int[] Split(int tags, int perPage = MaxPerPage)
    {
        if (tags <= 0) return Array.Empty<int>();
        int pages = (tags + perPage - 1) / perPage;
        return Enumerable.Range(0, pages).Select(i => tags / pages + (i < tags % pages ? 1 : 0)).ToArray();
    }
}
