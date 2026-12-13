using System.Globalization;

namespace DryCleanPro.UI;

/// <summary>
/// A DataGridView that behaves like a spreadsheet: type to edit, Enter moves down, Tab moves right,
/// Delete clears, Ctrl+C / Ctrl+V copy and paste blocks of cells (also from Excel).
/// </summary>
public class SheetGrid : DataGridView
{
    /// <summary>Called for every pasted or cleared cell: (row, column, text). Return false to skip.</summary>
    public Func<int, int, string, bool> SetCellText;
    /// <summary>Called once after a paste or clear touched cells.</summary>
    public Action<IReadOnlyCollection<int>> CellsChanged;
    /// <summary>Called when a paste needs another row below the last editable row. Return false if not possible.</summary>
    public Func<bool> AddRowForPaste;
    /// <summary>Rows at the bottom that are not editable (the Total row).</summary>
    public int FooterRows { get; set; }

    public SheetGrid()
    {
        DoubleBuffered = true;
        BackgroundColor = Color.White;
        BorderStyle = BorderStyle.None;
        GridColor = Theme.GridLine;
        CellBorderStyle = DataGridViewCellBorderStyle.Single;
        EnableHeadersVisualStyles = false;
        ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Theme.HeaderBg, ForeColor = Theme.Muted, Font = new Font(Theme.FontName, 8.25f, FontStyle.Bold),
            SelectionBackColor = Theme.HeaderBg, SelectionForeColor = Theme.Muted, Alignment = DataGridViewContentAlignment.MiddleCenter,
            WrapMode = DataGridViewTriState.True,
        };
        ColumnHeadersHeight = 38;
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.White, ForeColor = Theme.Text, Font = new Font(Theme.FontName, 10f),
            SelectionBackColor = Theme.AccentLight, SelectionForeColor = Theme.Text, Padding = new Padding(4, 0, 4, 0),
        };
        RowTemplate.Height = 30;
        RowHeadersVisible = true;
        RowHeadersWidth = 38;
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
            if (e.RowIndex >= dataRows) return;
            var r = new Rectangle(e.RowBounds.Left, e.RowBounds.Top, RowHeadersWidth - 1, e.RowBounds.Height - 1);
            bool cur = CurrentCell != null && CurrentCell.RowIndex == e.RowIndex && ContainsFocus;
            // paint over the default row-header arrow with our own number
            using (var b = new SolidBrush(cur ? Theme.AccentSoft : Theme.HeaderBg)) e.Graphics.FillRectangle(b, r);
            TextRenderer.DrawText(e.Graphics, (e.RowIndex + 1).ToString(), RowHeadersDefaultCellStyle.Font, r, cur ? Theme.Accent : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        CurrentCellChanged += (s, e) => Invalidate();
        GotFocus += (s, e) => Invalidate();
        LostFocus += (s, e) => Invalidate();
        DataError += (s, e) => e.ThrowException = false;
    }

    public bool IsFooter(int row) => row >= Rows.Count - FooterRows;

    /// <summary>Excel-style cursor: a crisp indigo frame around the active cell.</summary>
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (CurrentCell == null || !ContainsFocus || ReadOnly) return;
        var r = GetCellDisplayRectangle(CurrentCell.ColumnIndex, CurrentCell.RowIndex, false);
        if (r.Width <= 0) return;
        r.Inflate(0, 0);
        r.Width -= 1; r.Height -= 1;
        using var p = new Pen(Theme.Accent, 2f) { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset };
        e.Graphics.DrawRectangle(p, r);
        using var dot = new SolidBrush(Theme.Accent);
        e.Graphics.FillRectangle(dot, r.Right - 3, r.Bottom - 3, 5, 5);
    }

    /// <summary>Height that shows every row without an inner scrollbar.</summary>
    public int FullHeight => ColumnHeadersHeight + Rows.Cast<DataGridViewRow>().Sum(r => r.Height) + 2;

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
        if (e.KeyCode == Keys.Delete && !IsCurrentCellInEditMode && e.Modifiers == Keys.None) { ClearSelection_(); return true; }
        if (e.KeyCode == Keys.V && e.Control && !IsCurrentCellInEditMode) { Paste(); return true; }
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
            if (dRow > 0) { LeaveDown?.Invoke(); return; }
            row = lastEditable;
        }
        if (row < 0)
        {
            if (dRow < 0) { LeaveUp?.Invoke(); return; }
            row = 0;
        }
        CurrentCell = Rows[row].Cells[visible[ci].Index];
    }

    /// <summary>Raised when Enter / arrow goes past the last row.</summary>
    public Action LeaveDown;
    public Action LeaveUp;

    void ClearSelection_()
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
        if (CurrentCell == null || !Clipboard.ContainsText()) return;
        var text = Clipboard.GetText().Replace("\r\n", "\n").TrimEnd('\n');
        var lines = text.Split('\n');
        var visible = Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).OrderBy(c => c.DisplayIndex).ToList();
        int startCol = visible.IndexOf(Columns[CurrentCell.ColumnIndex]);
        int startRow = CurrentCell.RowIndex;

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
