using System.Globalization;
using DryClean.Core;
using DryCleanPro.Printing;

namespace DryCleanPro.UI;

/// <summary>
/// The weekly sheet: Credit and Cash tables, edited like Excel (formula bar, column letters, sum of the selection),
/// almost full screen. The אחראי line has its own panel on the right, with a notes box.
/// Week details, totals and notes live in a panel that slides out from the right; printing and exporting are pop-out menus.
/// Every change is kept in an undo history (Ctrl+Z / Ctrl+Y) per week.
/// </summary>
public class SheetPage : Page
{
    readonly MainForm _main;
    readonly ComboBox _weekPick;
    readonly DateTimePicker _date;
    readonly TextBox _hebDate;
    readonly NumericUpDown _number;
    readonly Panel _scroll, _body;
    readonly SectionView _credit, _cash;
    readonly ResponsiblePanel _resp;
    readonly SheetGrid _totalsGrid;
    readonly FormulaBar _formula;
    readonly SumBar _sumBar;
    readonly Label _sCredit, _sCash, _sResp, _sDisc, _sSum, _sPieces;
    readonly HeroCard _hero;
    readonly NumericUpDown _justified;
    readonly TextBox _justNote, _weekNotes;
    readonly WeekPanel _panel;
    readonly FlatButton _undoBtn, _redoBtn, _panelBtn, _respBtn;
    readonly Edge _respGap;
    readonly SheetHistory _history = new();
    Week _week;
    bool _binding;
    List<HeaderStat> _stats = new();
    SheetGrid _activeGrid;

    public override string Title => _week == null ? "Week" : $"Week {_week.Number}";
    public override string Subtitle => _week == null ? "" : _week.Date.ToString("dddd d MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"));
    public override IReadOnlyList<HeaderStat> HeaderStats => _stats;

    public SheetPage(MainForm main)
    {
        _main = main;
        Padding = Pad(20, 2, 20, 14);

        // ---------------- toolbar: week navigation on the left, actions on the right
        var bar = new Panel { Dock = DockStyle.Top, Height = S(54), BackColor = Theme.Bg };
        var left = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Padding = Pad(0, 4, 0, 0) };
        var prev = Theme.Tool("left", null, (s, e) => { EndEdits(); Step(1); }, "Previous week  " + KeysFor("sheet.prevweek")); prev.Margin = Pad(0, 0, 6, 0);
        _weekPick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font(Theme.FontName, 10.5f), Margin = new Padding(0) };
        var next = Theme.Tool("right", null, (s, e) => { EndEdits(); Step(-1); }, "Next week  " + KeysFor("sheet.nextweek")); next.Margin = Pad(6, 0, 0, 0);
        // tooltips follow the keys when they are changed in Settings
        Shortcuts.Changed += () =>
        {
            Theme.Tip(prev, "Previous week  " + KeysFor("sheet.prevweek"));
            Theme.Tip(next, "Next week  " + KeysFor("sheet.nextweek"));
        };
        var weekBox = Theme.Box(_weekPick, S(250)); weekBox.Margin = Pad(0, 1, 0, 0);
        _weekPick.AccessibleName = "Choose week";
        var newWeek = Theme.Primary("New week", (s, e) => NewWeek()); newWeek.IconName = "plus"; newWeek.IconColor = Color.White; newWeek.Width = S(136); newWeek.Height = S(40); newWeek.Margin = new Padding(S(14), -S(1), 0, 0);
        Theme.Tip(newWeek, "Start a new week  " + KeysFor("sheet.newweek"));
        var weekArrows = new ButtonGroup(prev, next) { Margin = Pad(0, 0, 8, 0) };
        left.Controls.AddRange(new Control[] { weekArrows, weekBox, newWeek });

        var right = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Padding = Pad(0, 4, 0, 0), FlowDirection = FlowDirection.LeftToRight };
        _undoBtn = Theme.Tool("undo", null, (s, e) => Undo(), "Undo  " + KeysFor("edit.undo")); _undoBtn.Margin = Pad(0, 0, 4, 0);
        _redoBtn = Theme.Tool("redo", null, (s, e) => Redo(), "Redo  " + KeysFor("edit.redo")); _redoBtn.Margin = Pad(0, 0, 4, 0);
        FlatButton historyBtn = null;
        historyBtn = Theme.Tool("history", null, (s, e) => ShowHistory(historyBtn), "Recent changes: go back to any of them"); historyBtn.Margin = Pad(0, 0, 14, 0);
        FlatButton printBtn = null, exportBtn = null;
        printBtn = Theme.Primary("Print", (s, e) => Menus.Pop(printBtn, new[]
        {
            new Menus.Item("Check and print tags", "tag", Shortcuts.Text("sheet.print"), PrintTags, Hint: "Credit tags ask for the card info password"),
            new Menus.Item("Print week summary page", "print", null, () => { if (_week != null) Reports.WeekSummary(_week, FindForm()); }),
            Menus.Sep,
            new Menus.Item("Save tags as text file", "text", null, SaveTagsText),
        }));
        printBtn.IconName = "print"; printBtn.IconColor = Color.White; printBtn.DropArrow = true; printBtn.Width = S(118); printBtn.Height = S(40); printBtn.Margin = new Padding(0, -S(1), S(8), 0);
        printBtn.AccessibleName = "Print menu";
        exportBtn = Theme.Tool("export", "Export", (s, e) => Menus.Pop(exportBtn, new[]
        {
            new Menus.Item("Export this week to Excel", "table", null, ExportExcel),
            new Menus.Item("Export this week as CSV", "text", null, ExportCsv),
            Menus.Sep,
            new Menus.Item("Export to a workbook…", "export", null, () => WorkbookIO.Export(FindForm()), Hint: "Choose the weeks, Totals, prices and customers"),
            new Menus.Item("Import from a workbook or CSV…", "import", null, () => WorkbookIO.Import(FindForm()), Hint: "Choose what to bring in"),
        }), drop: true);
        exportBtn.Margin = Pad(0, 0, 8, 0);
        _panelBtn = Theme.Tool("panel", "Week", (s, e) => TogglePanel(), "Week details, totals and notes  " + KeysFor("sheet.panel"));
        _panelBtn.Margin = new Padding(0);
        _respBtn = Theme.Tool("customers", Hebrew.Responsible, (s, e) => ShowResponsible(!_resp.Visible, remember: true), "Show or hide the person-in-charge panel");
        _respBtn.Margin = Pad(0, 0, 8, 0);
        var historyGroup = new ButtonGroup(_undoBtn, _redoBtn, historyBtn) { Margin = Pad(0, 0, 14, 0) };
        right.Controls.AddRange(new Control[] { historyGroup, printBtn, exportBtn, _respBtn, _panelBtn });
        bar.Controls.Add(left);
        bar.Controls.Add(right);

        // ---------------- body: formula bar on top, the sheet card, the אחראי panel on the right
        _body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        Controls.Add(_body);
        Controls.Add(bar);

        _formula = new FormulaBar { Dock = DockStyle.Top };
        _formula.Commit += FormulaCommit;
        _formula.Cancel += () => _activeGrid?.Focus();
        var gap = new Panel { Dock = DockStyle.Top, Height = S(8), BackColor = Theme.Bg };

        _resp = new ResponsiblePanel { Dock = DockStyle.Right };
        _resp.Changed += () => { Recalc(); Record(); };

        var sheetCard = new CardPanel { Dock = DockStyle.Fill, Padding = Pad(8, 6, 8, 10) };
        _scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White, Padding = Pad(10, 4, 10, 10) };
        _sumBar = new SumBar { Dock = DockStyle.Bottom };
        sheetCard.Controls.Add(_scroll);
        sheetCard.Controls.Add(_sumBar);
        _body.Controls.Add(sheetCard);
        _body.Controls.Add(_resp);
        _body.Controls.Add(gap);
        _body.Controls.Add(_formula);
        // drag the edge between the sheet and the אחראי panel (remembered; double-click or Settings resets it)
        _respGap = Edge.Attach(_resp, "sheet.resp", _resp.Width, S(240), S(640));

        _credit = new SectionView(Section.Credit, App.Db.GetInt("blank_credit_rows"));
        _cash = new SectionView(Section.Cash, App.Db.GetInt("blank_cash_rows"));
        _totalsGrid = new SheetGrid { ReadOnly = true, FooterRows = 0, RowHeadersVisible = true, TabStop = false, ShowLetters = false };
        _totalsGrid.ColumnHeadersHeight = S(34);
        var stack = _stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.White, Location = Pt(14, 8) };
        foreach (var v in new[] { _credit, _cash }) { v.Margin = Pad(0, 0, 0, 14); stack.Controls.Add(v); }
        var tLabel = new Label { Text = "Week totals", Font = Theme.H2, Height = S(40), AutoSize = false, Width = S(400), TextAlign = ContentAlignment.MiddleLeft };
        stack.Controls.Add(tLabel);
        stack.Controls.Add(_totalsGrid);
        _scroll.Controls.Add(stack);
        _scroll.Resize += (s, e) => { SizeSections(); if (IsHandleCreated) BeginInvoke(SizeSections); };
        SheetColumns.Changed += () => { if (_week != null) { BuildTotalsGrid(_totalsGrid.Tag as List<Garment> ?? App.ColumnsFor(_week)); Recalc(); SizeSections(); } };

        // Enter / arrows flow from one table to the next
        _credit.Grid.LeaveDown = () => _cash.FocusCell(false);
        _cash.Grid.LeaveUp = () => _credit.FocusCell(true);
        _cash.Grid.LeaveDown = () => { if (_resp.Visible) _resp.FocusFirst(); };
        _resp.Grid.LeaveUp = () => _cash.FocusCell(true);
        foreach (var v in new[] { _credit, _cash })
        {
            var view = v;
            v.Changed += () => { Recalc(); Record(); UpdateFormula(); };
            v.Grid.Enter += (s, e) => { _activeGrid = view.Grid; ScrollIntoView(view); UpdateFormula(); };
            v.CellMoved += () => { if (view.Grid.ContainsFocus || _activeGrid == view.Grid) { _activeGrid = view.Grid; UpdateFormula(); } };
        }
        _resp.Grid.Enter += (s, e) => { _activeGrid = _resp.Grid; UpdateFormula(); };
        _resp.CellMoved += () => { if (_activeGrid == _resp.Grid) UpdateFormula(); };

        // ---------------- the slide-out week panel (floats over the sheet's right edge)
        _panel = new WeekPanel { Visible = false };
        _body.Controls.Add(_panel);
        _panel.BringToFront();
        _panel.CloseRequested += () => TogglePanel(false);
        _body.Resize += (s, e) => PlacePanel();
        var f = _panel.Content;
        int W = WeekPanel.InnerWidth;

        // week details
        f.Controls.Add(WeekPanel.Caption("Week details", 2));
        _date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "ddd dd/MM/yyyy", Font = new Font(Theme.FontName, 10.5f) };
        _hebDate = new TextBox { Font = new Font(Theme.FontName, 10.5f), RightToLeft = RightToLeft.Yes };
        _number = new NumericUpDown { Minimum = 1, Maximum = 100000, Font = new Font(Theme.FontName, 10.5f) };
        _date.AccessibleName = "Week date"; _hebDate.AccessibleName = "Hebrew date"; _number.AccessibleName = "Week number";
        var details = new TableLayoutPanel { Width = W, Height = 3 * S(44), ColumnCount = 2, RowCount = 3, BackColor = Theme.Bg, Margin = Pad(0, 0, 0, 6) };
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(104)));
        details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Detail(int row, string label, Control input, int width)
        {
            details.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Theme.Muted, Font = Theme.Body, Anchor = AnchorStyles.Left, Margin = new Padding(0) }, 0, row);
            var b = Theme.Box(input, width); b.Anchor = AnchorStyles.Left; b.Margin = Pad(0, 4, 0, 4);
            details.Controls.Add(b, 1, row);
        }
        Detail(0, "Date", _date, W - S(104));
        Detail(1, "Hebrew date", _hebDate, W - S(104));
        Detail(2, "Week number", _number, S(96));
        f.Controls.Add(details);

        // totals
        f.Controls.Add(WeekPanel.Caption("This week", 10));
        _hero = new HeroCard { Width = W, Height = S(122), Margin = Pad(0, 0, 0, 8) };
        f.Controls.Add(_hero);
        var numbers = new CardPanel { Width = W, Padding = Pad(18, 10, 18, 12), Margin = Pad(0, 0, 0, 4) };
        var nf = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White };
        numbers.Controls.Add(nf);
        int IW = W - S(40);
        void Line(string caption, out Label value, bool divider = true)
        {
            var p = new LinePanel { Width = IW, Height = S(31), Margin = new Padding(0), Divider = divider };
            var c = new Label { Text = caption, AutoSize = true, Font = Theme.Body, ForeColor = Theme.Muted, Location = Pt(0, 6), BackColor = Color.Transparent };
            value = new Label { AutoSize = false, Width = S(170), Height = S(29), Location = new Point(IW - S(170), S(1)), TextAlign = ContentAlignment.MiddleRight, Font = Theme.BodyBold, BackColor = Color.Transparent };
            p.Controls.Add(c); p.Controls.Add(value);
            nf.Controls.Add(p);
        }
        Line("Credit", out _sCredit);
        Line("Cash", out _sCash);
        Line(Hebrew.Responsible, out _sResp);
        Line("Discrepancy", out _sDisc);
        Line("Sum (unexplained)", out _sSum);
        Line("Orders / pieces", out _sPieces, divider: false);
        numbers.Height = 6 * S(31) + S(30);
        f.Controls.Add(numbers);

        f.Controls.Add(WeekPanel.Caption("Justified discrepancy", 10));
        var jRow = new FlowLayoutPanel { Width = W, Height = S(40), WrapContents = false, Margin = new Padding(0), BackColor = Theme.Bg };
        _justified = new NumericUpDown { DecimalPlaces = 2, Minimum = -100000, Maximum = 100000, TextAlign = HorizontalAlignment.Right, Font = Theme.Body, AccessibleName = "Justified discrepancy" };
        _justNote = new TextBox { Font = Theme.Body, PlaceholderText = "why (e.g. tallit)", AccessibleName = "Reason for justified discrepancy" };
        var jb = Theme.Box(_justified, S(104)); jb.Margin = Pad(0, 0, 8, 0);
        var nb = Theme.Box(_justNote, W - S(112)); nb.Margin = new Padding(0);
        jRow.Controls.Add(jb); jRow.Controls.Add(nb);
        f.Controls.Add(jRow);
        f.Controls.Add(WeekPanel.Caption("Week notes", 10));
        _weekNotes = new TextBox { Height = S(52), Multiline = true, Font = Theme.Body, AccessibleName = "Week notes" };
        var wb = Theme.Box(_weekNotes, W); wb.Margin = Pad(0, 0, 0, 16);
        f.Controls.Add(wb);
        var del = Theme.DangerButton("Delete this week", (s, e) => DeleteWeek()); del.IconName = "trash"; del.IconColor = Theme.Danger; del.Width = W; del.Margin = Pad(0, 0, 0, 10);
        f.Controls.Add(del);

        // ---------------- events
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
            // a dated price change may give this date other prices: show the week at its new date's prices
            if (App.Prices.HasChanges) BeginInvoke(() => { if (_week != null) Open(_week.Id); });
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

        App.DataChanged += () =>
        {
            if (_week == null || IsDisposed) return;
            // Settings > Weekly sheet: the number of lines applies straight away, no restart
            _credit.MinRows = App.Db.GetInt("blank_credit_rows");
            _cash.MinRows = App.Db.GetInt("blank_cash_rows");
            if (App.Db.GetWeek(_week.Id) != null) { Open(_week.Id); return; }
            _week = null;          // the open week was replaced (e.g. a blank week by an import): show the newest one
            OnShown();
        };
        UpdateHistoryButtons();
    }

    static string KeysFor(string id) => Shortcuts.Text(id) is { Length: > 0 } k ? $"({k})" : "";

    public void FocusSheet() => BeginInvoke(() => _credit.FocusNewRow());

    // ------------------------------------------------------------------ formula bar and sum of the selection
    SectionView ActiveView => _activeGrid == _credit.Grid ? _credit : _activeGrid == _cash.Grid ? _cash : null;

    (SheetGrid grid, int row, int col)? _fxTarget;

    void UpdateFormula()
    {
        if (_formula.Editing) return;
        var g = _activeGrid;
        if (g?.CurrentCell == null) { _fxTarget = null; _formula.Show("", "", false); _sumBar.Show(null); return; }
        int row = g.CurrentCell.RowIndex, col = g.CurrentCell.ColumnIndex;
        _fxTarget = (g, row, col);
        string where = g == _resp.Grid ? Hebrew.Responsible : g == _credit.Grid ? "Credit" : "Cash";
        string addr = g == _resp.Grid ? (row < g.Rows.Count ? Convert.ToString(g.Rows[row].Cells[0].Value) : "") : g.Address(row, col);
        bool editable = !g.IsFooter(row) && !g.Columns[col].ReadOnly && !g.ReadOnly && !(row < g.Rows.Count && g.Rows[row].Cells[col].ReadOnly);
        _formula.Show(where + "  " + addr, g.Raw(row, col), editable);

        // sum / count / average of the numbers selected, like Excel's status bar
        if (g.SelectedCells.Count < 2 || g.SelectedCells.Count > 3000) { _sumBar.Show(null); return; }
        decimal sum = 0; int count = 0; bool money = false;
        foreach (DataGridViewCell c in g.SelectedCells)
        {
            var raw = g.Raw(c.RowIndex, c.ColumnIndex);
            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var v))
            {
                sum += v; count++;
                if (ActiveView?.IsPriceColumn(c.ColumnIndex) == true || (g == _resp.Grid && _resp.IsPriceRow(c.RowIndex))) money = true;
            }
        }
        string F(decimal v) => money ? App.Money(v) : v.ToString("#,0.##", CultureInfo.InvariantCulture);
        _sumBar.Show(count == 0 ? null : new[] { ("Average", F(count == 0 ? 0 : Math.Round(sum / count, 2))), ("Count", count.ToString()), ("Sum", F(sum)) });
    }

    void FormulaCommit(string text)
    {
        if (_fxTarget is not { } t) return;
        var (g, row, col) = t;
        if (g == _resp.Grid) _resp.SetFromFormulaBar(row, text);
        else if (g == _credit.Grid) _credit.SetFromFormulaBar(row, col, text);
        else if (g == _cash.Grid) _cash.SetFromFormulaBar(row, col, text);
        // Enter in the formula bar: back to the sheet, on the same cell (a click elsewhere keeps that click)
        if (ContainsFocus && !g.ContainsFocus && FindFocusedGrid() == null)
        {
            g.Focus();
            if (row < g.Rows.Count && col < g.Columns.Count) g.CurrentCell = g.Rows[row].Cells[col];
        }
        BeginInvoke(UpdateFormula);
    }

    // ------------------------------------------------------------------ panel
    bool _panelOpen;
    void PlacePanel()
    {
        _panel.Height = _body.ClientSize.Height;
        _panel.Left = _panelOpen ? _body.ClientSize.Width - _panel.Width : _body.ClientSize.Width;
        _panel.Top = 0;
    }

    public void TogglePanel(bool? open = null)
    {
        bool want = open ?? !_panelOpen;
        if (want == _panelOpen && _panel.Visible == want) return;
        _panelOpen = want;
        _panelBtn.BaseColor = want ? Theme.AccentLight : Color.White;
        _panelBtn.BorderColor = want ? Theme.AccentSoft : Theme.Border;
        _panelBtn.Invalidate();
        _panel.Height = _body.ClientSize.Height;
        int shown = _body.ClientSize.Width - _panel.Width, hidden = _body.ClientSize.Width;
        if (want) { _panel.Left = hidden; _panel.Visible = true; _panel.BringToFront(); }
        int from = _panel.Left, to = want ? shown : hidden;
        Anim.Run(_panel, 220, p => _panel.Left = (int)(from + (to - from) * p), () => { if (!_panelOpen) _panel.Visible = false; else _panel.FocusFirst(); });
    }

    bool EditingText => ActiveControl is TextBoxBase || (FindFocusedGrid()?.IsCurrentCellInEditMode ?? false)
                        || (FindForm()?.ActiveControl is TextBoxBase) || ContainsFocus && GetFocused() is TextBoxBase;

    public override bool RunCommand(string id)
    {
        switch (id)
        {
            case "edit.undo": if (EditingText) return false; Undo(); return true;
            case "edit.redo": if (EditingText) return false; Redo(); return true;
            case "sheet.print": PrintTags(); return true;
            case "sheet.panel": TogglePanel(); return true;
            case "sheet.newweek": NewWeek(); return true;
            case "sheet.prevweek": EndEdits(); if (!Step(1)) Toast.Show(FindForm(), "This is the first week"); return true;
            case "sheet.nextweek": EndEdits(); if (!Step(-1)) Toast.Show(FindForm(), "This is the newest week"); return true;
            case "sheet.find":
                if (FindFocusedGrid() is { } g && g.IsCurrentCellInEditMode) g.EndEdit();
                if (_activeGrid == _cash.Grid) { Toast.Show(FindForm(), "Customers are looked up on Credit lines"); return true; }
                if (_activeGrid != _credit.Grid) _credit.FocusNewRow();
                _credit.FindCustomer();
                return true;
        }
        return false;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && _panelOpen) { TogglePanel(false); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    static Control GetFocused()
    {
        var c = Form.ActiveForm?.ActiveControl;
        while (c is ContainerControl cc && cc.ActiveControl != null) c = cc.ActiveControl;
        return c;
    }
    DataGridView FindFocusedGrid() => new[] { _credit.Grid, _cash.Grid, _resp.Grid }.FirstOrDefault(g => g.ContainsFocus);

    // ------------------------------------------------------------------ history (undo / redo)
    void Record()
    {
        if (_week == null || _binding) return;
        _history.Record(_week);
        UpdateHistoryButtons();
    }

    void Undo()
    {
        if (_week == null) return;
        var state = _history.Undo(_week.Id, SheetHistory.Capture(_week));
        if (state == null) { Toast.Show(FindForm(), "Nothing to undo"); return; }
        Apply(state.Value.state, "Undid: " + state.Value.label);
    }

    void Redo()
    {
        if (_week == null) return;
        var state = _history.Redo(_week.Id, SheetHistory.Capture(_week));
        if (state == null) { Toast.Show(FindForm(), "Nothing to redo"); return; }
        Apply(state.Value.state, "Redid: " + state.Value.label);
    }

    void ShowHistory(Control anchor)
    {
        if (_week == null) return;
        var list = _history.Recent(_week.Id, 12);
        var items = new List<Menus.Item>();
        if (list.Count == 0) items.Add(new Menus.Item("No changes yet this session", "history"));
        else
        {
            items.Add(new Menus.Item("Go back to before…", null) );
            for (int i = 0; i < list.Count; i++)
            {
                int steps = i + 1;
                var (label, at) = list[i];
                items.Add(new Menus.Item($"{label}", "undo", at.ToString("HH:mm"), () => { for (int k = 0; k < steps; k++) Undo(); }));
            }
        }
        Menus.Pop(anchor, items, alignRight: true);
    }

    void Apply(SheetHistory.State state, string message)
    {
        SheetHistory.Restore(state, _week, App.Db);
        _history.SetCurrent(_week.Id, state);
        Open(_week.Id);
        UpdateHistoryButtons();
        Toast.Show(FindForm(), message);
    }

    void UpdateHistoryButtons()
    {
        long id = _week?.Id ?? 0;
        _undoBtn.Enabled = _history.CanUndo(id);
        _redoBtn.Enabled = _history.CanRedo(id);
    }

    // ------------------------------------------------------------------ loading
    bool _respInit;
    public override void OnShown()
    {
        if (!_respInit) { _respInit = true; InitResponsible(); }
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
        _activeGrid ??= _credit.Grid;
        BuildTotalsGrid(cols);
        SizeSections();
        _scroll.ResumeLayout();
        _scroll.AutoScrollPosition = new Point(0, 0);
        Recalc();
        _history.Ensure(w);
        UpdateHistoryButtons();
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

    /// <summary>+1 = the week before (the list is newest first), -1 = the week after. False at either end.</summary>
    bool Step(int d)
    {
        int i = _weekPick.SelectedIndex + d;
        if (i < 0 || i >= _weekPick.Items.Count) return false;
        _weekPick.SelectedIndex = i;
        return true;
    }

    /// <summary>Finishes a cell being typed in, so it is saved before another week opens.</summary>
    void EndEdits()
    {
        foreach (var g in new[] { _credit.Grid, _cash.Grid, _resp.Grid })
            if (g.IsCurrentCellInEditMode) g.EndEdit();
        Validate();
    }

    void SaveHeader()
    {
        if (_week == null) return;
        if (App.Db.WeekList().Any(x => x.Id != _week.Id && x.Number == _week.Number))
            Toast.Show(FindForm(), $"Another week is already number {_week.Number}", error: true);
        App.Db.SaveWeek(_week);
        Record();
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
    FlowLayoutPanel _stack;

    /// <summary>
    /// The אחראי panel beside the sheet. Remembered; the first time it is shown only on wide screens,
    /// so a laptop keeps the whole sheet in view (the toolbar button brings it back).
    /// </summary>
    void ShowResponsible(bool show, bool remember)
    {
        if (remember) App.Db.Set("resp_panel", show ? "1" : "0");
        _resp.Visible = _respGap.Visible = show;
        _respBtn.BaseColor = show ? Theme.AccentLight : Color.White;
        _respBtn.BorderColor = show ? Theme.AccentSoft : Theme.Border;
        _respBtn.Invalidate();
        if (!show && _resp.ContainsFocus) _cash.FocusCell(true);
    }

    void InitResponsible()
    {
        var saved = App.Db.Get("resp_panel");
        bool show = saved.Length > 0 ? saved == "1" : Screen.FromControl(this).WorkingArea.Width / Dpi.Scale >= 1500;
        ShowResponsible(show, remember: false);
    }

    void SizeSections()
    {
        // as wide as the window, or wider (then the sheet scrolls sideways) so no column gets squeezed
        // as wide as its columns (they can be widened by dragging, like Excel); the card scrolls sideways when needed
        int need = Math.Max(_credit.NeededWidth, _cash.NeededWidth);
        int w = Math.Max(need, _scroll.ClientSize.Width - _scroll.Padding.Horizontal - 2);
        foreach (var v in new[] { _credit, _cash }) v.FitWidth(w);   // Notes takes the room that is left
        _totalsGrid.Width = Math.Min(w, _totalsGrid.Columns.Cast<DataGridViewColumn>().Sum(c => c.Width) + _totalsGrid.RowHeadersWidth + 2);
        _totalsGrid.Height = _totalsGrid.ColumnHeadersHeight + _totalsGrid.Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 2;
        // After the window gets narrower, make the scroll area shrink too (WinForms keeps the old width otherwise).
        _stack.PerformLayout();
        _scroll.PerformLayout();
        if (_stack.Right <= _scroll.ClientSize.Width && _scroll.HorizontalScroll.Value != 0)
            _scroll.AutoScrollPosition = new Point(0, -_scroll.AutoScrollPosition.Y);
    }

    void ScrollIntoView(Control c)
    {
        try { _scroll.ScrollControlIntoView(c); } catch { }
    }

    void BuildTotalsGrid(List<Garment> cols)
    {
        _totalsGrid.Columns.Clear();
        void Col(string h, int w, DataGridViewContentAlignment a) =>
            _totalsGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, Width = w, SortMode = DataGridViewColumnSortMode.NotSortable, DefaultCellStyle = { Alignment = a }, Resizable = DataGridViewTriState.False });
        // lines up with the Credit and Cash columns above (same widths)
        Col("", SheetColumns.Width("name") + SheetColumns.Width("id"), DataGridViewContentAlignment.MiddleRight);
        foreach (var g in cols) Col(g.Name, SheetColumns.Width("g" + g.Id, g.IsMain), DataGridViewContentAlignment.MiddleCenter);
        Col("Price", SheetColumns.Width("price"), DataGridViewContentAlignment.MiddleRight);
        _totalsGrid.Rows.Clear();
        _totalsGrid.Rows.Add(1);
        _totalsGrid.DefaultCellStyle.Font = new Font(Theme.FontName, 10f, FontStyle.Bold);
        _totalsGrid.DefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
        _totalsGrid.Tag = cols;
    }

    // ------------------------------------------------------------------ totals
    void Recalc()
    {
        if (_week == null) return;
        bool inc = App.Db.GetBool("include_responsible");
        var s = Calc.Summarize(_week, App.GarmentsFor(_week), inc);
        _sCredit.Text = App.Money(s.Credit.Price);
        _sCash.Text = App.Money(s.Cash.Price);
        _sResp.Text = App.Money(s.Responsible.Price) + (inc ? "" : " (not in total)");
        _sResp.ForeColor = inc ? Theme.Text : Theme.Muted;
        _resp.SetTotal(s.Responsible.Price, inc);
        _sDisc.Text = s.Discrepancy == 0 ? App.Money(0) : Theme.Flag(App.Money(s.Discrepancy), 0);
        _sDisc.ForeColor = s.Discrepancy == 0 ? Theme.Text : Theme.Warning;
        _sSum.Text = s.Unexplained == 0 ? Theme.Flag(App.Money(0), 1) : Theme.Flag(App.Money(s.Unexplained), -1);
        _sSum.ForeColor = s.Unexplained == 0 ? Theme.Success : Theme.Danger;
        _hero.Set(s.Total, s.All.Orders, s.All.Pieces);
        _sPieces.Text = $"{s.All.Orders} / {s.All.Pieces}";
        _stats = new List<HeaderStat>
        {
            new("Total taken in", App.Money(s.Total), Theme.Accent),
            new("Orders · pieces", $"{s.All.Orders} · {s.All.Pieces}", Theme.Accent2),
            new("Unexplained", s.Unexplained == 0 ? App.Money(0) : Theme.Flag(App.Money(s.Unexplained), -1), s.Unexplained == 0 ? Theme.Success : Theme.Danger, s.Unexplained == 0 ? Theme.Success : Theme.Danger),
        };
        _main.UpdateTitle();

        // the Multiplier row is not on the sheet any more (it is still in the Excel export and the summary printout)
        if (_totalsGrid.Tag is List<Garment> cols && _totalsGrid.Rows.Count == 1)
        {
            var t = _totalsGrid.Rows[0].Cells;
            t[0].Value = inc ? "Credit + Cash + " + Hebrew.Responsible : "Credit + Cash";
            for (int i = 0; i < cols.Count; i++) t[1 + i].Value = s.All.Count(cols[i].Id).ToString();
            t[1 + cols.Count].Value = App.Money(s.All.Price);
        }
    }

    // ------------------------------------------------------------------ outputs
    bool RunChecks(string action)
    {
        var problems = TagBuilder.Check(_week, App.GarmentsFor(_week), App.Customers);
        if (problems.Count == 0) return true;
        var text = string.Join("\n", problems.Take(25).Select(p => "• " + p)) + (problems.Count > 25 ? $"\n…and {problems.Count - 25} more" : "");
        return Ask.Show(FindForm(), $"Please check these before you {action}:\n\n{text}\n\n{action[..1].ToUpper() + action[1..]} anyway?",
            "Check the sheet", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
    }

    List<Tag> BuildTags() => TagBuilder.Build(_week, App.ColumnsFor(_week), App.Customers, App.Currency);

    /// <summary>Credit tags carry the card info (Info 1-3), so they need the card info password. Without it, tags print without that info.</summary>
    List<Tag> TagsWithCardGate(string action)
    {
        var tags = BuildTags();
        bool hasCard = tags.Any(t => t.Section == Section.Credit && t.Payment.Any(p => !string.IsNullOrWhiteSpace(p)));
        if (!hasCard || Security.UnlockCard(FindForm(), $"Credit tags show the card info (Info 1-3). Type the card info password to {action}.")) return tags;
        if (Ask.Show(FindForm(), $"No password, so the card info can't be used.\n\n{action[..1].ToUpper() + action[1..]} without the card info?", "Card info",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return null;
        foreach (var t in tags.Where(t => t.Section == Section.Credit)) for (int i = 0; i < t.Payment.Count; i++) t.Payment[i] = "";
        return tags;
    }

    void PrintTags()
    {
        if (_week == null) return;
        if (FindFocusedGrid() is { IsCurrentCellInEditMode: true } eg) eg.EndEdit();
        if (!RunChecks("print the tags")) return;
        var tags = TagsWithCardGate("print the tags");
        if (tags == null) return;
        // the week summary goes on the אחראי tag (never "Our cut")
        var marker = tags.LastOrDefault(t => t.IsResponsibleMarker);
        if (marker != null) marker.Summary.AddRange(TagBuilder.SummaryLines(_week, Calc.Summarize(_week, App.GarmentsFor(_week), App.Db.GetBool("include_responsible")), App.Currency));
        TagPrinter.Print(tags, FindForm());
    }

    void SaveTagsText()
    {
        if (_week == null) return;
        if (!RunChecks("save the tags")) return;
        var tags = TagsWithCardGate("save the tags");
        if (tags == null) return;
        using var dlg = new SaveFileDialog { Filter = "Text file|*.txt", FileName = "Generated Tags.txt", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop) };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        File.WriteAllText(dlg.FileName, TagBuilder.ToText(tags), new System.Text.UTF8Encoding(false));
        Toast.Show(FindForm(), "Tags saved");
    }

    void ExportExcel()
    {
        if (_week == null) return;
        using var dlg = new SaveFileDialog { Filter = "Excel workbook|*.xlsx", FileName = $"Week {_week.Number} {_week.Date:yyyy-MM-dd}.xlsx" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            SheetExport.ExportWeek(_week, App.GarmentsFor(_week), App.Db.GetBool("include_responsible"), dlg.FileName);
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
            File.WriteAllText(dlg.FileName, SheetExport.WeekCsv(_week, App.GarmentsFor(_week), App.Db.GetBool("include_responsible")), new System.Text.UTF8Encoding(true));
            Toast.Show(FindForm(), "CSV saved");
        }
        catch (IOException ex) { Ask.Show(FindForm(), "Could not save. Is the file open?\n\n" + ex.Message, "Export", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}

/// <summary>The gradient card in the week panel: the week's total (counts up when it changes), orders and pieces. No "Our cut" here: workers see this.</summary>
public class HeroCard : Control
{
    decimal _total, _shownTotal;
    int _orders, _pieces;
    static readonly Font BigFont = new(Theme.FontName, 24f, FontStyle.Bold);
    static readonly Font CapFont = new(Theme.FontName, 8f, FontStyle.Bold);
    public HeroCard()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }
    public void Set(decimal total, int orders, int pieces)
    {
        decimal from = _shownTotal;
        _total = total; _orders = orders; _pieces = pieces;
        AccessibleName = $"{App.Money(total)} taken in this week, {orders} orders, {pieces} pieces";
        Anim.Run(this, from == total ? 0 : 650, p =>
        {
            _shownTotal = p >= 1 ? total : from + (total - from) * (decimal)p;
            if (!IsDisposed) Invalidate();
        });
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var r = new RectangleF(S(1f), 0, Width - S(3f), Height - S(7f));
        Theme.Shadow(g, r, S(14f), 26, Theme.Accent);
        using var path = Theme.Rounded(r, S(14f));
        using (var br = Theme.Gradient(r, Color.FromArgb(17, 64, 72), Theme.Accent, Color.FromArgb(8, 145, 178), 25f)) g.FillPath(br, path);
        g.SetClip(path);
        using (var c1 = new SolidBrush(Color.FromArgb(28, 255, 255, 255))) g.FillEllipse(c1, r.Right - S(110f), r.Y - S(50f), S(170f), S(170f));
        using (var c2 = new SolidBrush(Color.FromArgb(18, 255, 255, 255))) g.FillEllipse(c2, r.Right - S(60f), r.Bottom - S(50f), S(110f), S(110f));
        g.ResetClip();
        var soft = Color.FromArgb(207, 241, 248);
        TextRenderer.DrawText(g, "TOTAL TAKEN IN", CapFont, Pt(18, 14), soft);
        TextRenderer.DrawText(g, App.Money(Math.Round(_shownTotal, 2)), BigFont, Pt(14, 30), Color.White);
        var strip = new RectangleF(r.X + S(12f), r.Bottom - S(36f), r.Width - S(24f), S(26f));
        using (var sp = Theme.Rounded(strip, S(8f)))
        using (var sb = new SolidBrush(Color.FromArgb(38, 255, 255, 255))) g.FillPath(sb, sp);
        var text = _total == 0 && _orders == 0 ? "No orders yet. Type the first one in Credit or Cash."
            : $"{_orders} {(_orders == 1 ? "order" : "orders")}  ·  {_pieces} {(_pieces == 1 ? "piece" : "pieces")}";
        TextRenderer.DrawText(g, text, Theme.Small, Rectangle.Round(strip), soft, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>The panel that slides out from the right of the sheet: a soft edge shadow, a header with a close button, and scrolling content.</summary>
public class WeekPanel : Panel
{
    public static int PanelWidth => S(360);
    public static int InnerWidth => PanelWidth - S(56);
    public FlowLayoutPanel Content { get; }
    public event Action CloseRequested;
    static readonly Font TitleFont = new(Theme.FontName, 13f, FontStyle.Bold);

    public WeekPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Width = PanelWidth;
        BackColor = Theme.Bg;
        Padding = Pad(16, 58, 6, 0);
        Content = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            BackColor = Theme.Bg, Padding = Pad(8, 0, 8, 12),
        };
        Controls.Add(Content);
        var close = Theme.Tool("close", null, (s, e) => CloseRequested?.Invoke(), "Close  (Esc)");
        close.Location = new Point(PanelWidth - S(52), S(10));
        close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        Controls.Add(close);
        close.BringToFront();
        AccessibleName = "Week panel";
    }

    public void FocusFirst() { }

    public static Label Caption(string text, int top) => new()
    {
        Text = text.ToUpperInvariant(), Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, Margin = Pad(2, top, 0, 6),
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        // soft shadow along the left edge so the panel reads as a layer over the sheet
        using (var sh = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, S(10), Math.Max(1, Height)), Color.FromArgb(40, 12, 30, 40), Color.FromArgb(0, 12, 30, 40), 0f))
            g.FillRectangle(sh, 0, 0, S(10), Height);
        using (var edge = new Pen(Theme.Border)) g.DrawLine(edge, 0, 0, 0, Height);
        TextRenderer.DrawText(g, "Week", TitleFont, Pt(24, 16), Theme.Text);
        TextRenderer.DrawText(g, "details, totals and notes", Theme.Small, new Point(S(24) + TextRenderer.MeasureText("Week", TitleFont).Width, S(21)), Theme.Muted);
    }
}

/// <summary>
/// Undo / redo for the weekly sheet. After every change the whole week (header and rows, at most ~100 rows) is captured as a
/// compact snapshot; undo puts the previous one back in one database transaction. Kept per week for this session.
/// </summary>
public class SheetHistory
{
    public record RowState(int S, int P, string N, string I, Dictionary<long, int> C, decimal? O, string No, bool Pu);
    public record State(int Number, DateTime Date, string Heb, string Notes, decimal Just, string JustNote, List<RowState> Rows, string Key);

    sealed class Track { public State Current; public readonly List<(State state, string label, DateTime at)> Undo = new(), Redo = new(); }
    readonly Dictionary<long, Track> _tracks = new();
    const int Max = 150;

    public static State Capture(Week w)
    {
        var rows = w.Rows.Where(r => !r.IsEmpty).OrderBy(r => r.Section).ThenBy(r => r.Position)
            .Select(r => new RowState((int)r.Section, r.Position, r.Name ?? "", r.IdPhone ?? "", new Dictionary<long, int>(r.Counts.Where(k => k.Value != 0)), r.PriceOverride, r.Notes ?? "", r.PickedUp))
            .ToList();
        var key = System.Text.Json.JsonSerializer.Serialize(new { w.Number, w.Date, w.HebrewDate, w.Notes, w.JustifiedDiscrepancy, w.JustifiedNote, rows });
        return new State(w.Number, w.Date, w.HebrewDate ?? "", w.Notes ?? "", w.JustifiedDiscrepancy, w.JustifiedNote ?? "", rows, key);
    }

    public static void Restore(State s, Week w, Db db)
    {
        w.Number = s.Number; w.Date = s.Date; w.HebrewDate = s.Heb; w.Notes = s.Notes; w.JustifiedDiscrepancy = s.Just; w.JustifiedNote = s.JustNote;
        db.SaveWeek(w);
        var rows = s.Rows.Select(r => new OrderRow
        {
            WeekId = w.Id, Section = (Section)r.S, Position = r.P, Name = r.N, IdPhone = r.I, Counts = new Dictionary<long, int>(r.C), PriceOverride = r.O, Notes = r.No, PickedUp = r.Pu,
        }).ToList();
        db.ReplaceWeekRows(w.Id, rows);
    }

    Track For(long id) => _tracks.TryGetValue(id, out var t) ? t : _tracks[id] = new Track();
    public void Ensure(Week w) { var t = For(w.Id); t.Current ??= Capture(w); }
    public void SetCurrent(long weekId, State s) => For(weekId).Current = s;
    public bool CanUndo(long id) => _tracks.TryGetValue(id, out var t) && t.Undo.Count > 0;
    public bool CanRedo(long id) => _tracks.TryGetValue(id, out var t) && t.Redo.Count > 0;

    public void Record(Week w)
    {
        var t = For(w.Id);
        var now = Capture(w);
        if (t.Current == null) { t.Current = now; return; }
        if (now.Key == t.Current.Key) return;
        t.Undo.Add((t.Current, Describe(t.Current, now), DateTime.Now));
        if (t.Undo.Count > Max) t.Undo.RemoveAt(0);
        t.Redo.Clear();
        t.Current = now;
    }

    public (State state, string label)? Undo(long id, State live)
    {
        var t = For(id);
        if (t.Undo.Count == 0) return null;
        var (state, label, _) = t.Undo[^1];
        t.Undo.RemoveAt(t.Undo.Count - 1);
        t.Redo.Add((live, label, DateTime.Now));
        return (state, label);
    }

    public (State state, string label)? Redo(long id, State live)
    {
        var t = For(id);
        if (t.Redo.Count == 0) return null;
        var (state, label, _) = t.Redo[^1];
        t.Redo.RemoveAt(t.Redo.Count - 1);
        t.Undo.Add((live, label, DateTime.Now));
        return (state, label);
    }

    /// <summary>Most recent first.</summary>
    public List<(string label, DateTime at)> Recent(long id, int n) =>
        _tracks.TryGetValue(id, out var t) ? t.Undo.AsEnumerable().Reverse().Take(n).Select(x => (x.label, x.at)).ToList() : new();

    /// <summary>A short human description of what changed between two snapshots.</summary>
    static string Describe(State a, State b)
    {
        if (a.Date != b.Date) return "Week date";
        if (a.Number != b.Number) return "Week number";
        if (a.Heb != b.Heb) return "Hebrew date";
        if (a.Just != b.Just || a.JustNote != b.JustNote) return "Justified discrepancy";
        if (a.Notes != b.Notes) return "Week notes";
        static string Sec(int s) => s switch { 0 => "Credit", 1 => "Cash", _ => Hebrew.Responsible };
        static string Same(RowState r) => System.Text.Json.JsonSerializer.Serialize(r);
        var before = a.Rows.ToDictionary(r => (r.S, r.P));
        var after = b.Rows.ToDictionary(r => (r.S, r.P));
        var changed = after.Keys.Union(before.Keys).Where(k => !before.TryGetValue(k, out var x) || !after.TryGetValue(k, out var y) || Same(x) != Same(y))
            .OrderBy(k => k.S).ThenBy(k => k.P).ToList();
        if (changed.Count == 0) return "Edit";
        // rows that only moved (inserted / deleted / moved lines)
        if (a.Rows.Count == b.Rows.Count && changed.Count > 1 && a.Rows.Select(r => r with { P = 0 }).Select(Same).OrderBy(x => x).SequenceEqual(b.Rows.Select(r => r with { P = 0 }).Select(Same).OrderBy(x => x)))
            return "Lines moved";
        var k0 = changed[0];
        var row = after.TryGetValue(k0, out var ra) ? ra : before[k0];
        string what = !before.ContainsKey(k0) ? "added" : !after.ContainsKey(k0) ? "removed" : "edited";
        var name = string.IsNullOrWhiteSpace(row.N) ? row.I : row.N;
        var label = $"{Sec(k0.S)} line {k0.P + 1}{(string.IsNullOrWhiteSpace(name) ? "" : $" ({name})")} {what}";
        return changed.Count > 1 ? label + $" +{changed.Count - 1}" : label;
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
