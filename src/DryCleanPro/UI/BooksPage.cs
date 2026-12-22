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
    ColumnFitter _weeksFit, _periodsFit;
    readonly EmptyState _noPeriods = new() { Visible = false };
    readonly NumericUpDown _historic, _paid;
    readonly Label _profit, _gain, _totalGain;
    List<Week> _allWeeks = new();
    List<Period> _allPeriods = new();
    Dictionary<long, WeekSummary> _summaries = new();
    bool _binding;
    public override string Title => "Books";
    public override string Subtitle => "Weeks, settlement periods and what is still owed";

    public BooksPage(MainForm main)
    {
        _main = main;
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Theme.Bg };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(126)));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(54)));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        Controls.Add(root);
        _root = root;

        var tiles = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, Margin = new Padding(0), BackColor = Theme.Bg };
        for (int i = 0; i < 4; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(520)));
        _tTaken = new StatTile("Taken in (all weeks)", Theme.Accent) { IconName = "books", ShortCaption = "Taken in" };
        _tCut = new StatTile("Our cut (all weeks)", Theme.Success) { IconName = "prices", ShortCaption = "Our cut" };
        _tReceived = new StatTile("Received from Best Clean", Theme.Warning) { IconName = "import", ShortCaption = "Received" };
        _tOwed = new StatTile("Cut not yet received", Theme.Danger) { IconName = "history", ShortCaption = "Still owed" };
        StatTile.SameSize(_tTaken, _tCut, _tReceived, _tOwed);
        int k = 0;
        foreach (var t in new[] { _tTaken, _tCut, _tReceived, _tOwed }) { t.Dock = DockStyle.Fill; t.Margin = Pad(0, 0, 12, 14); tiles.Controls.Add(t, k++, 0); }

        // partners' figures from before the app: two inputs on the left, what they come to on the right
        var hist = new CardPanel { Dock = DockStyle.Fill, Margin = Pad(0, 0, 0, 14), Padding = new Padding(0) };
        _historic = Money(); _paid = Money();
        Label Cap(string t) => Theme.Label(t, Theme.Caption, Theme.Muted);
        var hb = Theme.Box(_historic, S(128)); var pb = Theme.Box(_paid, S(128));
        var hCap = Cap("HISTORIC RECEIVED"); var pCap = Cap("WE PAID");
        hist.Controls.AddRange(new Control[] { hCap, hb, pCap, pb });
        Theme.Tip(hb, "What Best Clean paid before this app was used (from your Historic sheet)");
        _profit = Theme.Label("", Theme.BodyBold); _gain = Theme.Label("", Theme.BodyBold); _totalGain = Theme.Label("", Theme.BodyBold);
        var names = new List<Label>();
        foreach (var (name, value) in new[] { ("Profit", _profit), ("Gain", _gain), ("Total gain", _totalGain) })
        {
            var l = Theme.Label(name, Theme.Small, Theme.Muted); names.Add(l);
            value.AutoSize = false; value.AutoEllipsis = true; value.TextAlign = ContentAlignment.MiddleRight;
            hist.Controls.Add(l); hist.Controls.Add(value);
        }
        int divider = S(304);
        // two sizes: roomy on wide screens, tighter on a 1366 px laptop so the four tiles keep their room
        void LayoutHist(bool compact)
        {
            int bw = S(compact ? 110 : 128), gap = S(14);
            hCap.Location = Pt(20, 20); hb.Bounds = new Rectangle(S(18), S(42), bw, hb.Height);
            pCap.Location = new Point(S(18 + 2) + bw + gap, S(20)); pb.Bounds = new Rectangle(S(18) + bw + gap, S(42), bw, pb.Height);
            divider = S(18) + 2 * bw + gap + S(compact ? 16 : 22);
            int lx = divider + S(compact ? 14 : 18), ry = S(16);
            var values = new[] { _profit, _gain, _totalGain };
            for (int i = 0; i < 3; i++)
            {
                names[i].Location = new Point(lx, ry + S(4));
                int vx = lx + S(66);
                values[i].Bounds = new Rectangle(vx, ry, Math.Max(S(40), hist.Width - S(20) - vx), S(22));
                ry += S(28);
            }
            hist.Invalidate();
        }
        hist.Paint += (s, e) => { using var p = new Pen(Theme.GridLine); e.Graphics.DrawLine(p, divider, S(18), divider, hist.Height - S(24)); };
        bool compactNow = false;
        LayoutHist(false);
        hist.Resize += (s, e) => LayoutHist(compactNow);
        tiles.Resize += (s, e) =>
        {
            bool compact = tiles.Width < S(1500);
            if (compact != compactNow) { compactNow = compact; tiles.ColumnStyles[4].Width = S(compact ? 430 : 520); }
            LayoutHist(compactNow);
        };
        tiles.Controls.Add(hist, 4, 0);
        root.Controls.Add(tiles, 0, 0);
        _tiles = tiles;

        // Periods & weeks (the lists) or History (the charts); the history range on the right
        var switchBar = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Theme.Bg };
        _view = new Segmented(new[] { "Periods & weeks", "History" }, new[] { "table", "books" }) { Location = Pt(0, 2), AccessibleDescription = "Show the lists or the history charts" };
        _range = new Segmented(new[] { "4 weeks", "13 weeks", "52 weeks", "All" }) { AccessibleDescription = "How many weeks the history shows", Visible = false };
        _rangeCap = Theme.Label("SHOW", Theme.Caption, Theme.Muted); _rangeCap.Visible = false;
        switchBar.Controls.AddRange(new Control[] { _view, _range, _rangeCap });
        switchBar.Resize += (s, e) =>
        {
            _range.Location = new Point(switchBar.Width - _range.Width, S(2));
            _rangeCap.Location = new Point(_range.Left - _rangeCap.Width - S(10), S(15));
        };
        root.Controls.Add(switchBar, 0, 1);
        _historic.ValueChanged += (s, e) => { if (!_binding) { App.Db.Set("historic_received", _historic.Value.ToString(CultureInfo.InvariantCulture)); UpdateHistoric(); } };
        _paid.ValueChanged += (s, e) => { if (!_binding) { App.Db.Set("we_paid", _paid.Value.ToString(CultureInfo.InvariantCulture)); UpdateHistoric(); } };

        var content = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Theme.Bg };
        root.Controls.Add(content, 0, 2);
        var lists = _lists = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        _history = new HistoryView { Dock = DockStyle.Fill, Visible = false };
        content.Controls.Add(lists);
        content.Controls.Add(_history);

        _periods = MakeGrid();
        foreach (var (n, h, w) in new[] { ("Name", "PERIOD", 22), ("Weeks", "WEEKS", 12), ("Total", "TOTAL", 17), ("ToUs", "TO US", 16), ("Received", "RECEIVED", 17), ("Diff", "DIFFERENCE", 16) })
            _periods.Columns.Add(new DataGridViewTextBoxColumn { Name = n, HeaderText = h, FillWeight = w, ReadOnly = n != "Received" && n != "Name" });
        foreach (var n in new[] { "Total", "ToUs", "Received", "Diff" }) _periods.Columns[n].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _periods.Columns["Received"].DefaultCellStyle.BackColor = Theme.NoteBg;
        _periods.ReadOnly = false;
        _periods.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        _periods.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _periods.CellEndEdit += (s, e) => PeriodEdited(e.RowIndex, e.ColumnIndex);
        _periods.SelectionChanged += (s, e) => HighlightWeeks();
        var periodsCard = Card("Settlement periods", "Like your Totals sheets. Type what Best Clean paid in RECEIVED.", _periods, new Padding(0),
            WithIcon(Theme.Primary("New period", (s, e) => NewPeriod()), "plus", Color.White),
            Theme.Tool("print", "Print statement", (s, e) => PrintPeriod()),
            WithIcon(Theme.DangerButton("Delete", (s, e) => DeletePeriod()), "trash", Theme.Danger));
        periodsCard.Dock = DockStyle.Left;

        _weeks = MakeGrid();
        foreach (var (n, h, w) in new[] { ("No", "WEEK", 8), ("Date", "DATE", 14), ("Credit", "CREDIT", 13), ("Cash", "CASH", 12), ("Total", "TOTAL", 13), ("Cut", "OUR CUT", 12), ("Pcs", "PIECES", 9), ("Sum", "UNEXPLAINED", 12), ("Period", "PERIOD", 12) })
            _weeks.Columns.Add(new DataGridViewTextBoxColumn { Name = n, HeaderText = h, FillWeight = w });
        foreach (var n in new[] { "Credit", "Cash", "Total", "Cut", "Pcs", "Sum" }) _weeks.Columns[n].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _weeks.ReadOnly = true;
        _weeks.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) _main.OpenWeek(_allWeeks[e.RowIndex].Id); };
        var weeksCard = Card("Weeks", "Double-click a week to open its sheet.", _weeks, new Padding(0),
            Theme.Tool("sheet", "Open week", (s, e) => { if (_weeks.CurrentRow != null) _main.OpenWeek(_allWeeks[_weeks.CurrentRow.Index].Id); }),
            Theme.Tool("import", "Import…", (s, e) => Import()),
            Theme.Tool("export", "Export…", (s, e) => ExportAll()));
        lists.Controls.Add(weeksCard);
        lists.Controls.Add(periodsCard);
        // drag the edge between the two lists; until then the periods take 42 % of the width
        Edge.Attach(periodsCard, "books.periods", () => lists.Width * 42 / 100, S(380), S(460));
        // on narrow screens the least important columns step aside instead of every figure being cut off
        _weeksFit = new ColumnFitter(_weeks, "Pcs", "Credit", "Cash");
        _periodsFit = new ColumnFitter(_periods, "Weeks", "Total");
        _noPeriods.Set("books", "No settlement periods yet", "When Best Clean pays you, click New period to group those weeks, like your Totals sheets.");
        _periods.Controls.Add(_noPeriods);
        _periods.Resize += (s, e) => PlaceEmpty();
        // Tab starts in the weeks list, not in the Historic box
        content.TabIndex = 0; switchBar.TabIndex = 1; tiles.TabIndex = 2;
        weeksCard.TabIndex = 0; periodsCard.TabIndex = 1;

        _view.Changed += () => { App.Db.Set("books_view", _view.Index == 1 ? "history" : ""); ShowView(); };
        _range.Changed += () => { App.Db.Set("books_range", RangeWeeks[_range.Index].ToString()); _history.Range = RangeWeeks[_range.Index]; };
        int saved = App.Db.GetInt("books_range");
        _range.Index = Math.Max(0, Array.IndexOf(RangeWeeks, saved > 0 || App.Db.Get("books_range") == "0" ? saved : 13));
        _history.Range = RangeWeeks[_range.Index];
        _view.Index = App.Db.Get("books_view") == "history" ? 1 : 0;
        ShowView();
    }

    static readonly int[] RangeWeeks = { 4, 13, 52, 0 };
    readonly TableLayoutPanel _root, _tiles;
    readonly Panel _lists;
    readonly HistoryView _history;
    readonly Segmented _view, _range;
    readonly Label _rangeCap;

    // the history has its own figures, so the all-weeks tiles step aside and the charts get the room
    void ShowView()
    {
        bool h = _view.Index == 1;
        _root.SuspendLayout();
        _tiles.Visible = !h;
        _root.RowStyles[0].Height = h ? 0 : S(126);
        _lists.Visible = !h;
        _history.Visible = h;
        _range.Visible = _rangeCap.Visible = h;
        _root.ResumeLayout();
        if (h) FillHistory();
    }

    void FillHistory()
    {
        if (_view.Index != 1) return;   // (Visible is false until the page itself is on screen)
        decimal cutPct = App.Db.GetDecimal("cut_percent");
        var weeks = _allWeeks.Select(w => { var s = _summaries[w.Id]; return new HistoryView.WeekPoint(w.Number, w.Date, s.Credit.Price, s.Cash.Price, s.OurCut, s.All.Pieces); }).ToList();
        var periods = _allPeriods.Select(p => new HistoryView.PeriodPoint(p.Name, p.FromWeek, p.ToWeek, PeriodTotals(p, cutPct).toUs, p.Received)).ToList();
        _history.SetData(weeks, periods, App.Db.GetDecimal("historic_received"), App.Db.GetDecimal("we_paid"), cutPct);
    }

    void PlaceEmpty() => _noPeriods.Bounds = new Rectangle(1, _periods.ColumnHeadersHeight, Math.Max(0, _periods.ClientSize.Width - 2), Math.Max(0, _periods.ClientSize.Height - _periods.ColumnHeadersHeight - 1));

    static FlatButton WithIcon(FlatButton b, string icon, Color color)
    {
        b.IconName = icon; b.IconColor = color;
        b.Width = TextRenderer.MeasureText(b.Text, Theme.BodyBold).Width + S(18 + 8 + 34);
        return b;
    }

    static NumericUpDown Money() => new()
    {
        DecimalPlaces = 2, Maximum = 100_000_000, Minimum = 0, Width = S(110), TextAlign = HorizontalAlignment.Right, ThousandsSeparator = true, Font = Theme.Body,
    };

    static DataGridView MakeGrid()
    {
        var g = new DataGridView { Dock = DockStyle.Fill };
        Theme.StyleGrid(g);
        g.RowTemplate.Height = S(34);
        g.DataError += (s, e) => e.ThrowException = false;
        return g;
    }

    static Control Card(string title, string sub, Control grid, Padding margin, params FlatButton[] buttons)
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Margin = margin, Padding = Pad(6, 64, 7, 12) };
        var t = Theme.Label(title, Theme.H2); t.Location = Pt(18, 10);
        var s = Theme.Label(sub, Theme.Small, Theme.Muted); s.Location = Pt(19, 36);
        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = S(56), Padding = Pad(14, 10, 0, 0), BackColor = Color.White, WrapContents = false };
        foreach (var b in buttons) { b.Height = S(36); bar.Controls.Add(b); }
        card.Controls.Add(grid);
        card.Controls.Add(bar);
        card.Controls.Add(t); card.Controls.Add(s);
        return card;
    }

    long _shownVersion = -1;

    public override void OnShown()
    {
        if (IsHandleCreated) BeginInvoke(() => { if (Visible && ActiveControl is not DataGridView) _weeks.Focus(); });
        // nothing changed since the last time: the page is already right, show it straight away
        if (_shownVersion == App.Db.Version) return;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        _allWeeks = App.Db.AllWeeks().OrderByDescending(w => w.Number).ThenByDescending(w => w.Date).ToList();
        _allPeriods = App.Db.Periods();
        bool inc = App.Db.GetBool("include_responsible");
        decimal cutPct = App.Db.GetDecimal("cut_percent");
        _summaries = _allWeeks.ToDictionary(w => w.Id, w => Calc.Summarize(w, App.GarmentsFor(w), inc));

        decimal taken = 0, cut = 0;
        var weekRows = new List<DataGridViewRow>(_allWeeks.Count);
        foreach (var w in _allWeeks)
        {
            var s = _summaries[w.Id];
            taken += s.Total; cut += s.OurCut;
            var p = PeriodOf(w);
            var row = new DataGridViewRow();
            row.CreateCells(_weeks, w.Number, w.Date.ToString("ddd d MMM yy", CultureInfo.InvariantCulture), App.Money(s.Credit.Price), App.Money(s.Cash.Price),
                App.Money(s.Total), App.Money(s.OurCut), s.All.Pieces, s.Unexplained == 0 ? "—" : Theme.Flag(App.Money(s.Unexplained), -1), p?.Name ?? Theme.Flag("not settled", 0));
            if (s.Unexplained != 0) row.Cells[_weeks.Columns["Sum"].Index].Style.ForeColor = Theme.Danger;
            if (p == null) row.Cells[_weeks.Columns["Period"].Index].Style.ForeColor = Theme.Warning;
            weekRows.Add(row);
        }
        _weeks.SuspendLayout();
        _weeks.Rows.Clear();
        _weeks.Rows.AddRange(weekRows.ToArray());
        _weeks.ResumeLayout();
        _weeksFit.Refresh();

        decimal received = 0;
        var periodRows = new List<DataGridViewRow>(_allPeriods.Count);
        foreach (var p in _allPeriods)
        {
            var (total, toUs) = PeriodTotals(p, cutPct);
            received += p.Received ?? 0;
            var diff = p.Received.HasValue ? p.Received.Value - toUs : (decimal?)null;
            var row = new DataGridViewRow();
            row.CreateCells(_periods, p.Name, $"{p.FromWeek}–{p.ToWeek}", App.Money(total), App.Money(toUs),
                p.Received.HasValue ? p.Received.Value.ToString("0.##", CultureInfo.InvariantCulture) : "",
                diff.HasValue ? Theme.Flag(App.Money(diff.Value), Math.Sign(diff.Value)) : "");
            if (diff.HasValue) row.Cells[_periods.Columns["Diff"].Index].Style.ForeColor = diff.Value < 0 ? Theme.Danger : Theme.Success;
            periodRows.Add(row);
        }
        _periods.SuspendLayout();
        _periods.Rows.Clear();
        _periods.Rows.AddRange(periodRows.ToArray());
        _periods.ResumeLayout();
        _periodsFit.Refresh();
        _noPeriods.Visible = _allPeriods.Count == 0;
        PlaceEmpty();

        _tTaken.Value = App.Money(taken); _tTaken.Sub = _allWeeks.Count == 1 ? "1 week" : $"{_allWeeks.Count} weeks";
        _tCut.Value = App.Money(cut); _tCut.Sub = $"{cutPct:0.##}% of what was taken in";
        _tReceived.Value = App.Money(received); _tReceived.Sub = $"{_allPeriods.Count(p => p.Received.HasValue)} of {_allPeriods.Count} periods paid";
        _tOwed.Value = App.Money(cut - received); _tOwed.Sub = "our cut minus what was received";

        _binding = true;
        _historic.Value = Math.Clamp(App.Db.GetDecimal("historic_received"), _historic.Minimum, _historic.Maximum);
        _paid.Value = Math.Clamp(App.Db.GetDecimal("we_paid"), _paid.Minimum, _paid.Maximum);
        _binding = false;
        UpdateHistoric();
        FillHistory();
        _shownVersion = App.Db.Version;
        Perf.Log("books", clock);
    }

    void UpdateHistoric()
    {
        decimal received = _allPeriods.Sum(p => p.Received ?? 0);
        decimal h = _historic.Value, paid = _paid.Value;
        _profit.Text = App.Money(h - paid);
        _gain.Text = paid == 0 ? "—" : (h / paid).ToString("0.00", CultureInfo.InvariantCulture);
        _totalGain.Text = paid == 0 ? "—" : ((h + received) / paid).ToString("0.00", CultureInfo.InvariantCulture);
    }

    Period PeriodOf(Week w) => _allPeriods.FirstOrDefault(p => w.Number >= p.FromWeek && w.Number <= p.ToWeek);

    (decimal total, decimal toUs) PeriodTotals(Period p, decimal cutPct)
    {
        decimal total = _allWeeks.Where(w => w.Number >= p.FromWeek && w.Number <= p.ToWeek).Sum(w => _summaries[w.Id].Total);
        return (total, Math.Round(total * cutPct / 100m, 2, MidpointRounding.AwayFromZero));
    }

    void HighlightWeeks()
    {
        if (_periods.CurrentCell == null || _periods.CurrentCell.RowIndex >= _allPeriods.Count) return;
        var p = _allPeriods[_periods.CurrentCell.RowIndex];
        for (int i = 0; i < _allWeeks.Count; i++)
        {
            bool inP = _allWeeks[i].Number >= p.FromWeek && _allWeeks[i].Number <= p.ToWeek;
            _weeks.Rows[i].DefaultCellStyle.BackColor = inP ? Theme.AccentLight : Color.White;
            _weeks.Rows[i].DefaultCellStyle.Font = inP ? Theme.BodyBold : null;   // not only a tint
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
        var f = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = from, Width = S(90), Font = Theme.Body, TextAlign = HorizontalAlignment.Right };
        var t = new NumericUpDown { Minimum = 1, Maximum = 100000, Value = to, Width = S(90), Font = Theme.Body, TextAlign = HorizontalAlignment.Right };
        if (!Ask.Fields(FindForm(), "New settlement period", "Group the weeks Best Clean is paying you for, like one of your Totals sheets.", "Create period",
                ("From week", f), ("To week", t))) return;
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
        if (WorkbookIO.Import(FindForm())) OnShown();
    }

    void ExportAll() => WorkbookIO.Export(FindForm());
}
