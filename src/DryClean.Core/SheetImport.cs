using System.Globalization;
using System.Text.RegularExpressions;
using ClosedXML.Excel;

namespace DryClean.Core;

/// <summary>Reads the shop's existing Excel workbook / CSV export (Week sheets and Totals sheets).</summary>
public static class SheetImport
{
    public class Result
    {
        public List<Week> Weeks { get; } = new();
        public List<Period> Periods { get; } = new();
        public List<string> Messages { get; } = new();
        /// <summary>The "Historic" block of the Totals sheets (Received / We paid), if found.</summary>
        public decimal? HistoricReceived { get; set; }
        public decimal? WePaid { get; set; }
    }

    /// <summary>Parses a .xlsx workbook or a .csv export. Nothing is saved; see <see cref="SaveInto"/>.</summary>
    public static Result Read(string path, IReadOnlyList<Garment> garments, decimal cutPercent)
    {
        var res = new Result();
        if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var lines = File.ReadAllLines(path, System.Text.Encoding.UTF8);
            var grid = lines.Select(l => Parse.CsvLine(l.TrimStart('﻿')).ToArray()).ToList();
            var w = ParseWeek(grid, System.IO.Path.GetFileNameWithoutExtension(path), garments, cutPercent, res.Messages);
            if (w != null) res.Weeks.Add(w);
            return res;
        }

        using var wb = new XLWorkbook(path);
        foreach (var ws in wb.Worksheets)
        {
            var title = ws.Name.Trim();
            if (title.Contains("Template", StringComparison.OrdinalIgnoreCase)) continue;
            var grid = ReadGrid(ws);
            if (title.StartsWith("Totals", StringComparison.OrdinalIgnoreCase))
            {
                var p = ParsePeriod(grid, title);
                if (p != null) res.Periods.Add(p);
                ReadHistoric(grid, res);
                continue;
            }
            if (!grid.Any(r => Cell(r, 0).Equals("Credit", StringComparison.OrdinalIgnoreCase))) continue; // not a week sheet (e.g. Prices)
            var w = ParseWeek(grid, title, garments, cutPercent, res.Messages);
            if (w != null) res.Weeks.Add(w);
        }
        return res;
    }

    static List<string[]> ReadGrid(IXLWorksheet ws)
    {
        var used = ws.RangeUsed();
        var rows = new List<string[]>();
        if (used == null) return rows;
        int lastRow = used.LastRow().RowNumber(), lastCol = Math.Max(14, used.LastColumn().ColumnNumber());
        for (int r = 1; r <= lastRow; r++)
        {
            var arr = new string[lastCol];
            for (int c = 1; c <= lastCol; c++) arr[c - 1] = CellText(ws.Cell(r, c));
            rows.Add(arr);
        }
        return rows;
    }

    static string CellText(IXLCell cell)
    {
        XLCellValue v;
        try { v = cell.HasFormula ? cell.CachedValue : cell.Value; }
        catch { return ""; }
        return v.Type switch
        {
            XLDataType.Blank => "",
            XLDataType.Number => v.GetNumber().ToString(CultureInfo.InvariantCulture),
            XLDataType.DateTime => "date:" + v.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            XLDataType.Boolean => v.GetBoolean() ? "TRUE" : "FALSE",
            XLDataType.Text => v.GetText(),
            _ => v.ToString(),
        };
    }

    static string Cell(string[] row, int i) => row != null && i < row.Length ? (row[i] ?? "").Trim() : "";

    static DateTime? ParseDate(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (s.StartsWith("date:")) return DateTime.ParseExact(s[5..], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        string[] fmts = { "M/d/yy", "M/d/yyyy", "MM/dd/yy", "MM/dd/yyyy", "yyyy-MM-dd", "M-d-yy" };
        if (DateTime.TryParseExact(s, fmts, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) return d;
        // Excel serial number
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial > 20000 && serial < 80000)
            return DateTime.FromOADate(serial);
        return null;
    }

    /// <summary>Parses one Week sheet laid out like the Week Template.</summary>
    public static Week ParseWeek(List<string[]> grid, string title, IReadOnlyList<Garment> garments, decimal cutPercent, List<string> messages)
    {
        var date = grid.Count > 0 ? ParseDate(Cell(grid[0], 0)) ?? ParseDate(Cell(grid[0], 1)) : null;
        if (date == null) { messages.Add($"{title}: no date in the first cell, skipped."); return null; }
        var w = new Week { Date = date.Value.Date, HebrewDate = HebrewDates.Format(date.Value), CutPercent = cutPercent };
        var m = Regex.Match(title, @"Week\s*(\d+)", RegexOptions.IgnoreCase);
        if (m.Success) w.Number = int.Parse(m.Groups[1].Value);

        Dictionary<int, Garment> colMap = null;
        int priceCol = -1;

        Dictionary<int, Garment> MapHeader(string[] header, out int price)
        {
            var map = new Dictionary<int, Garment>();
            price = -1;
            for (int c = 2; c < header.Length; c++)
            {
                var h = Cell(header, c);
                if (h.Length == 0) continue;
                if (h.Equals("Price", StringComparison.OrdinalIgnoreCase)) { price = c; break; }
                var g = garments.FirstOrDefault(x => x.Name.Equals(h, StringComparison.OrdinalIgnoreCase))
                        ?? garments.FirstOrDefault(x => x.Name.TrimEnd('s').Equals(h.TrimEnd('s'), StringComparison.OrdinalIgnoreCase));
                if (g != null) map[c] = g;
                else messages.Add($"{title}: column \"{h}\" is not in the price list, ignored.");
            }
            return map;
        }

        OrderRow ReadRow(string[] r, Section s, int pos)
        {
            var row = new OrderRow { Section = s, Position = pos, Name = Cell(r, 0), IdPhone = s == Section.Responsible ? "" : Cell(r, 1) };
            if (row.IdPhone.EndsWith(".0")) row.IdPhone = row.IdPhone[..^2];
            foreach (var kv in colMap)
            {
                int n = Parse.Int(Cell(r, kv.Key));
                if (n != 0) row.Counts[kv.Value.Id] = n;
            }
            var notes = new List<string>();
            for (int c = priceCol + 1; c < r.Length; c++)
            {
                var t = Cell(r, c);
                if (t.Length > 0 && t != "0" && t != Hebrew.WithGod) notes.Add(t);
            }
            row.Notes = string.Join(" · ", notes);
            var price = Parse.Money(Cell(r, priceCol)) ?? 0;
            var calc = Calc.Calculated(row, garments);
            row.PriceOverride = price == calc ? null : price;
            return row;
        }

        for (int i = 0; i < grid.Count; i++)
        {
            var first = Cell(grid[i], 0);
            Section? sec = first.Equals("Credit", StringComparison.OrdinalIgnoreCase) ? Section.Credit
                         : first.Equals("Cash", StringComparison.OrdinalIgnoreCase) ? Section.Cash : null;
            if (sec != null)
            {
                colMap = MapHeader(grid[i], out priceCol);
                if (priceCol < 0) { messages.Add($"{title}: {sec} table has no Price column, skipped."); continue; }
                int pos = 0;
                for (i = i + 1; i < grid.Count; i++)
                {
                    if (Cell(grid[i], 0).Equals("Total", StringComparison.OrdinalIgnoreCase)) break;
                    var row = ReadRow(grid[i], sec.Value, pos);
                    if (row.IsEmpty) continue;
                    pos++;
                    w.Rows.Add(row);
                }
                continue;
            }
            if (Cell(grid[i], 1) == Hebrew.Responsible && colMap != null)
            {
                var row = ReadRow(grid[i], Section.Responsible, 0);
                if (!row.IsEmpty) w.Rows.Add(row);
                continue;
            }
            for (int c = 0; c + 1 < grid[i].Length; c++)
                if (Cell(grid[i], c).Equals("justified discrepancy", StringComparison.OrdinalIgnoreCase))
                    w.JustifiedDiscrepancy = Parse.Money(Cell(grid[i], c + 1)) ?? 0;
        }
        if (colMap == null) { messages.Add($"{title}: no Credit table found, skipped."); return null; }
        return w;
    }

    /// <summary>Parses a "Totals a-b" sheet: which weeks it covers and what was received.</summary>
    public static Period ParsePeriod(List<string[]> grid, string title)
    {
        var m = Regex.Match(title, @"(\d+)\s*-\s*(\d+)");
        if (!m.Success) return null;
        var p = new Period { Name = title, FromWeek = int.Parse(m.Groups[1].Value), ToWeek = int.Parse(m.Groups[2].Value) };
        // "Recieved" sits right under "To us" (the Historic block further right also says "Received": not this one)
        for (int i = 0; i + 1 < grid.Count; i++)
            for (int c = 0; c + 1 < grid[i].Length; c++)
            {
                if (!Cell(grid[i], c).Equals("To us", StringComparison.OrdinalIgnoreCase)) continue;
                var label = Cell(grid[i + 1], c);
                if (label.Equals("Recieved", StringComparison.OrdinalIgnoreCase) || label.Equals("Received", StringComparison.OrdinalIgnoreCase))
                    p.Received = Parse.Money(Cell(grid[i + 1], c + 1));
            }
        return p;
    }

    static void ReadHistoric(List<string[]> grid, Result res)
    {
        for (int i = 0; i < grid.Count; i++)
            for (int c = 0; c < grid[i].Length; c++)
            {
                if (!Cell(grid[i], c).Equals("Historic", StringComparison.OrdinalIgnoreCase)) continue;
                for (int k = i + 1; k < Math.Min(grid.Count, i + 8); k++)
                {
                    var label = Cell(grid[k], c);
                    var v = Parse.Money(Cell(grid[k], c + 1));
                    if (v == null) continue;
                    if (label.Equals("Received", StringComparison.OrdinalIgnoreCase)) res.HistoricReceived = v;
                    if (label.Equals("We paid", StringComparison.OrdinalIgnoreCase)) res.WePaid = v;
                }
                return;
            }
    }

    /// <summary>Saves what was read, skipping weeks whose date is already in the app.</summary>
    public static (int weeks, int periods, List<string> skipped) SaveInto(Db db, Result res)
    {
        var existing = db.WeekList();
        var skipped = new List<string>();
        int weeks = 0, periods = 0;
        foreach (var w in res.Weeks.OrderBy(x => x.Date))
        {
            if (existing.Any(e => e.Date == w.Date)) { skipped.Add($"Week of {w.Date:d MMM yyyy} is already in the app."); continue; }
            if (w.Number == 0 || existing.Any(e => e.Number == w.Number)) w.Number = db.NextWeekNumber();
            db.SaveWholeWeek(w);
            existing.Add(new Db.WeekInfo { Id = w.Id, Number = w.Number, Date = w.Date });
            weeks++;
        }
        var have = db.Periods();
        foreach (var p in res.Periods.OrderBy(x => x.FromWeek).ThenBy(x => x.ToWeek))
        {
            if (have.Any(h => h.Name == p.Name || (h.FromWeek == p.FromWeek && h.ToWeek == p.ToWeek))) { skipped.Add($"{p.Name} is already in the app."); continue; }
            // "Totals 8-12" then "Totals 12-16": week 12 belongs to the first one, so the second starts at 13
            foreach (var h in have.Where(h => h.FromWeek <= p.FromWeek && h.ToWeek >= p.FromWeek))
                p.FromWeek = Math.Max(p.FromWeek, h.ToWeek + 1);
            if (p.FromWeek > p.ToWeek) { skipped.Add($"{p.Name} overlaps weeks already settled."); continue; }
            db.SavePeriod(p);
            have.Add(p);
            periods++;
        }
        if (res.HistoricReceived.HasValue && db.GetDecimal("historic_received") == 0) db.Set("historic_received", res.HistoricReceived.Value.ToString(CultureInfo.InvariantCulture));
        if (res.WePaid.HasValue && db.GetDecimal("we_paid") == 0) db.Set("we_paid", res.WePaid.Value.ToString(CultureInfo.InvariantCulture));
        return (weeks, periods, skipped);
    }
}
