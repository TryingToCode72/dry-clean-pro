using System.Globalization;
using DryClean.Core;
using DryCleanPro.Printing;

namespace DryCleanPro.UI;

/// <summary>Bookkeeping: every week's totals, settlement periods ("Totals 12-16") and the Historic figures.</summary>
public class BooksPage : Page
{
    readonly MainForm _main;
    readonly StatTile _tTaken, _tCut, _tReceived, _tOwed;
    readonly DataGridView _weeks, _periods;
    readonly NumericUpDown _historic, _paid;
    readonly Label _profit, _gain, _totalGain;
    List<Week> _allWeeks = new();
    List<Period> _allPeriods = new();
    bool _binding;
    public override string Title => "Books";
    public override string Subtitle => "Weeks, settlement periods and what is still owed";

    public BooksPage(MainForm main)
    {
        _main = main;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, BackColor = Theme.Bg };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 126));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);

        var tiles = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, Margin = new Padding(0), BackColor = Theme.Bg };
        for (int i = 0; i < 4; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 440));
        _tTaken = new StatTile("Taken in (all weeks)", Theme.Accent);
        _tCut = new StatTile("Our cut (all weeks)", Theme.Success);
        _tReceived = new StatTile("Received from Best Clean", Theme.Warning);
        _tOwed = new StatTile("Cut not yet received", Theme.Danger);
        int k = 0;
        foreach (var t in new[] { _tTaken, _tCut, _tReceived, _tOwed }) { t.Dock = DockStyle.Fill; t.Margin = new Padding(0, 0, 12, 14); tiles.Controls.Add(t, k++, 0); }

        var hist = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14), Padding = new Padding(16, 10, 16, 8) };
        var hLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 3, BackColor = Color.White };
        hLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
        hLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        hLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _historic = Money(); _paid = Money();
        _profit = Theme.Label("", Theme.BodyBold); _gain = Theme.Label("", Theme.BodyBold); _totalGain = Theme.Label("", Theme.BodyBold);
        hLayout.Controls.Add(Theme.Label("Historic received", Theme.Small, Theme.Muted), 0, 0); hLayout.Controls.Add(Theme.Box(_historic, 120), 1, 0);
        hLayout.Controls.Add(Theme.Label("We paid", Theme.Small, Theme.Muted), 0, 1); hLayout.Controls.Add(Theme.Box(_paid, 120), 1, 1);
        hLayout.Controls.Add(Theme.Label("Profit", Theme.Small, Theme.Muted), 2, 0); hLayout.Controls.Add(_profit, 3, 0);
        hLayout.Controls.Add(Theme.Label("Gain", Theme.Small, Theme.Muted), 2, 1); hLayout.Controls.Add(_gain, 3, 1);
        hLayout.Controls.Add(Theme.Label("Total gain", Theme.Small, Theme.Muted), 2, 2); hLayout.Controls.Add(_totalGain, 3, 2);
        for (int r = 0; r < 3; r++) hLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 33.34f));
        foreach (Control c in hLayout.Controls) { c.Anchor = AnchorStyles.Left; c.Margin = new Padding(0, 0, 10, 0); }
        hist.Controls.Add(hLayout);
        tiles.Controls.Add(hist, 4, 0);
        root.Controls.Add(tiles, 0, 0);
        _historic.ValueChanged += (s, e) => { if (!_binding) { App.Db.Set("historic_received", _historic.Value.ToString(CultureInfo.InvariantCulture)); UpdateHistoric(); } };
        _paid.ValueChanged += (s, e) => { if (!_binding) { App.Db.Set("we_paid", _paid.Value.ToString(CultureInfo.InvariantCulture)); UpdateHistoric(); } };

        var lists = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0), BackColor = Theme.Bg };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        root.Controls.Add(lists, 0, 1);

        _periods = MakeGrid();
        foreach (var (n, h, w) in new[] { ("Name", "PERIOD", 22), ("Weeks", "WEEKS", 12), ("Total", "TOTAL", 17), ("ToUs", "TO US", 16), ("Received", "RECEIVED ✎", 17), ("Diff", "DIFFERENCE", 16) })
            _periods.Columns.Add(new DataGridViewTextBoxColumn { Name = n, HeaderText = h, FillWeight = w, ReadOnly = n != "Received" && n != "Name" });
        foreach (var n in new[] { "Total", "ToUs", "Received", "Diff" }) _periods.Columns[n].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _periods.Columns["Received"].DefaultCellStyle.BackColor = Color.FromArgb(255, 251, 235);
        _periods.ReadOnly = false;
        _periods.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        _periods.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _periods.CellEndEdit += (s, e) => PeriodEdited(e.RowIndex, e.ColumnIndex);
        _periods.SelectionChanged += (s, e) => HighlightWeeks();
        lists.Controls.Add(Card("Settlement periods", "Like your Totals sheets. Type what Best Clean paid in RECEIVED.", _periods, new Padding(0, 0, 12, 0),
            Theme.Primary("+ New period", (s, e) => NewPeriod()),
            Theme.Secondary("Print statement", (s, e) => PrintPeriod()),
            Theme.DangerButton("Delete", (s, e) => DeletePeriod())), 0, 0);

        _weeks = MakeGrid();
        foreach (var (n, h, w) in new[] { ("No", "WEEK", 8), ("Date", "DATE", 14), ("Credit", "CREDIT", 13), ("Cash", "CASH", 12), ("Total", "TOTAL", 13), ("Cut", "OUR CUT", 12), ("Pcs", "PIECES", 9), ("Sum", "UNEXPLAINED", 12), ("Period", "PERIOD", 12) })
            _weeks.Columns.Add(new DataGridViewTextBoxColumn { Name = n, HeaderText = h, FillWeight = w });
        foreach (var n in new[] { "Credit", "Cash", "Total", "Cut", "Pcs", "Sum" }) _weeks.Columns[n].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _weeks.ReadOnly = true;
        _weeks.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) _main.OpenWeek(_allWeeks[e.RowIndex].Id); };
        lists.Controls.Add(Card("Weeks", "Double-click a week to open its sheet.", _weeks, new Padding(0),
            Theme.Secondary("Open week", (s, e) => { if (_weeks.CurrentRow != null) _main.OpenWeek(_allWeeks[_weeks.CurrentRow.Index].Id); }),
            Theme.Secondary("Import from Excel / CSV…", (s, e) => Import()),
            Theme.Primary("Export all to Excel…", (s, e) => ExportAll())), 1, 0);
    }

    static NumericUpDown Money() => new()
    {
        DecimalPlaces = 2, Maximum = 100_000_000, Minimum = 0, Width = 110, TextAlign = HorizontalAlignment.Right, ThousandsSeparator = true, Font = Theme.Body,
    };

    static DataGridView MakeGrid()
    {
        var g = new DataGridView { Dock = DockStyle.Fill };
        Theme.StyleGrid(g);
        g.RowTemplate.Height = 34;
        g.DataError += (s, e) => e.ThrowException = false;
        return g;
    }

    static Control Card(string title, string sub, Control grid, Padding margin, params FlatButton[] buttons)
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Margin = margin, Padding = new Padding(6, 64, 7, 12) };
        var t = Theme.Label(title, Theme.H2); t.Location = new Point(18, 10);
        var s = Theme.Label(sub, Theme.Small, Theme.Muted); s.Location = new Point(19, 36);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, Padding = new Padding(14, 10, 0, 0), BackColor = Color.White, WrapContents = false };
        foreach (var b in buttons) { b.Height = 36; bar.Controls.Add(b); }
        card.Controls.Add(grid);
        card.Controls.Add(bar);
        card.Controls.Add(t); card.Controls.Add(s);
        return card;
    }

    public override void OnShown()
    {
        _allWeeks = App.Db.AllWeeks().OrderByDescending(w => w.Number).ThenByDescending(w => w.Date).ToList();
        _allPeriods = App.Db.Periods();
        var g = App.Garments;
        bool inc = App.Db.GetBool("include_responsible");

        _weeks.Rows.Clear();
        decimal taken = 0, cut = 0;
        foreach (var w in _allWeeks)
        {
            var s = Calc.Summarize(w, g, inc);
            taken += s.Total; cut += s.OurCut;
            var p = PeriodOf(w);
            int i = _weeks.Rows.Add(w.Number, w.Date.ToString("ddd d MMM yy", CultureInfo.InvariantCulture), App.Money(s.Credit.Price), App.Money(s.Cash.Price),
                App.Money(s.Total), App.Money(s.OurCut), s.All.Pieces, s.Unexplained == 0 ? "—" : App.Money(s.Unexplained), p?.Name ?? "not settled");
            if (s.Unexplained != 0) _weeks.Rows[i].Cells["Sum"].Style.ForeColor = Theme.Danger;
            if (p == null) _weeks.Rows[i].Cells["Period"].Style.ForeColor = Theme.Warning;
        }

        _periods.Rows.Clear();
        decimal received = 0, settledCut = 0;
        foreach (var p in _allPeriods)
        {
            var (total, toUs) = PeriodTotals(p);
            received += p.Received ?? 0;
            settledCut += toUs;
            var diff = p.Received.HasValue ? p.Received.Value - toUs : (decimal?)null;
            int i = _periods.Rows.Add(p.Name, $"{p.FromWeek}–{p.ToWeek}", App.Money(total), App.Money(toUs),
                p.Received.HasValue ? p.Received.Value.ToString("0.##", CultureInfo.InvariantCulture) : "", diff.HasValue ? App.Money(diff.Value) : "");
            if (diff.HasValue) _periods.Rows[i].Cells["Diff"].Style.ForeColor = diff.Value < 0 ? Theme.Danger : Theme.Success;
        }

        _tTaken.Value = App.Money(taken); _tTaken.Sub = $"{_allWeeks.Count} weeks";
        _tCut.Value = App.Money(cut); _tCut.Sub = $"{App.Db.GetDecimal("cut_percent"):0.##}% of what was taken in";
        _tReceived.Value = App.Money(received); _tReceived.Sub = $"{_allPeriods.Count(p => p.Received.HasValue)} of {_allPeriods.Count} periods paid";
        _tOwed.Value = App.Money(cut - received); _tOwed.Sub = "our cut minus what was received";

        _binding = true;
        _historic.Value = Math.Clamp(App.Db.GetDecimal("historic_received"), _historic.Minimum, _historic.Maximum);
        _paid.Value = Math.Clamp(App.Db.GetDecimal("we_paid"), _paid.Minimum, _paid.Maximum);
        _binding = false;
        UpdateHistoric();
    }

    void UpdateHistoric()
    {
        decimal received = App.Db.Periods().Sum(p => p.Received ?? 0);
        decimal h = _historic.Value, paid = _paid.Value;
        _profit.Text = App.Money(h - paid);
        _gain.Text = paid == 0 ? "—" : (h / paid).ToString("0.00", CultureInfo.InvariantCulture);
        _totalGain.Text = paid == 0 ? "—" : ((h + received) / paid).ToString("0.00", CultureInfo.InvariantCulture);
    }

    Period PeriodOf(Week w) => _allPeriods.FirstOrDefault(p => w.Number >= p.FromWeek && w.Number <= p.ToWeek);

    (decimal total, decimal toUs) PeriodTotals(Period p)
    {
        var weeks = _allWeeks.Where(w => w.Number >= p.FromWeek && w.Number <= p.ToWeek).ToList();
        decimal total = weeks.Sum(w => Calc.Summarize(w, App.Garments, App.Db.GetBool("include_responsible")).Total);
        return (total, Math.Round(total * App.Db.GetDecimal("cut_percent") / 100m, 2, MidpointRounding.AwayFromZero));
    }

    void HighlightWeeks()
    {
        if (_periods.CurrentCell == null || _periods.CurrentCell.RowIndex >= _allPeriods.Count) return;
        var p = _allPeriods[_periods.CurrentCell.RowIndex];
        for (int i = 0; i < _allWeeks.Count; i++)
        {
            bool inP = _allWeeks[i].Number >= p.FromWeek && _allWeeks[i].Number <= p.ToWeek;
            _weeks.Rows[i].DefaultCellStyle.BackColor = inP ? Theme.AccentLight : Color.White;
        }
    }

    void PeriodEdited(int row, int col)
    {
        if (row < 0 || row >= _allPeriods.Count) return;
        var p = _allPeriods[row];
        var name = _periods.Columns[col].Name;
        var text = Convert.ToString(_periods.Rows[row].Cells[col].Value) ?? "";
        if (name == "Received")
        {
            p.Received = Parse.Money(text);
            if (p.Received.HasValue && p.ReceivedDate == null) p.ReceivedDate = DateTime.Today;
        }
        else if (name == "Name" && text.Trim().Length > 0) p.Name = text.Trim();
        else return;
        App.Db.SavePeriod(p);
        BeginInvoke(OnShown);
    }

    void NewPeriod()
    {
        int from = _allPeriods.Count == 0 ? 1 : _allPeriods.Max(p => p.ToWeek) + 1;
        int to = _allWeeks.Count == 0 ? from : Math.Max(from, _allWeeks.Max(w => w.Number));
        using var dlg = new Form
        {
            Text = "New settlement period", Size = new Size(380, 230), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false, MaximizeBox = false, Font = Theme.Body, BackColor = Color.White, ShowInTaskbar = false,
        };
        var f = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = from, Location = new Point(150, 24), Width = 90 };
        var t = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = to, Location = new Point(150, 64), Width = 90 };
        dlg.Controls.Add(new Label { Text = "From week", Location = new Point(24, 28), AutoSize = true });
        dlg.Controls.Add(new Label { Text = "To week", Location = new Point(24, 68), AutoSize = true });
        dlg.Controls.Add(f); dlg.Controls.Add(t);
        var ok = Theme.Primary("Create", (s, e) => dlg.DialogResult = DialogResult.OK); ok.Location = new Point(150, 120);
        dlg.Controls.Add(ok);
        dlg.AcceptButton = null;
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        int a = (int)Math.Min(f.Value, t.Value), b = (int)Math.Max(f.Value, t.Value);
        var clash = _allPeriods.FirstOrDefault(p => a <= p.ToWeek && b >= p.FromWeek);
        if (clash != null && Ask.Show(FindForm(), $"Weeks {a}–{b} overlap {clash.Name}. Create anyway?", "New period", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;
        App.Db.SavePeriod(new Period { Name = $"Totals {a}-{b}", FromWeek = a, ToWeek = b });
        OnShown();
    }

    void DeletePeriod()
    {
        if (_periods.CurrentCell == null || _periods.CurrentCell.RowIndex >= _allPeriods.Count) return;
        var p = _allPeriods[_periods.CurrentCell.RowIndex];
        if (Ask.Show(FindForm(), $"Delete {p.Name}? The weeks themselves are kept.", "Delete period", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        App.Db.DeletePeriod(p.Id);
        OnShown();
    }

    void PrintPeriod()
    {
        if (_periods.CurrentCell == null || _periods.CurrentCell.RowIndex >= _allPeriods.Count)
        {
            Ask.Show(FindForm(), "Select a period first.", "Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Reports.PeriodStatement(_allPeriods[_periods.CurrentCell.RowIndex], _allWeeks, FindForm());
    }

    void Import()
    {
        using var dlg = new OpenFileDialog { Filter = "Excel or CSV|*.xlsx;*.csv|All files|*.*", Title = "Choose your Best Clean workbook or a week CSV" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        SheetImport.Result res;
        try { res = SheetImport.Read(dlg.FileName, App.Garments, App.Db.GetDecimal("cut_percent")); }
        catch (Exception ex)
        {
            Ask.Show(FindForm(), "Could not read that file. If it is open in Excel, close it and try again.\n\n" + ex.Message, "Import", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var summary = $"Found {res.Weeks.Count} weeks and {res.Periods.Count} Totals sheets.";
        if (res.Weeks.Count > 0) summary += $"\nWeeks {res.Weeks.Min(w => w.Number)}–{res.Weeks.Max(w => w.Number)}, {res.Weeks.Min(w => w.Date):d MMM yyyy} to {res.Weeks.Max(w => w.Date):d MMM yyyy}.";
        if (res.Messages.Count > 0) summary += "\n\nNotes:\n" + string.Join("\n", res.Messages.Take(10));
        if (Ask.Show(FindForm(), summary + "\n\nImport them? Weeks already in the app (same date) are skipped.", "Import",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        var (weeks, periods, skipped) = SheetImport.SaveInto(App.Db, res);
        App.Reload();
        OnShown();
        Ask.Show(FindForm(), $"Imported {weeks} weeks and {periods} periods." + (skipped.Count > 0 ? "\n\nSkipped:\n" + string.Join("\n", skipped.Take(15)) : ""),
            "Import", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    void ExportAll()
    {
        using var dlg = new SaveFileDialog { Filter = "Excel workbook|*.xlsx", FileName = $"Best Clean Main {DateTime.Today:yyyy-MM-dd}.xlsx" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            SheetExport.ExportWorkbook(App.Db, dlg.FileName);
            Toast.Show(FindForm(), "Workbook exported");
        }
        catch (IOException ex) { Ask.Show(FindForm(), "Could not save. Is the file open in Excel?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
