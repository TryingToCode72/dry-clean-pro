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
    readonly Label _sCredit, _sCash, _sResp, _sMult, _sDisc, _sSum, _sPieces;
    readonly HeroCard _hero;
    readonly NumericUpDown _justified;
    readonly TextBox _justNote, _weekNotes;
    Week _week;
    bool _binding;

    public override string Title => _week == null ? "Week" : $"Week {_week.Number}";
    public override string Subtitle => _week == null ? "" : _week.Date.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"));

    public SheetPage(MainForm main)
    {
        _main = main;
        Padding = new Padding(24, 4, 24, 16);

        // ---------------- top bar
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58, WrapContents = false, BackColor = Theme.Bg, Padding = new Padding(0, 2, 0, 0) };
        var prev = Theme.Secondary("<", (s, e) => Step(1)); prev.Width = 38; prev.Height = 36; prev.Margin = new Padding(0, 0, 6, 0);
        _weekPick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font(Theme.FontName, 10.5f), Margin = new Padding(0) };
        var next = Theme.Secondary(">", (s, e) => Step(-1)); next.Width = 38; next.Height = 36; next.Margin = new Padding(6, 0, 0, 0);
        var newWeek = Theme.Primary("+  New week", (s, e) => NewWeek()); newWeek.Height = 40; newWeek.Margin = new Padding(14, -2, 26, 0);
        _date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "ddd dd/MM/yyyy", Width = 150, Font = new Font(Theme.FontName, 10.5f), Margin = new Padding(0, 4, 14, 0) };
        _hebDate = new TextBox { Font = new Font(Theme.FontName, 10.5f), RightToLeft = RightToLeft.Yes };
        _number = new NumericUpDown { Minimum = 1, Maximum = 100000, Font = new Font(Theme.FontName, 10.5f) };
        Label Cap(string t) => new() { Text = t.ToUpperInvariant(), AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Caption, Margin = new Padding(0, 12, 6, 0) };
        var weekBox = Theme.Box(_weekPick, 260); weekBox.Margin = new Padding(0);
        var hebBox = Theme.Box(_hebDate, 230); hebBox.Margin = new Padding(0, 0, 14, 0);
        var numBox = Theme.Box(_number, 78); numBox.Margin = new Padding(0);
        var dateBox = Theme.Box(_date, 160); dateBox.Margin = new Padding(0, 0, 14, 0);
        _date.AccessibleName = "Week date"; _hebDate.AccessibleName = "Hebrew date"; _number.AccessibleName = "Week number"; _weekPick.AccessibleName = "Choose week";
        prev.AccessibleName = "Previous week"; next.AccessibleName = "Next week";
        var caps = new[] { Cap("Date"), Cap("Hebrew date"), Cap("Week #") };
        bar.Controls.AddRange(new Control[] { prev, weekBox, next, newWeek, caps[0], dateBox, caps[1], hebBox, caps[2], numBox });
        // small screens (1366 wide): drop the captions and tighten, so everything stays on one line
        bar.Resize += (s, e) =>
        {
            bool narrow = bar.Width < 1240;
            foreach (var c in caps) c.Visible = !narrow;
            weekBox.Width = narrow ? 232 : 260;
            hebBox.Width = narrow ? 186 : 230;
            newWeek.Margin = new Padding(narrow ? 10 : 14, -2, narrow ? 12 : 26, 0);
        };

        // ---------------- body
        var body = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Theme.Bg };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 340));
        Controls.Add(body);
        Controls.Add(bar);

        var sheetCard = new CardPanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 16, 0), Padding = new Padding(8, 6, 8, 12) };
        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = new Padding(10, 4, 10, 10) };
        sheetCard.Controls.Add(_scroll);
        body.Controls.Add(sheetCard, 0, 0);

        _credit = new SectionView(Section.Credit, App.Db.GetInt("blank_credit_rows"));
        _cash = new SectionView(Section.Cash, App.Db.GetInt("blank_cash_rows"));
        _resp = new SectionView(Section.Responsible, 1);
        _totalsGrid = new SheetGrid { ReadOnly = true, FooterRows = 0, RowHeadersVisible = true, TabStop = false };
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.White, Location = new Point(14, 8) };
        foreach (var v in new[] { _credit, _cash, _resp }) { v.Margin = new Padding(0, 0, 0, 14); stack.Controls.Add(v); }
        var tLabel = new Label { Text = "Totals and multiplier", Font = Theme.H2, Height = 40, AutoSize = false, Width = 400, TextAlign = ContentAlignment.MiddleLeft };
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

        // ---------------- summary column: hero on the page, numbers in one card, actions below (no cards inside cards)
        var f = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Bg, Padding = new Padding(0, 0, 0, 8) };
        body.Controls.Add(f, 1, 0);
        const int W = 300; // leaves room for a vertical scrollbar on short screens
        _hero = new HeroCard { Width = W, Height = 138, Margin = new Padding(0, 0, 0, 6) };
        f.Controls.Add(_hero);
        var numbers = new CardPanel { Width = W, Padding = new Padding(18, 12, 18, 14), Margin = new Padding(0, 0, 0, 4) };
        var nf = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White };
        numbers.Controls.Add(nf);
        const int IW = W - 40;
        void Line(string caption, out Label value, bool divider = true)
        {
            var p = new LinePanel { Width = IW, Height = 31, Margin = new Padding(0), Divider = divider };
            var c = new Label { Text = caption, AutoSize = true, Font = Theme.Body, ForeColor = Theme.Muted, Location = new Point(0, 6), BackColor = Color.Transparent };
            value = new Label { AutoSize = false, Width = 190, Height = 29, Location = new Point(IW - 190, 1), TextAlign = ContentAlignment.MiddleRight, Font = Theme.BodyBold, BackColor = Color.Transparent };
            p.Controls.Add(c); p.Controls.Add(value);
            nf.Controls.Add(p);
        }
        Line("Credit", out _sCredit);
        Line("Cash", out _sCash);
        Line(Hebrew.Responsible, out _sResp);
        Line("Multiplier", out _sMult);
        Line("Discrepancy", out _sDisc);
        Line("Sum (unexplained)", out _sSum);
        Line("Orders / pieces", out _sPieces, divider: false);
        nf.Controls.Add(new Label { Text = "JUSTIFIED DISCREPANCY", Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 12, 0, 4) });
        var jRow = new FlowLayoutPanel { Width = IW, Height = 40, WrapContents = false, Margin = new Padding(0), BackColor = Color.White };
        _justified = new NumericUpDown { DecimalPlaces = 2, Minimum = -100000, Maximum = 100000, TextAlign = HorizontalAlignment.Right, Font = Theme.Body, AccessibleName = "Justified discrepancy" };
        _justNote = new TextBox { Font = Theme.Body, PlaceholderText = "why (e.g. tallit)", AccessibleName = "Reason for justified discrepancy" };
        var jb = Theme.Box(_justified, 100); jb.Margin = new Padding(0, 0, 8, 0);
        var nb = Theme.Box(_justNote, IW - 108); nb.Margin = new Padding(0);
        jRow.Controls.Add(jb); jRow.Controls.Add(nb);
        nf.Controls.Add(jRow);
        nf.Controls.Add(new Label { Text = "WEEK NOTES", Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 10, 0, 4) });
        _weekNotes = new TextBox { Height = 40, Multiline = true, Font = Theme.Body, AccessibleName = "Week notes" };
        var wb = Theme.Box(_weekNotes, IW); wb.Margin = new Padding(0);
        nf.Controls.Add(wb);
        numbers.Height = 7 * 31 + 30 + 40 + 30 + wb.Height + 40;
        f.Controls.Add(numbers);

        FlatButton Btn(FlatButton b, int top = 8) { b.Width = W - 4; b.Margin = new Padding(2, top, 0, 0); f.Controls.Add(b); return b; }
        Btn(Theme.Primary("Check && print tags", (s, e) => PrintTags()), 16).Height = 48;
        Btn(Theme.Secondary("Save tags as text file", (s, e) => SaveTagsText()));
        Btn(Theme.Secondary("Print week summary", (s, e) => { if (_week != null) Reports.WeekSummary(_week, FindForm()); }));
        Btn(Theme.Secondary("Export week to Excel", (s, e) => ExportExcel()));
        Btn(Theme.Secondary("Export week as CSV", (s, e) => ExportCsv()));
        Btn(Theme.DangerButton("Delete this week", (s, e) => DeleteWeek()), 20);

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
            _main.UpdateTitle();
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
        if (Ask.Show(FindForm(), $"Start Week {App.Db.NextWeekNumber()} for {date:dddd d MMMM yyyy}?\n\nYou can change the date afterwards.",
                "New week", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        var w = App.Db.CreateWeek(date);
        Open(w.Id);
        _credit.FocusNewRow();
    }

    void DeleteWeek()
    {
        if (_week == null) return;
        if (Ask.Show(FindForm(), $"Delete Week {_week.Number} ({_week.Date:d MMM yyyy}) and all its orders?\n\nThis cannot be undone.", "Delete week",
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
        _sMult.Text = App.Money(s.All.MultiplierSum);
        _sDisc.Text = App.Money(s.Discrepancy);
        _sDisc.ForeColor = s.Discrepancy == 0 ? Theme.Text : Theme.Warning;
        _sSum.Text = App.Money(s.Unexplained);
        _sSum.ForeColor = s.Unexplained == 0 ? Theme.Success : Theme.Danger;
        _hero.Set(s.OurCut, s.Total, _week.CutPercent);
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
        return Ask.Show(FindForm(), $"Please check these before you {action}:\n\n{text}\n\n{action[..1].ToUpper() + action[1..]} anyway?",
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
        catch (IOException ex) { Ask.Show(FindForm(), "Could not save. Is the file open in Excel?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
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
        catch (IOException ex) { Ask.Show(FindForm(), "Could not save. Is the file open?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

/// <summary>The gradient card at the top of the summary: our cut (counts up when it changes) and the week's total.</summary>
public class HeroCard : Control
{
    decimal _cut, _total, _shownCut, _shownTotal, _pct = 22;
    static readonly Font BigFont = new(Theme.FontName, 25f, FontStyle.Bold);
    static readonly Font CapFont = new(Theme.FontName, 8f, FontStyle.Bold);
    static readonly Font TotFont = new(Theme.FontName, 11f, FontStyle.Bold);
    public HeroCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }
    public void Set(decimal cut, decimal total, decimal pct)
    {
        _pct = pct;
        decimal fromCut = _shownCut, fromTotal = _shownTotal;
        _cut = cut; _total = total;
        AccessibleName = $"Our cut {App.Money(cut)} of {App.Money(total)} taken in this week";
        Anim.Run(this, fromCut == cut && fromTotal == total ? 0 : 650, p =>
        {
            _shownCut = fromCut + (cut - fromCut) * (decimal)p;
            _shownTotal = fromTotal + (total - fromTotal) * (decimal)p;
            if (p >= 1) { _shownCut = cut; _shownTotal = total; }
            if (!IsDisposed) Invalidate();
        });
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 0, Width - 3, Height - 7);
        Theme.Shadow(g, r, 14, 26, Theme.Accent);
        using var path = Theme.Rounded(r, 14);
        using (var br = Theme.Gradient(r, Color.FromArgb(17, 64, 72), Theme.Accent, Color.FromArgb(8, 145, 178), 25f)) g.FillPath(br, path);
        // decorative soft circles
        g.SetClip(path);
        using (var c1 = new SolidBrush(Color.FromArgb(28, 255, 255, 255))) g.FillEllipse(c1, r.Right - 110, r.Y - 50, 170, 170);
        using (var c2 = new SolidBrush(Color.FromArgb(18, 255, 255, 255))) g.FillEllipse(c2, r.Right - 60, r.Bottom - 50, 110, 110);
        g.ResetClip();
        var white = Color.White;
        var soft = Color.FromArgb(207, 241, 248);
        TextRenderer.DrawText(g, $"THIS WEEK  ·  OUR CUT {_pct:0.##}%", CapFont, new Point(18, 16), soft);
        TextRenderer.DrawText(g, App.Money(Math.Round(_shownCut, 2)), BigFont, new Point(14, 34), white);
        // bottom strip: total taken in
        var strip = new RectangleF(r.X + 12, r.Bottom - 40, r.Width - 24, 30);
        using (var sp = Theme.Rounded(strip, 8))
        using (var sb = new SolidBrush(Color.FromArgb(38, 255, 255, 255))) g.FillPath(sb, sp);
        if (_total == 0 && _shownTotal == 0)
        {
            TextRenderer.DrawText(g, "No orders yet. Type the first one in Credit or Cash.", Theme.Small, new Rectangle((int)strip.X, (int)strip.Y, (int)strip.Width, (int)strip.Height), soft,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
            return;
        }
        TextRenderer.DrawText(g, "Total taken in", Theme.Small, new Rectangle((int)strip.X + 10, (int)strip.Y, 140, (int)strip.Height), soft, TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, App.Money(Math.Round(_shownTotal, 2)), TotFont, new Rectangle((int)strip.X, (int)strip.Y, (int)strip.Width - 10, (int)strip.Height), white,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }
}

/// <summary>A summary row with a hairline under it.</summary>
public class LinePanel : Panel
{
    public bool Divider { get; set; } = true;
    public LinePanel() { BackColor = Color.White; DoubleBuffered = true; }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Divider) using (var p = new Pen(Theme.GridLine)) e.Graphics.DrawLine(p, 0, Height - 1, Width, Height - 1);
    }
}
