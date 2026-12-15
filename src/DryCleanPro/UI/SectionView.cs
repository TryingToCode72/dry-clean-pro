using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>One table of the weekly sheet (Credit, Cash or אחראי), edited like Excel and saved as you type.</summary>
public class SectionView : Panel
{
    public const int NameWidth = 160, IdWidth = 98, CountWidth = 58, ExtraWidth = 54, PriceWidth = 92, LookupWidth = 150;

    readonly Section _section;
    readonly SheetGrid _grid;
    readonly SectionHeader _title;
    Week _week;
    List<OrderRow> _rows = new();
    List<Garment> _cols = new();
    readonly int _minRows;

    /// <summary>Raised after any change, so the totals can be recalculated.</summary>
    public event Action Changed;
    static readonly Font TotalFont = new(Theme.FontName, 10f, FontStyle.Bold);
    public SheetGrid Grid => _grid;
    public Section Section => _section;

    public SectionView(Section section, int minRows)
    {
        _section = section;
        _minRows = minRows;
        BackColor = Color.White;
        Padding = new Padding(0);
        _title = new SectionHeader(section) { Dock = DockStyle.Top, Height = 46 };
        _grid = new SheetGrid { Dock = DockStyle.Top, FooterRows = section == Section.Responsible ? 0 : 1 };
        Controls.Add(_grid);
        Controls.Add(_title);

        _grid.SetCellText = SetCellText;
        _grid.CellsChanged = rows => Commit(rows);
        _grid.AddRowForPaste = () => { InsertBlank(_rows.Count); return true; };
        _grid.CellEndEdit += (s, e) =>
        {
            if (e.RowIndex < 0 || _grid.IsFooter(e.RowIndex)) return;
            var text = Convert.ToString(_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value) ?? "";
            int row = e.RowIndex;
            if (SetCellText(row, e.ColumnIndex, text)) BeginInvoke(() => Commit(new[] { row }));
            else BeginInvoke(() => RenderRow(row));
        };
        _grid.CellBeginEdit += (s, e) =>
        {
            if (_grid.IsFooter(e.RowIndex)) { e.Cancel = true; return; }
            // edit the raw number, not "₪ 70.00"
            if (Kind(e.ColumnIndex) == ColKind.Price && e.RowIndex < _rows.Count)
            {
                var r = _rows[e.RowIndex];
                _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = r.IsEmpty ? "" : Calc.Price(r, App.Garments).ToString("0.##");
            }
        };
        _grid.CellDoubleClick += (s, e) =>
        {
            if (e.RowIndex >= 0 && _section == Section.Credit && (Kind(e.ColumnIndex) is ColKind.IdPhone or ColKind.Lookup)) PickCustomer(e.RowIndex);
        };
        _grid.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.F4 && _section == Section.Credit && _grid.CurrentCell != null) { PickCustomer(_grid.CurrentCell.RowIndex); e.Handled = true; }
            if (e.KeyCode == Keys.Insert && _grid.CurrentCell != null) { InsertAt(_grid.CurrentCell.RowIndex); e.Handled = true; }
            if (e.KeyCode == Keys.Delete && e.Control) { DeleteSelectedRows(); e.Handled = true; }
        };
        _grid.CellToolTipTextNeeded += (s, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rows.Count) return;
            var r = _rows[e.RowIndex];
            if (Kind(e.ColumnIndex) == ColKind.Price && Calc.HasManualPrice(r, App.Garments))
                e.ToolTipText = $"Typed by hand. Calculated price is {App.Money(Calc.Calculated(r, App.Garments))}. Clear the cell to use the calculated price.";
            if (Kind(e.ColumnIndex) == ColKind.IdPhone && _section == Section.Credit) e.ToolTipText = "Customer ID. Press F4 or double-click to look a customer up.";
        };

        var items = new List<Menus.Item>
        {
            new("Insert line above", "plus", "Ins", () => { if (_grid.CurrentCell != null) InsertAt(_grid.CurrentCell.RowIndex); }),
            new("Move line up", "up", null, () => MoveRow(-1)),
            new("Move line down", "down", null, () => MoveRow(1)),
        };
        if (section == Section.Credit) { items.Add(Menus.Sep); items.Add(new("Find a customer…", "search", "F4", () => { if (_grid.CurrentCell != null) PickCustomer(_grid.CurrentCell.RowIndex); })); }
        items.Add(Menus.Sep);
        items.Add(new("Copy", "table", "Ctrl+C", () => { var d = _grid.GetClipboardContent(); if (d != null) Clipboard.SetDataObject(d); }));
        items.Add(new("Paste", "import", "Ctrl+V", () => _grid.Paste()));
        items.Add(Menus.Sep);
        items.Add(new("Delete line", "trash", "Ctrl+Del", DeleteSelectedRows, Danger: true));
        _grid.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) Menus.ShowAt(_grid, Cursor.Position, items); };
        _grid.KeyDown += (s, e) =>
        {
            if ((e.KeyCode == Keys.Apps || (e.KeyCode == Keys.F10 && e.Shift)) && _grid.CurrentCell != null && !_grid.IsCurrentCellInEditMode)
            {
                var r = _grid.GetCellDisplayRectangle(_grid.CurrentCell.ColumnIndex, _grid.CurrentCell.RowIndex, false);
                Menus.ShowAt(_grid, _grid.PointToScreen(new Point(r.Left + 8, r.Bottom)), items);
                e.Handled = true;
            }
        };
        _grid.CellMouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.ColumnIndex >= 0 && !_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Selected)
                _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        };
    }

    // ------------------------------------------------------------------ columns
    enum ColKind { Name, IdPhone, Count, Price, Notes, Lookup }
    record ColTag(ColKind Kind, long GarmentId);
    ColKind Kind(int col) => col >= 0 && col < _grid.Columns.Count ? ((ColTag)_grid.Columns[col].Tag).Kind : ColKind.Notes;

    void BuildColumns()
    {
        _grid.Columns.Clear();
        DataGridViewTextBoxColumn Col(string header, int width, ColKind kind, long gid = 0, bool ro = false)
        {
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = header, Width = width, Tag = new ColTag(kind, gid), ReadOnly = ro, SortMode = DataGridViewColumnSortMode.NotSortable,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Resizable = DataGridViewTriState.False,
            };
            _grid.Columns.Add(c);
            return c;
        }
        var head = _section switch { Section.Credit => "Credit", Section.Cash => "Cash", _ => "Name" };
        if (_section == Section.Responsible) Col(head, NameWidth + IdWidth, ColKind.Name);
        else
        {
            Col(head, NameWidth, ColKind.Name);
            var id = Col("ID/Phone", IdWidth, ColKind.IdPhone);
            id.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }
        foreach (var g in _cols)
        {
            var c = Col(g.Name.Replace("/", "/\u200B"), g.IsMain ? CountWidth : ExtraWidth, ColKind.Count, g.Id); // lets "Beck/Coat" wrap
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            if (!g.IsMain) { c.HeaderCell.Style.BackColor = Color.FromArgb(240, 253, 250); c.HeaderCell.Style.ForeColor = Theme.Accent2; }
            c.ToolTipText = $"{g.HeSingular} · {App.Money(g.PriceFor(_section))}";
        }
        var p = Col("Price", PriceWidth, ColKind.Price);
        p.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        p.DefaultCellStyle.Font = new Font(Theme.FontName, 10f, FontStyle.Bold);
        var n = Col("Notes", 240, ColKind.Notes);
        n.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        n.MinimumWidth = 80;
        if (_section == Section.Credit)
        {
            var l = Col("On file (from ID)", LookupWidth, ColKind.Lookup, ro: true);
            l.DefaultCellStyle.BackColor = Theme.HeaderBg;
            l.DefaultCellStyle.Font = new Font(Theme.FontName, 9f);
        }
    }

    // ------------------------------------------------------------------ binding
    public void Bind(Week week, List<Garment> cols)
    {
        _week = week;
        _cols = cols;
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
        Height = _title.Height + _grid.Height + 4;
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
                    cell.Value = empty ? "" : App.Money(Calc.Price(r, App.Garments));
                    if (Calc.HasManualPrice(r, App.Garments)) { cell.Style.BackColor = Color.FromArgb(255, 241, 222); cell.Style.ForeColor = Color.FromArgb(194, 65, 12); }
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
            cell.Value = string.IsNullOrWhiteSpace(r.IdPhone) ? "no ID yet (F4 to look up)" : "ID must be a number";
            cell.Style.ForeColor = string.IsNullOrWhiteSpace(r.IdPhone) ? Theme.Muted : Theme.Danger;
            return;
        }
        if (!App.Customers.TryGetValue(id, out var c))
        {
            cell.Value = $"ID {id} is not on file";
            cell.Style.ForeColor = Theme.Danger;
            return;
        }
        bool match = TagBuilder.NamesMatch(r.Name, c);
        var who = string.Join(" / ", new[] { c.NameHe, c.NameEn }.Where(x => !string.IsNullOrWhiteSpace(x)));
        cell.Value = (match ? "" : "name differs: ") + who;
        cell.Style.ForeColor = match ? Theme.Success : Theme.Warning;
    }

    void RenderTotal()
    {
        if (_grid.FooterRows == 0) return;
        int i = _grid.Rows.Count - 1;
        var t = new Totals();
        foreach (var r in _rows) t.Add(r, App.Garments);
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
                if (r.Name == text) return false;
                r.Name = text;
                if (_section == Section.Credit && string.IsNullOrWhiteSpace(r.IdPhone)) AutoFillId(r);
                return true;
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
                var calcBefore = Calc.Calculated(r, App.Garments);
                if (n == 0) r.Counts.Remove(tag.GarmentId); else r.Counts[tag.GarmentId] = n;
                // a hand-typed price that equalled the old calculation follows the new count
                if (r.PriceOverride == calcBefore) r.PriceOverride = null;
                return true;
            }
            case ColKind.Price:
            {
                decimal? v = Parse.Money(text);
                if (v.HasValue && v.Value == Calc.Calculated(r, App.Garments)) v = null;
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

    /// <summary>Typed a name with no ID: if exactly one customer has that name, fill the ID.</summary>
    static void AutoFillId(OrderRow r)
    {
        static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var n = Norm(r.Name);
        if (n.Length < 3) return;
        var hits = App.Customers.Values.Where(c => Norm(c.NameEn) == n || Norm(c.NameHe) == n).Take(2).ToList();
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

    void PickCustomer(int row)
    {
        if (row < 0 || row >= _rows.Count) return;
        var r = _rows[row];
        using var dlg = new CustomerPicker(string.IsNullOrWhiteSpace(r.IdPhone) ? r.Name : "");
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK || dlg.Selected == null) return;
        r.IdPhone = dlg.Selected.Id.ToString();
        if (string.IsNullOrWhiteSpace(r.Name)) r.Name = string.IsNullOrWhiteSpace(dlg.Selected.NameEn) ? dlg.Selected.NameHe : dlg.Selected.NameEn;
        Commit(new[] { row });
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
        var chip = new RectangleF(2, Height / 2f - 9, 6, 18);
        using (var p = Theme.Rounded(chip, 3))
        using (var br = Theme.Gradient(chip, a, b, angle: 90f)) g.FillPath(br, p);
        var tsz = TextRenderer.MeasureText(title, TitleFont);
        TextRenderer.DrawText(g, title, TitleFont, new Point(16, (Height - tsz.Height) / 2), Theme.Text);
        TextRenderer.DrawText(g, desc, Theme.Small, new Point(22 + tsz.Width, (Height - 16) / 2 + 2), Theme.Muted);
        if (_info.Length > 0)
        {
            // sits right after the description, so it's always on screen even when the table scrolls sideways
            int dx = 22 + tsz.Width + TextRenderer.MeasureText(desc, Theme.Small).Width + 12;
            var isz = TextRenderer.MeasureText(_info, Theme.Small);
            var pill = new RectangleF(dx, Height / 2f - 12, isz.Width + 22, 24);
            using (var pp = Theme.Rounded(pill, 12))
            using (var pb = new SolidBrush(Color.FromArgb(28, a))) g.FillPath(pb, pp);
            TextRenderer.DrawText(g, _info, Theme.Small, Rectangle.Round(pill), Theme.Mix(a, Theme.Text, 0.35f),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
