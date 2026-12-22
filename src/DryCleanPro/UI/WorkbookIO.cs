using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// Import and export as one multi-sheet Excel workbook, the same layout as "Best Clean Main.xlsx":
/// a sheet per week, a Totals sheet per period, the price list and "Personal Info Main" (customers).
/// Both ask what to include first (which weeks, which Totals, prices, customers, card info).
/// Used from the sheet's Export menu, Books, Customers and Settings so it works the same everywhere.
/// </summary>
public static class WorkbookIO
{
    public static void Export(IWin32Window owner)
    {
        var weeks = App.Db.WeekList().Select(w => new DataChooser.Item
        {
            Text = $"Week {w.Number}", Detail = w.Date.ToString("ddd d MMM yyyy"), Checked = true, Tag = w.Id,
        }).ToList();
        var periods = App.Db.Periods().OrderByDescending(p => p.ToWeek).Select(p => new DataChooser.Item
        {
            Text = p.Name, Detail = $"weeks {p.FromWeek} to {p.ToWeek}", Checked = true, Tag = p.Id,
        }).ToList();
        var prices = new DataChooser.Option { Text = "Price list", Hint = "Items, Hebrew tag words and prices.", Checked = true };
        var customers = new DataChooser.Option { Text = "Customers (Personal Info Main)", Hint = "IDs, names and phones.", Checked = true, Enabled = App.Customers.Count > 0 };
        var card = new DataChooser.Option { Text = "Include card info (Info 1-3)", Hint = "Written as plain text in the file. Needs the card info password.", Checked = false };
        var lists = new List<(string, string, List<DataChooser.Item>)> { ("Weeks", "weeks", weeks) };
        if (periods.Count > 0) lists.Add(("Totals sheets", "sheets", periods));
        using var f = new DataChooser("Export to Excel", "Choose what goes into the workbook. Totals sheets show our cut, so keep the file with the partners.",
            "Export…", "export", lists, new[] { prices, customers, card });
        f.BeforeOk = () =>
        {
            bool any = weeks.Any(i => i.Checked) || periods.Any(i => i.Checked) || prices.Checked || customers.Checked;
            if (!any) { Ask.Show(f, "Nothing is chosen. Tick at least one week, Totals sheet, the price list or the customers.", "Export", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; }
            if (customers.Checked && card.Checked && !Security.UnlockCard(f, "The file will have the card info (Info 1-3). Enter the card info password.")) return false;
            return true;
        };
        if (f.ShowDialog(owner) != DialogResult.OK) return;

        var options = new SheetExport.WorkbookOptions
        {
            WeekIds = weeks.Where(i => i.Checked).Select(i => (long)i.Tag).ToHashSet(),
            PeriodIds = periods.Where(i => i.Checked).Select(i => (long)i.Tag).ToHashSet(),
            Prices = prices.Checked,
            Customers = customers.Checked && customers.Enabled,
            CardInfo = card.Checked,
        };
        int nw = options.WeekIds.Count;
        var name = nw == weeks.Count && options.PeriodIds.Count == periods.Count ? "Best Clean Main" : "Best Clean export";
        using var dlg = new SaveFileDialog { Filter = "Excel workbook|*.xlsx", FileName = $"{name} {DateTime.Today:yyyy-MM-dd}.xlsx" };
        if (dlg.ShowDialog(owner) != DialogResult.OK) return;
        try
        {
            SheetExport.ExportWorkbook(App.Db, dlg.FileName, options);
            var parts = new List<string>();
            if (nw > 0) parts.Add(N(nw, "week"));
            if (options.PeriodIds.Count > 0) parts.Add($"{options.PeriodIds.Count} Totals sheet{(options.PeriodIds.Count == 1 ? "" : "s")}");
            if (options.Prices) parts.Add("prices");
            if (options.Customers) parts.Add(options.CardInfo ? "customers with card info" : "customers");
            Toast.Show(owner as Form ?? Form.ActiveForm, "Exported " + string.Join(", ", parts));
        }
        catch (IOException ex) { Ask.Show(owner, "Could not save. Is the file open in Excel?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    /// <summary>Reads a workbook (or a week CSV), lets you choose what to bring in, and saves it. Returns true if anything was imported.</summary>
    public static bool Import(IWin32Window owner)
    {
        using var dlg = new OpenFileDialog { Filter = "Excel or CSV|*.xlsx;*.csv|All files|*.*", Title = "Choose your Best Clean workbook or a week CSV" };
        if (dlg.ShowDialog(owner) != DialogResult.OK) return false;
        SheetImport.Result res;
        try { res = SheetImport.Read(dlg.FileName, App.Garments, App.Db.GetDecimal("cut_percent")); }
        catch (Exception ex)
        {
            Ask.Show(owner, "Could not read that file. If it is open in Excel, close it and try again.\n\n" + ex.Message, "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        if (res.Weeks.Count == 0 && res.Periods.Count == 0 && res.Customers.Count == 0 && res.Prices.Count == 0)
        {
            Ask.Show(owner, "Nothing to import was found in that file. It needs week sheets (with a Credit section), Totals sheets, a Prices sheet or a Personal Info sheet.",
                "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        // weeks the app already has with orders in them are skipped on import, so they start unticked and say so
        var have = App.Db.WeekList();
        bool InApp(Week w) => have.Any(h => h.Date == w.Date && App.Db.GetWeek(h.Id).Rows.Any(r => r.Section != Section.Responsible && !r.IsEmpty));
        var weeks = res.Weeks.OrderByDescending(w => w.Date).Select(w =>
        {
            bool dup = InApp(w);
            return new DataChooser.Item { Text = w.Number > 0 ? $"Week {w.Number}" : "Week", Detail = dup ? $"{w.Date:d MMM yyyy} · already in the app" : w.Date.ToString("ddd d MMM yyyy"), Checked = !dup, Dim = dup, Tag = w };
        }).ToList();
        var havePeriods = App.Db.Periods();
        var periods = res.Periods.Select(p =>
        {
            bool dup = havePeriods.Any(h => h.Name == p.Name || (h.FromWeek == p.FromWeek && h.ToWeek == p.ToWeek));
            return new DataChooser.Item { Text = p.Name, Detail = dup ? "already in the app" : $"weeks {p.FromWeek} to {p.ToWeek}", Checked = !dup, Dim = dup, Tag = p };
        }).ToList();

        var options = new List<DataChooser.Option>();
        DataChooser.Option prices = null, customers = null, replace = null;
        if (res.Prices.Count > 0)
            options.Add(prices = new DataChooser.Option { Text = $"Price list ({res.Prices.Count} items)", Hint = "Updates the prices and Hebrew words of items with the same name.", Checked = true });
        int clash = res.Customers.Count(c => App.Customers.ContainsKey(c.Id));
        if (res.Customers.Count > 0)
        {
            options.Add(customers = new DataChooser.Option { Text = $"Customers ({res.Customers.Count})", Hint = clash > 0 ? $"New IDs are added. {clash} of these IDs are already in the app." : "All of them are new IDs.", Checked = true });
            if (clash > 0)
                options.Add(replace = new DataChooser.Option { Text = $"Replace the {clash} customers already in the app", Hint = "Off: the app keeps its own details for those IDs. Card info in the app is kept if the file has none.", Checked = false });
        }

        var lists = new List<(string, string, List<DataChooser.Item>)>();
        if (weeks.Count > 0) lists.Add(("Weeks", "weeks", weeks));
        if (periods.Count > 0) lists.Add(("Totals sheets", "sheets", periods));
        var sub = $"Found in {Path.GetFileName(dlg.FileName)}. Tick what to bring in." + (res.Messages.Count > 0 ? $" {N(res.Messages.Count, "note")} about the file are shown after." : "");
        using var f = new DataChooser("Import", sub, "Import", "import", lists, options);
        f.BeforeOk = () =>
        {
            bool any = weeks.Any(i => i.Checked) || periods.Any(i => i.Checked) || (prices?.Checked ?? false) || (customers?.Checked ?? false);
            if (!any) { Ask.Show(f, "Nothing is chosen.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; }
            return true;
        };
        if (f.ShowDialog(owner) != DialogResult.OK) return false;

        // keep only what was ticked
        var keepWeeks = weeks.Where(i => i.Checked).Select(i => (Week)i.Tag).ToHashSet();
        res.Weeks.RemoveAll(w => !keepWeeks.Contains(w));
        var keepPeriods = periods.Where(i => i.Checked).Select(i => (Period)i.Tag).ToHashSet();
        res.Periods.RemoveAll(p => !keepPeriods.Contains(p));
        if (res.Periods.Count == 0) { res.HistoricReceived = null; res.WePaid = null; }
        if (prices is { Checked: false }) res.Prices.Clear();
        if (customers is { Checked: false }) res.Customers.Clear();

        // lines whose typed price is higher than their items, where the notes say what's missing: Raf ticks the right ones
        IReadOnlyList<Garment> PricesOf(Week w) => App.Prices.At(w.Date);
        var fixes = NoteFixes.Find(res.Weeks, PricesOf);
        int fixedLines = 0;
        if (fixes.Count > 0)
        {
            using var nf = new NoteFixDialog(fixes, NoteFixes.Unexplained(res.Weeks, PricesOf, fixes), PricesOf);
            if (nf.ShowDialog(owner) != DialogResult.OK) return false;
            foreach (var fx in nf.Ticked) { NoteFixes.Apply(fx); fixedLines++; }
        }

        var (nWeeks, nPeriods, skipped) = SheetImport.SaveInto(App.Db, res, replace?.Checked ?? false, out int nCustomers, out int nPrices);
        App.Reload();
        var done = new List<string>();
        if (res.Weeks.Count > 0) done.Add(N(nWeeks, "week"));
        if (res.Periods.Count > 0) done.Add($"{nPeriods} Totals sheet{(nPeriods == 1 ? "" : "s")}");
        if (res.Customers.Count > 0) done.Add(N(nCustomers, "customer"));
        if (res.Prices.Count > 0) done.Add(N(nPrices, "price change"));
        if (fixedLines > 0) done.Add($"{N(fixedLines, "line")} fixed from the notes");
        var msg = "Imported " + (done.Count > 0 ? string.Join(", ", done) : "nothing") + ".";
        if (skipped.Count > 0) msg += "\n\nSkipped:\n" + string.Join("\n", skipped.Take(12)) + (skipped.Count > 12 ? $"\n…and {skipped.Count - 12} more" : "");
        if (res.Messages.Count > 0) msg += "\n\nNotes about the file:\n" + string.Join("\n", res.Messages.Take(8));
        Ask.Show(owner, msg, "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return true;
    }

    static string N(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";
}
