using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// Import and export of everything in one multi-sheet Excel workbook, the same layout as "Best Clean Main.xlsx":
/// a sheet per week, a Totals sheet per period, the price list and "Personal Info Main" (customers).
/// Used from the sheet's Export menu, Books, Customers and Settings so it works the same everywhere.
/// </summary>
public static class WorkbookIO
{
    public static void Export(IWin32Window owner)
    {
        if (Ask.Show(owner, "The workbook has every week, the Totals sheets (with our cut), the price list and the customer list, " +
                "including the Info 1-3 fields as plain text. Keep the file somewhere safe.\n\nContinue?",
                "Export everything", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
        using var dlg = new SaveFileDialog { Filter = "Excel workbook|*.xlsx", FileName = $"Best Clean Main {DateTime.Today:yyyy-MM-dd}.xlsx" };
        if (dlg.ShowDialog(owner) != DialogResult.OK) return;
        try
        {
            SheetExport.ExportWorkbook(App.Db, dlg.FileName);
            Toast.Show(owner as Form ?? Form.ActiveForm, "Workbook exported: weeks, totals, prices and customers");
        }
        catch (IOException ex) { Ask.Show(owner, "Could not save. Is the file open in Excel?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    /// <summary>Reads a workbook (or a week CSV), shows what it found, and saves it after a yes. Returns true if anything was imported.</summary>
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

        var lines = new List<string>();
        if (res.Weeks.Count > 0)
            lines.Add($"• {res.Weeks.Count} week{(res.Weeks.Count == 1 ? "" : "s")} ({res.Weeks.Min(w => w.Date):d MMM yyyy} to {res.Weeks.Max(w => w.Date):d MMM yyyy})");
        if (res.Periods.Count > 0) lines.Add($"• {res.Periods.Count} Totals sheet{(res.Periods.Count == 1 ? "" : "s")}");
        if (res.Customers.Count > 0) lines.Add($"• {N(res.Customers.Count, "customer")}");
        if (res.Prices.Count > 0) lines.Add($"• the price list ({res.Prices.Count} items)");
        var msg = "Found:\n" + string.Join("\n", lines) + "\n\nWeeks and Totals already in the app are skipped (a blank week with the same date is replaced). Prices update the items with the same name.";
        if (res.Messages.Count > 0) msg += "\n\nNotes:\n" + string.Join("\n", res.Messages.Take(8));

        bool replace = false;
        int clash = res.Customers.Count(c => App.Customers.ContainsKey(c.Id));
        if (clash > 0)
        {
            var r = Ask.Show(owner, msg + $"\n\n{clash} customer IDs are already in the app.\nYes = replace them with the file. No = keep the app's, add only new IDs.",
                "Import", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            replace = r == DialogResult.Yes;
        }
        else if (Ask.Show(owner, msg + "\n\nImport now?", "Import", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return false;

        var (weeks, periods, skipped) = SheetImport.SaveInto(App.Db, res, replace, out int customers, out int prices);
        App.Reload();
        var done = new List<string>();
        if (res.Weeks.Count > 0) done.Add(N(weeks, "week"));
        if (res.Periods.Count > 0) done.Add($"{periods} Totals sheet{(periods == 1 ? "" : "s")}");
        if (res.Customers.Count > 0) done.Add(N(customers, "customer"));
        if (res.Prices.Count > 0) done.Add(N(prices, "price change"));
        Ask.Show(owner, "Imported " + string.Join(", ", done) + "." + (skipped.Count > 0 ? "\n\nSkipped:\n" + string.Join("\n", skipped.Take(12)) + (skipped.Count > 12 ? $"\n…and {skipped.Count - 12} more" : "") : ""),
            "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return true;
    }

    static string N(int n, string word) => $"{n} {word}{(n == 1 ? "" : "s")}";
}
