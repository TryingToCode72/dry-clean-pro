using System.Drawing.Drawing2D;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// Import step: lines whose typed price is higher than their counts, where the notes name the missing item.
/// Nothing is ticked at the start; only ticked lines change. Gaps the notes can't explain are listed below, unchanged.
/// </summary>
public sealed class NoteFixDialog : Form
{
    static readonly Font CaptionFont = new(Theme.SemiName, 13f, Theme.SemiName == Theme.FontName ? FontStyle.Bold : FontStyle.Regular);
    readonly List<NoteFix> _fixes;
    readonly DataGridView _grid;
    readonly Label _count;
    readonly FlatButton _ok;
    readonly string _sub;
    Point _drag;

    /// <summary>The fixes Raf ticked (valid after OK).</summary>
    public List<NoteFix> Ticked => _fixes.Where((f, i) => _grid.Rows[i].Cells[0].Value is true).ToList();

    public NoteFixDialog(List<NoteFix> fixes, List<(Week week, OrderRow row, decimal gap)> unexplained, Func<Week, IReadOnlyList<Garment>> garmentsFor)
    {
        _fixes = fixes;
        Text = "Fix from the notes";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false; KeyPreview = true; DoubleBuffered = true;
        BackColor = Color.White; Font = Theme.Body; AutoScaleMode = AutoScaleMode.None;
        AccessibleName = Text; AccessibleRole = AccessibleRole.Dialog;
        _sub = "These lines were typed at a higher price than their items add up to, and the notes name what's missing. " +
               "Tick the ones that are right; only those get the item added. Lines that say \"adds up\" match the typed price exactly.";

        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        int width = Math.Min(S(1040), area.Width - S(40)), inner = width - S(48);
        int subH = TextRenderer.MeasureText(_sub, Theme.Body, new Size(inner, int.MaxValue), TextFormatFlags.WordBreak).Height;
        int y = S(62) + subH + S(14);

        var head = Theme.Label("FOUND IN THE NOTES", Theme.Caption, Theme.Muted); head.Location = new Point(S(24), y + S(4)); Controls.Add(head);
        _count = Theme.Label("", Theme.Small, Theme.Muted); _count.AutoSize = false; _count.Size = new Size(S(160), S(20)); _count.TextAlign = ContentAlignment.MiddleRight;
        var exact = LinkButton("Tick the ones that add up", () => SetTicks(f => f.AddsUp));
        var none = LinkButton("None", () => SetTicks(_ => false));
        none.Location = new Point(S(24) + inner - none.Width, y);
        exact.Location = new Point(none.Left - exact.Width - S(6), y);
        _count.Location = new Point(exact.Left - S(8) - _count.Width, y + S(4));
        Controls.AddRange(new Control[] { _count, exact, none });

        _grid = new DataGridView { Location = new Point(S(24), y + S(32)), Width = inner };
        Theme.StyleGrid(_grid);
        _grid.RowTemplate.Height = S(36);
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.ReadOnly = false;
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "", FillWeight = 5, MinimumWidth = S(40) });
        foreach (var (h, w) in new[] { ("WEEK", 6), ("CUSTOMER", 15), ("NOTE", 18), ("COUNT NOW", 14), ("SUGGESTED", 26), ("PRICE GAP", 19) })
            _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = h, FillWeight = w, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        _grid.Columns[0].SortMode = DataGridViewColumnSortMode.NotSortable;
        Theme.PaintChecks(_grid);
        foreach (var f in fixes)
        {
            var g = garmentsFor(f.Week);
            string gap = f.AddsUp ? Theme.Flag($"{App.Money(f.Gap)} · adds up", 1) : Theme.Flag($"{App.Money(f.Gap)} · {App.Money(f.Gap - f.Adds)} still open", 0);
            int i = _grid.Rows.Add(false, f.Week.Number.ToString(), Who(f.Row), f.Row.Notes, NoteFixes.Counts(f.Row, g), NoteFixes.Counts(f.Row, g, f.Add) + $"  ({f.Items(g)})", gap);
            _grid.Rows[i].Cells[6].Style.ForeColor = f.AddsUp ? Theme.Success : Theme.Warning;
            _grid.Rows[i].Cells[5].Style.Font = Theme.BodyBold;
            _grid.Rows[i].Cells[3].ToolTipText = f.Row.Notes;
        }
        _grid.CellContentClick += (s, e) => { if (e.ColumnIndex == 0 && e.RowIndex >= 0) _grid.EndEdit(); };
        _grid.CellValueChanged += (s, e) => UpdateCount();
        _grid.CurrentCellDirtyStateChanged += (s, e) => { if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        // a click anywhere on a line ticks it
        _grid.CellClick += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex == 0) return;
            var c = _grid.Rows[e.RowIndex].Cells[0];
            c.Value = c.Value is not true;
        };
        _grid.Height = Math.Min(S(40) + Math.Max(1, fixes.Count) * S(36) + 2, Math.Max(S(160), area.Height - y - S(330)));
        Controls.Add(_grid);
        y = _grid.Bottom + S(18);

        if (unexplained.Count > 0)
        {
            var h2 = Theme.Label("NOT EXPLAINED BY THE NOTES · LEFT AS THEY ARE", Theme.Caption, Theme.Muted); h2.Location = new Point(S(24), y); Controls.Add(h2);
            var list = new ListBox { Location = new Point(S(24), y + S(24)), Width = inner, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Small, IntegralHeight = false, SelectionMode = SelectionMode.None };
            foreach (var (w, r, gap) in unexplained)
                list.Items.Add($"Week {w.Number} · {Who(r)} · typed {App.Money(r.PriceOverride ?? 0)}, items {App.Money((r.PriceOverride ?? 0) - gap)} · " +
                               $"{(gap > 0 ? "▲ " : "▼ ")}{App.Money(Math.Abs(gap))} {(gap > 0 ? "more" : "less")}" + (string.IsNullOrWhiteSpace(r.Notes) ? "" : $" · \"{r.Notes}\""));
            list.Height = Math.Min(S(120), unexplained.Count * list.ItemHeight + S(6));
            Controls.Add(list);
            y = list.Bottom + S(18);
        }

        ClientSize = new Size(width, y + S(76));
        _ok = Theme.Primary("Fix ticked and import"); _ok.IconName = "import"; _ok.IconColor = Color.White;
        _ok.Width = TextRenderer.MeasureText(_ok.Text, Theme.BodyBold).Width + S(60);
        var skip = Theme.Secondary("Import without fixes"); skip.Width = TextRenderer.MeasureText(skip.Text, Theme.BodyBold).Width + S(36);
        var cancel = Theme.Secondary("Cancel import"); cancel.Width = TextRenderer.MeasureText(cancel.Text, Theme.BodyBold).Width + S(36);
        _ok.Location = new Point(ClientSize.Width - S(24) - _ok.Width, ClientSize.Height - S(21 + 38));
        skip.Location = new Point(_ok.Left - S(10) - skip.Width, _ok.Top);
        cancel.Location = new Point(S(24), _ok.Top);
        _ok.Click += (s, e) => { _grid.EndEdit(); DialogResult = DialogResult.OK; Close(); };
        skip.Click += (s, e) => { SetTicks(_ => false); DialogResult = DialogResult.OK; Close(); };
        cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.AddRange(new Control[] { _ok, skip, cancel });
        UpdateCount();
    }

    static string Who(OrderRow r) => (string.IsNullOrWhiteSpace(r.Name) ? "(no name)" : r.Name) + (r.Section == Section.Cash ? " · cash" : "");

    void SetTicks(Func<NoteFix, bool> on)
    {
        for (int i = 0; i < _fixes.Count; i++) _grid.Rows[i].Cells[0].Value = on(_fixes[i]);
        UpdateCount();
    }

    void UpdateCount()
    {
        int n = 0;
        foreach (DataGridViewRow r in _grid.Rows) if (r.Cells[0].Value is true) n++;
        _count.Text = $"{n} of {_fixes.Count} ticked";
        if (_ok != null) _ok.Text = n == 0 ? "Import (nothing ticked)" : $"Fix {n} and import";
    }

    static FlatButton LinkButton(string text, Action run)
    {
        var b = Theme.Secondary(text, (s, e) => run());
        b.Height = S(26); b.Width = TextRenderer.MeasureText(text, Theme.BodyBold).Width + S(22); b.Radius = S(7f);
        return b;
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) _drag = e.Location; }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - _drag.X, Top + e.Y - _drag.Y);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var br = Theme.Gradient(new RectangleF(0, 0, Width, S(4f)), Theme.Accent, Theme.Mix(Theme.Accent, Color.White, 0.45f), angle: 0f))
            g.FillRectangle(br, 0, 0, Width, S(4f));
        TextRenderer.DrawText(g, "Fix from the notes", CaptionFont, new Rectangle(S(24), S(24), Width - S(48), S(30)), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, _sub, Theme.Body, new Rectangle(S(24), S(60), Width - S(48), S(200)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        using var line = new Pen(Theme.GridLine);
        g.SmoothingMode = SmoothingMode.None;
        g.DrawLine(line, 0, ClientSize.Height - S(80), Width, ClientSize.Height - S(80));
        using var frame = new Pen(Theme.Border);
        g.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);
    }
}
