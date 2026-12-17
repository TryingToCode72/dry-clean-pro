using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

/// <summary>
/// Pick what goes into an export, or what comes in from an import: which weeks, which Totals sheets,
/// the price list, the customers and (export only) the card info. Same look as the app's other dialogs.
/// </summary>
public sealed class DataChooser : Form
{
    public sealed class Item
    {
        public string Text, Detail;
        public bool Checked;
        public bool Dim;          // e.g. "already in the app"
        public object Tag;
    }

    /// <summary>A check box row with a label, a hint and its own switch.</summary>
    public sealed class Option
    {
        public string Text, Hint;
        public bool Checked, Enabled = true;
        internal Toggle Toggle;
        internal Label Label;
    }

    readonly string _caption, _subtitle;
    static readonly Font CaptionFont = new(Theme.SemiName, 13f, Theme.SemiName == Theme.FontName ? FontStyle.Bold : FontStyle.Regular);
    Point _drag;
    readonly FlatButton _ok;
    readonly List<(CheckList list, Label count, string noun)> _lists = new();
    public Func<bool> BeforeOk;

    public DataChooser(string caption, string subtitle, string okLabel, string okIcon,
        IList<(string title, string noun, List<Item> items)> lists, IList<Option> options)
    {
        _caption = caption; _subtitle = subtitle;
        Text = caption;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        BackColor = Color.White;
        Font = Theme.Body;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        AccessibleName = caption; AccessibleRole = AccessibleRole.Dialog;

        int width = S(580), inner = width - S(48);
        int subH = TextRenderer.MeasureText(subtitle, Theme.Body, new Size(inner, int.MaxValue), TextFormatFlags.WordBreak).Height;
        int y = S(62) + subH + S(14);
        int screenH = Screen.FromPoint(Cursor.Position).WorkingArea.Height;
        // the weeks list gets the room that is left on small screens
        int fixedH = y + S(100) + options.Count * S(46) + lists.Count * S(40) + (lists.Count - 1) * S(110);
        int firstListH = Math.Clamp(screenH - fixedH - S(60), S(130), S(260));

        for (int li = 0; li < lists.Count; li++)
        {
            var (title, noun, items) = lists[li];
            var head = Theme.Label(title.ToUpperInvariant(), Theme.Caption, Theme.Muted);
            head.Location = new Point(S(24), y + S(4));
            Controls.Add(head);
            var count = Theme.Label("", Theme.Small, Theme.Muted);
            Controls.Add(count);
            var list = new CheckList(items) { Location = new Point(S(24), y + S(28)), Width = inner };
            int rowsH = Math.Max(1, items.Count) * CheckList.RowH;
            list.Height = Math.Min(rowsH, li == 0 ? firstListH : S(110)) + S(2);
            var all = LinkButton("All", () => list.SetAll(true));
            var none = LinkButton("None", () => list.SetAll(false));
            none.Location = new Point(S(24) + inner - none.Width, y);
            all.Location = new Point(none.Left - all.Width - S(4), y);
            count.Location = new Point(all.Left - S(8) - S(150), y + S(5));
            count.AutoSize = false; count.Size = new Size(S(150), S(20)); count.TextAlign = ContentAlignment.MiddleRight;
            Controls.Add(all); Controls.Add(none); Controls.Add(list);
            _lists.Add((list, count, noun));
            list.Changed += UpdateCounts;
            y = list.Bottom + S(18);
        }

        foreach (var o in options)
        {
            var t = new Toggle { Location = new Point(S(24), y + S(2)), Checked = o.Checked, Enabled = o.Enabled, AccessibleName = o.Text };
            var l = Theme.Label(o.Text, Theme.BodyBold, o.Enabled ? Theme.Text : Theme.Faint); l.Location = new Point(S(80), y);
            l.Click += (s, e) => { if (t.Enabled) t.Checked = !t.Checked; };
            Controls.Add(t); Controls.Add(l);
            o.Toggle = t; o.Label = l;
            int h = S(28);
            if (!string.IsNullOrEmpty(o.Hint))
            {
                var hint = Theme.Label(o.Hint, Theme.Small, Theme.Muted);
                hint.MaximumSize = new Size(inner - S(56), 0);
                hint.Location = new Point(S(80), y + S(22));
                Controls.Add(hint);
                h = hint.Bottom - y + S(4);
            }
            t.CheckedChanged += (s, e) => { o.Checked = t.Checked; UpdateCounts(); };
            y += h + S(12);
        }

        ClientSize = new Size(width, y + S(76));

        _ok = Theme.Primary(okLabel);
        _ok.IconName = okIcon; _ok.IconColor = Color.White;
        _ok.Width = Math.Max(S(120), TextRenderer.MeasureText(okLabel, Theme.BodyBold).Width + S(60));
        var cancel = Theme.Secondary("Cancel"); cancel.Width = S(96);
        _ok.Location = new Point(ClientSize.Width - S(24) - _ok.Width, ClientSize.Height - S(21 + 38));
        cancel.Location = new Point(_ok.Left - S(10) - cancel.Width, _ok.Top);
        _ok.Click += (s, e) => Accept();
        cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(_ok); Controls.Add(cancel);
        UpdateCounts();
    }

    void Accept() { if (BeforeOk == null || BeforeOk()) { DialogResult = DialogResult.OK; Close(); } }

    static FlatButton LinkButton(string text, Action run)
    {
        var b = Theme.Secondary(text, (s, e) => run());
        b.Height = S(26); b.Width = TextRenderer.MeasureText(text, Theme.BodyBold).Width + S(22); b.Radius = S(7f);
        return b;
    }

    void UpdateCounts()
    {
        foreach (var (list, count, noun) in _lists)
        {
            int n = list.Items.Count(i => i.Checked), all = list.Items.Count;
            count.Text = all == 0 ? "none in the file" : $"{n} of {all} {noun}";
        }
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; /* CS_DROPSHADOW */ return cp; }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _ok.Focus();
        if (Anim.Enabled)
        {
            Opacity = 0;
            int top = Top;
            Anim.Run(this, 180, p => { if (IsDisposed) return; Opacity = p; Top = top + (int)((1 - p) * S(10)); });
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
        if (keyData == Keys.Enter && ActiveControl is not FlatButton) { Accept(); return true; }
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
        TextRenderer.DrawText(g, _caption, CaptionFont, new Rectangle(S(24), S(24), Width - S(48), S(30)), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, _subtitle, Theme.Body, new Rectangle(S(24), S(60), Width - S(48), S(200)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        using var line = new Pen(Theme.GridLine);
        g.SmoothingMode = SmoothingMode.None;
        g.DrawLine(line, 0, ClientSize.Height - S(80), Width, ClientSize.Height - S(80));
        using var frame = new Pen(Theme.Border);
        g.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);
    }

    /// <summary>A scrolling list of check rows (teal boxes like the sheet). Click or Space toggles; Shift+click ticks a range.</summary>
    public sealed class CheckList : Control
    {
        public readonly List<Item> Items;
        public static int RowH => S(34);
        int _top, _hover = -1, _cur, _anchor = -1;
        public event Action Changed;

        public CheckList(List<Item> items)
        {
            Items = items;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true; Font = Theme.Body; BackColor = Color.White;
            AccessibleRole = AccessibleRole.List;
        }

        int MaxTop => Math.Max(0, Items.Count * RowH - (Height - S(2)));
        public void SetAll(bool on) { foreach (var i in Items) i.Checked = on; Invalidate(); Changed?.Invoke(); }

        int At(int y) { int i = (y + _top) / RowH; return i >= 0 && i < Items.Count ? i : -1; }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            _top = Math.Clamp(_top - e.Delta / 120 * RowH * 2, 0, MaxTop); Invalidate(); base.OnMouseWheel(e);
        }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Y); if (h != _hover) { _hover = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = At(e.Y);
            if (i >= 0)
            {
                if ((ModifierKeys & Keys.Shift) != 0 && _anchor >= 0)
                {
                    bool on = Items[_anchor].Checked;
                    for (int k = Math.Min(_anchor, i); k <= Math.Max(_anchor, i); k++) Items[k].Checked = on;
                }
                else { Items[i].Checked = !Items[i].Checked; _anchor = i; }
                _cur = i; Invalidate(); Changed?.Invoke();
            }
            base.OnMouseDown(e);
        }
        protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down or Keys.Space or Keys.PageUp or Keys.PageDown || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Items.Count == 0) return;
            int page = Math.Max(1, Height / RowH - 1);
            if (e.KeyCode == Keys.Down) _cur = Math.Min(Items.Count - 1, _cur + 1);
            else if (e.KeyCode == Keys.Up) _cur = Math.Max(0, _cur - 1);
            else if (e.KeyCode == Keys.PageDown) _cur = Math.Min(Items.Count - 1, _cur + page);
            else if (e.KeyCode == Keys.PageUp) _cur = Math.Max(0, _cur - page);
            else if (e.KeyCode == Keys.Space) { Items[_cur].Checked = !Items[_cur].Checked; _anchor = _cur; Changed?.Invoke(); }
            else { base.OnKeyDown(e); return; }
            // keep the current row in view
            if (_cur * RowH < _top) _top = _cur * RowH;
            if ((_cur + 1) * RowH > _top + Height - S(2)) _top = Math.Min(MaxTop, (_cur + 1) * RowH - (Height - S(2)));
            Invalidate(); e.Handled = true;
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(8f)))
            using (var p = new Pen(Focused ? Theme.Accent : Theme.Border)) g.DrawPath(p, path);
            var clip = Rectangle.Inflate(ClientRectangle, -1, -1);
            g.SetClip(clip);
            if (Items.Count == 0)
                TextRenderer.DrawText(g, "Nothing here", Theme.Small, ClientRectangle, Theme.Faint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            for (int i = _top / RowH; i < Items.Count && i * RowH - _top < Height; i++)
            {
                var it = Items[i];
                var r = new Rectangle(1, i * RowH - _top + 1, Width - 2, RowH);
                if (i == _hover || (Focused && i == _cur))
                    using (var b = new SolidBrush(i == _hover ? Theme.HeaderBg : Theme.AccentLight)) g.FillRectangle(b, r);
                float bs = S(18f);
                var box = new RectangleF(r.X + S(10), r.Y + (r.Height - bs) / 2f, bs, bs);
                using (var path = Theme.Rounded(box, S(5f)))
                {
                    if (it.Checked) { using var b = Theme.Gradient(box, Theme.Accent, Theme.Accent2, angle: 45f); g.FillPath(b, path); }
                    else { using var b = new SolidBrush(Color.White); g.FillPath(b, path); using var p = new Pen(Color.FromArgb(188, 204, 212), S(1.2f)); g.DrawPath(p, path); }
                }
                if (it.Checked) Icons.Draw(g, "check", RectangleF.Inflate(box, -S(2.5f), -S(2.5f)), Color.White, 2.2f);
                int tx = r.X + S(38);
                TextRenderer.DrawText(g, it.Text, Font, new Rectangle(tx, r.Y, r.Width / 2, r.Height), it.Dim ? Theme.Muted : Theme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                if (!string.IsNullOrEmpty(it.Detail))
                    TextRenderer.DrawText(g, it.Detail, Theme.Small, new Rectangle(r.X + r.Width / 2, r.Y, r.Width / 2 - S(14), r.Height), it.Dim ? Theme.Warning : Theme.Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            g.ResetClip();
            // a slim scroll thumb when the list is longer than the box
            if (MaxTop > 0)
            {
                float total = Items.Count * RowH, h = Math.Max(S(24f), Height * Height / total);
                float y = (Height - h) * _top / MaxTop;
                using var path = Theme.Rounded(new RectangleF(Width - S(7f), y + S(3f), S(4f), h - S(6f)), S(2f));
                using var b = new SolidBrush(Color.FromArgb(160, Theme.Faint));
                g.FillPath(b, path);
            }
        }
    }
}
