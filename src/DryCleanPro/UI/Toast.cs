using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

/// <summary>Short confirmation that slides up at the bottom-right of the window and fades away.</summary>
public static class Toast
{
    public static void Show(Form owner, string text, bool error = false)
    {
        if (owner == null || owner.IsDisposed) return;
        var t = new ToastControl(text, error);
        var cs = owner.ClientSize;
        int x = cs.Width - t.Width - 28, y = cs.Height - t.Height - 28;
        t.Location = new Point(x, y + 24);
        t.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        owner.Controls.Add(t);
        t.BringToFront();
        Anim.Run(t, 260, p => { t.Top = y + (int)((1 - p) * 24); t.Opacity = p; t.Invalidate(); });
        var timer = new System.Windows.Forms.Timer { Interval = 2600 };
        timer.Tick += (s, e) =>
        {
            timer.Stop(); timer.Dispose();
            Anim.Run(t, 220, p => { t.Opacity = 1 - p; t.Invalidate(); }, () => { owner.Controls.Remove(t); t.Dispose(); });
        };
        timer.Start();
    }

    sealed class ToastControl : Control
    {
        readonly bool _error;
        public float Opacity = 1;
        public ToastControl(string text, bool error)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Text = text; _error = error; Font = Theme.BodyBold;
            Size = new Size(TextRenderer.MeasureText(text, Font).Width + 70, 52);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(2, 1, Width - 5, Height - 7);
            int a = (int)(255 * Opacity);
            Theme.Shadow(g, r, 12, (int)(20 * Opacity));
            using (var path = Theme.Rounded(r, 12))
            using (var b = new SolidBrush(Color.FromArgb(a, 9, 33, 43))) g.FillPath(b, path);
            // coloured pip on the left
            var pip = new RectangleF(r.X + 16, r.Y + r.Height / 2 - 6, 12, 12);
            using (var pb = _error ? (Brush)new SolidBrush(Color.FromArgb(a, Theme.Danger)) : Theme.Gradient(pip, Color.FromArgb(a, 52, 211, 153), Color.FromArgb(a, 16, 185, 129)))
                g.FillEllipse(pb, pip);
            TextRenderer.DrawText(g, Text, Font, new Rectangle((int)r.X + 38, (int)r.Y, (int)r.Width - 44, (int)r.Height),
                Theme.Mix(Color.FromArgb(9, 33, 43), Color.White, Opacity), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
