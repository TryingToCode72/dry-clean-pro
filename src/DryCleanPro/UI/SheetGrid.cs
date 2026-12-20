using System.Drawing.Drawing2D;
using System.Globalization;

namespace DryCleanPro.UI;

/// <summary>
/// A DataGridView that behaves like Excel: column letters and row numbers, the active column and row light up,
/// type to edit (F2 edits, Backspace clears and edits), Enter moves down, Tab moves right, Delete clears,
/// Ctrl+C / Ctrl+X / Ctrl+V copy, cut and paste blocks (also from Excel), Ctrl+D / Ctrl+R fill down / right,
/// and the fill handle (the square at the corner of the selection) can be dragged down or across to copy.
/// Columns can be widened by dragging the edge of their header; double-click the edge to fit.
/// </summary>
public class SheetGrid : DataGridView
{
    /// <summary>Called for every pasted, filled or cleared cell: (row, column, text). Return false to skip.</summary>
    public Func<int, int, string, bool> SetCellText;
    /// <summary>Called once after a paste, fill or clear touched cells.</summary>
    public Action<IReadOnlyCollection<int>> CellsChanged;
    /// <summary>Called when a paste needs another row below the last editable row. Return false if not possible.</summary>
    public Func<bool> AddRowForPaste;
    /// <summary>The value behind a cell (e.g. "70" for "₪ 70.00"), for copying, filling, the formula bar and sums.</summary>
    public Func<int, int, string> RawText;
    /// <summary>Rows at the bottom that are not editable (the Total row).</summary>
    public int FooterRows { get; set; }
    /// <summary>Shows the A, B, C… band above the column names (like Excel).</summary>
    public bool ShowLetters { get; set; } = true;

    static readonly Font LetterFont = new(Theme.FontName, 7.5f, FontStyle.Bold);
    static readonly Color LetterBg = Color.FromArgb(236, 242, 245);
    public static int LetterBand => S(17);

    public SheetGrid()
    {
        DoubleBuffered = true;
        BackgroundColor = Color.White;
        BorderStyle = BorderStyle.None;
        GridColor = Color.FromArgb(222, 230, 235);
        CellBorderStyle = DataGridViewCellBorderStyle.Single;
        EnableHeadersVisualStyles = false;
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.HeaderBg, ForeColor = Theme.Muted, Font = new Font(Theme.FontName, 8.25f, FontStyle.Bold),
            SelectionBackColor = Theme.HeaderBg, SelectionForeColor = Theme.Muted, Alignment = DataGridViewContentAlignment.MiddleCenter,
            WrapMode = DataGridViewTriState.True,
        };
        ColumnHeadersHeight = S(38) + LetterBand;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White, ForeColor = Theme.Text, Font = new Font(Theme.FontName, 10f),
            SelectionBackColor = Color.FromArgb(224, 244, 248), SelectionForeColor = Theme.Text, Padding = Pad(4, 0, 4, 0),
        };
        RowTemplate.Height = S(30);
        RowHeadersVisible = true;
        RowHeadersWidth = S(40);
        RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
        RowHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.HeaderBg, ForeColor = Theme.Faint, Font = new Font(Theme.FontName, 8.25f),
            SelectionBackColor = Theme.AccentSoft, SelectionForeColor = Theme.Accent, Alignment = DataGridViewContentAlignment.MiddleCenter,
        };
        AdvancedCellBorderStyle.All = DataGridViewAdvancedCellBorderStyle.Single;
        AllowUserToAddRows = false;
        AllowUserToDeleteRows = false;
        AllowUserToResizeRows = false;
        AllowUserToResizeColumns = true;
        AllowUserToOrderColumns = false;
        SelectionMode = DataGridViewSelectionMode.CellSelect;
        MultiSelect = true;
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableWithoutHeaderText;
        ScrollBars = ScrollBars.None;
        StandardTab = false;
        RowPostPaint += (s, e) =>
        {
            int dataRows = Rows.Count - FooterRows;
            if (e.RowIndex >= dataRows || !RowHeadersVisible) return;
            var r = new Rectangle(e.RowBounds.Left, e.RowBounds.Top, RowHeadersWidth - 1, e.RowBounds.Height - 1);
            bool cur = ContainsFocus && RowSelected(e.RowIndex);
            // paint over the default row-header arrow with our own number; the selected rows light up like Excel
            using (var b = new SolidBrush(cur ? Theme.AccentSoft : Theme.HeaderBg)) e.Graphics.FillRectangle(b, r);
            if (cur) using (var p = new Pen(Theme.Accent, S(2f))) e.Graphics.DrawLine(p, r.Right - S(1f), r.Top, r.Right - S(1f), r.Bottom);
            TextRenderer.DrawText(e.Graphics, (e.RowIndex + 1).ToString(), RowHeadersDefaultCellStyle.Font, r, cur ? Theme.Accent : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        CellPainting += PaintHeader;
        CurrentCellChanged += (s, e) => Invalidate();
        SelectionChanged += (s, e) => Invalidate();
        GotFocus += (s, e) => Invalidate();
        LostFocus += (s, e) => Invalidate();
        DataError += (s, e) => e.ThrowException = false;
    }


    public bool IsFooter(int row) => row >= Rows.Count - FooterRows;

    bool RowSelected(int row)
    {
        if (CurrentCell != null && CurrentCell.RowIndex == row) return true;
        if (SelectedCells.Count > 200) return false;
        foreach (DataGridViewCell c in SelectedCells) if (c.RowIndex == row) return true;
        return false;
    }

    bool ColumnSelected(int col)
    {
        if (!ContainsFocus) return false;
        if (CurrentCell != null && CurrentCell.ColumnIndex == col) return true;
        if (SelectedCells.Count > 200) return false;
        foreach (DataGridViewCell c in SelectedCells) if (c.ColumnIndex == col) return true;
        return false;
    }

    /// <summary>"A", "B", … "Z", "AA" for a column, counted in the order the columns are shown.</summary>
    public string Letter(int columnIndex)
    {
        int n = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList().IndexOf(Columns[columnIndex]);
        var s = "";
        for (n++; n > 0; n = (n - 1) / 26) s = (char)('A' + (n - 1) % 26) + s;
        return s;
    }

    /// <summary>Excel-style address of a cell, like "C5".</summary>
    public string Address(int row, int col) => Letter(col) + (row + 1);

    // Column headers: the letter band on top, the column name under it; the selected columns light up.
    void PaintHeader(object sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex != -1) return;
        var g = e.Graphics;
        var b = e.CellBounds;
        if (e.ColumnIndex < 0)
        {
            // top-left corner: Excel's "select all" triangle
            using (var bg = new SolidBrush(Theme.HeaderBg)) g.FillRectangle(bg, b);
            using (var p = new Pen(GridColor)) { g.DrawLine(p, b.Right - 1, b.Top, b.Right - 1, b.Bottom); g.DrawLine(p, b.Left, b.Bottom - 1, b.Right, b.Bottom - 1); }
            var st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float t = S(9f);
            using (var tri = new GraphicsPath())
            {
                tri.AddPolygon(new[] { new PointF(b.Right - S(5f), b.Bottom - S(5f) - t), new PointF(b.Right - S(5f), b.Bottom - S(5f)), new PointF(b.Right - S(5f) - t, b.Bottom - S(5f)) });
                using var tb = new SolidBrush(Theme.Faint);
                g.FillPath(tb, tri);
            }
            g.Restore(st);
            e.Handled = true;
            return;
        }
        var col = Columns[e.ColumnIndex];
        bool sel = ColumnSelected(e.ColumnIndex);
        var back = col.HeaderCell.Style.BackColor.IsEmpty ? Theme.HeaderBg : col.HeaderCell.Style.BackColor;
        var fore = col.HeaderCell.Style.ForeColor.IsEmpty ? Theme.Muted : col.HeaderCell.Style.ForeColor;
        using (var bg = new SolidBrush(sel ? Theme.Mix(back, Theme.AccentSoft, 0.7f) : back)) g.FillRectangle(bg, b);
        int band = ShowLetters ? LetterBand : 0;
        if (band > 0)
        {
            var lb = new Rectangle(b.X, b.Y, b.Width, band);
            using (var bb = new SolidBrush(sel ? Theme.AccentSoft : LetterBg)) g.FillRectangle(bb, lb);
            TextRenderer.DrawText(g, Letter(e.ColumnIndex), LetterFont, lb, sel ? Theme.Accent : Color.FromArgb(120, 140, 150),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            using var lp = new Pen(GridColor);
            g.DrawLine(lp, b.Left, lb.Bottom - 1, b.Right, lb.Bottom - 1);
        }
        var tr = new Rectangle(b.X + S(3), b.Y + band, b.Width - S(6), b.Height - band - 1);
        var align = col.HeaderCell.Style.Alignment == DataGridViewContentAlignment.NotSet ? ColumnHeadersDefaultCellStyle.Alignment : col.HeaderCell.Style.Alignment;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                    (align is DataGridViewContentAlignment.MiddleLeft ? TextFormatFlags.Left : align is DataGridViewContentAlignment.MiddleRight ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g, col.HeaderText, ColumnHeadersDefaultCellStyle.Font, tr, sel ? Theme.Accent : fore, flags);
        using (var p = new Pen(GridColor)) { g.DrawLine(p, b.Right - 1, b.Top, b.Right - 1, b.Bottom); g.DrawLine(p, b.Left, b.Bottom - 1, b.Right, b.Bottom - 1); }
        if (sel) using (var p = new Pen(Theme.Accent, S(2f))) g.DrawLine(p, b.Left, b.Bottom - S(1f), b.Right, b.Bottom - S(1f));
        e.Handled = true;
    }

    // ------------------------------------------------------------------ selection frame and fill handle
    /// <summary>The selected block (rows and visible columns by display position), or null when nothing is selected.</summary>
    (int r0, int r1, int c0, int c1)? Block()
    {
        if (CurrentCell == null) return null;
        int r0 = CurrentCell.RowIndex, r1 = r0, c0 = Columns[CurrentCell.ColumnIndex].DisplayIndex, c1 = c0;
        if (SelectedCells.Count > 1 && SelectedCells.Count < 5000)
            foreach (DataGridViewCell c in SelectedCells)
            {
                int d = Columns[c.ColumnIndex].DisplayIndex;
                r0 = Math.Min(r0, c.RowIndex); r1 = Math.Max(r1, c.RowIndex); c0 = Math.Min(c0, d); c1 = Math.Max(c1, d);
            }
        return (r0, r1, c0, c1);
    }

    DataGridViewColumn ByDisplay(int d) => Columns.Cast<DataGridViewColumn>().FirstOrDefault(c => c.DisplayIndex == d);

    Rectangle BlockRect((int r0, int r1, int c0, int c1) b)
    {
        var a = GetCellDisplayRectangle(ByDisplay(b.c0).Index, b.r0, false);
        var z = GetCellDisplayRectangle(ByDisplay(b.c1).Index, b.r1, false);
        if (a.Width <= 0 || z.Width <= 0) return Rectangle.Empty;
        return Rectangle.FromLTRB(a.Left, a.Top, z.Right, z.Bottom);
    }

    Rectangle HandleRect()
    {
        if (!ContainsFocus || ReadOnly || Block() is not { } b || IsFooter(b.r1)) return Rectangle.Empty;
        var r = BlockRect(b);
        if (r.IsEmpty) return r;
        int h = S(7);
        return new Rectangle(r.Right - h / 2 - 1, r.Bottom - h / 2 - 1, h, h);
    }

    bool _filling;
    int _fillRow = -1, _fillCol = -1;

    /// <summary>Excel-style cursor: a crisp teal frame around the selected block, with the fill handle at its corner.</summary>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!ContainsFocus || ReadOnly || Block() is not { } b) return;
        var r = BlockRect(b);
        if (r.IsEmpty) return;
        var g = e.Graphics;
        r.Width -= 1; r.Height -= 1;
        using (var p = new Pen(Theme.Accent, S(2f)) { Alignment = PenAlignment.Inset }) g.DrawRectangle(p, r);
        if (_filling && FillTarget(b) is { } t && !BlockRect(t).IsEmpty)
        {
            var fr = BlockRect(t); fr.Width -= 1; fr.Height -= 1;
            using var dp = new Pen(Theme.Accent, S(1.5f)) { DashStyle = DashStyle.Dash, Alignment = PenAlignment.Inset };
            g.DrawRectangle(dp, fr);
        }
        var h = HandleRect();
        if (!h.IsEmpty)
        {
            using var wb = new SolidBrush(Color.White);
            g.FillRectangle(wb, Rectangle.Inflate(h, 1, 1));
            using var dot = new SolidBrush(Theme.Accent);
            g.FillRectangle(dot, h);
        }
    }

    /// <summary>The block the fill handle is being dragged over (down or across, whichever is further), including the source.</summary>
    (int r0, int r1, int c0, int c1)? FillTarget((int r0, int r1, int c0, int c1) b)
    {
        if (_fillRow < 0 && _fillCol < 0) return null;
        int lastRow = Rows.Count - FooterRows - 1;
        int down = Math.Max(0, Math.Min(_fillRow, lastRow) - b.r1);
        int across = _fillCol < 0 ? 0 : Math.Max(0, _fillCol - b.c1);
        if (down == 0 && across == 0) return null;
        return down >= across ? (b.r0, b.r1 + down, b.c0, b.c1) : (b.r0, b.r1, b.c0, b.c1 + across);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && HandleRect() is { IsEmpty: false } h && Rectangle.Inflate(h, S(3), S(3)).Contains(e.Location))
        {
            if (IsCurrentCellInEditMode) EndEdit();
            _filling = true; _fillRow = -1; _fillCol = -1;
            Capture = true;
            return;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_filling)
        {
            var hit = HitTest(e.X, Math.Max(ColumnHeadersHeight + 1, Math.Min(e.Y, ClientSize.Height - 2)));
            if (hit.RowIndex >= 0) _fillRow = hit.RowIndex;
            if (hit.ColumnIndex >= 0) _fillCol = Columns[hit.ColumnIndex].DisplayIndex;
            Invalidate();
            return;
        }
        var hr = HandleRect();
        if (!hr.IsEmpty && Rectangle.Inflate(hr, S(3), S(3)).Contains(e.Location)) { Cursor = Cursors.Cross; return; }
        if (Cursor == Cursors.Cross) Cursor = Cursors.Default;
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_filling)
        {
            _filling = false;
            Capture = false;
            if (Block() is { } b && FillTarget(b) is { } t) Fill(b, t);
            _fillRow = _fillCol = -1;
            Invalidate();
            return;
        }
        base.OnMouseUp(e);
    }

    /// <summary>Copies the source block over the target block, repeating it (like Excel's fill handle, Ctrl+D and Ctrl+R).</summary>
    void Fill((int r0, int r1, int c0, int c1) src, (int r0, int r1, int c0, int c1) dst)
    {
        var touched = new HashSet<int>();
        int h = src.r1 - src.r0 + 1, w = src.c1 - src.c0 + 1;
        var values = new string[h, w];
        for (int i = 0; i < h; i++)
            for (int j = 0; j < w; j++) values[i, j] = Raw(src.r0 + i, ByDisplay(src.c0 + j).Index);
        for (int r = dst.r0; r <= dst.r1; r++)
            for (int d = dst.c0; d <= dst.c1; d++)
            {
                if (r >= src.r0 && r <= src.r1 && d >= src.c0 && d <= src.c1) continue;
                var col = ByDisplay(d);
                if (col == null || col.ReadOnly || IsFooter(r)) continue;
                var v = values[(r - dst.r0) % h, (d - dst.c0) % w];
                if (SetCellText?.Invoke(r, col.Index, v) ?? false) touched.Add(r);
            }
        if (touched.Count > 0) CellsChanged?.Invoke(touched);
        // select what was filled, like Excel
        ClearSelection();
        for (int r = dst.r0; r <= dst.r1 && r < Rows.Count; r++)
            for (int d = dst.c0; d <= dst.c1; d++) if (ByDisplay(d) is { } c && c.Visible) Rows[r].Cells[c.Index].Selected = true;
    }

    public string Raw(int row, int col) =>
        RawText?.Invoke(row, col) ?? Convert.ToString(Rows[row].Cells[col].FormattedValue, CultureInfo.CurrentCulture) ?? "";

    /// <summary>Ctrl+D: the top row of the selection is copied down it (one cell selected: copy the cell above).</summary>
    public void FillDown()
    {
        if (Block() is not { } b || IsCurrentCellInEditMode) return;
        if (b.r0 == b.r1) { if (b.r0 == 0) return; Fill((b.r0 - 1, b.r0 - 1, b.c0, b.c1), (b.r0 - 1, b.r1, b.c0, b.c1)); }
        else Fill((b.r0, b.r0, b.c0, b.c1), b);
    }

    /// <summary>Ctrl+R: the left column of the selection is copied across it (one cell selected: copy the cell to the left).</summary>
    public void FillRight()
    {
        if (Block() is not { } b || IsCurrentCellInEditMode) return;
        if (b.c0 == b.c1) { if (b.c0 == 0) return; Fill((b.r0, b.r1, b.c0 - 1, b.c0 - 1), (b.r0, b.r1, b.c0 - 1, b.c1)); }
        else Fill((b.r0, b.r1, b.c0, b.c0), b);
    }

    /// <summary>Copies the selection as text (tab between cells, a line per row), the values behind the cells.</summary>
    public void CopySelection()
    {
        if (Block() is not { } b) return;
        var sb = new System.Text.StringBuilder();
        for (int r = b.r0; r <= b.r1; r++)
        {
            for (int d = b.c0; d <= b.c1; d++)
            {
                var c = ByDisplay(d);
                if (c == null || !c.Visible) continue;
                if (d > b.c0) sb.Append('\t');
                if (Rows[r].Cells[c.Index].Selected || (r == CurrentCell?.RowIndex && c.Index == CurrentCell.ColumnIndex)) sb.Append(Raw(r, c.Index));
            }
            sb.Append("\r\n");
        }
        try { Clipboard.SetText(sb.ToString()); } catch (System.Runtime.InteropServices.ExternalException) { }
    }

    /// <summary>Height that shows every row without an inner scrollbar.</summary>
    public int FullHeight => (ColumnHeadersVisible ? ColumnHeadersHeight : 0) + Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 2;

    // Enter: move down like Excel (also when not editing). Tab / Shift+Tab: move across, wrapping to the next row.
    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData == Keys.Enter || keyData == (Keys.Shift | Keys.Enter))
        {
            if (IsCurrentCellInEditMode) EndEdit();
            MoveCursor(keyData == Keys.Enter ? 1 : -1, 0);
            return true;
        }
        if (keyData == Keys.Tab || keyData == (Keys.Shift | Keys.Tab))
        {
            if (IsCurrentCellInEditMode) EndEdit();
            MoveCursor(0, keyData == Keys.Tab ? 1 : -1, wrap: true);
            return true;
        }
        return base.ProcessDialogKey(keyData);
    }

    protected override bool ProcessDataGridViewKey(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter) { MoveCursor(e.Shift ? -1 : 1, 0); return true; }
        if (e.KeyCode == Keys.Down && e.Modifiers == Keys.None && CurrentCell != null && CurrentCell.RowIndex >= Rows.Count - FooterRows - 1)
        { LeaveDown?.Invoke(); return true; }
        if (e.KeyCode == Keys.Up && e.Modifiers == Keys.None && CurrentCell != null && CurrentCell.RowIndex == 0)
        { LeaveUp?.Invoke(); return true; }
        if (IsCurrentCellInEditMode) return base.ProcessDataGridViewKey(e);
        if (e.KeyCode == Keys.Delete && e.Modifiers == Keys.None) { ClearSelection_(); return true; }
        if (e.KeyCode == Keys.Back && e.Modifiers == Keys.None && CurrentCell != null && !CurrentCell.ReadOnly && !IsFooter(CurrentCell.RowIndex))
        {
            // Excel: Backspace empties the cell and starts typing in it
            if (BeginEdit(false) && EditingControl is TextBox tb) { tb.Text = ""; }
            return true;
        }
        if (e.KeyCode == Keys.V && e.Control) { Paste(); return true; }
        if (e.KeyCode == Keys.C && e.Control && !e.Shift) { CopySelection(); return true; }
        if (e.KeyCode == Keys.X && e.Control) { CopySelection(); ClearSelection_(); return true; }
        if (e.KeyCode == Keys.D && e.Control) { FillDown(); return true; }
        if (e.KeyCode == Keys.R && e.Control) { FillRight(); return true; }
        return base.ProcessDataGridViewKey(e);
    }

    void MoveCursor(int dRow, int dCol, bool wrap = false)
    {
        if (CurrentCell == null) return;
        var visible = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
        int ci = visible.IndexOf(Columns[CurrentCell.ColumnIndex]);
        int row = CurrentCell.RowIndex + dRow;
        ci += dCol;
        // Tab / arrows skip read-only columns (e.g. the "On file" lookup)
        while (dCol != 0 && ci >= 0 && ci < visible.Count && visible[ci].ReadOnly) ci += Math.Sign(dCol);
        if (wrap && ci >= visible.Count) { ci = 0; row++; }
        if (wrap && ci < 0) { ci = visible.Count - 1; row--; }
        ci = Math.Clamp(ci, 0, visible.Count - 1);
        int lastEditable = Rows.Count - FooterRows - 1;
        if (row > lastEditable)
        {
            // leave the grid downwards: let the page move focus to the next section
            if (dRow > 0 || wrap) { LeaveDown?.Invoke(); return; }
            row = lastEditable;
        }
        if (row < 0)
        {
            if (dRow < 0 || wrap) { LeaveUp?.Invoke(); return; }
            row = 0;
        }
        CurrentCell = Rows[row].Cells[visible[ci].Index];
    }

    /// <summary>Raised when Enter / arrow goes past the last row.</summary>
    public Action LeaveDown;
    public Action LeaveUp;

    public void ClearSelection_()
    {
        var touched = new HashSet<int>();
        foreach (DataGridViewCell c in SelectedCells)
        {
            if (IsFooter(c.RowIndex) || c.ReadOnly || Columns[c.ColumnIndex].ReadOnly) continue;
            if (SetCellText?.Invoke(c.RowIndex, c.ColumnIndex, "") ?? false) touched.Add(c.RowIndex);
        }
        if (touched.Count > 0) CellsChanged?.Invoke(touched);
    }

    public void Paste()
    {
        string clip;
        try { if (CurrentCell == null || !Clipboard.ContainsText()) return; clip = Clipboard.GetText(); }
        catch (System.Runtime.InteropServices.ExternalException) { return; }
        var text = clip.Replace("\r\n", "\n").TrimEnd('\n');
        var lines = text.Split('\n');
        var visible = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
        int startCol = visible.IndexOf(Columns[CurrentCell.ColumnIndex]);
        int startRow = CurrentCell.RowIndex;
        if (Block() is { } blk) { startRow = blk.r0; startCol = visible.IndexOf(ByDisplay(blk.c0)); }

        // a single value pasted onto a selection fills every selected cell (like Excel)
        if (lines.Length == 1 && !lines[0].Contains('\t') && SelectedCells.Count > 1)
        {
            var touched1 = new HashSet<int>();
            foreach (DataGridViewCell c in SelectedCells)
                if (!IsFooter(c.RowIndex) && !Columns[c.ColumnIndex].ReadOnly && (SetCellText?.Invoke(c.RowIndex, c.ColumnIndex, lines[0].Trim()) ?? false))
                    touched1.Add(c.RowIndex);
            if (touched1.Count > 0) CellsChanged?.Invoke(touched1);
            return;
        }

        var touched = new HashSet<int>();
        for (int i = 0; i < lines.Length; i++)
        {
            int row = startRow + i;
            while (row >= Rows.Count - FooterRows)
                if (AddRowForPaste == null || !AddRowForPaste()) goto done;
            var cells = lines[i].Split('\t');
            for (int j = 0; j < cells.Length; j++)
            {
                int vc = startCol + j;
                if (vc >= visible.Count) break;
                var col = visible[vc];
                if (col.ReadOnly) continue;
                if (SetCellText?.Invoke(row, col.Index, cells[j].Trim()) ?? false) touched.Add(row);
            }
        }
        done:
        if (touched.Count > 0) CellsChanged?.Invoke(touched);
    }

    public static int ParseCount(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        return int.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0 ? n
             : decimal.TryParse(s.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) && d > 0 ? (int)Math.Round(d) : 0;
    }
}
