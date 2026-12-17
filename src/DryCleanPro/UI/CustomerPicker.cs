using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>Find a customer by name, Hebrew name, phone or ID (from the sheet, or by itself when a typed name fits several customers). Type, arrow down, Enter.</summary>
public class CustomerPicker : Form
{
    readonly TextBox _search;
    readonly DataGridView _list;
    readonly Label _count;
    readonly EmptyState _empty;
    public Customer Selected { get; private set; }
    static readonly Font TitleFont = new(Theme.FontName, 13f, FontStyle.Bold);
    Point _drag;

    readonly string _hint;

    /// <param name="hint">Optional line under the title (e.g. when the sheet opened the picker by itself for a typed name).</param>
    public CustomerPicker(string initial, string hint = null)
    {
        _hint = hint;
        AutoScaleMode = AutoScaleMode.None;
        Text = "Find a customer";
        Font = Theme.Body;
        FormBorderStyle = FormBorderStyle.None;
        Size = Sz(660, 540 + (hint != null ? 22 : 0));
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        BackColor = Color.White;
        DoubleBuffered = true;
        Padding = Pad(24, 66 + (hint != null ? 22 : 0), 24, 18);

        _search = new TextBox { Font = new Font(Theme.FontName, 11.5f), PlaceholderText = "Name, Hebrew name, phone or ID", Text = initial ?? "", AccessibleName = "Search customers" };
        var box = Theme.Box(_search, S(612)); box.Dock = DockStyle.Top; box.Height = S(40);
        _list = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AccessibleName = "Customers found" };
        Theme.StyleGrid(_list);
        _list.RowTemplate.Height = S(36);
        _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", FillWeight = 12 });
        _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "NAME", FillWeight = 34 });
        _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "HEBREW", FillWeight = 30, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
        _list.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "PHONE", FillWeight = 24 });
        foreach (DataGridViewColumn c in _list.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        _list.Columns[0].DefaultCellStyle.ForeColor = Theme.Accent;
        _list.Columns[0].DefaultCellStyle.Font = Theme.BodyBold;
        var gap = new Panel { Dock = DockStyle.Top, Height = S(12), BackColor = Color.White };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = S(56), FlowDirection = FlowDirection.RightToLeft, Padding = Pad(0, 14, 0, 0), BackColor = Color.White };
        var ok = Theme.Primary("Use this customer", (s, e) => Accept());
        var cancel = Theme.Secondary("Cancel", (s, e) => DialogResult = DialogResult.Cancel);
        _count = new Label { AutoSize = false, Width = S(612) - ok.Width - cancel.Width - S(24), Height = S(38), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Margin = new Padding(0) };
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel); buttons.Controls.Add(_count);
        _empty = new EmptyState { Dock = DockStyle.Fill, Visible = false };
        Controls.Add(_list); Controls.Add(_empty); Controls.Add(gap); Controls.Add(box); Controls.Add(buttons);

        _search.TextChanged += (s, e) => Fill();
        _search.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Down && _list.Rows.Count > 0) { _list.Focus(); _list.CurrentCell = _list.Rows[0].Cells[0]; e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Accept(); }
        };
        _list.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Accept(); };
        _list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; e.Handled = true; Accept(); } };
        Shown += (s, e) => { _search.Focus(); _search.SelectAll(); };
        Fill();
    }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _drag = e.Location; }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - _drag.X, Top + e.Y - _drag.Y); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var br = Theme.Gradient(new RectangleF(0, 0, Width, S(4f)), Theme.Accent, Theme.Accent2, angle: 0f)) g.FillRectangle(br, 0, 0, Width, S(4f));
        var badge = RcF(24, 20, 32, 32);
        using (var soft = new SolidBrush(Theme.AccentLight)) g.FillEllipse(soft, badge);
        Icons.Draw(g, "search", RectangleF.Inflate(badge, -S(7f), -S(7f)), Theme.Accent, 2f);
        TextRenderer.DrawText(g, "Find a customer", TitleFont, Pt(66, 22), Theme.Text);
        TextRenderer.DrawText(g, "Type to search, arrow keys to choose, Enter to use", Theme.Small, new Point(S(70) + TextRenderer.MeasureText("Find a customer", TitleFont).Width, S(28)), Theme.Muted);
        if (_hint != null)
            TextRenderer.DrawText(g, _hint, Theme.Body, new Rectangle(S(66), S(52), Width - S(90), S(24)), Theme.Accent, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var frame = new Pen(Theme.Border);
        g.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);
    }

    void Fill()
    {
        var q = _search.Text.Trim().ToLowerInvariant();
        _list.SuspendLayout();
        _list.Rows.Clear();
        int n = 0;
        // names that fit word by word ("dav coh" = David Cohen) come first, best match on top
        var fits = CustomerLookup.Candidates(q, App.Customers.Values);
        var rank = fits.Select((c, i) => (c.Id, i)).ToDictionary(x => x.Id, x => x.i);
        foreach (var c in App.Customers.Values.OrderBy(c => rank.TryGetValue(c.Id, out int r) ? r : int.MaxValue).ThenBy(c => c.Id))
        {
            if (q.Length > 0 && !(rank.ContainsKey(c.Id) || c.Id.ToString() == q || (c.NameEn ?? "").ToLowerInvariant().Contains(q) || (c.NameHe ?? "").Contains(q) || (c.Phone ?? "").Contains(q)))
                continue;
            int i = _list.Rows.Add(c.Id, c.NameEn, c.NameHe, c.Phone);
            _list.Rows[i].Tag = c;
            n++;
        }
        _list.ResumeLayout();
        bool none = n == 0;
        if (none)
            _empty.Set(App.Customers.Count == 0 ? "customers" : "search",
                App.Customers.Count == 0 ? "No customers on file yet" : "No customer matches",
                App.Customers.Count == 0 ? "Add customers on the Customers page, or import Personal Info Main.csv there." : "Try part of the name, the Hebrew name, the phone number or the ID.");
        _empty.Visible = none; _list.Visible = !none;
        _count.Text = App.Customers.Count == 0 ? "" : n == 0 ? "No match" : $"{n} of {App.Customers.Count} {(App.Customers.Count == 1 ? "customer" : "customers")}";
    }

    void Accept()
    {
        DataGridViewRow row = _list.CurrentRow ?? (_list.Rows.Count > 0 ? _list.Rows[0] : null);
        if (row?.Tag is not Customer c) return;
        Selected = c;
        DialogResult = DialogResult.OK;
    }
}
