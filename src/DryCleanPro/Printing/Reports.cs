using System.Globalization;
using DryClean.Core;

namespace DryCleanPro.Printing;

/// <summary>Printed week summary (the sheet on paper) and the period statement (a Totals sheet on paper).</summary>
public static class Reports
{
    static readonly Color Head = Color.FromArgb(221, 228, 238);
    static readonly Color Tot = Color.FromArgb(238, 242, 247);

    /// <summary>Credit lines print the Hebrew name on file for their ID; IDs without one are listed in missing.</summary>
    static string HebrewName(OrderRow r, ICollection<string> missing)
    {
        if (r.Section != Section.Credit || r.CustomerId is not long id) return r.Name;
        if (App.Customers.TryGetValue(id, out var c) && !string.IsNullOrWhiteSpace(c.NameHe)) return c.NameHe.Trim();
        missing.Add(id.ToString(CultureInfo.InvariantCulture));
        return string.IsNullOrWhiteSpace(r.Name) ? c?.NameEn ?? "" : r.Name;
    }

    static string HebrewNote(string s) => Hebrew.IsMostlyHebrew(s) ? s.Trim() : "";

    /// <summary>The week summary (סיכום): all in Hebrew, right to left, without the אחראי, with the Hebrew name for each ID
    /// and only the notes written in Hebrew.</summary>
    public static void WeekSummary(Week w, IWin32Window owner)
    {
        var garments = App.GarmentsFor(w);
        // main garments always; extras (tallit, vest...) only when this week uses them, so the columns stay readable
        var cols = App.ColumnsFor(w).Where(g => g.IsMain || w.Rows.Any(r => r.Section != Section.Responsible && r.Count(g.Id) > 0)).ToList();
        bool inc = App.Db.GetBool("include_responsible");
        var s = Calc.Summarize(w, garments, inc);
        string shop = App.Db.Get("shop_name");
        var he = CultureInfo.GetCultureInfo("he-IL");
        var doc = new PrintKit.PagedDoc { FooterLeft = $"{shop} · {Hebrew.Week} {w.Number} · {w.Date:dd/MM/yyyy}", Hebrew = true };
        var fH = new Font(PrintKit.Font, 7.5f, FontStyle.Bold);
        var fB = new Font(PrintKit.Font, 8f);
        var fBB = new Font(PrintKit.Font, 8f, FontStyle.Bold);
        var missing = new SortedSet<string>(Comparer<string>.Create((a, b) => long.Parse(a).CompareTo(long.Parse(b))));

        // columns from the right: name | ID/phone | garments... | price | notes  (drawn left to right, so reversed)
        int n = cols.Count;
        var widths = new List<float> { 0.18f, 0.10f };
        float gw = Math.Min(0.07f, 0.42f / Math.Max(1, n));
        widths.AddRange(Enumerable.Repeat(gw, n));
        widths.Add(0.11f);
        widths.Add(1f - widths.Sum());
        var W = Enumerable.Reverse(widths).ToArray();
        var A = Enumerable.Reverse(new[] { 1, 0 }.Concat(Enumerable.Repeat(0, n)).Concat(new[] { 0, 1 })).ToArray();
        string[] Rtl(IEnumerable<string> cells) => cells.Reverse().ToArray();
        string Name(Garment g) => string.IsNullOrWhiteSpace(g.HePlural) ? g.Name : g.HePlural;
        string Money(decimal v) => App.Money(v);

        doc.Add(24, (g, x, y, wd) =>
        {
            using var f1 = new Font(PrintKit.Font, 16f, FontStyle.Bold);
            using var f2 = new Font(PrintKit.Font, 10f);
            PrintKit.Text(g, Hebrew.WithGod, f2, new RectangleF(x, y, wd * 0.3f, 6), -1);
            PrintKit.Text(g, $"סיכום {Hebrew.Week} {w.Number} — {shop}", f1, new RectangleF(x + wd * 0.3f, y, wd * 0.7f, 9), 1);
            PrintKit.Text(g, w.Date.ToString("dddd dd/MM/yyyy", he), f2, new RectangleF(x + wd * 0.5f, y + 10, wd * 0.5f, 6), 1, Brushes.DimGray);
            PrintKit.Text(g, w.HebrewDate, f2, new RectangleF(x, y + 10, wd * 0.5f, 6), -1, Brushes.DimGray);
        });

        void Table(Section sec)
        {
            var rows = w.Rows.Where(r => r.Section == sec && !r.IsEmpty).OrderBy(r => r.Position).ToList();
            string title = sec == Section.Credit ? Hebrew.Credit : Hebrew.Cash;
            var header = Rtl(new[] { title, sec == Section.Credit ? "מס׳" : "טלפון" }.Concat(cols.Select(Name)).Concat(new[] { "מחיר", "הערות" }));
            doc.Add(7, (g, x, y, wd) => PrintKit.Row(g, x, y + 1, wd, 6, header, W, A, fH, Head));
            foreach (var r in rows)
            {
                var cells = Rtl(new[] { HebrewName(r, missing), r.IdPhone }
                    .Concat(cols.Select(c => r.Count(c.Id) == 0 ? "" : r.Count(c.Id).ToString()))
                    .Concat(new[] { Money(Calc.Price(r, garments)) + (Calc.HasManualPrice(r, garments) ? " *" : ""), HebrewNote(r.Notes) }));
                doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, cells, W, A, fB));
            }
            if (rows.Count == 0) doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, new[] { "—" }, new[] { 1f }, new[] { 1 }, fB));
            var t = s.For(sec);
            var tot = Rtl(new[] { Hebrew.Total, "" }.Concat(cols.Select(c => t.Count(c.Id).ToString())).Concat(new[] { Money(t.Price), $"{Hebrew.Orders(t.Orders)}, {Hebrew.Pieces(t.Pieces)}" }));
            doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, tot, W, A, fBB, Tot, topRule: true));
            doc.Add(5, (g, x, y, wd) => { });
        }
        Table(Section.Credit);
        Table(Section.Cash);

        var totals = Rtl(new[] { "סה״כ כללי", "" }.Concat(cols.Select(c => s.All.Count(c.Id).ToString())).Concat(new[] { Money(s.All.Price), "" }));
        var mult = Rtl(new[] { "מכפיל", "" }.Concat(cols.Select(c => s.All.MultiplierFor(c.Id).ToString("#,0.##", CultureInfo.InvariantCulture))).Concat(new[] { Money(s.All.MultiplierSum), "" }));
        doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, totals, W, A, fBB, Tot, topRule: true));
        doc.Add(10, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, mult, W, A, fB, Tot));

        string justifiedNote = HebrewNote(w.JustifiedNote), weekNotes = HebrewNote(w.Notes);
        doc.Add(44, (g, x, y, wd) =>
        {
            // the figures box sits at the left (the end of a Hebrew line), notes on the right
            float bx = x, bw = 85;
            var lines = new (string, string, bool)[]
            {
                ("פער", Money(s.Discrepancy), false),
                ("פער מוצדק" + (justifiedNote.Length == 0 ? "" : $" ({justifiedNote})"), Money(s.Justified), false),
                ("פער לא מוסבר", Money(s.Unexplained), false),
                (Hebrew.Total, Money(s.Total), true),
            };
            float yy = y;
            foreach (var (l, v, bold) in lines)
            {
                var f = bold ? fBB : fB;
                if (bold) using (var b = new SolidBrush(Tot)) g.FillRectangle(b, bx, yy, bw, 6.5f);
                PrintKit.Text(g, l, f, new RectangleF(bx + 34, yy, bw - 36, 6.5f), 1);
                PrintKit.Text(g, v, f, new RectangleF(bx + 2, yy, 32, 6.5f), -1);
                g.DrawLine(Pens.Gainsboro, bx, yy + 6.5f, bx + bw, yy + 6.5f);
                yy += 6.5f;
            }
            if (w.Rows.Any(r => r.Section != Section.Responsible && Calc.HasManualPrice(r, garments)))
                PrintKit.Text(g, "* מחיר שהוקלד ידנית", fB, new RectangleF(x + wd - 80, y, 80, 6), 1, Brushes.DimGray);
            if (weekNotes.Length > 0)
                PrintKit.Text(g, "הערות: " + weekNotes, fB, new RectangleF(x + 95, y + 8, wd - 95, 30), 1, Brushes.Black, wrap: true);
        });
        PrintKit.Preview(doc.Build($"Week {w.Number}"), "report_printer", owner);
        // the names are looked up while the pages are drawn, so this is known once the preview closes
        if (missing.Count > 0 && owner is Control oc && oc.FindForm() is Form form)
            UI.Toast.Show(form, $"No Hebrew name on file for ID {string.Join(", ", missing)}: those lines used the name on the sheet");
    }

    /// <summary>Like a "Totals a-b" sheet: a card row and a cash row per week, then totals and what was received.</summary>
    public static void PeriodStatement(Period p, IReadOnlyList<Week> allWeeks, IWin32Window owner)
    {
        var garments = App.Garments;
        var main = garments.Where(g => g.IsMain).ToList();
        var weeks = allWeeks.Where(w => w.Number >= p.FromWeek && w.Number <= p.ToWeek).OrderBy(w => w.Number).ToList();
        string shop = App.Db.Get("shop_name");
        decimal cutPct = App.Db.GetDecimal("cut_percent");
        var doc = new PrintKit.PagedDoc { FooterLeft = $"{shop} · {p.Name}" };
        var fH = new Font(PrintKit.Font, 7.5f, FontStyle.Bold);
        var fB = new Font(PrintKit.Font, 8.5f);
        var fBB = new Font(PrintKit.Font, 8.5f, FontStyle.Bold);
        int n = main.Count;
        var widths = new List<float> { 0.08f, 0.13f, 0.08f };
        widths.AddRange(Enumerable.Repeat(0.07f, n));
        widths.Add(0.12f); widths.Add(0.11f);
        widths.Add(1f - widths.Sum());
        var W = widths.ToArray();
        var A = new[] { 0, -1, -1 }.Concat(Enumerable.Repeat(0, n)).Concat(new[] { 1, 1, 1 }).ToArray();

        doc.Add(22, (g, x, y, wd) =>
        {
            using var f1 = new Font(PrintKit.Font, 16f, FontStyle.Bold);
            using var f2 = new Font(PrintKit.Font, 10f);
            PrintKit.Text(g, $"{shop} — {p.Name}", f1, new RectangleF(x, y, wd * 0.75f, 9));
            PrintKit.Text(g, "בס״ד", f2, new RectangleF(x + wd * 0.75f, y, wd * 0.25f, 6), 1);
            var range = weeks.Count == 0 ? "no weeks" : $"Weeks {p.FromWeek}–{p.ToWeek} · {weeks.First().Date:dd/MM/yyyy} to {weeks.Last().Date:dd/MM/yyyy}";
            PrintKit.Text(g, range, f2, new RectangleF(x, y + 10, wd, 6), -1, Brushes.DimGray);
        });
        var header = new[] { "Week", "Date", "" }.Concat(main.Select(m => m.Name)).Concat(new[] { "Price", "Other", "Name" }).ToArray();
        doc.Add(7, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 7, header, W, A, fH, Color.FromArgb(221, 228, 238)));
        var totCard = new Totals(); var totCash = new Totals();
        decimal otherCard = 0, otherCash = 0;
        foreach (var w in weeks)
        {
            var wg = App.GarmentsFor(w);
            var s = Calc.Summarize(w, wg, false);
            foreach (var (sec, t) in new[] { (Section.Credit, s.Credit), (Section.Cash, s.Cash) })
            {
                decimal other = t.OtherServices + (sec == Section.Credit ? w.JustifiedDiscrepancy : 0);
                if (sec == Section.Credit) otherCard += other; else otherCash += other;
                var names = string.Join(", ", garments.Where(g => !g.IsMain && t.Count(g.Id) > 0).Select(g => t.Count(g.Id) == 1 ? g.HeSingular : $"{t.Count(g.Id)} {g.HeSingular}"));
                var cells = new[] { sec == Section.Credit ? w.Number.ToString() : "", sec == Section.Credit ? w.Date.ToString("dd/MM/yy") : "", sec == Section.Credit ? "Card" : "Cash" }
                    .Concat(main.Select(m => t.Count(m.Id).ToString())).Concat(new[] { App.Money(t.Price), other == 0 ? "" : App.Money(other), names }).ToArray();
                doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, cells, W, A, fB));
            }
            foreach (var r in w.Rows.Where(r => r.Section == Section.Credit)) totCard.Add(r, wg);
            foreach (var r in w.Rows.Where(r => r.Section == Section.Cash)) totCash.Add(r, wg);
        }
        string[] TotRow(string label, Func<long, int> count, decimal price, decimal other) =>
            new[] { "", label, "" }.Concat(main.Select(m => count(m.Id).ToString())).Concat(new[] { App.Money(price), App.Money(other), "" }).ToArray();
        decimal total = totCard.Price + totCash.Price, otherAll = otherCard + otherCash;
        decimal MultOf(long id) => totCard.MultiplierFor(id) + totCash.MultiplierFor(id); // uses each section's own price
        decimal mult = main.Sum(m => MultOf(m.Id));
        doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, TotRow("Totals Cash", totCash.Count, totCash.Price, otherCash), W, A, fB, Color.FromArgb(238, 242, 247), topRule: true));
        doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, TotRow("Totals Card", totCard.Count, totCard.Price, otherCard), W, A, fB, Color.FromArgb(238, 242, 247)));
        doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, TotRow("Totals", id => totCard.Count(id) + totCash.Count(id), total, otherAll), W, A, fBB, Color.FromArgb(238, 242, 247)));
        var multCells = new[] { "", "Multiplier", "" }.Concat(main.Select(m => MultOf(m.Id).ToString("#,0.##", CultureInfo.InvariantCulture))).Concat(new[] { App.Money(mult), "", "" }).ToArray();
        doc.Add(12, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, multCells, W, A, fB, Color.FromArgb(238, 242, 247)));

        decimal toUs = Math.Round(total * cutPct / 100m, 2, MidpointRounding.AwayFromZero);
        doc.Add(48, (g, x, y, wd) =>
        {
            float bx = x + wd - 90, bw = 90, yy = y;
            var lines = new List<(string, string, bool)>
            {
                ("Discrepancy", App.Money(total - mult), false),
                ("Sum (after other services)", App.Money(total - mult - otherAll), false),
                ($"To us ({cutPct:0.##}%)", App.Money(toUs), true),
                ("Received", p.Received.HasValue ? App.Money(p.Received.Value) + (p.ReceivedDate.HasValue ? $"  ({p.ReceivedDate:dd/MM/yy})" : "") : "not yet", true),
            };
            if (p.Received.HasValue) lines.Add(("Difference", App.Money(p.Received.Value - toUs), false));
            foreach (var (l, v, bold) in lines)
            {
                var f = bold ? fBB : fB;
                if (bold) using (var b = new SolidBrush(Color.FromArgb(238, 242, 247))) g.FillRectangle(b, bx, yy, bw, 7);
                PrintKit.Text(g, l, f, new RectangleF(bx + 2, yy, 48, 7));
                PrintKit.Text(g, v, f, new RectangleF(bx + 50, yy, bw - 52, 7), 1);
                g.DrawLine(Pens.Gainsboro, bx, yy + 7, bx + bw, yy + 7);
                yy += 7;
            }
        });
        PrintKit.Preview(doc.Build(p.Name, landscape: false), "report_printer", owner);
    }
}
