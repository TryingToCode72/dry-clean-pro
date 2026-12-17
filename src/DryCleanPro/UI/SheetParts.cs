using System.Drawing.Drawing2D;
using System.Globalization;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// Excel's formula bar: the name box (which cell, e.g. "Credit  C5") and the cell's value, editable here too.
/// Enter saves it into the cell, Esc goes back to the sheet.
/// </summary>
public class FormulaBar : Control
{
    readonly TextBox _box;
    string _where = "";
    string _original = "";
    bool _editable;
    public event Action<string> Commit;
    public event Action Cancel;
    static readonly Font WhereFont = new(Theme.FontName, 9.5f, FontStyle.Bold);
    static int NameW => S(150);

    public FormulaBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = S(40);
        BackColor = Theme.Bg;
        _box = new TextBox { BorderStyle = BorderStyle.None, Font = new Font(Theme.FontName, 10.5f), BackColor = Color.White, ForeColor = Theme.Text, AccessibleName = "Cell value (formula bar)" };
        Controls.Add(_box);
        _box.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; e.Handled = true; _original = _box.Text; Commit?.Invoke(_box.Text); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; e.Handled = true; _box.Text = _original; Cancel?.Invoke(); }
        };
        _box.Leave += (s, e) => { if (_editable && _box.Text != _original) { _original = _box.Text; Commit?.Invoke(_box.Text); } };
        _box.Enter += (s, e) => Invalidate();
        Resize += (s, e) => Place();
        Place();
    }

    /// <summary>True while the value box has the keyboard (then the bar is not refreshed from the sheet).</summary>
    public bool Editing => _box.Focused;

    void Place()
    {
        int x = NameW + S(44);
        _box.Location = new Point(x, (Height - _box.PreferredHeight) / 2 + S(1));
        _box.Width = Math.Max(S(40), Width - x - S(12));
    }

    public void Show(string where, string value, bool editable)
    {
        if (_box.Focused) return;
        _where = where; _original = value ?? ""; _editable = editable;
        _box.Text = _original;
        _box.ReadOnly = !editable;
        _box.BackColor = Color.White;
        _box.ForeColor = editable ? Theme.Text : Theme.Muted;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Rounded(r, S(10f)))
        {
            using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
            using (var p = new Pen(_box.Focused ? Theme.Accent : Theme.Border, _box.Focused ? S(1.5f) : 1f)) g.DrawPath(p, path);
        }
        // name box
        var nb = new RectangleF(S(5f), S(5f), NameW, Height - S(10f));
        using (var np = Theme.Rounded(nb, S(7f))) using (var b = new SolidBrush(Theme.HeaderBg)) g.FillPath(b, np);
        TextRenderer.DrawText(g, _where.Length == 0 ? "—" : _where, WhereFont, Rectangle.Round(nb), Theme.Accent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        g.SmoothingMode = SmoothingMode.None;
        using (var p = new Pen(Theme.GridLine)) g.DrawLine(p, NameW + S(11), S(8), NameW + S(11), Height - S(9));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Icons.Draw(g, "fx", new RectangleF(NameW + S(17f), (Height - S(18f)) / 2f, S(18f), S(18f)), Theme.Muted, 1.7f);
    }

    protected override void OnClick(EventArgs e) { _box.Focus(); base.OnClick(e); }
}

/// <summary>Excel's status bar under the sheet: Average, Count and Sum of the selected numbers, and a tip on the left.</summary>
public class SumBar : Control
{
    (string label, string value)[] _items;
    static readonly Font ValueFont = new(Theme.FontName, 9f, FontStyle.Bold);

    public SumBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = S(30);
        BackColor = Color.White;
    }

    public void Show((string label, string value)[] items)
    {
        _items = items;
        AccessibleName = items == null ? "" : string.Join(", ", items.Select(i => i.label + " " + i.value));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        using (var p = new Pen(Theme.GridLine)) g.DrawLine(p, S(10), 0, Width - S(10), 0);
        int right = Width - S(14);
        if (_items != null)
            for (int i = _items.Length - 1; i >= 0; i--)
            {
                var (label, value) = _items[i];
                int vw = TextRenderer.MeasureText(value, ValueFont).Width, lw = TextRenderer.MeasureText(label + ":", Theme.Small).Width;
                TextRenderer.DrawText(g, value, ValueFont, new Rectangle(right - vw, 0, vw, Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, label + ":", Theme.Small, new Rectangle(right - vw - lw, 0, lw, Height), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                right -= vw + lw + S(22);
            }
        var tip = "Drag the small square at the corner of a selection to copy it  ·  Ctrl+D fill down  ·  drag a column edge to widen it";
        TextRenderer.DrawText(g, tip, Theme.Small, new Rectangle(S(14), 0, Math.Max(0, right - S(24)), Height), Theme.Faint,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

/// <summary>
/// The אחראי (person in charge) line, beside the sheet instead of in it: name, pieces and price as a small
/// up-and-down spreadsheet, the line's total, and a notes box next to it.
/// </summary>
public class ResponsiblePanel : Panel
{
    readonly SheetGrid _grid;
    readonly TextBox _notes;
    readonly Label _total, _more;
    readonly CardPanel _card;
    Week _week;
    OrderRow _row;
    List<Garment> _cols = new();
    bool _binding;
    public event Action Changed;
    public event Action CellMoved;
    public SheetGrid Grid => _grid;
    static readonly Font TitleFont = new(Theme.FontName, 13f, FontStyle.Bold);

    public ResponsiblePanel()
    {
        Width = S(276) + SystemInformation.VerticalScrollBarWidth;   // room for the scroll bar on short screens
        BackColor = Theme.Bg;
        _card = new CardPanel { Dock = DockStyle.Fill, Padding = Pad(16, 62, 14, 14) };
        Controls.Add(_card);
        _card.Paint += PaintHeader;

        // scrolls up and down on short screens (a laptop at 150 %), never sideways
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White };
        flow.HorizontalScroll.Maximum = 0;
        flow.HorizontalScroll.Visible = false;
        flow.AutoScroll = true;
        _card.Controls.Add(flow);
        int W = S(276) - S(16 + 14) - S(6);

        _grid = new SheetGrid { FooterRows = 0, RowHeadersVisible = false, ShowLetters = false, ColumnHeadersVisible = false, Width = W, Margin = Pad(0, 0, 0, 8) };
        _grid.RowTemplate.Height = S(29);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "", Width = S(96), ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable, Resizable = DataGridViewTriState.False,
            DefaultCellStyle = { BackColor = Theme.HeaderBg, ForeColor = Theme.Muted, Font = Theme.Small, SelectionBackColor = Theme.HeaderBg, SelectionForeColor = Theme.Muted } });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "", Width = W - S(96) - 2, SortMode = DataGridViewColumnSortMode.NotSortable, Resizable = DataGridViewTriState.False });
        _grid.AllowUserToResizeColumns = false;
        _grid.AccessibleName = Hebrew.Responsible + " line";
        _grid.SetCellText = (r, c, t) => c == 1 && SetText(r, t);
        _grid.CellsChanged = rows => Save();
        _grid.RawText = Raw;
        _grid.CellBeginEdit += (s, e) => { if (IsPriceRow(e.RowIndex)) _grid.Rows[e.RowIndex].Cells[1].Value = Raw(e.RowIndex, 1); };
        _grid.CellEndEdit += (s, e) =>
        {
            var text = Convert.ToString(_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value) ?? "";
            if (SetText(e.RowIndex, text)) BeginInvoke(Save); else BeginInvoke(Render);
        };
        _grid.CurrentCellChanged += (s, e) => CellMoved?.Invoke();
        _grid.SelectionChanged += (s, e) => CellMoved?.Invoke();
        flow.Controls.Add(_grid);

        _total = new Label { AutoSize = false, Width = W, Height = S(24), Font = Theme.BodyBold, ForeColor = Theme.Text, Margin = Pad(0, 0, 0, 2), TextAlign = ContentAlignment.MiddleLeft };
        flow.Controls.Add(_total);
        _more = new Label { AutoSize = true, MaximumSize = new Size(W, 0), Font = Theme.Small, ForeColor = Theme.Warning, Margin = Pad(0, 0, 0, 4), Visible = false };
        flow.Controls.Add(_more);
        flow.Controls.Add(new Label { Text = "NOTES", Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, Margin = Pad(2, 8, 0, 6) });
        _notes = new TextBox { Multiline = true, Height = S(92), Font = Theme.Body, AccessibleName = Hebrew.Responsible + " notes", PlaceholderText = "Anything to remember for this week", ScrollBars = ScrollBars.Vertical };
        var nb = Theme.Box(_notes, W);
        nb.Margin = new Padding(0);
        flow.Controls.Add(nb);
        _notes.Leave += (s, e) =>
        {
            if (_row == null || _binding || (_row.Notes ?? "") == _notes.Text.Trim()) return;
            _row.Notes = _notes.Text.Trim();
            Save();
        };
    }

    void PaintHeader(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var chip = new RectangleF(S(18f), S(22f), S(6f), S(18f));
        using (var p = Theme.Rounded(chip, S(3f)))
        using (var br = Theme.Gradient(chip, Color.FromArgb(148, 163, 184), Color.FromArgb(71, 85, 105), angle: 90f)) g.FillPath(br, p);
        TextRenderer.DrawText(g, Hebrew.Responsible, TitleFont, Pt(30, 16), Theme.Text, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "person in charge", Theme.Small, Pt(32, 40), Theme.Muted, TextFormatFlags.NoPrefix);
    }

    int NameRow => 0;
    int PriceRow => _cols.Count + 1;
    public bool IsPriceRow(int row) => row == PriceRow;

    public void Bind(Week week, List<Garment> cols)
    {
        _week = week;
        _cols = cols;
        var all = week.Rows.Where(r => r.Section == Section.Responsible).OrderBy(r => r.Position).ToList();
        _row = all.FirstOrDefault() ?? new OrderRow { Section = Section.Responsible, WeekId = week.Id, Position = 0 };
        _more.Visible = all.Count > 1;
        _more.Text = all.Count > 1 ? $"+{all.Count - 1} more {Hebrew.Responsible} lines in this week (kept, and counted as before)." : "";
        _binding = true;
        _grid.Rows.Clear();
        _grid.Rows.Add(cols.Count + 2);
        _grid.Rows[0].Cells[0].Value = "Name";
        for (int i = 0; i < cols.Count; i++) _grid.Rows[1 + i].Cells[0].Value = cols[i].Name;
        _grid.Rows[PriceRow].Cells[0].Value = "Price";
        _grid.Rows[PriceRow].Cells[1].Style.Font = new Font(Theme.FontName, 10f, FontStyle.Bold);
        _grid.Height = _grid.FullHeight;
        _notes.Text = _row.Notes ?? "";
        _binding = false;
        Render();
    }

    void Render()
    {
        if (_row == null) return;
        _grid.Rows[NameRow].Cells[1].Value = _row.Name;
        for (int i = 0; i < _cols.Count; i++)
        {
            int k = _row.Count(_cols[i].Id);
            _grid.Rows[1 + i].Cells[1].Value = k == 0 ? "" : k.ToString();
        }
        var price = _grid.Rows[PriceRow].Cells[1];
        price.Value = _row.IsEmpty ? "" : App.Money(Calc.Price(_row, App.Garments));
        bool manual = Calc.HasManualPrice(_row, App.Garments);
        price.Style.BackColor = manual ? Color.FromArgb(255, 241, 222) : Color.Empty;
        price.Style.ForeColor = manual ? Color.FromArgb(194, 65, 12) : Color.Empty;
    }

    string Raw(int row, int col)
    {
        if (col == 0 || row < 0 || row >= _grid.Rows.Count) return Convert.ToString(_grid.Rows[Math.Max(0, row)].Cells[0].Value) ?? "";
        if (row == PriceRow) return _row == null || _row.IsEmpty ? "" : Calc.Price(_row, App.Garments).ToString("0.##", CultureInfo.InvariantCulture);
        return Convert.ToString(_grid.Rows[row].Cells[1].Value) ?? "";
    }

    bool SetText(int row, string text)
    {
        if (_row == null) return false;
        text = (text ?? "").Trim();
        if (row == NameRow)
        {
            if (_row.Name == text) return false;
            _row.Name = text; return true;
        }
        if (row == PriceRow)
        {
            decimal? v = Parse.Money(text);
            if (v.HasValue && v.Value == Calc.Calculated(_row, App.Garments)) v = null;
            if (_row.PriceOverride == v) return false;
            _row.PriceOverride = v; return true;
        }
        if (row < 1 || row > _cols.Count) return false;
        var g = _cols[row - 1];
        int n = SheetGrid.ParseCount(text);
        if (_row.Count(g.Id) == n) return false;
        var before = Calc.Calculated(_row, App.Garments);
        if (n == 0) _row.Counts.Remove(g.Id); else _row.Counts[g.Id] = n;
        if (_row.PriceOverride == before) _row.PriceOverride = null;
        return true;
    }

    public void SetFromFormulaBar(int row, string text) { if (SetText(row, text)) Save(); else Render(); }

    void Save()
    {
        if (_row == null || _week == null) return;
        _row.WeekId = _week.Id;
        _row.Section = Section.Responsible;
        if (_row.IsEmpty)
        {
            if (_row.Id != 0) { App.Db.DeleteRow(_row.Id); _week.Rows.Remove(_row); _row.Id = 0; }
        }
        else
        {
            bool isNew = _row.Id == 0;
            App.Db.SaveRow(_row);
            if (isNew && !_week.Rows.Contains(_row)) _week.Rows.Add(_row);
        }
        Render();
        Changed?.Invoke();
    }

    public void SetTotal(decimal price, bool counted)
    {
        _total.Text = (price == 0 ? "No pieces" : App.Money(price)) + (counted ? "  ·  in the week total" : "  ·  not in the week total");
        _total.ForeColor = counted ? Theme.Text : Theme.Muted;
    }

    public void FocusFirst()
    {
        _grid.Focus();
        if (_grid.Rows.Count > 0) _grid.CurrentCell = _grid.Rows[0].Cells[1];
    }
}
