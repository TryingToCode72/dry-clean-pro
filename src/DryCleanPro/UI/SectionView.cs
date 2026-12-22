using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// Column widths of the weekly sheet, shared by Credit, Cash and the Totals row and remembered between runs.
/// Drag a column edge in any of them and all follow. Kept in 100 % pixels, so they look the same at any screen scale.
/// </summary>
public static class SheetColumns
{
    static readonly Dictionary<string, int> Defaults = new() { ["name"] = 160, ["id"] = 98, ["count"] = 58, ["extra"] = 54, ["price"] = 92, ["notes"] = 200, ["lookup"] = 150 };
    static Dictionary<string, int> _w;
    public static event Action Changed;

    /// <summary>Width in screen pixels for a column key ("name", "id", "price", "notes", "lookup", or "g&lt;garment id&gt;").</summary>
    public static int Width(string key, bool main = true)
    {
        _w ??= new();
        if (!_w.TryGetValue(key, out int w))
        {
            w = int.TryParse(App.Db.Get("colw." + key), out int saved) && saved >= 30 ? saved
                : Defaults.TryGetValue(key, out int d) ? d : main ? Defaults["count"] : Defaults["extra"];
            _w[key] = w;
        }
        return S(w);
    }

    public static void Set(string key, int screenPixels)
    {
        int w = Math.Max(30, (int)Math.Round(screenPixels / Dpi.Scale));
        _w ??= new();
        if (_w.TryGetValue(key, out int old) && old == w) return;
        _w[key] = w;
        App.Db.Set("colw." + key, w.ToString());
        Changed?.Invoke();
    }

    public static void Reset()
    {
        foreach (var k in (_w ?? new()).Keys.ToList()) App.Db.Set("colw." + k, "");
        _w = null;
        Changed?.Invoke();
    }
}

/// <summary>One table of the weekly sheet (Credit or Cash), edited like Excel and saved as you type.</summary>
public class SectionView : Panel
{
    readonly Section _section;
    readonly SheetGrid _grid;
    readonly SectionHeader _title;
    Week _week;
    List<OrderRow> _rows = new();
    List<Garment> _cols = new();
    /// <summary>Every garment at this week's prices (dated price changes).</summary>
    List<Garment> _prices = new();
    int _minRows;
    bool _sizing;

    /// <summary>Raised after any change, so the totals can be recalculated.</summary>
    public event Action Changed;
    /// <summary>Raised when the current cell or selection moves (formula bar, sum bar).</summary>
    public event Action CellMoved;
    static readonly Font TotalFont = new(Theme.FontName, 10f, FontStyle.Bold);
    public SheetGrid Grid => _grid;
    public Section Section => _section;
    /// <summary>Lines the table always shows (Settings > Weekly sheet). Takes effect at the next Bind.</summary>
    public int MinRows { get => _minRows; set => _minRows = Math.Max(1, value); }

    static AutoCompleteStringCollection _names;
    static AutoCompleteStringCollection Names
    {
        get
        {
            if (_names != null) return _names;
            _names = new AutoCompleteStringCollection();
            foreach (var c in App.Customers.Values)
                foreach (var n in new[] { c.NameEn, c.NameHe })
                    if (!string.IsNullOrWhiteSpace(n) && !_names.Contains(n.Trim())) _names.Add(n.Trim());
            return _names;
        }
    }

    public SectionView(Section section, int minRows)
    {
        _section = section;
        _minRows = Math.Max(1, minRows);
        BackColor = Color.White;
        Padding = new Padding(0);
        _title = new SectionHeader(section) { Dock = DockStyle.Top, Height = S(46) };
        _grid = new SheetGrid { Dock = DockStyle.Top, FooterRows = section == Section.Responsible ? 0 : 1 };
        Controls.Add(_grid);
        Controls.Add(_title);
        App.DataChanged += () => _names = null;

        _grid.SetCellText = SetCellText;
        _grid.CellsChanged = rows => Commit(rows);
        _grid.AddRowForPaste = () => { InsertBlank(_rows.Count); return true; };
        _grid.RawText = RawText;
        _grid.CellEndEdit += (s, e) =>
        {
            if (e.RowIndex < 0 || _grid.IsFooter(e.RowIndex)) return;
            var text = Convert.ToString(_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value) ?? "";
            int row = e.RowIndex;
            bool nameTyped = Kind(e.ColumnIndex) == ColKind.Name;
            if (SetCellText(row, e.ColumnIndex, text))
                BeginInvoke(() =>
                {
                    Commit(new[] { row });
                    // typed a name with no customer ID: if it fits several customers (or one, loosely), offer them straight away
                    if (nameTyped && _section == Section.Credit && row < _rows.Count && string.IsNullOrWhiteSpace(_rows[row].IdPhone)
                        && CustomerLookup.Candidates(_rows[row].Name, App.Customers.Values).Count > 0)
                        PickCustomer(row, auto: true);
                });
            else BeginInvoke(() => RenderRow(row));
        };
        _grid.CellBeginEdit += (s, e) =>
        {
            if (_grid.IsFooter(e.RowIndex)) { e.Cancel = true; return; }
            // edit the raw number, not "₪ 70.00"
            if (Kind(e.ColumnIndex) == ColKind.Price && e.RowIndex < _rows.Count)
                _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = RawText(e.RowIndex, e.ColumnIndex);
        };
        _grid.EditingControlShowing += (s, e) =>
        {
            // names of customers on file pop up while typing a Credit name
            if (e.Control is not TextBox tb) return;
            try
            {
                bool names = _section == Section.Credit && _grid.CurrentCell != null && Kind(_grid.CurrentCell.ColumnIndex) == ColKind.Name;
                tb.AutoCompleteMode = names ? AutoCompleteMode.SuggestAppend : AutoCompleteMode.None;
                tb.AutoCompleteSource = names ? AutoCompleteSource.CustomSource : AutoCompleteSource.None;
                if (names) tb.AutoCompleteCustomSource = Names;
            }
            catch (Exception) { /* autocomplete is a nice extra; never block typing */ }
        };
        _grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && _section == Section.Credit && (Kind(e.ColumnIndex) is ColKind.IdPhone or ColKind.Lookup)) PickCustomer(e.RowIndex);
        };
        _grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Insert && e.Modifiers == Keys.None && _grid.CurrentCell != null) { InsertAt(_grid.CurrentCell.RowIndex); e.Handled = true; }
            if (e.KeyCode == Keys.Delete && e.Control) { DeleteSelectedRows(); e.Handled = true; }
        };
        _grid.CellToolTipTextNeeded += (s, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rows.Count) return;
            var r = _rows[e.RowIndex];
            if (Kind(e.ColumnIndex) == ColKind.Price && Calc.HasManualPrice(r, _prices))
                e.ToolTipText = $"Typed by hand. Calculated price is {App.Money(Calc.Calculated(r, _prices))}. Clear the cell to use the calculated price.";
            if (Kind(e.ColumnIndex) == ColKind.IdPhone && _section == Section.Credit)
                e.ToolTipText = "Customer ID. Type a name and the ID fills itself in; or double-click / " + FindKeys + " to look a customer up.";
        };
        _grid.CurrentCellChanged += (s, e) => CellMoved?.Invoke();
        _grid.SelectionChanged += (s, e) => CellMoved?.Invoke();
        _grid.GotFocus += (s, e) => CellMoved?.Invoke();
        _grid.ColumnWidthChanged += (s, e) =>
        {
            if (_sizing || e.Column.Tag is not ColTag tag) return;
            SheetColumns.Set(WidthKey(tag), e.Column.Width);
        };
        SheetColumns.Changed += ApplyWidths;
        _grid.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) Menus.ShowAt(_grid, Cursor.Position, MenuItems()); };
        _grid.KeyDown += (s, e) =>
        {
            if ((e.KeyCode == Keys.Apps || (e.KeyCode == Keys.F10 && e.Shift)) && _grid.CurrentCell != null && !_grid.IsCurrentCellInEditMode)
            {
                var r = _grid.GetCellDisplayRectangle(_grid.CurrentCell.ColumnIndex, _grid.CurrentCell.RowIndex, false);
                Menus.ShowAt(_grid, _grid.PointToScreen(new Point(r.Left + S(8), r.Bottom)), MenuItems());
                e.Handled = true;
            }
        };
        _grid.CellMouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.ColumnIndex >= 0 && !_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Selected)
                _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        };
    }

    static string FindKeys => Shortcuts.Text("sheet.find") is { Length: > 0 } k ? k : "the find key";

    List<Menus.Item> MenuItems()
    {
        var items = new List<Menus.Item>
        {
            new("Insert line above", "plus", "Ins", () => { if (_grid.CurrentCell != null) InsertAt(_grid.CurrentCell.RowIndex); }),
            new("Move line up", "up", null, () => MoveRow(-1)),
            new("Move line down", "down", null, () => MoveRow(1)),
        };
        if (_section == Section.Credit)
        {
            items.Add(Menus.Sep);
            items.Add(new("Find a customer…", "search", Shortcuts.Text("sheet.find"), FindCustomer));
            items.Add(new("Card didn't go through…", "alert", null, FlagCard, Hint: "Puts the customer on the Customers page list until paid"));
        }
        items.Add(Menus.Sep);
        items.Add(new("Cut", "export", "Ctrl+X", () => { _grid.CopySelection(); _grid.ClearSelection_(); }));
        items.Add(new("Copy", "table", "Ctrl+C", _grid.CopySelection));
        items.Add(new("Paste", "import", "Ctrl+V", () => _grid.Paste()));
        items.Add(new("Fill down", "down", "Ctrl+D", _grid.FillDown));
        items.Add(Menus.Sep);
        items.Add(new("Delete line", "trash", "Ctrl+Del", DeleteSelectedRows, Danger: true));
        return items;
    }

    /// <summary>Right-click a Credit line: flag the customer's card for this week's order (its price as the amount).</summary>
    void FlagCard()
    {
        if (_grid.CurrentCell == null || _week == null) return;
        int row = _grid.CurrentCell.RowIndex;
        if (row < 0 || row >= _rows.Count) return;
        var r = _rows[row];
        if (r.CustomerId is not long id || !App.Customers.ContainsKey(id))
        {
            Toast.Show(FindForm(), "Give the line a customer ID from the list first", error: true);
            return;
        }
        if (App.OpenFlags(id).Any(f => f.WeekNumber == _week.Number))
        {
            Toast.Show(FindForm(), $"Already flagged for week {_week.Number}: see the Customers page");
            return;
        }
        if (CardFlagUi.Add(FindForm(), id, _week.Number, _week.Date, Calc.Price(r, _prices), r.Notes)) RenderAll();
    }

    /// <summary>The find-a-customer shortcut: looks up the customer for the current Credit line.</summary>
    public void FindCustomer()
    {
        if (_section == Section.Credit && _grid.CurrentCell != null) PickCustomer(_grid.CurrentCell.RowIndex);
    }

    // ------------------------------------------------------------------ columns
    enum ColKind { Name, IdPhone, Count, Price, Notes, Lookup }
    record ColTag(ColKind Kind, long GarmentId, bool Main = true);
    ColKind Kind(int col) => col >= 0 && col < _grid.Columns.Count ? ((ColTag)_grid.Columns[col].Tag).Kind : ColKind.Notes;
    public bool IsPriceColumn(int col) => Kind(col) == ColKind.Price;
    public bool IsCountColumn(int col) => Kind(col) == ColKind.Count;

    static string WidthKey(ColTag t) => t.Kind switch
    {
        ColKind.Name => "name", ColKind.IdPhone => "id", ColKind.Price => "price", ColKind.Notes => "notes", ColKind.Lookup => "lookup",
        _ => "g" + t.GarmentId,
    };
    /// <summary>The width key of a column (for the Totals row, which lines up with these columns).</summary>
    public static string WidthKeyFor(string kind, long gid = 0) => kind == "count" ? "g" + gid : kind;

    void ApplyWidths()
    {
        _sizing = true;
        try
        {
            foreach (DataGridViewColumn c in _grid.Columns)
                if (c.Tag is ColTag t) c.Width = SheetColumns.Width(WidthKey(t), t.Main);
        }
        finally { _sizing = false; }
    }

    void BuildColumns()
    {
        _sizing = true;
        _grid.Columns.Clear();
        DataGridViewTextBoxColumn Col(string header, ColKind kind, long gid = 0, bool ro = false, bool main = true)
        {
            var tag = new ColTag(kind, gid, main);
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = header, Width = SheetColumns.Width(WidthKey(tag), main), Tag = tag, ReadOnly = ro, SortMode = DataGridViewColumnSortMode.NotSortable,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Resizable = DataGridViewTriState.True, MinimumWidth = S(30),
            };
            _grid.Columns.Add(c);
            return c;
        }
        var head = _section switch { Section.Credit => "Credit", Section.Cash => "Cash", _ => "Name" };
        Col(head, ColKind.Name);
        if (_section != Section.Responsible)
        {
            var id = Col("ID/Phone", ColKind.IdPhone);
            id.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        foreach (var g in _cols)
        {
            var c = Col(g.Name.Replace("/", "/\u200B"), ColKind.Count, g.Id, main: g.IsMain); // lets "Beck/Coat" wrap
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            if (!g.IsMain) { c.HeaderCell.Style.BackColor = Color.FromArgb(240, 253, 250); c.HeaderCell.Style.ForeColor = Theme.Accent2; }
            c.ToolTipText = $"{g.HeSingular} · {App.Money(g.PriceFor(_section))}";
        }
        var p = Col("Price", ColKind.Price);
        p.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        p.DefaultCellStyle.Font = new Font(Theme.FontName, 10f, FontStyle.Bold);
        Col("Notes", ColKind.Notes).Resizable = DataGridViewTriState.False;   // Notes fills the room that is left
        if (_section == Section.Credit)
        {
            var l = Col("On file (from ID)", ColKind.Lookup, ro: true);
            l.DefaultCellStyle.BackColor = Theme.HeaderBg;
            l.DefaultCellStyle.Font = new Font(Theme.FontName, 9f);
        }
        _sizing = false;
    }

    /// <summary>Width the table needs with every column at its own width (Notes at its saved width).</summary>
    public int NeededWidth => _grid.RowHeadersWidth + S(4) + _grid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible)
        .Sum(c => c.Tag is ColTag { Kind: ColKind.Notes } ? SheetColumns.Width("notes") : c.Width);

    /// <summary>Makes the table this wide; the Notes column takes any room left over (not saved as its width).</summary>
    public void FitWidth(int w)
    {
        Width = w;
        var notes = _grid.Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.Tag is ColTag { Kind: ColKind.Notes });
        if (notes == null) return;
        _sizing = true;
        try { notes.Width = SheetColumns.Width("notes") + Math.Max(0, w - NeededWidth); }
        finally { _sizing = false; }
    }

    /// <summary>The value behind a cell: the number for a price ("70"), the text otherwise.</summary>
    string RawText(int row, int col)
    {
        if (row < 0 || col < 0 || row >= _grid.Rows.Count) return "";
        if (Kind(col) == ColKind.Price && row < _rows.Count)
        {
            var r = _rows[row];
            return r.IsEmpty ? "" : Calc.Price(r, _prices).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
        if (Kind(col) == ColKind.Price && _grid.IsFooter(row))
        {
            var t = new Totals();
            foreach (var r in _rows) t.Add(r, _prices);
            return t.Price.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }
        if (Kind(col) == ColKind.Count && row < _rows.Count && _rows[row].IsEmpty) return "";
        return Convert.ToString(_grid.Rows[row].Cells[col].Value) ?? "";
    }

    /// <summary>Sets a cell from the formula bar, as if it was typed in the cell.</summary>
    public void SetFromFormulaBar(int row, int col, string text)
    {
        if (row < 0 || row >= _rows.Count || col < 0 || _grid.Columns[col].ReadOnly) return;
        if (SetCellText(row, col, text)) Commit(new[] { row }); else RenderRow(row);
    }

    // ------------------------------------------------------------------ binding
    public void Bind(Week week, List<Garment> cols)
    {
        _week = week;
        _cols = cols;
        _prices = App.GarmentsFor(week);
        _rows = week.Rows.Where(r => r.Section == _section).OrderBy(r => r.Position).ToList();
        BuildColumns();
        EnsureBlankRows(render: false);
        RenderAll();
    }

    void RenderAll()
    {
        _grid.SuspendLayout();
        _grid.Rows.Clear();
        int n = _rows.Count + _grid.FooterRows;
        if (n > 0) _grid.Rows.Add(n);
        for (int i = 0; i < _rows.Count; i++) RenderRow(i);
        RenderTotal();
        _grid.ResumeLayout();
        UpdateHeight();
    }

    void UpdateHeight()
    {
        _grid.Height = _grid.FullHeight;
        Height = _title.Height + _grid.Height + S(4);
    }

    void RenderRow(int i)
    {
        if (i < 0 || i >= _rows.Count || i >= _grid.Rows.Count) return;
        var r = _rows[i];
        var cells = _grid.Rows[i].Cells;
        bool empty = r.IsEmpty;
        for (int c = 0; c < _grid.Columns.Count; c++)
        {
            var tag = (ColTag)_grid.Columns[c].Tag;
            var cell = cells[c];
            cell.Style.BackColor = Color.Empty;
            cell.Style.ForeColor = Color.Empty;
            switch (tag.Kind)
            {
                case ColKind.Name: cell.Value = r.Name; break;
                case ColKind.IdPhone: cell.Value = r.IdPhone; break;
                case ColKind.Count:
                    int k = r.Count(tag.GarmentId);
                    cell.Value = k == 0 ? (empty ? "" : "0") : k.ToString();
                    if (k == 0) cell.Style.ForeColor = Theme.Faint;
                    break;
                case ColKind.Price:
                    cell.Value = empty ? "" : App.Money(Calc.Price(r, _prices));
                    if (Calc.HasManualPrice(r, _prices))
                    {
                        cell.Style.BackColor = Theme.ManualBg; cell.Style.ForeColor = Theme.ManualInk;
                        cell.Value = Theme.Flag((string)cell.Value, 0);   // colour-blind mode: a dot marks a typed price too
                    }
                    break;
                case ColKind.Notes: cell.Value = r.Notes; break;
                case ColKind.Lookup: RenderLookup(r, cell); break;
            }
        }
    }

    void RenderLookup(OrderRow r, DataGridViewCell cell)
    {
        if (r.IsEmpty) { cell.Value = ""; return; }
        if (r.CustomerId is not long id)
        {
            bool blank = string.IsNullOrWhiteSpace(r.IdPhone);
            cell.Value = blank
                ? (CustomerLookup.Candidates(r.Name, App.Customers.Values).Count > 0 ? $"pick the customer ({FindKeys})"
                    : App.Customers.ContainsKey(TagBuilder.BlankIdCustomer) ? $"no ID: prints as customer {TagBuilder.BlankIdCustomer}" : "not on file yet")
                : Theme.Flag("ID must be a number", -1);
            cell.Style.ForeColor = blank ? Theme.Muted : Theme.Danger;
            return;
        }
        if (!App.Customers.TryGetValue(id, out var c))
        {
            cell.Value = Theme.Flag($"ID {id} is not on file", -1);
            cell.Style.ForeColor = Theme.Danger;
            return;
        }
        bool match = TagBuilder.NamesMatch(r.Name, c);
        var who = string.Join(" / ", new[] { c.NameHe, c.NameEn }.Where(x => !string.IsNullOrWhiteSpace(x)));
        // a card that didn't go through on an earlier order: warn every time they come in until it is marked paid
        var open = App.OpenFlags(id).Where(f => _week == null || f.WeekNumber != _week.Number).ToList();
        if (open.Count > 0)
        {
            cell.Value = Theme.Flag("card didn't go through, " + string.Join(", ", open.Select(CardFlagUi.Short)) + " · " + who, -1);
            cell.Style.ForeColor = Theme.Danger;
            cell.ToolTipText = "Their card didn't go through last time and it isn't marked paid. Settle it on the Customers page.";
            return;
        }
        cell.ToolTipText = "";
        cell.Value = match ? who : Theme.Flag("name differs: " + who, 0);
        cell.Style.ForeColor = match ? Theme.Success : Theme.Warning;
    }

    void RenderTotal()
    {
        if (_grid.FooterRows == 0) return;
        int i = _grid.Rows.Count - 1;
        var t = new Totals();
        foreach (var r in _rows) t.Add(r, _prices);
        var row = _grid.Rows[i];
        row.ReadOnly = true;
        row.DefaultCellStyle.BackColor = Theme.AccentLight;
        row.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
        row.DefaultCellStyle.ForeColor = Theme.AccentDark;
        row.DefaultCellStyle.SelectionForeColor = Theme.AccentDark;
        row.DefaultCellStyle.Font = TotalFont;
        _title.Info = t.Orders == 0 ? "empty" : $"{t.Orders} {(t.Orders == 1 ? "order" : "orders")}  ·  {App.Money(t.Price)}";
        for (int c = 0; c < _grid.Columns.Count; c++)
        {
            var tag = (ColTag)_grid.Columns[c].Tag;
            row.Cells[c].Value = tag.Kind switch
            {
                ColKind.Name => "Total",
                ColKind.Count => t.Count(tag.GarmentId).ToString(),
                ColKind.Price => App.Money(t.Price),
                ColKind.Lookup => $"{t.Orders} {(t.Orders == 1 ? "order" : "orders")} · {t.Pieces} {(t.Pieces == 1 ? "piece" : "pieces")}",
                _ => "",
            };
        }
    }

    // ------------------------------------------------------------------ editing
    bool SetCellText(int row, int col, string text)
    {
        if (row < 0 || row >= _rows.Count) return false;
        var r = _rows[row];
        var tag = (ColTag)_grid.Columns[col].Tag;
        text = (text ?? "").Trim();
        switch (tag.Kind)
        {
            case ColKind.Name:
            {
                if (r.Name == text) return false;
                var old = r.Name;
                r.Name = text;
                if (_section == Section.Credit)
                {
                    // the ID was found from the old name and the name was changed to someone else: look it up again
                    bool linkedToOld = !string.IsNullOrWhiteSpace(old) && r.CustomerId is long cid && App.Customers.TryGetValue(cid, out var was)
                                       && TagBuilder.NamesMatch(old, was) && !TagBuilder.NamesMatch(text, was);
                    if (linkedToOld) r.IdPhone = "";
                    if (string.IsNullOrWhiteSpace(r.IdPhone)) AutoFillId(r);
                }
                return true;
            }
            case ColKind.IdPhone:
                if (r.IdPhone == text) return false;
                r.IdPhone = text;
                if (_section == Section.Credit && string.IsNullOrWhiteSpace(r.Name) && r.CustomerId is long id && App.Customers.TryGetValue(id, out var c))
                    r.Name = string.IsNullOrWhiteSpace(c.NameEn) ? c.NameHe : c.NameEn;
                return true;
            case ColKind.Count:
            {
                int n = SheetGrid.ParseCount(text);
                if (r.Count(tag.GarmentId) == n) return false;
                var calcBefore = Calc.Calculated(r, _prices);
                if (n == 0) r.Counts.Remove(tag.GarmentId); else r.Counts[tag.GarmentId] = n;
                // a hand-typed price that equalled the old calculation follows the new count
                if (r.PriceOverride == calcBefore) r.PriceOverride = null;
                return true;
            }
            case ColKind.Price:
            {
                decimal? v = Parse.Money(text);
                if (v.HasValue && v.Value == Calc.Calculated(r, _prices)) v = null;
                if (r.PriceOverride == v) return false;
                r.PriceOverride = v;
                return true;
            }
            case ColKind.Notes:
                if (r.Notes == text) return false;
                r.Notes = text;
                return true;
        }
        return false;
    }

    /// <summary>Typed a name with no ID: if exactly one customer has that name, fill the ID (no key needed).</summary>
    static void AutoFillId(OrderRow r)
    {
        var hits = CustomerLookup.Exact(r.Name, App.Customers.Values);
        if (hits.Count == 1) r.IdPhone = hits[0].Id.ToString();
    }

    void Commit(IEnumerable<int> rows)
    {
        foreach (var i in rows.Distinct().OrderBy(x => x))
            if (i >= 0 && i < _rows.Count) Persist(i);
        bool grew = EnsureBlankRows(render: true);
        foreach (var i in rows) RenderRow(i);
        RenderTotal();
        if (grew) UpdateHeight();
        Changed?.Invoke();
        WarnFlagged(rows);
    }

    // a customer whose card didn't go through comes in again: say so once, as the line is filled in
    readonly HashSet<(long week, long customer)> _warned = new();
    void WarnFlagged(IEnumerable<int> rows)
    {
        if (_section != Section.Credit || _week == null) return;
        foreach (var i in rows.Distinct())
        {
            if (i < 0 || i >= _rows.Count || _rows[i].CustomerId is not long id) continue;
            var open = App.OpenFlags(id).Where(f => f.WeekNumber != _week.Number).ToList();
            if (open.Count == 0 || !_warned.Add((_week.Id, id))) continue;
            Toast.Show(FindForm(), $"{CardFlagUi.NameOf(id)}: card didn't go through ({string.Join(", ", open.Select(CardFlagUi.Short))}), not paid yet", error: true);
        }
    }

    void Persist(int i)
    {
        var r = _rows[i];
        r.WeekId = _week.Id;
        r.Section = _section;
        r.Position = i;
        if (r.IsEmpty)
        {
            if (r.Id != 0) { App.Db.DeleteRow(r.Id); _week.Rows.Remove(r); r.Id = 0; }
            return;
        }
        bool isNew = r.Id == 0;
        App.Db.SaveRow(r);
        if (isNew && !_week.Rows.Contains(r)) _week.Rows.Add(r);
    }

    void Renumber()
    {
        for (int i = 0; i < _rows.Count; i++) { _rows[i].Position = i; _rows[i].Section = _section; }
        App.Db.SetPositions(_rows);
    }

    /// <summary>Keeps the minimum number of rows and one blank row at the bottom, like the sheet template.</summary>
    bool EnsureBlankRows(bool render)
    {
        bool changed = false;
        int want = _section == Section.Responsible ? 0 : 1;
        int trailing = 0;
        for (int i = _rows.Count - 1; i >= 0 && _rows[i].IsEmpty; i--) trailing++;
        while (_rows.Count < _minRows || trailing < want)
        {
            InsertBlank(_rows.Count, render);
            trailing++;
            changed = true;
        }
        return changed;
    }

    void InsertBlank(int index, bool render = true)
    {
        var r = new OrderRow { Section = _section, WeekId = _week?.Id ?? 0 };
        _rows.Insert(index, r);
        if (render && _grid.Rows.Count > 0 || render && _grid.FooterRows == 0)
        {
            _grid.Rows.Insert(Math.Min(index, _grid.Rows.Count), 1);
            RenderRow(index);
            UpdateHeight();
        }
    }

    void InsertAt(int index)
    {
        if (index < 0) return;
        index = Math.Min(index, _rows.Count);
        InsertBlank(index);
        Renumber();
        Changed?.Invoke();
    }

    void DeleteSelectedRows()
    {
        var idx = _grid.SelectedCells.Cast<DataGridViewCell>().Select(c => c.RowIndex).Where(i => i < _rows.Count).Distinct().OrderByDescending(i => i).ToList();
        if (idx.Count == 0) return;
        var withData = idx.Where(i => !_rows[i].IsEmpty).ToList();
        if (withData.Count > 0 &&
            Ask.Show(FindForm(), withData.Count == 1 ? $"Delete the row for {_rows[withData[0]].Name}?" : $"Delete {withData.Count} rows?",
                "Delete row", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        foreach (var i in idx)
        {
            var r = _rows[i];
            if (r.Id != 0) { App.Db.DeleteRow(r.Id); _week.Rows.Remove(r); }
            _rows.RemoveAt(i);
        }
        EnsureBlankRows(render: false);
        Renumber();
        RenderAll();
        Changed?.Invoke();
    }

    void MoveRow(int d)
    {
        if (_grid.CurrentCell == null) return;
        int i = _grid.CurrentCell.RowIndex, j = i + d;
        if (i >= _rows.Count || j < 0 || j >= _rows.Count) return;
        (_rows[i], _rows[j]) = (_rows[j], _rows[i]);
        Renumber();
        int col = _grid.CurrentCell.ColumnIndex;
        RenderRow(i); RenderRow(j);
        _grid.CurrentCell = _grid.Rows[j].Cells[col];
    }

    void PickCustomer(int row, bool auto = false)
    {
        if (row < 0 || row >= _rows.Count) return;
        var r = _rows[row];
        using var dlg = new CustomerPicker(string.IsNullOrWhiteSpace(r.IdPhone) ? r.Name : "", auto ? $"Who is “{r.Name}”? Pick the customer, or Esc if they are not on file." : null);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.Selected == null) return;
        r.IdPhone = dlg.Selected.Id.ToString();
        if (string.IsNullOrWhiteSpace(r.Name)) r.Name = string.IsNullOrWhiteSpace(dlg.Selected.NameEn) ? dlg.Selected.NameHe : dlg.Selected.NameEn;
        Commit(new[] { row });
        _grid.Focus();
    }

    public void FocusCell(bool last)
    {
        _grid.Focus();
        int row = last ? Math.Max(0, _rows.Count - 1) : 0;
        if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[row].Cells[0];
    }

    /// <summary>Puts the cursor in the first blank row, ready to type a new order.</summary>
    public void FocusNewRow()
    {
        int i = _rows.FindIndex(r => r.IsEmpty);
        if (i < 0) i = Math.Max(0, _rows.Count - 1);
        _grid.Focus();
        if (_grid.Rows.Count > i) _grid.CurrentCell = _grid.Rows[i].Cells[0];
    }
}

/// <summary>Section title: a coloured marker, the name, a short description and a live count on the right.</summary>
public class SectionHeader : Control
{
    readonly Section _section;
    string _info = "";
    static readonly Font TitleFont = new(Theme.FontName, 13f, FontStyle.Bold);
    public SectionHeader(Section section)
    {
        _section = section;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
    }
    public string Info { get => _info; set { if (_info != value) { _info = value; Invalidate(); } } }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var (a, b, title, desc) = _section switch
        {
            Section.Credit => (Theme.AccentBright, Theme.Accent, "Credit", "customers on file, paid by card"),
            Section.Cash => (Color.FromArgb(16, 185, 129), Theme.Money, "Cash", "paid on pickup"),
            _ => (Color.FromArgb(148, 163, 184), Color.FromArgb(71, 85, 105), Hebrew.Responsible, "person in charge, not counted in the totals"),
        };
        var chip = new RectangleF(S(2f), Height / 2f - S(9f), S(6f), S(18f));
        using (var p = Theme.Rounded(chip, S(3f)))
        using (var br = Theme.Gradient(chip, a, b, angle: 90f)) g.FillPath(br, p);
        var tsz = TextRenderer.MeasureText(title, TitleFont);
        TextRenderer.DrawText(g, title, TitleFont, new Point(S(16), (Height - tsz.Height) / 2), Theme.Text);
        var dsz = TextRenderer.MeasureText(desc, Theme.Small);
        TextRenderer.DrawText(g, desc, Theme.Small, new Point(S(22) + tsz.Width, (Height - dsz.Height) / 2 + S(2)), Theme.Muted);
        if (_info.Length > 0)
        {
            // sits right after the description, so it's always on screen even when the table scrolls sideways
            int dx = S(22) + tsz.Width + dsz.Width + S(12);
            var isz = TextRenderer.MeasureText(_info, Theme.Small);
            var pill = new RectangleF(dx, Height / 2f - S(12f), isz.Width + S(22f), S(24f));
            using (var pp = Theme.Rounded(pill, S(12f)))
            using (var pb = new SolidBrush(Color.FromArgb(28, a))) g.FillPath(pb, pp);
            TextRenderer.DrawText(g, _info, Theme.Small, Rectangle.Round(pill), Theme.Mix(a, Theme.Text, 0.35f),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
