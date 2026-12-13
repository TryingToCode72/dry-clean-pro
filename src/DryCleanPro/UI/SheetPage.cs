using DryClean.Core;
using DryCleanPro.Printing;

namespace DryCleanPro.UI;

/// <summary>The weekly sheet: Credit, Cash and אחראי tables, live totals, and tag / summary printing.</summary>
public class SheetPage : Page
{
    readonly MainForm _main;
    readonly ComboBox _weekPick;
    readonly DateTimePicker _date;
    readonly TextBox _hebDate;
    readonly NumericUpDown _number;
    readonly Panel _scroll;
    readonly SectionView _credit, _cash, _resp;
    readonly DataGridView _totalsGrid;
    readonly Label _sCredit, _sCash, _sResp, _sTotal, _sMult, _sDisc, _sSum, _sCut, _sCutCaption, _sPieces;
    readonly NumericUpDown _justified;
    readonly TextBox _justNote, _weekNotes;
    Week _week;
    bool _binding;

    public override string Title => _week == null ? "Week" : $"Week {_week.Number}";

    public SheetPage(MainForm main)
    {
        _main = main;
        Padding = new Padding(24, 4, 24, 16);

        // ---------------- top bar
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 50, WrapContents = false, BackColor = Theme.Bg };
        var prev = Theme.Secondary("<", (s, e) => Step(1)); prev.Width = 40; prev.Height = 34;
        _weekPick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Font = new Font(Theme.FontName, 11f), Margin = new Padding(4, 4, 4, 0) };
        var next = Theme.Secondary(">", (s, e) => Step(-1)); next.Width = 40; next.Height = 34;
        var newWeek = Theme.Primary("+  New week", (s, e) => NewWeek()); newWeek.Height = 34; newWeek.Margin = new Padding(12, 0, 24, 0);
        _date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "ddd dd/MM/yyyy", Width = 150, Font = new Font(Theme.FontName, 10.5f), Margin = new Padding(0, 5, 10, 0) };
        _hebDate = new TextBox { Width = 220, Font = new Font(Theme.FontName, 10.5f), RightToLeft = RightToLeft.Yes, Margin = new Padding(0, 5, 10, 0), BorderStyle = BorderStyle.FixedSingle };
        _number = new NumericUpDown { Minimum = 1, Maximum = 100000, Width = 70, Font = new Font(Theme.FontName, 10.5f), Margin = new Padding(0, 5, 0, 0) };
        Label Cap(string t) => new() { Text = t, AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 10, 4, 0) };
        bar.Controls.AddRange(new Control[] { prev, _weekPick, next, newWeek, Cap("Date"), _date, Cap("Hebrew date"), _hebDate, Cap("Week #"), _number });

        // ---------------- body
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Theme.Bg };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        Controls.Add(body);
        Controls.Add(bar);

        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Margin = new Padding(0, 0, 14, 0), Padding = new Padding(14, 8, 14, 14) };
        body.Controls.Add(_scroll, 0, 0);

        _credit = new SectionView(Section.Credit, App.Db.GetInt("blank_credit_rows"));
        _cash = new SectionView(Section.Cash, App.Db.GetInt("blank_cash_rows"));
        _resp = new SectionView(Section.Responsible, 1);
        _totalsGrid = new SheetGrid { ReadOnly = true, FooterRows = 0, RowHeadersVisible = true, TabStop = false };
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.White, Location = new Point(14, 8) };
        foreach (var v in new[] { _credit, _cash, _resp }) { v.Margin = new Padding(0, 0, 0, 14); stack.Controls.Add(v); }
        var tLabel = new Label { Text = "Totals", Font = Theme.H2, Height = 30, AutoSize = false, Width = 300 };
        stack.Controls.Add(tLabel);
        stack.Controls.Add(_totalsGrid);
        _scroll.Controls.Add(stack);
        _scroll.Resize += (s, e) => SizeSections();

        // Enter / arrows flow from one table to the next
        _credit.Grid.LeaveDown = () => _cash.FocusCell(false);
        _cash.Grid.LeaveUp = () => _credit.FocusCell(true);
        _cash.Grid.LeaveDown = () => _resp.FocusCell(false);
        _resp.Grid.LeaveUp = () => _cash.FocusCell(true);
        foreach (var v in new[] { _credit, _cash, _resp })
        {
            v.Changed += Recalc;
            v.Grid.Enter += (s, e) => ScrollIntoView(v);
        }

        // ---------------- summary panel
        var side = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 14) };
        body.Controls.Add(side, 1, 0);
        var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Color.White };
        side.Controls.Add(f);
        const int W = 290;
        Label Line(string caption, out Label value, bool big = false)
        {
            var p = new Panel { Width = W, Height = big ? 40 : 26, Margin = new Padding(0), BackColor = Color.White };
            var c = new Label { Text = caption, AutoSize = true, Font = big ? Theme.BodyBold : Theme.Body, ForeColor = big ? Theme.Text : Theme.Muted, Location = new Point(0, big ? 10 : 4) };
            value = new Label { AutoSize = false, Width = 170, Height = p.Height, Location = new Point(W - 170, 0), TextAlign = ContentAlignment.MiddleRight, Font = big ? new Font(Theme.FontName, 15f, FontStyle.Bold) : Theme.BodyBold };
            p.Controls.Add(c); p.Controls.Add(value);
            f.Controls.Add(p);
            return c;
        }
        f.Controls.Add(new Label { Text = "This week", Font = Theme.H2, AutoSize = true, Margin = new Padding(0, 0, 0, 6) });
        Line("Credit", out _sCredit);
        Line("Cash", out _sCash);
        Line(Hebrew.Responsible, out _sResp);
        Line("Total", out _sTotal, big: true);
        Line("Multiplier", out _sMult);
        Line("Discrepancy", out _sDisc);
        f.Controls.Add(new Label { Text = "JUSTIFIED DISCREPANCY", Font = new Font(Theme.FontName, 8f, FontStyle.Bold), ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 8, 0, 2) });
        var jRow = new FlowLayoutPanel { Width = W, Height = 32, WrapContents = false, Margin = new Padding(0), BackColor = Color.White };
        _justified = new NumericUpDown { DecimalPlaces = 2, Minimum = -100000, Maximum = 100000, Width = 90, TextAlign = HorizontalAlignment.Right, Font = Theme.Body, Margin = new Padding(0, 0, 6, 0) };
        _justNote = new TextBox { Width = W - 100, Font = Theme.Body, PlaceholderText = "why (e.g. tallit)", BorderStyle = BorderStyle.FixedSingle };
        jRow.Controls.Add(_justified); jRow.Controls.Add(_justNote);
        f.Controls.Add(jRow);
        Line("Sum (unexplained)", out _sSum);
        _sCutCaption = Line("Our cut", out _sCut, big: true);
        Line("Orders / pieces", out _sPieces);
        f.Controls.Add(new Label { Text = "WEEK NOTES", Font = new Font(Theme.FontName, 8f, FontStyle.Bold), ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 10, 0, 2) });
        _weekNotes = new TextBox { Width = W, Height = 48, Multiline = true, Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle };
        f.Controls.Add(_weekNotes);

        FlatButton Btn(FlatButton b, int top = 8) { b.Width = W; b.Margin = new Padding(0, top, 0, 0); f.Controls.Add(b); return b; }
        Btn(Theme.Primary("Check && print tags", (s, e) => PrintTags()), 16).Height = 44;
        Btn(Theme.Secondary("Save tags as text file", (s, e) => SaveTagsText()));
        Btn(Theme.Secondary("Print week summary", (s, e) => { if (_week != null) Reports.WeekSummary(_week, FindForm()); }));
        Btn(Theme.Secondary("Export week to Excel", (s, e) => ExportExcel()));
        Btn(Theme.Secondary("Export week as CSV", (s, e) => ExportCsv()));
        Btn(Theme.DangerButton("Delete this week", (s, e) => DeleteWeek()), 22);

        // ---------------- header events
        _weekPick.SelectedIndexChanged += (s, e) => { if (!_binding && _weekPick.SelectedItem is Db.WeekInfo wi) Open(wi.Id); };
        _date.ValueChanged += (s, e) =>
        {
            if (_binding || _week == null) return;
            bool autoHeb = _hebDate.Text == HebrewDates.Format(_week.Date) || string.IsNullOrWhiteSpace(_hebDate.Text);
            _week.Date = _date.Value.Date;
            if (autoHeb) { _week.HebrewDate = HebrewDates.Format(_week.Date); _binding = true; _hebDate.Text = _week.HebrewDate; _binding = false; }
            SaveHeader();
            RefreshWeekList();
        };
        _hebDate.Leave += (s, e) => { if (_week != null && _week.HebrewDate != _hebDate.Text) { _week.HebrewDate = _hebDate.Text.Trim(); SaveHeader(); } };
        _number.ValueChanged += (s, e) =>
        {
            if (_binding || _week == null) return;
            _week.Number = (int)_number.Value;
            SaveHeader();
            RefreshWeekList();
            _main.UpdateTitle();
        };
        _justified.ValueChanged += (s, e) => { if (_binding || _week == null) return; _week.JustifiedDiscrepancy = _justified.Value; SaveHeader(); Recalc(); };
        _justNote.Leave += (s, e) => { if (_week != null && _week.JustifiedNote != _justNote.Text) { _week.JustifiedNote = _justNote.Text; SaveHeader(); } };
        _weekNotes.Leave += (s, e) => { if (_week != null && _week.Notes != _weekNotes.Text) { _week.Notes = _weekNotes.Text; SaveHeader(); } };

        App.DataChanged += () => { if (_week != null && !IsDisposed) Open(_week.Id); };
    }

    // ------------------------------------------------------------------ loading
    public override void OnShown()
    {
        if (_week == null)
        {
            var list = App.Db.WeekList();
            if (list.Count == 0) { var w = App.Db.CreateWeek(DateTime.Today); Open(w.Id); }
            else Open(list[0].Id);
        }
    }

    public void Open(long weekId)
    {
        var w = App.Db.GetWeek(weekId);
        if (w == null) return;
        _week = w;
        _binding = true;
        RefreshWeekList();
        _date.Value = w.Date < _date.MinDate ? DateTime.Today : w.Date;
        _hebDate.Text = w.HebrewDate;
        _number.Value = Math.Clamp(w.Number, 1, (int)_number.Maximum);
        _justified.Value = Math.Clamp(w.JustifiedDiscrepancy, _justified.Minimum, _justified.Maximum);
        _justNote.Text = w.JustifiedNote;
        _weekNotes.Text = w.Notes;
        _binding = false;

        var cols = App.ColumnsFor(w);
        _scroll.SuspendLayout();
        _credit.Bind(w, cols);
        _cash.Bind(w, cols);
        _resp.Bind(w, cols);
        BuildTotalsGrid(cols);
        SizeSections();
        _scroll.ResumeLayout();
        _scroll.AutoScrollPosition = new Point(0, 0);
        Recalc();
        _main.UpdateTitle();
    }

    void RefreshWeekList()
    {
        bool was = _binding;
        _binding = true;
        var list = App.Db.WeekList();
        _weekPick.BeginUpdate();
        _weekPick.Items.Clear();
        foreach (var wi in list) _weekPick.Items.Add(wi);
        _weekPick.EndUpdate();
        if (_week != null) _weekPick.SelectedItem = list.FirstOrDefault(x => x.Id == _week.Id);
        _binding = was;
    }

    void Step(int d)
    {
        int i = _weekPick.SelectedIndex + d;
        if (i >= 0 && i < _weekPick.Items.Count) _weekPick.SelectedIndex = i;
    }

    void SaveHeader()
    {
        if (_week == null) return;
        if (App.Db.WeekList().Any(x => x.Id != _week.Id && x.Number == _week.Number))
            Toast.Show(FindForm(), $"Another week is already number {_week.Number}", error: true);
        App.Db.SaveWeek(_week);
    }

    void NewWeek()
    {
        var last = App.Db.WeekList().FirstOrDefault();
        var date = DateTime.Today;
        var existing = App.Db.WeekList().FirstOrDefault(x => x.Date == date);
        if (existing != null)
        {
            Toast.Show(FindForm(), "There is already a week for today. Opened it.");
            Open(existing.Id);
            return;
        }
        if (MessageBox.Show(FindForm(), $"Start Week {App.Db.NextWeekNumber()} for {date:dddd d MMMM yyyy}?\n\nYou can change the date afterwards.",
                "New week", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        var w = App.Db.CreateWeek(date);
        Open(w.Id);
        _credit.FocusNewRow();
    }

    void DeleteWeek()
    {
        if (_week == null) return;
        if (MessageBox.Show(FindForm(), $"Delete Week {_week.Number} ({_week.Date:d MMM yyyy}) and all its orders?\n\nThis cannot be undone.", "Delete week",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        App.Db.DeleteWeek(_week.Id);
        _week = null;
        var list = App.Db.WeekList();
        if (list.Count == 0) Open(App.Db.CreateWeek(DateTime.Today).Id); else Open(list[0].Id);
    }

    // ------------------------------------------------------------------ layout
    void SizeSections()
    {
        // as wide as the window, or wider (then the sheet scrolls sideways) so no column gets squeezed
        int need = new[] { _credit, _cash, _resp }.Max(v => v.Grid.RowHeadersWidth + v.Grid.Columns.Cast<DataGridViewColumn>()
            .Sum(c => c.AutoSizeMode == DataGridViewAutoSizeColumnMode.Fill ? c.MinimumWidth : c.Width) + 4);
        int w = Math.Max(need, _scroll.ClientSize.Width - _scroll.Padding.Horizontal - 2);
        foreach (var v in new[] { _credit, _cash, _resp }) v.Width = w;
        _totalsGrid.Width = Math.Min(w, _totalsGrid.Columns.Cast<DataGridViewColumn>().Sum(c => c.Width) + _totalsGrid.RowHeadersWidth + 2);
        _totalsGrid.Height = _totalsGrid.ColumnHeadersHeight + _totalsGrid.Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 2;
    }

    void ScrollIntoView(Control c)
    {
        try { _scroll.ScrollControlIntoView(c); } catch { }
    }

    void BuildTotalsGrid(List<Garment> cols)
    {
        _totalsGrid.Columns.Clear();
        void Col(string h, int w, DataGridViewContentAlignment a) =>
            _totalsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, Width = w, SortMode = DataGridViewColumnSortMode.NotSortable, DefaultCellStyle = { Alignment = a } });
        Col("", SectionView.NameWidth + SectionView.IdWidth, DataGridViewContentAlignment.MiddleRight);
        foreach (var g in cols) Col(g.Name, g.IsMain ? SectionView.CountWidth : SectionView.ExtraWidth, DataGridViewContentAlignment.MiddleCenter);
        Col("Price", SectionView.PriceWidth, DataGridViewContentAlignment.MiddleRight);
        _totalsGrid.Rows.Clear();
        _totalsGrid.Rows.Add(2);
        _totalsGrid.DefaultCellStyle.Font = new Font(Theme.FontName, 10f, FontStyle.Bold);
        _totalsGrid.DefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        _totalsGrid.Tag = cols;
    }

    // ------------------------------------------------------------------ totals
    void Recalc()
    {
        if (_week == null) return;
        bool inc = App.Db.GetBool("include_responsible");
        var s = Calc.Summarize(_week, App.Garments, inc);
        _sCredit.Text = App.Money(s.Credit.Price);
        _sCash.Text = App.Money(s.Cash.Price);
        _sResp.Text = App.Money(s.Responsible.Price) + (inc ? "" : " (not in total)");
        _sResp.ForeColor = inc ? Theme.Text : Theme.Muted;
        _sTotal.Text = App.Money(s.Total);
        _sMult.Text = App.Money(s.All.MultiplierSum);
        _sDisc.Text = App.Money(s.Discrepancy);
        _sDisc.ForeColor = s.Discrepancy == 0 ? Theme.Text : Theme.Warning;
        _sSum.Text = App.Money(s.Unexplained);
        _sSum.ForeColor = s.Unexplained == 0 ? Theme.Success : Theme.Danger;
        _sCutCaption.Text = $"Our cut ({_week.CutPercent:0.##}%)";
        _sCut.Text = App.Money(s.OurCut);
        _sCut.ForeColor = Theme.Accent;
        _sPieces.Text = $"{s.All.Orders} / {s.All.Pieces}";

        if (_totalsGrid.Tag is List<Garment> cols && _totalsGrid.Rows.Count == 2)
        {
            var t = _totalsGrid.Rows[0].Cells;
            var m = _totalsGrid.Rows[1].Cells;
            t[0].Value = "Totals"; m[0].Value = "Multiplier";
            for (int i = 0; i < cols.Count; i++)
            {
                t[1 + i].Value = s.All.Count(cols[i].Id).ToString();
                m[1 + i].Value = App.Money(s.All.MultiplierFor(cols[i].Id));
            }
            t[1 + cols.Count].Value = App.Money(s.All.Price);
            m[1 + cols.Count].Value = App.Money(s.All.MultiplierSum);
        }
    }

    // ------------------------------------------------------------------ outputs
    bool RunChecks(string action)
    {
        var problems = TagBuilder.Check(_week, App.Garments, App.Customers);
        if (problems.Count == 0) return true;
        var text = string.Join("\n", problems.Take(25).Select(p => "• " + p)) + (problems.Count > 25 ? $"\n…and {problems.Count - 25} more" : "");
        return MessageBox.Show(FindForm(), $"Please check these before you {action}:\n\n{text}\n\n{action[..1].ToUpper() + action[1..]} anyway?",
            "Check the sheet", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
    }

    List<Tag> BuildTags() => TagBuilder.Build(_week, App.ColumnsFor(_week), App.Customers, App.Currency);

    void PrintTags()
    {
        if (_week == null) return;
        if (!RunChecks("print the tags")) return;
        TagPrinter.Print(BuildTags(), FindForm());
    }

    void SaveTagsText()
    {
        if (_week == null) return;
        if (!RunChecks("save the tags")) return;
        using var dlg = new SaveFileDialog { Filter = "Text file|*.txt", FileName = "Generated Tags.txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop) };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, TagBuilder.ToText(BuildTags()), new System.Text.UTF8Encoding(false));
        Toast.Show(FindForm(), "Tags saved");
    }

    void ExportExcel()
    {
        if (_week == null) return;
        using var dlg = new SaveFileDialog { Filter = "Excel workbook|*.xlsx", FileName = $"Week {_week.Number} {_week.Date:yyyy-MM-dd}.xlsx" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            SheetExport.ExportWeek(_week, App.Garments, App.Db.GetBool("include_responsible"), dlg.FileName);
            Toast.Show(FindForm(), "Exported to Excel");
        }
        catch (IOException ex) { MessageBox.Show(FindForm(), "Could not save. Is the file open in Excel?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    void ExportCsv()
    {
        if (_week == null) return;
        using var dlg = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = "Best Clean Main.csv" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dlg.FileName, SheetExport.WeekCsv(_week, App.Garments, App.Db.GetBool("include_responsible")), new System.Text.UTF8Encoding(true));
            Toast.Show(FindForm(), "CSV saved");
        }
        catch (IOException ex) { MessageBox.Show(FindForm(), "Could not save. Is the file open?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
