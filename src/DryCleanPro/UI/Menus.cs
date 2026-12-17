using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace DryCleanPro.UI;

/// <summary>
/// Pop-out menus in the app's style: white card, soft shadow, rounded teal highlight, line icons, shortcut hints.
/// Drawn by the app itself (not ToolStrip), so it behaves the same on every Windows version and DPI setting.
/// </summary>
public static class Menus
{
    /// <summary>A menu line. No Run = shown greyed out. No Run and no Icon = a small heading.</summary>
    public record Item(string Text, string Icon = null, string Shortcut = null, Action Run = null, bool Danger = false, bool Separator = false, string Hint = null);
    public static Item Sep => new("", Separator: true);

    static Control _lastAnchor;
    static long _lastClosedAt;

    /// <summary>Shows a menu under a button (right-aligned to it when it would run off screen). Clicking the button again closes it.</summary>
    public static void Pop(Control anchor, IEnumerable<Item> items, bool alignRight = false)
    {
        // The click that closed the menu (by taking focus) should not open it again straight away.
        if (ReferenceEquals(_lastAnchor, anchor) && Environment.TickCount64 - _lastClosedAt < 250) { _lastAnchor = null; return; }
        var menu = new PopupMenu(items.ToList());
        var screen = Screen.FromControl(anchor).WorkingArea;
        var pt = anchor.PointToScreen(new Point(0, anchor.Height + S(6)));
        if (alignRight || pt.X + menu.Width > screen.Right) pt.X = anchor.PointToScreen(new Point(anchor.Width, 0)).X - menu.Width;
        if (pt.Y + menu.Height > screen.Bottom) pt.Y = anchor.PointToScreen(Point.Empty).Y - menu.Height - S(6);
        menu.FormClosed += (s, e) => { _lastAnchor = anchor; _lastClosedAt = Environment.TickCount64; };
        menu.ShowAt(anchor.FindForm(), pt);
    }

    /// <summary>Shows a menu at a point on screen (right-click menus).</summary>
    public static void ShowAt(Control owner, Point screenPoint, IEnumerable<Item> items)
    {
        var menu = new PopupMenu(items.ToList());
        var screen = Screen.FromPoint(screenPoint).WorkingArea;
        var pt = screenPoint;
        if (pt.X + menu.Width > screen.Right) pt.X = Math.Max(screen.Left, pt.X - menu.Width);
        if (pt.Y + menu.Height > screen.Bottom) pt.Y = Math.Max(screen.Top, pt.Y - menu.Height);
        menu.ShowAt(owner.FindForm(), pt);
    }

    sealed class PopupMenu : Form
    {
        static readonly int Pad = S(6), IconCol = S(40), RowH = S(36), HintRowH = S(52), SepH = S(11), HeadH = S(28);
        readonly List<Item> _items;
        readonly List<Rectangle> _rows = new();
        int _hover = -1;
        bool _closing;

        public PopupMenu(List<Item> items)
        {
            _items = items;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.White;
            KeyPreview = true;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            Font = Theme.Body;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Layout();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;   // CS_DROPSHADOW
                cp.ExStyle |= 0x80;         // WS_EX_TOOLWINDOW: no taskbar button, no Alt+Tab entry
                return cp;
            }
        }

        static bool IsHeading(Item it) => !it.Separator && it.Run == null && it.Icon == null;
        static bool IsClickable(Item it) => !it.Separator && it.Run != null;

        new void Layout()
        {
            int textW = 0, keyW = 0;
            foreach (var it in _items)
            {
                if (it.Separator) continue;
                var f = IsHeading(it) ? Theme.Caption : Theme.Body;
                textW = Math.Max(textW, TextRenderer.MeasureText(it.Text, f).Width);
                if (it.Hint != null) textW = Math.Max(textW, Math.Min(S(330), TextRenderer.MeasureText(it.Hint, Theme.Small).Width));
                if (!string.IsNullOrEmpty(it.Shortcut)) keyW = Math.Max(keyW, TextRenderer.MeasureText(it.Shortcut, Theme.Small).Width + S(16));
            }
            int width = Math.Max(S(230), Pad * 2 + IconCol + textW + S(24) + keyW + S(10));
            int y = Pad;
            _rows.Clear();
            foreach (var it in _items)
            {
                int h = it.Separator ? SepH : IsHeading(it) ? HeadH : it.Hint != null ? HintRowH : RowH;
                _rows.Add(new Rectangle(Pad, y, width - Pad * 2, h));
                y += h;
            }
            ClientSize = new Size(width, y + Pad);
        }

        public void ShowAt(Form owner, Point pt)
        {
            Location = pt;
            bool fade = Anim.Enabled;
            if (fade) Opacity = 0;
            if (owner != null) Show(owner); else Show();
            Activate();
            try { int pref = 3; DwmSetWindowAttribute(Handle, 33, ref pref, 4); } catch { }   // Windows 11: small rounded corners
            if (fade) Anim.Run(this, 110, p => { if (!IsDisposed) Opacity = p; });
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); CloseMenu(); }

        void CloseMenu()
        {
            if (_closing) return;
            _closing = true;
            BeginInvoke(() => { Close(); Dispose(); });
        }

        void Run(int i)
        {
            if (i < 0 || i >= _items.Count || !IsClickable(_items[i])) return;
            var run = _items[i].Run;
            var owner = Owner;
            _closing = true;
            Hide();
            Action after = () => { Close(); Dispose(); run(); };
            if (owner != null && !owner.IsDisposed) owner.BeginInvoke(after); else BeginInvoke(after);
        }

        int HitTest(Point p)
        {
            for (int i = 0; i < _rows.Count; i++) if (_rows[i].Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int i = HitTest(e.Location);
            if (i >= 0 && !IsClickable(_items[i])) i = -1;
            if (i != _hover) { _hover = i; Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_hover != -1) { _hover = -1; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Run(HitTest(e.Location)); }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Escape: CloseMenu(); return true;
                case Keys.Down: Step(1); return true;
                case Keys.Up: Step(-1); return true;
                case Keys.Tab: Step(1); return true;
                case Keys.Shift | Keys.Tab: Step(-1); return true;
                case Keys.Enter: case Keys.Space: Run(_hover); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void Step(int dir)
        {
            if (!_items.Any(IsClickable)) return;
            int i = _hover;
            do { i = ((i + dir) % _items.Count + _items.Count) % _items.Count; } while (!IsClickable(_items[i]));
            _hover = i;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.White);
            using (var border = new Pen(Theme.Border)) g.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);

            for (int i = 0; i < _items.Count; i++)
            {
                var it = _items[i];
                var r = _rows[i];
                if (it.Separator)
                {
                    using var p = new Pen(Theme.GridLine);
                    g.DrawLine(p, r.Left + S(8), r.Top + r.Height / 2, r.Right - S(8), r.Top + r.Height / 2);
                    continue;
                }
                if (IsHeading(it))
                {
                    TextRenderer.DrawText(g, it.Text.ToUpperInvariant(), Theme.Caption, new Rectangle(r.Left + S(12), r.Top, r.Width - S(12), r.Height),
                        Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    continue;
                }
                bool enabled = IsClickable(it);
                if (i == _hover)
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using var path = Theme.Rounded(new RectangleF(r.Left + 0.5f, r.Top + S(1.5f), r.Width - 1, r.Height - S(3f)), S(7f));
                    using var b = new SolidBrush(it.Danger ? Color.FromArgb(255, 241, 244) : Theme.AccentLight);
                    using var pen = new Pen(it.Danger ? Color.FromArgb(254, 205, 211) : Theme.AccentSoft);
                    g.FillPath(b, path);
                    g.DrawPath(pen, path);
                    g.SmoothingMode = SmoothingMode.None;
                }
                var fg = !enabled ? Theme.Muted : it.Danger ? Theme.Danger : Theme.Text;
                if (it.Icon != null)
                {
                    var ic = !enabled ? Theme.Faint : it.Danger ? Theme.Danger : Theme.Accent;
                    int isz = S(18);
                    int iy = it.Hint != null ? r.Top + S(10) : r.Top + (r.Height - isz) / 2;
                    g.DrawImage(Icons.Bitmap(it.Icon, isz, ic), r.Left + S(11), iy, isz, isz);
                }
                int tx = r.Left + IconCol;
                int keyW = string.IsNullOrEmpty(it.Shortcut) ? 0 : TextRenderer.MeasureText(it.Shortcut, Theme.Small).Width + S(16);
                var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (it.Hint != null)
                {
                    TextRenderer.DrawText(g, it.Text, Theme.Body, new Rectangle(tx, r.Top + S(6), r.Right - tx - keyW - S(8), S(22)), fg, flags);
                    TextRenderer.DrawText(g, it.Hint, Theme.Small, new Rectangle(tx, r.Top + S(27), r.Right - tx - S(10), S(18)), Theme.Muted, flags);
                }
                else TextRenderer.DrawText(g, it.Text, Theme.Body, new Rectangle(tx, r.Top, r.Right - tx - keyW - S(8), r.Height), fg, flags);

                if (keyW > 0)
                {
                    // Shortcut as a soft key chip on the right.
                    var ks = TextRenderer.MeasureText(it.Shortcut, Theme.Small);
                    int cy = it.Hint != null ? r.Top + S(7) : r.Top + (r.Height - S(20)) / 2;
                    var chip = new RectangleF(r.Right - ks.Width - S(18), cy, ks.Width + S(10), S(20));
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    using (var path = Theme.Rounded(chip, S(5f)))
                    using (var b = new SolidBrush(i == _hover ? Color.White : Theme.HeaderBg))
                    using (var p = new Pen(Theme.Border)) { g.FillPath(b, path); g.DrawPath(p, path); }
                    g.SmoothingMode = SmoothingMode.None;
                    TextRenderer.DrawText(g, it.Shortcut, Theme.Small, Rectangle.Round(chip), Theme.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
        }
    }
}
