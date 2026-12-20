using System.Globalization;
using DryClean.Core;

namespace DryCleanPro.Printing;

/// <summary>Printed week summary (the sheet on paper) and the period statement (a Totals sheet on paper).</summary>
public static class Reports
{
    static readonly Color Head = Color.FromArgb(221, 228, 238);
    static readonly Color Tot = Color.FromArgb(238, 242, 247);

    public static void WeekSummary(Week w, IWin32Window owner)
    {
        var garments = App.GarmentsFor(w);
        // main garments always; extras (tallit, vest...) only when this week uses them, so the columns stay readable
        var cols = App.ColumnsFor(w).Where(g => g.IsMain || w.Rows.Any(r => r.Count(g.Id) > 0)).ToList();
        bool inc = App.Db.GetBool("include_responsible");
        var s = Calc.Summarize(w, garments, inc);
        string shop = App.Db.Get("shop_name");
        var doc = new PrintKit.PagedDoc { FooterLeft = $"{shop} · Week {w.Number} · {w.Date:dd/MM/yyyy}" };
        var fH = new Font(PrintKit.Font, 7.5f, FontStyle.Bold);
        var fB = new Font(PrintKit.Font, 8f);
        var fBB = new Font(PrintKit.Font, 8f, FontStyle.Bold);

        // column layout: Name | ID/Phone | garments... | Price | Notes
        int n = cols.Count;
        var widths = new List<float> { 0.18f, 0.11f };
        float gw = Math.Min(0.07f, 0.42f / Math.Max(1, n));
        widths.AddRange(Enumerable.Repeat(gw, n));
        widths.Add(0.10f);
        widths.Add(1f - widths.Sum());
        var W = widths.ToArray();
        var A = new[] { -1, 0 }.Concat(Enumerable.Repeat(0, n)).Concat(new[] { 1, -1 }).ToArray();

        doc.Add(24, (g, x, y, wd) =>
        {
            using var f1 = new Font(PrintKit.Font, 16f, FontStyle.Bold);
            using var f2 = new Font(PrintKit.Font, 10f);
            PrintKit.Text(g, $"{shop} — Week {w.Number}", f1, new RectangleF(x, y, wd * 0.7f, 9));
            PrintKit.Text(g, Hebrew.WithGod, f2, new RectangleF(x + wd * 0.7f, y, wd * 0.3f, 6), 1);
            PrintKit.Text(g, w.Date.ToString("dddd dd/MM/yyyy", CultureInfo.GetCultureInfo("en-GB")), f2, new RectangleF(x, y + 10, wd * 0.5f, 6), -1, Brushes.DimGray);
            PrintKit.Text(g, w.HebrewDate, f2, new RectangleF(x + wd * 0.5f, y + 10, wd * 0.5f, 6), 1, Brushes.DimGray);
        });

        void Table(Section sec)
        {
            var rows = w.Rows.Where(r => r.Section == sec && !r.IsEmpty).OrderBy(r => r.Position).ToList();
            string title = sec switch { Section.Credit => "Credit", Section.Cash => "Cash", _ => Hebrew.Responsible };
            var header = new[] { title, sec == Section.Responsible ? "" : "ID/Phone" }.Concat(cols.Select(c => c.Name)).Concat(new[] { "Price", "Notes" }).ToArray();
            doc.Add(7, (g, x, y, wd) => PrintKit.Row(g, x, y + 1, wd, 6, header, W, A, fH, Head));
            foreach (var r in rows)
            {
                var cells = new[] { r.Name, sec == Section.Responsible ? "" : r.IdPhone }
                    .Concat(cols.Select(c => r.Count(c.Id) == 0 ? "" : r.Count(c.Id).ToString()))
                    .Concat(new[] { App.Money(Calc.Price(r, garments)) + (Calc.HasManualPrice(r, garments) ? " *" : ""), r.Notes }).ToArray();
                doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, cells, W, A, fB));
            }
            if (rows.Count == 0) doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, new[] { "—" }, new[] { 1f }, new[] { -1 }, fB));
            if (sec != Section.Responsible)
            {
                var t = s.For(sec);
                var tot = new[] { "Total", "" }.Concat(cols.Select(c => t.Count(c.Id).ToString())).Concat(new[] { App.Money(t.Price), $"{t.Orders} order{(t.Orders == 1 ? "" : "s")}, {t.Pieces} piece{(t.Pieces == 1 ? "" : "s")}" }).ToArray();
                doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, tot, W, A, fBB, Tot, topRule: true));
            }
            doc.Add(5, (g, x, y, wd) => { });
        }
        Table(Section.Credit);
        Table(Section.Cash);
        Table(Section.Responsible);

        var totals = new[] { "Totals", "" }.Concat(cols.Select(c => s.All.Count(c.Id).ToString())).Concat(new[] { App.Money(s.All.Price), "" }).ToArray();
        var mult = new[] { "Multiplier", "" }.Concat(cols.Select(c => s.All.MultiplierFor(c.Id).ToString("#,0.##", CultureInfo.InvariantCulture))).Concat(new[] { App.Money(s.All.MultiplierSum), "" }).ToArray();
        doc.Add(6, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, totals, W, A, fBB, Tot, topRule: true));
        doc.Add(10, (g, x, y, wd) => PrintKit.Row(g, x, y, wd, 6, mult, W, A, fB, Tot));

        doc.Add(44, (g, x, y, wd) =>
        {
            float bx = x + wd - 85, bw = 85;
            var lines = new (string, string, bool)[]
            {
                ("Discrepancy", App.Money(s.Discrepancy), false),
                ("Justified discrepancy" + (string.IsNullOrWhiteSpace(w.JustifiedNote) ? "" : $" ({w.JustifiedNote})"), App.Money(s.Justified), false),
                ("Sum", App.Money(s.Unexplained), false),
                ("Total", App.Money(s.Total), true),
            };
            float yy = y;
            foreach (var (l, v, bold) in lines)
            {
                var f = bold ? fBB : fB;
                if (bold) using (var b = new SolidBrush(Tot)) g.FillRectangle(b, bx, yy, bw, 6.5f);
                PrintKit.Text(g, l, f, new RectangleF(bx + 2, yy, bw - 34, 6.5f));
                PrintKit.Text(g, v, f, new RectangleF(bx + bw - 34, yy, 32, 6.5f), 1);
                g.DrawLine(Pens.Gainsboro, bx, yy + 6.5f, bx + bw, yy + 6.5f);
                yy += 6.5f;
            }
            if (w.Rows.Any(r => Calc.HasManualPrice(r, garments)))
                PrintKit.Text(g, "* price typed by hand", fB, new RectangleF(x, y, 80, 6), -1, Brushes.DimGray);
            if (!string.IsNullOrWhiteSpace(w.Notes))
                PrintKit.Text(g, "Notes: " + w.Notes, fB, new RectangleF(x, y + 8, wd - 95, 30), -1, Brushes.Black, wrap: true);
        });
        PrintKit.Preview(doc.Build($"Week {w.Number}"), "report_printer", owner);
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
