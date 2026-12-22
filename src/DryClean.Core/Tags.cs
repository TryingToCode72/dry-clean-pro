using System.Text;

namespace DryClean.Core;

/// <summary>One printed tag: the same text v3.py wrote for an order.</summary>
public class Tag
{
    public Section Section { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public List<string> Items { get; } = new();
    public string TotalLine { get; set; } = "";
    public List<string> Payment { get; } = new();
    public bool IsResponsibleMarker { get; set; }
    /// <summary>Printed under אחראי on the last tag: the week's totals (never "Our cut"). Not part of the v3.py text.</summary>
    public List<string> Summary { get; } = new();

    /// <summary>The tag exactly as v3.py formatted it.</summary>
    public string ToText()
    {
        if (IsResponsibleMarker) return "\n" + Hebrew.Responsible + "\n\n";
        var sb = new StringBuilder();
        sb.Append(Name);
        if (!string.IsNullOrEmpty(Phone)) sb.Append('\n').Append(Phone);
        sb.Append("\n\n");
        foreach (var i in Items) sb.Append(i).Append('\n');
        sb.Append(TotalLine).Append('\n');
        sb.Append(string.Join("\n", Payment)).Append("\n\n\n");
        return sb.ToString();
    }
}

public static class Hebrew
{
    public const string Total = "סה״כ";      // סה״כ (with gershayim)
    public const string Cash = "מזומן";
    public const string Responsible = "אחראי";
    public const string WithGod = "בעז\"ה";
    public const string Credit = "אשראי";
    public const string Week = "שבוע";
    public const string Unexplained = "לא מוסבר";

    public static string Orders(int n) => n == 1 ? "הזמנה אחת" : $"{n} הזמנות";
    public static string Pieces(int n) => n == 1 ? "פריט אחד" : $"{n} פריטים";

    /// <summary>True when most of the letters are Hebrew ("כתם על השרוול" yes, "also ציצית" no).</summary>
    public static bool IsMostlyHebrew(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return false;
        int he = s.Count(ch => ch >= '\u05D0' && ch <= '\u05EA'), other = s.Count(ch => char.IsLetter(ch) && !(ch >= '\u0590' && ch <= '\u05FF'));
        return he > 0 && he >= other;
    }
}

public static class TagBuilder
{
    /// <summary>v3.py prints the phone only when it is longer than 6 characters.</summary>
    public static string PhoneIfValid(string phone) => (phone ?? "").Trim().Length > 6 ? phone.Trim() : "";

    /// <summary>The customer list number a Credit line with an empty ID cell is printed with.</summary>
    public const long BlankIdCustomer = 1;

    /// <summary>The customer a Credit line prints with: the one in its ID cell, or customer 1 when the cell is empty.</summary>
    public static Customer CustomerFor(OrderRow r, IReadOnlyDictionary<long, Customer> customers)
    {
        long? id = string.IsNullOrWhiteSpace(r.IdPhone) ? BlankIdCustomer : r.CustomerId;
        return id is long k && customers.TryGetValue(k, out var c) ? c : null;
    }

    static readonly System.Text.RegularExpressions.Regex YBetweenDigits = new(@"(?<=\d)\s*[yY]\s*(?=\d)");

    /// <summary>Card info as printed on a tag: a "y" between numbers becomes "/" (05y28 → 05/28).</summary>
    public static string CardText(string s) => string.IsNullOrEmpty(s) ? "" : YBetweenDigits.Replace(s, "/");

    public static List<string> ItemLines(OrderRow r, IReadOnlyList<Garment> garments)
    {
        var lines = new List<string>();
        foreach (var g in garments)
        {
            int n = r.Count(g.Id);
            if (n == 1) lines.Add($"{g.HeSingular} {n}");
            else if (n > 1) lines.Add($"{g.HePlural} {n}");
        }
        return lines;
    }

    /// <summary>
    /// Builds tags in v3.py order: credit orders, then cash orders, then the אחראי marker.
    /// Empty rows are skipped. Credit rows get the Hebrew name, phone and payment fields from the customer list.
    /// </summary>
    public static List<Tag> Build(Week week, IReadOnlyList<Garment> garments, IReadOnlyDictionary<long, Customer> customers, string currency = "₪")
    {
        var tags = new List<Tag>();
        foreach (var section in new[] { Section.Credit, Section.Cash })
        {
            foreach (var r in week.Rows.Where(x => x.Section == section && !x.IsEmpty).OrderBy(x => x.Position))
            {
                var t = new Tag { Section = section };
                if (section == Section.Credit)
                {
                    var c = CustomerFor(r, customers);
                    t.Name = string.IsNullOrWhiteSpace(c?.TagName) ? r.Name : c.TagName;
                    t.Phone = PhoneIfValid(c?.Phone);
                    t.Payment.Add(CardText(c?.Pay1));
                    t.Payment.Add($"{CardText(c?.Pay2)}       {CardText(c?.Pay3)}");
                }
                else
                {
                    t.Name = r.Name;
                    t.Phone = PhoneIfValid(r.IdPhone);
                    t.Payment.Add(Hebrew.Cash);
                }
                t.Items.AddRange(ItemLines(r, garments));
                t.TotalLine = $"{Hebrew.Total}: {Calc.TagMoney(Calc.Price(r, garments), currency)}";
                tags.Add(t);
            }
        }
        tags.Add(new Tag { Section = Section.Responsible, IsResponsibleMarker = true, Name = Hebrew.Responsible });
        return tags;
    }

    /// <summary>The whole "Generated Tags.txt" file, byte-for-byte what v3.py produced.</summary>
    public static string ToText(IEnumerable<Tag> tags) => string.Concat(tags.Select(t => t.ToText()));

    /// <summary>
    /// The checks v3.py printed to the console (Target vs Retrieved, Expected vs Calculated), as a list of problems.
    /// </summary>
    /// <summary>The short week summary printed on the אחראי tag, in Hebrew.</summary>
    public static List<string> SummaryLines(Week week, WeekSummary s, string currency = "₪")
    {
        string M(decimal v) => currency + v.ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture);
        var l = new List<string>
        {
            $"{Hebrew.Week} {week.Number} · {week.Date:dd/MM/yyyy}",
            $"{Hebrew.Credit}: {Hebrew.Orders(s.Credit.Orders)} · {M(s.Credit.Price)}",
            $"{Hebrew.Cash}: {Hebrew.Orders(s.Cash.Orders)} · {M(s.Cash.Price)}",
            $"{Hebrew.Total}: {M(s.Total)}",
            $"{Hebrew.Orders(s.All.Orders)} · {Hebrew.Pieces(s.All.Pieces)}",
        };
        if (s.Unexplained != 0) l.Add($"{Hebrew.Unexplained}: {M(s.Unexplained)}");
        return l;
    }

    public static List<string> Check(Week week, IReadOnlyList<Garment> garments, IReadOnlyDictionary<long, Customer> customers)
    {
        var problems = new List<string>();
        int line = 0;
        foreach (var r in week.Rows.Where(x => x.Section == Section.Credit).OrderBy(x => x.Position))
        {
            line++;
            if (r.IsEmpty) continue;
            var label = $"Credit line {line} ({(string.IsNullOrWhiteSpace(r.Name) ? "no name" : r.Name.Trim())})";
            if (string.IsNullOrWhiteSpace(r.IdPhone))
                problems.Add(customers.ContainsKey(BlankIdCustomer)
                    ? $"{label}: no customer ID, so it prints with customer {BlankIdCustomer}'s details."
                    : $"{label}: no customer ID, and there is no customer {BlankIdCustomer} to print it with.");
            else if (r.CustomerId is not long id)
                problems.Add($"{label}: the ID \"{r.IdPhone.Trim()}\" is not a number.");
            else if (!customers.TryGetValue(id, out var c))
                problems.Add($"{label}: ID {id} is not in the customer list.");
            else if (!NamesMatch(r.Name, c))
                problems.Add($"{label}: ID {id} belongs to \"{c.NameEn}\" ({c.NameHe}). Check the ID.");
            if (r.Pieces == 0) problems.Add($"{label}: no pieces entered.");
            if (Calc.HasManualPrice(r, garments))
                problems.Add($"{label}: price typed by hand {Calc.Money(r.PriceOverride.Value)}, calculated {Calc.Money(Calc.Calculated(r, garments))}.");
        }
        line = 0;
        var prev = Section.Credit;
        foreach (var r in week.Rows.Where(x => x.Section != Section.Credit).OrderBy(x => x.Section).ThenBy(x => x.Position))
        {
            if (r.Section != prev) { line = 0; prev = r.Section; }
            line++;
            if (r.IsEmpty) continue;
            var label = $"{(r.Section == Section.Cash ? "Cash" : Hebrew.Responsible)} line {line} ({(string.IsNullOrWhiteSpace(r.Name) ? "no name" : r.Name.Trim())})";
            if (string.IsNullOrWhiteSpace(r.Name) && r.Section == Section.Cash) problems.Add($"{label}: no name, so the tag has no heading.");
            if (r.Pieces == 0) problems.Add($"{label}: no pieces entered.");
            if (Calc.HasManualPrice(r, garments))
                problems.Add($"{label}: price typed by hand {Calc.Money(r.PriceOverride.Value)}, calculated {Calc.Money(Calc.Calculated(r, garments))}.");
        }
        return problems;
    }

    /// <summary>Loose match between the name typed on the sheet and the customer on file (ignores case, '?', extra spaces).</summary>
    public static bool NamesMatch(string typed, Customer c)
    {
        static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var t = Norm(typed);
        if (t.Length == 0) return true; // nothing typed: nothing to contradict
        foreach (var n in new[] { c.NameEn, c.NameHe })
        {
            var k = Norm(n);
            if (k.Length == 0) continue;
            if (k == t || k.Contains(t) || t.Contains(k)) return true;
            // share a word of 3+ letters (e.g. a surname)
            var tw = (typed ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Norm).Where(w => w.Length >= 3);
            var kw = (n ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Norm).Where(w => w.Length >= 3).ToHashSet();
            if (tw.Any(kw.Contains)) return true;
        }
        return false;
    }
}

/// <summary>Finds customers on file by the name typed on a Credit line (English or Hebrew name).</summary>
public static class CustomerLookup
{
    static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    static IEnumerable<string> Words(string s) => (s ?? "").ToLowerInvariant().Split(new[] { ' ', '-', '.', ',', '\'', '"' }, StringSplitOptions.RemoveEmptyEntries).Select(Norm).Where(w => w.Length > 0);

    /// <summary>Customers whose whole name is the name typed (case, spaces and punctuation ignored).</summary>
    public static List<Customer> Exact(string typed, IEnumerable<Customer> customers)
    {
        var t = Norm(typed);
        if (t.Length < 2) return new();
        return customers.Where(c => Norm(c.NameEn) == t || Norm(c.NameHe) == t).ToList();
    }

    /// <summary>
    /// Customers the typed name could mean: every typed word is the start of a word of their name
    /// ("dav coh" finds "David Cohen"). Exact matches first.
    /// </summary>
    public static List<Customer> Candidates(string typed, IEnumerable<Customer> customers)
    {
        var tw = Words(typed).ToList();
        if (tw.Count == 0 || tw.Sum(w => w.Length) < 2) return new();
        bool Fits(string name)
        {
            var nw = Words(name).ToList();
            return nw.Count > 0 && tw.All(t => nw.Any(n => n.StartsWith(t)));
        }
        var exact = Exact(typed, customers).Select(c => c.Id).ToHashSet();
        return customers.Where(c => Fits(c.NameEn) || Fits(c.NameHe))
            .OrderByDescending(c => exact.Contains(c.Id)).ThenBy(c => c.Id).ToList();
    }
}
