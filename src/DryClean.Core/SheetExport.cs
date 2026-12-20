using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace DryClean.Core;

/// <summary>Writes weeks back out in the shop's own Excel layout (Week Template / Totals Template).</summary>
public static class SheetExport
{
    public const string MoneyFormat = "[$‎₪]\" \"#,##0.00;[Red][$‎₪]\" -\"#,##0.00";
    static readonly XLColor HeaderFill = XLColor.FromHtml("#DDE4EE");
    static readonly XLColor TotalFill = XLColor.FromHtml("#EEF2F7");
    static readonly XLColor CutFill = XLColor.FromHtml("#DDDDDD");

    /// <summary>
    /// A row as it appears in the sheet's five main columns. Extra garments (Tallit, Tzitzit, ...) are not columns
    /// in the shop's sheet: their pieces are written into the notes and their money stays in the Price, exactly as the
    /// shop does by hand, and is counted as justified discrepancy.
    /// </summary>
    static string ExtrasText(OrderRow r, IReadOnlyList<Garment> garments) =>
        string.Join(", ", garments.Where(g => !g.IsMain && r.Count(g.Id) > 0)
            .Select(g => r.Count(g.Id) == 1 ? g.HeSingular : $"{r.Count(g.Id)} {g.HePlural}"));

    public static void ExportWeek(Week w, IReadOnlyList<Garment> garments, bool includeResponsible, string path)
    {
        using var wb = new XLWorkbook();
        WriteWeek(wb.Worksheets.Add(SheetName(w, null)), w, garments, includeResponsible);
        wb.SaveAs(path);
    }

    public static string SheetName(Week w, IEnumerable<Period> periods)
    {
        var p = periods?.FirstOrDefault(x => w.Number >= x.FromWeek && w.Number <= x.ToWeek);
        return p != null ? $"Week {w.Number} ({w.Number - p.FromWeek + 1})" : $"Week {w.Number}";
    }

    public static void WriteWeek(IXLWorksheet ws, Week w, IReadOnlyList<Garment> allGarments, bool includeResponsible)
    {
        var main = allGarments.Where(g => g.IsMain && (g.Active || w.Rows.Any(r => r.Count(g.Id) != 0))).ToList();
        int nCols = main.Count;
        int priceCol = 3 + nCols;          // A=name, B=ID/Phone, then garments, then Price
        int notesCol = priceCol + 1;
        string L(int col) => XLHelper.GetColumnLetterFromNumber(col);
        var sum = Calc.Summarize(w, allGarments, includeResponsible);

        ws.Style.Font.FontName = "Liberation Sans";
        ws.Style.Font.FontSize = 10;
        ws.Cell(1, 1).Value = w.Date; ws.Cell(1, 1).Style.NumberFormat.Format = "mm/dd/yy";
        ws.Cell(1, 2).Value = w.HebrewDate;
        ws.Cell(1, notesCol).Value = "Notes";
        ws.Cell(1, notesCol + 3).Value = Hebrew.WithGod; ws.Cell(1, notesCol + 3).Style.Font.Bold = true;

        int row = 2;
        var totalRows = new Dictionary<Section, int>();
        foreach (var section in new[] { Section.Credit, Section.Cash })
        {
            int header = row;
            ws.Cell(row, 1).Value = section == Section.Credit ? "Credit" : "Cash";
            ws.Cell(row, 2).Value = "ID/Phone";
            for (int i = 0; i < nCols; i++) ws.Cell(row, 3 + i).Value = main[i].Name;
            ws.Cell(row, priceCol).Value = "Price";
            ws.Range(row, 1, row, priceCol).Style.Font.Bold = true;
            ws.Range(row, 1, row, priceCol).Style.Fill.BackgroundColor = HeaderFill;
            row++;
            var rows = w.Rows.Where(r => r.Section == section && !r.IsEmpty).OrderBy(r => r.Position).ToList();
            int minRows = section == Section.Credit ? 12 : 9;
            int first = row;
            for (int k = 0; k < Math.Max(minRows, rows.Count); k++, row++)
            {
                for (int i = 0; i < nCols; i++) ws.Cell(row, 3 + i).Value = 0;
                ws.Cell(row, priceCol).Value = 0;
                if (k >= rows.Count) continue;
                var r = rows[k];
                ws.Cell(row, 1).Value = r.Name;
                if (!(r.IdPhone ?? "").StartsWith("0") && long.TryParse(r.IdPhone, out var idn)) ws.Cell(row, 2).Value = idn; else ws.Cell(row, 2).Value = r.IdPhone;
                for (int i = 0; i < nCols; i++) ws.Cell(row, 3 + i).Value = r.Count(main[i].Id);
                ws.Cell(row, priceCol).Value = Calc.Price(r, allGarments);
                var notes = string.Join(" · ", new[] { ExtrasText(r, allGarments), r.Notes }.Where(s => !string.IsNullOrWhiteSpace(s)));
                if (notes.Length > 0) ws.Cell(row, notesCol).Value = notes;
            }
            int last = row - 1;
            ws.Cell(row, 1).Value = "Total";
            for (int c = 3; c <= priceCol; c++) ws.Cell(row, c).FormulaA1 = $"SUM({L(c)}{first}:{L(c)}{last})";
            ws.Range(row, 1, row, priceCol).Style.Font.Bold = true;
            ws.Range(row, 1, row, priceCol).Style.Fill.BackgroundColor = TotalFill;
            ws.Range(header, 1, row, priceCol).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            ws.Range(first, priceCol, row, priceCol).Style.NumberFormat.Format = MoneyFormat;
            ws.Range(first, priceCol, row, priceCol).Style.Font.Bold = true;
            totalRows[section] = row;
            row += 2;
        }

        // אחראי line(s)
        int respFirst = row;
        var resp = w.Rows.Where(r => r.Section == Section.Responsible && !r.IsEmpty).OrderBy(r => r.Position).ToList();
        if (resp.Count == 0) { ws.Cell(row, 2).Value = Hebrew.Responsible; row++; }
        foreach (var r in resp)
        {
            ws.Cell(row, 1).Value = r.Name;
            ws.Cell(row, 2).Value = Hebrew.Responsible;
            for (int i = 0; i < nCols; i++) if (r.Count(main[i].Id) != 0) ws.Cell(row, 3 + i).Value = r.Count(main[i].Id);
            ws.Cell(row, priceCol).Value = Calc.Price(r, allGarments);
            ws.Cell(row, priceCol).Style.NumberFormat.Format = MoneyFormat;
            var notes = string.Join(" · ", new[] { ExtrasText(r, allGarments), r.Notes }.Where(s => !string.IsNullOrWhiteSpace(s)));
            if (notes.Length > 0) ws.Cell(row, notesCol).Value = notes;
            row++;
        }
        int respLast = row - 1;
        row++;

        // Totals / Multiplier / Discrepancy
        int tRow = row, mRow = row + 1;
        ws.Cell(tRow, 2).Value = "Totals";
        ws.Cell(mRow, 2).Value = "Multiplier";
        for (int c = 3; c <= priceCol; c++)
        {
            var f = $"{L(c)}{totalRows[Section.Credit]}+{L(c)}{totalRows[Section.Cash]}";
            if (includeResponsible) f += $"+SUM({L(c)}{respFirst}:{L(c)}{respLast})";
            ws.Cell(tRow, c).FormulaA1 = f;
        }
        for (int i = 0; i < nCols; i++)
            ws.Cell(mRow, 3 + i).FormulaA1 = $"{L(3 + i)}{tRow}*{main[i].PriceCredit.ToString(CultureInfo.InvariantCulture)}";
        ws.Cell(mRow, priceCol).FormulaA1 = $"SUM({L(3)}{mRow}:{L(priceCol - 1)}{mRow})";
        ws.Range(tRow, 2, mRow, priceCol).Style.Font.Bold = true;
        ws.Range(tRow, 3, mRow, priceCol).Style.Fill.BackgroundColor = TotalFill;
        ws.Range(mRow, 3, mRow, priceCol).Style.NumberFormat.Format = MoneyFormat;
        ws.Cell(tRow, priceCol).Style.NumberFormat.Format = MoneyFormat;

        // extras (Tallit etc.) are in Price but not in the Multiplier: that part of the discrepancy is justified
        decimal justified = w.JustifiedDiscrepancy + sum.All.OtherServices;
        ws.Cell(row + 2, priceCol - 1).Value = "Discrepancy";
        ws.Cell(row + 2, priceCol).FormulaA1 = $"{L(priceCol)}{tRow}-{L(priceCol)}{mRow}";
        ws.Cell(row + 3, priceCol - 1).Value = "justified discrepancy";
        if (justified != 0) ws.Cell(row + 3, priceCol).Value = justified;
        if (!string.IsNullOrWhiteSpace(w.JustifiedNote)) ws.Cell(row + 3, notesCol).Value = w.JustifiedNote;
        ws.Cell(row + 4, priceCol - 1).Value = "sum";
        ws.Cell(row + 4, priceCol).FormulaA1 = $"{L(priceCol)}{row + 2}-{L(priceCol)}{row + 3}";
        ws.Range(row + 2, priceCol, row + 4, priceCol).Style.NumberFormat.Format = MoneyFormat;

        // "Our cut" is left off the weekly sheets on purpose: only partners see it, on the Totals sheets and in Books.

        ws.Column(1).Width = 22;
        ws.Column(2).Width = 12;
        for (int i = 0; i < nCols; i++) ws.Column(3 + i).Width = 9;
        ws.Column(priceCol).Width = 13;
        ws.Column(notesCol).Width = 30;
    }

    /// <summary>Writes a "Totals a-b" sheet like Totals Template: a card row and a cash row per week.</summary>
    public static void WriteTotals(IXLWorksheet ws, Period p, IReadOnlyList<Week> weeks, IReadOnlyList<Garment> garments, decimal cutPercent, decimal historicReceived, decimal wePaid, decimal receivedSoFar, PriceBook book = null)
    {
        var main = garments.Where(g => g.IsMain).ToList();
        int nCols = main.Count;
        int weekCol = 3, firstG = 4, priceCol = firstG + nCols, otherCol = priceCol + 1, nameCol = priceCol + 2;
        string L(int col) => XLHelper.GetColumnLetterFromNumber(col);
        ws.Style.Font.FontName = "Liberation Sans";
        ws.Style.Font.FontSize = 10;

        var inPeriod = weeks.Where(w => w.Number >= p.FromWeek && w.Number <= p.ToWeek).OrderBy(w => w.Number).ToList();
        if (inPeriod.Count > 0) { ws.Cell(1, 1).Value = inPeriod.Last().Date; ws.Cell(1, 1).Style.NumberFormat.Format = "mm/dd/yy"; }
        ws.Cell(1, nameCol - 2).Value = "בס״ד";
        ws.Cell(2, weekCol).Value = "Week";
        for (int i = 0; i < nCols; i++) ws.Cell(2, firstG + i).Value = main[i].Name;
        ws.Cell(2, priceCol).Value = "Price";
        ws.Cell(2, otherCol).Value = "Other Services";
        ws.Cell(2, nameCol).Value = "Name";
        ws.Range(2, weekCol, 2, nameCol).Style.Font.Bold = true;
        ws.Range(2, weekCol, 2, nameCol).Style.Fill.BackgroundColor = HeaderFill;

        int row = 3;
        int lastDataRow = Math.Max(18, 2 + inPeriod.Count * 2);
        foreach (var w in inPeriod)
        {
            var s = Calc.Summarize(w, book?.At(w.Date) ?? garments, false);
            foreach (var (sec, t) in new[] { (Section.Credit, s.Credit), (Section.Cash, s.Cash) })
            {
                if (sec == Section.Credit) ws.Cell(row, weekCol).Value = w.Number;
                for (int i = 0; i < nCols; i++) ws.Cell(row, firstG + i).Value = t.Count(main[i].Id);
                ws.Cell(row, priceCol).Value = t.Price;
                decimal other = t.OtherServices + (sec == Section.Credit ? w.JustifiedDiscrepancy : 0);
                if (other != 0) ws.Cell(row, otherCol).Value = other;
                var names = string.Join(", ", garments.Where(g => !g.IsMain && t.Count(g.Id) > 0)
                    .Select(g => t.Count(g.Id) == 1 ? g.HeSingular : $"{t.Count(g.Id)} {g.HeSingular}"));
                if (names.Length > 0) ws.Cell(row, nameCol).Value = names;
                row++;
            }
        }
        int tRow = lastDataRow + 3, mRow = tRow + 1;
        ws.Cell(tRow - 2, weekCol).Value = "Totals Cash";
        ws.Cell(tRow - 1, weekCol).Value = "Totals Card";
        // cash rows are the even offsets, card rows the odd ones (3,5,7.. = card; 4,6,8.. = cash)
        for (int c = firstG; c <= otherCol; c++)
        {
            var cash = string.Join("+", Enumerable.Range(0, inPeriod.Count).Select(k => $"{L(c)}{4 + 2 * k}"));
            var card = string.Join("+", Enumerable.Range(0, inPeriod.Count).Select(k => $"{L(c)}{3 + 2 * k}"));
            ws.Cell(tRow - 2, c).FormulaA1 = inPeriod.Count == 0 ? "0" : cash;
            ws.Cell(tRow - 1, c).FormulaA1 = inPeriod.Count == 0 ? "0" : card;
            ws.Cell(tRow, c).FormulaA1 = $"SUM({L(c)}3:{L(c)}{lastDataRow})";
        }
        ws.Cell(tRow, weekCol).Value = "Totals";
        ws.Cell(mRow, weekCol).Value = "Multiplier";
        for (int i = 0; i < nCols; i++) ws.Cell(mRow, firstG + i).FormulaA1 = $"{L(firstG + i)}{tRow}*{main[i].PriceCredit.ToString(CultureInfo.InvariantCulture)}";
        ws.Cell(mRow, priceCol).FormulaA1 = $"SUM({L(firstG)}{mRow}:{L(priceCol - 1)}{mRow})";
        ws.Cell(mRow + 1, priceCol - 1).Value = "Discrepancy";
        ws.Cell(mRow + 1, priceCol).FormulaA1 = $"{L(priceCol)}{tRow}-{L(priceCol)}{mRow}";
        ws.Cell(mRow + 2, priceCol - 1).Value = "sum";
        ws.Cell(mRow + 2, priceCol).FormulaA1 = $"{L(priceCol)}{mRow + 1}-{L(otherCol)}{tRow}";
        ws.Cell(mRow + 5, priceCol - 1).Value = "To us";
        ws.Cell(mRow + 5, priceCol).FormulaA1 = $"{L(priceCol)}{tRow}*{(cutPercent / 100m).ToString(CultureInfo.InvariantCulture)}";
        ws.Cell(mRow + 6, priceCol - 1).Value = "Recieved";
        if (p.Received.HasValue) ws.Cell(mRow + 6, priceCol).Value = p.Received.Value;
        ws.Range(tRow - 2, weekCol, mRow, otherCol).Style.Font.Bold = true;
        ws.Range(3, priceCol, mRow + 6, otherCol).Style.NumberFormat.Format = MoneyFormat;

        // Historic block
        int hc = nameCol + 2;
        ws.Cell(1, hc).Value = "Historic";
        ws.Cell(2, hc).Value = "Received"; ws.Cell(2, hc + 1).Value = historicReceived;
        ws.Cell(3, hc).Value = "We paid"; ws.Cell(3, hc + 1).Value = wePaid;
        ws.Cell(4, hc).Value = "Profit"; ws.Cell(4, hc + 1).FormulaA1 = $"{L(hc + 1)}2-{L(hc + 1)}3";
        ws.Cell(5, hc).Value = "Gain"; ws.Cell(5, hc + 1).FormulaA1 = $"IF({L(hc + 1)}3=0,0,{L(hc + 1)}2/{L(hc + 1)}3)";
        ws.Cell(7, hc).Value = "Total Gain"; ws.Cell(7, hc + 1).FormulaA1 = $"IF({L(hc + 1)}3=0,0,({L(hc + 1)}2+B2)/{L(hc + 1)}3)";
        // running total of what Best Clean has paid us, up to and including this period
        ws.Cell(2, 1).Value = "Received"; ws.Cell(2, 2).Value = receivedSoFar;
        ws.Range(2, hc + 1, 4, hc + 1).Style.NumberFormat.Format = MoneyFormat;
        ws.Column(weekCol).Width = 13;
        ws.Column(priceCol).Width = 13;
        ws.Column(otherCol).Width = 14;
        ws.Column(nameCol).Width = 16;
        ws.Column(hc).Width = 12;
        ws.Column(hc + 1).Width = 13;
    }

    /// <summary>What goes into an exported workbook. Null lists mean "all".</summary>
    public class WorkbookOptions
    {
        public ISet<long> WeekIds { get; set; }
        public ISet<long> PeriodIds { get; set; }
        public bool Prices { get; set; } = true;
        public bool Customers { get; set; } = true;
        /// <summary>Include the Info 1-3 (card) fields of the customers.</summary>
        public bool CardInfo { get; set; } = true;
    }

    /// <summary>Everything in one workbook (or the parts chosen in options): a Totals sheet per period, a sheet per week, the price list and the customers.</summary>
    public static void ExportWorkbook(Db db, string path, WorkbookOptions options = null)
    {
        options ??= new WorkbookOptions();
        var book = db.PriceBook();
        var garments = book.Garments;
        var weeks = db.AllWeeks();
        var periods = db.Periods();
        // Totals sheets are worked out from every week, so a period is right even when its week sheets are left out.
        var weekSheets = options.WeekIds == null ? weeks : weeks.Where(w => options.WeekIds.Contains(w.Id)).ToList();
        var periodSheets = options.PeriodIds == null ? periods : periods.Where(p => options.PeriodIds.Contains(p.Id)).ToList();
        bool incResp = db.GetBool("include_responsible");
        decimal cut = db.GetDecimal("cut_percent");
        decimal historic = db.GetDecimal("historic_received");
        using var wb = new XLWorkbook();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string Unique(string n)
        {
            n = new string(n.Where(ch => !"[]:*?/\\".Contains(ch)).ToArray());
            if (n.Length > 31) n = n[..31];
            var b = n; int k = 2;
            while (!used.Add(n)) n = $"{b[..Math.Min(b.Length, 27)]} ({k++})";
            return n;
        }
        foreach (var p in periodSheets)
            WriteTotals(wb.Worksheets.Add(Unique(p.Name.StartsWith("Totals") ? p.Name : "Totals " + p.Name)), p, weeks, garments, cut, historic, db.GetDecimal("we_paid"),
                periods.Where(x => x.ToWeek <= p.ToWeek).Sum(x => x.Received ?? 0), book);
        foreach (var w in weekSheets)
            WriteWeek(wb.Worksheets.Add(Unique(SheetName(w, periods))), w, book.At(w.Date), incResp);
        if (options.Prices) WritePrices(wb.Worksheets.Add(Unique("Prices")), garments);
        if (options.Customers) WritePersonalInfo(wb.Worksheets.Add(Unique("Personal Info Main")), db.Customers(), options.CardInfo);
        if (wb.Worksheets.Count == 0) wb.Worksheets.Add("Empty");
        wb.SaveAs(path);
    }

    static void WritePrices(IXLWorksheet ps, IReadOnlyList<Garment> garments)
    {
        ps.Cell(1, 1).Value = "Item"; ps.Cell(1, 2).Value = "Credit price"; ps.Cell(1, 3).Value = "Cash price";
        ps.Cell(1, 4).Value = "Hebrew (1)"; ps.Cell(1, 5).Value = "Hebrew (2+)"; ps.Cell(1, 6).Value = "Main column";
        ps.Range(1, 1, 1, 6).Style.Font.Bold = true;
        int r = 2;
        foreach (var g in garments)
        {
            ps.Cell(r, 1).Value = g.Name; ps.Cell(r, 2).Value = g.PriceCredit; ps.Cell(r, 3).Value = g.PriceCash;
            ps.Cell(r, 4).Value = g.HeSingular; ps.Cell(r, 5).Value = g.HePlural; ps.Cell(r, 6).Value = g.IsMain ? "yes" : "no";
            r++;
        }
        ps.Columns().AdjustToContents();
    }

    /// <summary>Customers in the same layout as "Personal Info Main.csv": row N is customer ID N
    /// (English name, Info 1, Info 2, Info 3, phone, Hebrew name, notes), so gaps in IDs are blank rows.</summary>
    public static void WritePersonalInfo(IXLWorksheet ws, IReadOnlyDictionary<long, Customer> customers, bool cardInfo = true)
    {
        long max = customers.Count == 0 ? 0 : customers.Keys.Max();
        for (long id = 1; id <= max; id++)
        {
            if (!customers.TryGetValue(id, out var c)) continue;
            var v = cardInfo ? new[] { c.NameEn, c.Pay1, c.Pay2, c.Pay3, c.Phone, c.NameHe, c.Notes }
                             : new[] { c.NameEn, "", "", "", c.Phone, c.NameHe, c.Notes };
            for (int k = 0; k < v.Length; k++) if (!string.IsNullOrEmpty(v[k])) ws.Cell((int)id, k + 1).SetValue(v[k]);
        }
        ws.Columns(1, 7).Width = 18;
    }

    /// <summary>Week as CSV in the same layout as "Best Clean Main.csv" (what v3.py read).</summary>
    public static string WeekCsv(Week w, IReadOnlyList<Garment> garments, bool includeResponsible)
    {
        var main = garments.Where(g => g.IsMain).ToList();
        int width = 2 + main.Count + 1 + 4;
        var sb = new StringBuilder();
        void Line(params string[] cells)
        {
            var all = cells.Concat(Enumerable.Repeat("", Math.Max(0, width - cells.Length))).Select(Parse.CsvCell);
            sb.Append(string.Join(",", all)).Append("\r\n");
        }
        string Money(decimal v) => "‎₪ " + v.ToString("#,0.00", CultureInfo.InvariantCulture);
        var s = Calc.Summarize(w, garments, includeResponsible);
        var head = new List<string> { w.Date.ToString("M/d/yy", CultureInfo.InvariantCulture), w.HebrewDate };
        while (head.Count < 3 + main.Count) head.Add("");   // "Notes" sits just right of Price
        head.AddRange(new[] { "Notes", "", "", Hebrew.WithGod });
        Line(head.ToArray());
        foreach (var section in new[] { Section.Credit, Section.Cash })
        {
            Line(new[] { section == Section.Credit ? "Credit" : "Cash", "ID/Phone" }.Concat(main.Select(g => g.Name)).Append("Price").ToArray());
            var rows = w.Rows.Where(r => r.Section == section && !r.IsEmpty).OrderBy(r => r.Position).ToList();
            foreach (var r in rows)
            {
                var notes = string.Join(" · ", new[] { ExtrasText(r, garments), r.Notes }.Where(x => !string.IsNullOrWhiteSpace(x)));
                Line(new[] { r.Name, r.IdPhone }.Concat(main.Select(g => r.Count(g.Id).ToString())).Append(Money(Calc.Price(r, garments))).Append(notes).ToArray());
            }
            var t = s.For(section);
            Line(new[] { "Total", "" }.Concat(main.Select(g => t.Count(g.Id).ToString())).Append(Money(t.Price)).ToArray());
            Line();
        }
        foreach (var r in w.Rows.Where(r => r.Section == Section.Responsible && !r.IsEmpty))
            Line(new[] { r.Name, Hebrew.Responsible }.Concat(main.Select(g => r.Count(g.Id) == 0 ? "" : r.Count(g.Id).ToString())).Append(Money(Calc.Price(r, garments))).Append(r.Notes).ToArray());
        Line();
        Line(new[] { "", "Totals" }.Concat(main.Select(g => s.All.Count(g.Id).ToString())).Append(Money(s.All.Price)).ToArray());
        var mainMult = main.Sum(g => s.All.MultiplierFor(g.Id));
        Line(new[] { "", "Multiplier" }.Concat(main.Select(g => Money(s.All.MultiplierFor(g.Id)))).Append(Money(mainMult)).ToArray());
        var pad = Enumerable.Repeat("", main.Count).ToArray();
        decimal disc = s.All.Price - mainMult, just = w.JustifiedDiscrepancy + s.All.OtherServices;
        Line(pad.Append("Discrepancy").Append(Money(disc)).ToArray());
        Line(pad.Append("justified discrepancy").Append(just == 0 ? "" : Money(just)).ToArray());
        Line(pad.Append("sum").Append(Money(disc - just)).ToArray());
        Line();
        Line("", "", "Total");
        Line("", "", Money(s.Total));
        return sb.ToString();
    }
}
