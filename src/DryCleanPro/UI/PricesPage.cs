using System.Drawing.Drawing2D;
using System.Globalization;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// The price list as a spreadsheet, like the weekly sheet: type over a cell and it is saved, paste blocks from Excel,
/// Ctrl+D fills down, Ctrl+Z / Ctrl+Y undo and redo. The empty line at the bottom adds an item.
/// Each item is a column on the weekly sheet; its Hebrew words print on the tags.
/// </summary>
public class PricesPage : Page
{
    readonly SheetGrid _grid;
    readonly Label _status;
    readonly FlatButton _undo, _redo;
    List<Garment> _items = new();
    /// <summary>Dated price changes (a price that starts on a date; older weeks keep the price they had).</summary>
    List<PriceChange> _changes = new();
    /// <summary>Prices typed since the last save: asked about (from when?) before they are saved.</summary>
    readonly List<(int row, bool cash, decimal value)> _pending = new();
    record State(List<Garment> Items, List<PriceChange> Changes);
    readonly List<State> _undoStack = new(), _redoStack = new();
    State _before;
    public override string Title => "Price list";
    public override string Subtitle => "Sheet columns, Hebrew tag words and prices in ₪. Saved as you type.";

    enum C { Name, He1, He2, Credit, Cash, Since, Main, Show }
    static bool IsCheck(int col) => col is (int)C.Main or (int)C.Show;

    public PricesPage()
    {
        // ---------- toolbar: order + undo/redo on the left, Add item on the right
        var bar = new Panel { Dock = DockStyle.Top, Height = S(56), BackColor = Theme.Bg };
        var left = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Padding = Pad(0, 4, 0, 0) };
        var up = Theme.Tool("up", null, (s, e) => MoveSelected(-1), "Move the item up (its column moves left on the sheet)");
        var down = Theme.Tool("down", null, (s, e) => MoveSelected(1), "Move the item down (its column moves right on the sheet)");
        var order = new ButtonGroup(up, down) { Margin = Pad(0, 0, 10, 0) };
        _undo = Theme.Tool("undo", null, (s, e) => Undo(), "Undo");
        _redo = Theme.Tool("redo", null, (s, e) => Redo(), "Redo");
        var hist = new ButtonGroup(_undo, _redo) { Margin = Pad(0, 0, 10, 0) };
        var del = Theme.Tool("trash", "Delete item", (s, e) => DeleteSelected(), "Delete the selected item (Ctrl+Del)");
        left.Controls.Add(order); left.Controls.Add(hist); left.Controls.Add(del);
        var add = Theme.Primary("Add item", (s, e) => GoToNewRow());
        add.IconName = "plus"; add.IconColor = Color.White; add.Width = S(140); add.Height = S(40);
        bar.Controls.Add(left); bar.Controls.Add(add);
        bar.Resize += (s, e) => add.Location = new Point(bar.Width - add.Width - S(2), S(3));

        // ---------- the sheet
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = Pad(6, 8, 7, 8) };
        _grid = new SheetGrid { Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, FooterRows = 0 };
        void Col(string h, int w, DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft)
        {
            var c = new DataGridViewTextBoxColumn { HeaderText = h, Width = S(w), SortMode = DataGridViewColumnSortMode.NotSortable };
            c.DefaultCellStyle.Alignment = align;
            _grid.Columns.Add(c);
        }
        Col("Item (sheet column)", 210); Col("Hebrew for 1", 160, DataGridViewContentAlignment.MiddleRight);
        Col("Hebrew for 2 or more", 170, DataGridViewContentAlignment.MiddleRight);
        Col("Credit price ₪", 130, DataGridViewContentAlignment.MiddleRight); Col("Cash price ₪", 130, DataGridViewContentAlignment.MiddleRight);
        Col("Price changes", 250);
        _grid.Columns[(int)C.Since].ReadOnly = true;
        _grid.Columns[(int)C.Since].DefaultCellStyle.ForeColor = Theme.Muted;
        _grid.Columns[(int)C.Since].ToolTipText = "When the price last changed, or a change still to come. Double-click to see or undo changes.";
        Col("Main column", 110, DataGridViewContentAlignment.MiddleCenter); Col("Show on sheet", 120, DataGridViewContentAlignment.MiddleCenter);
        _grid.Columns[(int)C.Show].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        _grid.Columns[(int)C.Show].MinimumWidth = S(110);
        card.Controls.Add(_grid);

        _status = new Label { Dock = DockStyle.Bottom, Height = S(30), Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleLeft, Padding = Pad(10, 0, 0, 0), BackColor = Color.White };
        card.Controls.Add(_status);

        var tip = new Callout("info", "Each item is a column on the weekly sheet, in this order. The Hebrew words print on the tags (the first for 1, the second for 2 or more). " +
            "Main columns are the five columns of your Excel sheet; the rest count as other services in the books. A new price starts on a date you choose: " +
            "weeks before it keep their old price, so the books of past weeks never change.", Theme.Accent, S(600)) { Dock = DockStyle.Fill };
        var foot = new Panel { Dock = DockStyle.Bottom, Height = tip.Height + S(16), BackColor = Color.White, Padding = Pad(10, 4, 10, 4) };
        foot.Controls.Add(tip);
        card.Controls.Add(foot);

        Controls.Add(card);
        Controls.Add(bar);

        _grid.SetCellText = SetCell;
        _grid.CellsChanged = _ => Commit("Paste");
        _grid.AddRowForPaste = () => { if (_grid.Rows.Count > _items.Count + 1) return false; _grid.Rows.Add(); return true; };
        _grid.RawText = Raw;
        _grid.CellBeginEdit += (s, e) => { if (IsCheck(e.ColumnIndex) || e.ColumnIndex == (int)C.Since) e.Cancel = true; };
        _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && e.RowIndex < _items.Count && e.ColumnIndex == (int)C.Since) ShowChanges(e.RowIndex); };
        _grid.CellEndEdit += (s, e) =>
        {
            int row = e.RowIndex, col = e.ColumnIndex;
            var text = Convert.ToString(_grid.Rows[row].Cells[col].Value) ?? "";
            if (SetCell(row, col, text)) BeginInvoke(() => Commit("Edit"));
            else BeginInvoke(() => { if (row < _items.Count) Render(row); else ClearNewRow(row); });
        };
        _grid.CellPainting += PaintCell;
        _grid.CellFormatting += (s, e) =>
        {
            // a missing Hebrew word on a shown item: soft amber, so it is easy to spot
            if (e.RowIndex < 0 || e.RowIndex >= _items.Count || e.ColumnIndex is not ((int)C.He1 or (int)C.He2)) return;
            var g = _items[e.RowIndex];
            if (g.Active && string.IsNullOrWhiteSpace(e.ColumnIndex == (int)C.He1 ? g.HeSingular : g.HePlural))
                e.CellStyle.BackColor = Theme.NoteBg;
        };
        _grid.CellMouseClick += (s, e) =>
        {
            if (e.Button != MouseButtons.Left || e.RowIndex < 0 || e.RowIndex >= _items.Count || !IsCheck(e.ColumnIndex)) return;
            var box = CheckBox(_grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false));
            var p = new Point(e.X + _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).X, e.Y + _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false).Y);
            if (RectangleF.Inflate(box, S(6f), S(6f)).Contains(p)) Toggle(e.RowIndex, e.ColumnIndex);
        };
        _grid.KeyDown += (s, e) =>
        {
            if (_grid.CurrentCell == null || _grid.IsCurrentCellInEditMode) return;
            if (e.KeyCode == Keys.Space && e.Modifiers == Keys.None && IsCheck(_grid.CurrentCell.ColumnIndex))
            { Toggle(_grid.CurrentCell.RowIndex, _grid.CurrentCell.ColumnIndex); e.Handled = e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Delete && e.Control) { DeleteSelected(); e.Handled = true; }
        };
        _grid.CellMouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.ColumnIndex >= 0 && !_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Selected)
                _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        };
        _grid.MouseUp += (s, e) =>
        {
            if (e.Button != MouseButtons.Right || _grid.CurrentCell == null) return;
            Menus.ShowAt(_grid, Cursor.Position, new[]
            {
                new Menus.Item("Move item up", "up", null, () => MoveSelected(-1)),
                new Menus.Item("Move item down", "down", null, () => MoveSelected(1)),
                Menus.Sep,
                new Menus.Item("Cut", "export", "Ctrl+X", () => { _grid.CopySelection(); _grid.ClearSelection_(); }),
                new Menus.Item("Copy", "table", "Ctrl+C", _grid.CopySelection),
                new Menus.Item("Paste", "import", "Ctrl+V", _grid.Paste),
                new Menus.Item("Fill down", "down", "Ctrl+D", _grid.FillDown),
                Menus.Sep,
                new Menus.Item("Price changes of this item…", "history", null, () => { if (_grid.CurrentCell.RowIndex < _items.Count) ShowChanges(_grid.CurrentCell.RowIndex); }),
                Menus.Sep,
                new Menus.Item("Delete item", "trash", "Ctrl+Del", DeleteSelected, Danger: true),
            });
        };
        UpdateHistoryButtons();
    }

    // ------------------------------------------------------------------ data

    static Garment Clone(Garment g) => new()
    {
        Id = g.Id, Name = g.Name, HeSingular = g.HeSingular, HePlural = g.HePlural, PriceCredit = g.PriceCredit, PriceCash = g.PriceCash,
        SortOrder = g.SortOrder, Active = g.Active, IsMain = g.IsMain,
    };
    State Snapshot() => new(_items.Select(Clone).ToList(), _changes.Select(c => c.Copy()).ToList());
    static State Copy(State st) => new(st.Items.Select(Clone).ToList(), st.Changes.Select(c => c.Copy()).ToList());

    public override void OnShown()
    {
        if (_grid.IsCurrentCellInEditMode) return;
        Fill();
    }

    void Fill()
    {
        var keep = _grid.CurrentCell == null ? (Point?)null : new Point(_grid.CurrentCell.ColumnIndex, _grid.CurrentCell.RowIndex);
        var book = App.Db.PriceBook();
        book.SyncListPrices(DateTime.Today);          // the list shows the prices in force today
        _items = book.Garments.Select(Clone).ToList();
        _changes = book.Changes.Select(c => c.Copy()).ToList();
        _pending.Clear();
        _before = Snapshot();
        _grid.Rows.Clear();
        _grid.Rows.Add(_items.Count + 1);   // + the empty line that adds an item
        for (int i = 0; i < _items.Count; i++) Render(i);
        if (keep is { } k && k.Y < _grid.Rows.Count) _grid.CurrentCell = _grid.Rows[k.Y].Cells[k.X];
        UpdateStatus();
    }

    static string Money(decimal d) => "₪ " + d.ToString("#,0.##", CultureInfo.InvariantCulture);

    void Render(int i)
    {
        if (i < 0 || i >= _items.Count || i >= _grid.Rows.Count) return;
        var g = _items[i];
        var c = _grid.Rows[i].Cells;
        c[(int)C.Name].Value = g.Name;
        c[(int)C.He1].Value = g.HeSingular;
        c[(int)C.He2].Value = g.HePlural;
        c[(int)C.Credit].Value = Money(g.PriceCredit);
        c[(int)C.Cash].Value = Money(g.PriceCash);
        c[(int)C.Since].Value = SinceText(g);
        c[(int)C.Main].Value = g.IsMain ? "Yes" : "No";
        c[(int)C.Show].Value = g.Active ? "Yes" : "No";
        _grid.Rows[i].DefaultCellStyle.ForeColor = g.Active ? Theme.Text : Theme.Muted;
    }

    void ClearNewRow(int row)
    {
        if (row < 0 || row >= _grid.Rows.Count) return;
        foreach (DataGridViewCell c in _grid.Rows[row].Cells) c.Value = null;
    }

    string Raw(int row, int col)
    {
        if (row >= _items.Count) return Convert.ToString(_grid.Rows[row].Cells[col].Value) ?? "";
        var g = _items[row];
        return (C)col switch
        {
            C.Name => g.Name, C.He1 => g.HeSingular, C.He2 => g.HePlural,
            C.Credit => g.PriceCredit.ToString("0.##", CultureInfo.InvariantCulture),
            C.Cash => g.PriceCash.ToString("0.##", CultureInfo.InvariantCulture),
            C.Since => SinceText(g),
            C.Main => g.IsMain ? "Yes" : "No", C.Show => g.Active ? "Yes" : "No", _ => "",
        };
    }

    static bool? YesNo(string t)
    {
        t = (t ?? "").Trim().ToLowerInvariant();
        if (t is "yes" or "y" or "true" or "1" or "x" or "✓" or "כן") return true;
        if (t is "no" or "n" or "false" or "0" or "" or "לא") return false;
        return null;
    }

    /// <summary>One cell typed, pasted or filled. Returns true if something changed (Commit then saves).</summary>
    bool SetCell(int row, int col, string text)
    {
        text = (text ?? "").Trim();
        if (row >= _items.Count)
        {
            // the empty line(s) at the bottom: a name makes a new item
            if (col != (int)C.Name)
            {
                if (text.Length > 0) Toast.Show(FindForm(), "Type the item's name first", error: true);
                return false;
            }
            if (text.Length == 0) return false;
            if (Duplicate(text, -1)) return false;
            if (row != _items.Count) return false;   // only the first empty line can start an item
            _items.Add(new Garment { Name = text, Active = true, IsMain = false });
            return true;
        }
        var g = _items[row];
        switch ((C)col)
        {
            case C.Name:
                if (text.Length == 0) { Toast.Show(FindForm(), "An item needs a name. To remove it: right-click > Delete item", error: true); return false; }
                if (text == g.Name || Duplicate(text, row)) return false;
                g.Name = text; return true;
            case C.He1: if (text == g.HeSingular) return false; g.HeSingular = text; return true;
            case C.He2: if (text == g.HePlural) return false; g.HePlural = text; return true;
            case C.Credit:
            case C.Cash:
            {
                decimal v;
                if (text.Length == 0) v = 0;
                else if (Parse.Money(text) is { } m && m >= 0) v = m;
                else { Toast.Show(FindForm(), "A price is a number, like 45 or 22.5", error: true); return false; }
                bool cash = col == (int)C.Cash;
                if ((cash ? g.PriceCash : g.PriceCredit) == v) return false;
                if (g.Id == 0) { if (cash) g.PriceCash = v; else g.PriceCredit = v; return true; }   // a new item: just its price
                _pending.RemoveAll(p => p.row == row && p.cash == cash);
                _pending.Add((row, cash, v));
                if (cash) g.PriceCash = v; else g.PriceCredit = v;   // shown straight away; saved by Commit (which asks from when)
                return true;
            }
            case C.Main:
            case C.Show:
            {
                if (YesNo(text) is not { } on) { Toast.Show(FindForm(), "Use Yes or No", error: true); return false; }
                if (col == (int)C.Main) { if (g.IsMain == on) return false; g.IsMain = on; }
                else { if (g.Active == on) return false; g.Active = on; }
                return true;
            }
        }
        return false;
    }

    bool Duplicate(string name, int except)
    {
        for (int i = 0; i < _items.Count; i++)
            if (i != except && string.Equals(_items[i].Name.Trim(), name, StringComparison.OrdinalIgnoreCase))
            {
                Toast.Show(FindForm(), $"\"{name}\" is already on the list (line {i + 1})", error: true);
                return true;
            }
        return false;
    }

    void Toggle(int row, int col)
    {
        if (row >= _items.Count) return;
        var g = _items[row];
        if (SetCell(row, col, (col == (int)C.Main ? g.IsMain : g.Active) ? "no" : "yes")) Commit(col == (int)C.Main ? "Main column" : "Show on sheet");
    }

    /// <summary>Saves the list as it is now, keeps the old one for undo and refreshes the sheet.</summary>
    void Commit(string what, bool undoable = true)
    {
        if (_pending.Count > 0 && !ApplyPending()) { Fill(); return; }   // cancelled: back to the saved prices
        if (undoable && _before != null)
        {
            _undoStack.Add(_before);
            if (_undoStack.Count > 100) _undoStack.RemoveAt(0);
            _redoStack.Clear();
        }
        Save(new State(_items, _changes));
        Fill();
        UpdateHistoryButtons();
    }

    static void Save(State st)
    {
        // an undo can bring back an item that was deleted from the file: add it again as new
        var ids = App.Db.Garments().Select(x => x.Id).ToHashSet();
        foreach (var g in st.Items) if (g.Id != 0 && !ids.Contains(g.Id)) g.Id = 0;
        App.Db.SaveGarments(st.Items);
        App.Db.SavePriceChanges(st.Changes);
        App.Reload();
    }

    /// <summary>
    /// New prices were typed: ask from which date they count. Weeks before that date keep the old price, so their books stay
    /// the same. Or, when asked, change every week. Without weeks that have orders there is nothing to protect: it just changes.
    /// </summary>
    bool ApplyPending()
    {
        var saved = App.Db.PriceBook();
        saved.SyncListPrices(DateTime.Today);
        var lines = new List<string>();
        foreach (var (row, cash, value) in _pending)
        {
            var g = _items[row];
            var (oc, ok) = saved.PriceOn(g.Id, DateTime.Today);
            lines.Add($"{g.Name} {(cash ? "cash" : "credit")}: {Money(cash ? ok : oc)} → {Money(value)}");
        }
        bool anyOrders = App.Db.WeekList().Count > 0 && App.Db.AllWeeks().Any(w => w.Rows.Any(r => r.Section != Section.Responsible && !r.IsEmpty));
        bool all = false;
        DateTime from = DateTime.Today;
        if (anyOrders)
        {
            var date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "ddd dd/MM/yyyy", Value = DateTime.Today, Width = S(180), Font = Theme.Body };
            var allWeeks = new Toggle { Checked = false };
            if (!Ask.Fields(FindForm(), lines.Count == 1 ? "New price" : $"{lines.Count} new prices",
                    string.Join("\n", lines) + "\n\nWeeks dated before the start date keep the old price, so past books stay the same. " +
                    "Turn on \"Every week\" only to correct a price that was wrong all along.",
                    "Save new price", ("Starts from", date), ("Every week, old ones too", allWeeks))) { _pending.Clear(); return false; }
            from = date.Value.Date;
            all = allWeeks.Checked;
        }
        else all = true;   // no weeks with orders yet: nothing to keep, the list simply changes

        var book = new PriceBook(_items, _changes);
        // put the items back to their saved prices first (both prices), then change them the chosen way
        foreach (var (row, _, _) in _pending)
        {
            var g = _items[row];
            (g.PriceCredit, g.PriceCash) = saved.PriceOn(g.Id, DateTime.Today);
        }
        foreach (var (row, cash, value) in _pending)
        {
            var g = _items[row];
            if (all) book.ChangeAll(g.Id, cash ? null : value, cash ? value : null);
            else book.ChangeFrom(g.Id, from, cash ? null : value, cash ? value : null);
        }
        book.SyncListPrices(DateTime.Today);
        _pending.Clear();
        if (!all && from > DateTime.Today) Toast.Show(FindForm(), $"New price from {from:d MMM}. Until then the old price stays.");
        else if (!all) Toast.Show(FindForm(), "New price saved. Older weeks keep their prices.");
        return true;
    }

    string SinceText(Garment g)
    {
        var list = _changes.Where(c => c.GarmentId == g.Id).OrderBy(c => c.From).ToList();
        if (list.Count == 0) return "";
        var next = list.FirstOrDefault(c => c.From.Date > DateTime.Today);
        if (next != null) return $"{Money(next.Credit)} / {Money(next.Cash)} from {next.From:d MMM}";
        var now = list.Last(c => c.From.Date <= DateTime.Today);
        int i = list.IndexOf(now);
        if (i <= 0) return "";
        var was = list[i - 1];
        return $"since {now.From:d MMM yy} · was {Money(was.Credit)}{(was.Cash != was.Credit ? " / " + Money(was.Cash) : "")}";
    }

    /// <summary>Every dated price of one item, with the option to take a change back.</summary>
    void ShowChanges(int row)
    {
        var g = _items[row];
        var list = _changes.Where(c => c.GarmentId == g.Id).OrderBy(c => c.From).ToList();
        if (list.Count == 0)
        {
            Ask.Show(FindForm(), $"{g.Name} has had one price all along: {Money(g.PriceCredit)} credit, {Money(g.PriceCash)} cash.\n\nType a new price in its cell to change it from a date on.",
                "Price changes", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var items = new List<Menus.Item> { new($"{g.Name}: credit / cash", null) };
        for (int i = 0; i < list.Count; i++)
        {
            var c = list[i];
            string when = i == 0 ? "before any change" : $"from {c.From:ddd d MMM yyyy}";
            items.Add(new Menus.Item($"{Money(c.Credit)} / {Money(c.Cash)}  {when}", i == 0 ? "prices" : "history"));
        }
        items.Add(Menus.Sep);
        var last = list[^1];
        items.Add(new Menus.Item($"Take back the change from {last.From:d MMM yyyy}", "undo", null, () =>
        {
            if (Ask.Show(FindForm(), $"Take back the {g.Name} price change from {last.From:d MMM yyyy}? Weeks from that date go back to {Money(list[^2].Credit)} / {Money(list[^2].Cash)}.",
                    "Price changes", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _before = Snapshot();
            var book = new PriceBook(_items, _changes);
            book.Remove(_changes.First(c => c.GarmentId == g.Id && c.From == last.From));
            book.SyncListPrices(DateTime.Today);
            Commit("Price change taken back");
        }, Danger: true));
        var rect = _grid.GetCellDisplayRectangle((int)C.Since, row, false);
        Menus.ShowAt(_grid, _grid.PointToScreen(new Point(rect.X, rect.Bottom)), items);
    }

    void Undo()
    {
        if (_grid.IsCurrentCellInEditMode) _grid.CancelEdit();
        if (_undoStack.Count == 0) return;
        _redoStack.Add(Snapshot());
        var s = _undoStack[^1]; _undoStack.RemoveAt(_undoStack.Count - 1);
        Save(Copy(s));
        Fill();
        UpdateHistoryButtons();
        Toast.Show(FindForm(), "Undone");
    }

    void Redo()
    {
        if (_grid.IsCurrentCellInEditMode) return;
        if (_redoStack.Count == 0) return;
        _undoStack.Add(Snapshot());
        var s = _redoStack[^1]; _redoStack.RemoveAt(_redoStack.Count - 1);
        Save(Copy(s));
        Fill();
        UpdateHistoryButtons();
        Toast.Show(FindForm(), "Redone");
    }

    void UpdateHistoryButtons()
    {
        _undo.Enabled = _undoStack.Count > 0;
        _redo.Enabled = _redoStack.Count > 0;
    }

    public override bool RunCommand(string id)
    {
        if (id == "edit.undo") { if (_grid.IsCurrentCellInEditMode || ActiveControl is TextBox) return false; Undo(); return true; }
        if (id == "edit.redo") { if (_grid.IsCurrentCellInEditMode || ActiveControl is TextBox) return false; Redo(); return true; }
        return false;
    }

    void MoveSelected(int d)
    {
        if (_grid.CurrentCell == null) return;
        int i = _grid.CurrentCell.RowIndex, j = i + d, col = _grid.CurrentCell.ColumnIndex;
        if (i >= _items.Count || j < 0 || j >= _items.Count) return;
        (_items[i], _items[j]) = (_items[j], _items[i]);
        Commit("Move");
        _grid.CurrentCell = _grid.Rows[j].Cells[col];
    }

    void DeleteSelected()
    {
        if (_grid.CurrentCell == null || _grid.CurrentCell.RowIndex >= _items.Count) return;
        int i = _grid.CurrentCell.RowIndex;
        var g = _items[i];
        if (Ask.Show(FindForm(), $"Delete \"{g.Name}\" from the price list?\n\nIf old weeks use it, it stays in those weeks and is only hidden here (Show on sheet = No). Ctrl+Z brings it back.",
                "Delete item", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        _items.RemoveAt(i);
        Commit("Delete");
    }

    void GoToNewRow()
    {
        int r = _items.Count;
        if (r >= _grid.Rows.Count) return;
        _grid.Focus();
        _grid.CurrentCell = _grid.Rows[r].Cells[(int)C.Name];
        _grid.BeginEdit(true);
    }

    void UpdateStatus()
    {
        var missing = _items.Where(g => g.Active && (string.IsNullOrWhiteSpace(g.HeSingular) || string.IsNullOrWhiteSpace(g.HePlural))).Select(g => g.Name).ToList();
        int shown = _items.Count(g => g.Active);
        var head = $"{_items.Count} items, {shown} shown on the sheet";
        if (missing.Count > 0)
        {
            _status.Text = $"{head}  ·  No Hebrew tag word for: {string.Join(", ", missing)} (their tag lines would be blank)";
            _status.ForeColor = Theme.Warning;
        }
        else
        {
            _status.Text = $"{head}  ·  Every shown item has its Hebrew tag words  ·  Saved";
            _status.ForeColor = Theme.Muted;
        }
    }

    // ------------------------------------------------------------------ painting

    static RectangleF CheckBox(Rectangle cell)
    {
        float bs = S(20f);
        return new RectangleF(cell.X + (cell.Width - bs) / 2f, cell.Y + (cell.Height - bs) / 2f, bs, bs);
    }

    void PaintCell(object sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
        var g = e.Graphics;
        if (e.RowIndex >= _items.Count)
        {
            // the add line: a faint hint in the name cell
            if (e.ColumnIndex != (int)C.Name || !string.IsNullOrEmpty(Convert.ToString(e.Value))) return;
            e.Paint(e.CellBounds, DataGridViewPaintParts.All);
            var r = Rectangle.Inflate(e.CellBounds, -S(8), 0);
            Icons.Draw(g, "plus", new RectangleF(r.X, r.Y + (r.Height - S(14f)) / 2f, S(14f), S(14f)), Theme.Faint, 1.8f);
            TextRenderer.DrawText(g, "Type a new item", Theme.Small, new Rectangle(r.X + S(20), r.Y, r.Width - S(20), r.Height), Theme.Faint,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            e.Handled = true;
            return;
        }
        if (!IsCheck(e.ColumnIndex)) return;
        e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.Focus);
        var item = _items[e.RowIndex];
        bool on = e.ColumnIndex == (int)C.Main ? item.IsMain : item.Active;
        var st = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var box = CheckBox(e.CellBounds);
        using (var path = Theme.Rounded(box, S(6f)))
        {
            if (on) { using var b = Theme.Gradient(box, Theme.Accent, Theme.Accent2, angle: 45f); g.FillPath(b, path); }
            else { using var b = new SolidBrush(Color.White); g.FillPath(b, path); using var p = new Pen(Color.FromArgb(188, 204, 212), S(1.2f)); g.DrawPath(p, path); }
        }
        if (on) Icons.Draw(g, "check", RectangleF.Inflate(box, -S(3f), -S(3f)), Color.White, 2.2f);
        g.Restore(st);
        e.Handled = true;
    }
}
