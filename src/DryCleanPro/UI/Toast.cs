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
        int x = cs.Width - t.Width - S(28), y = cs.Height - t.Height - S(28);
        t.Location = new Point(x, y + S(24));
        t.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        owner.Controls.Add(t);
        t.BringToFront();
        Anim.Run(t, 260, p => { t.Top = y + (int)((1 - p) * S(24)); t.Opacity = p; t.Invalidate(); });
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
            Size = new Size(TextRenderer.MeasureText(text, Font).Width + S(70), S(52));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(S(2f), S(1f), Width - S(5f), Height - S(7f));
            int a = (int)(255 * Opacity);
            Theme.Shadow(g, r, S(12f), (int)(20 * Opacity));
            using (var path = Theme.Rounded(r, S(12f)))
            using (var b = new SolidBrush(Color.FromArgb(a, 9, 33, 43))) g.FillPath(b, path);
            // pip on the left with a mark inside: ✓ done, ! problem (not only a colour)
            var pip = new RectangleF(r.X + S(13f), r.Y + r.Height / 2 - S(9f), S(18f), S(18f));
            using (var pb = _error ? (Brush)new SolidBrush(Color.FromArgb(a, Theme.Mix(Theme.Danger, Color.White, 0.3f))) : Theme.Gradient(pip, Color.FromArgb(a, Theme.AccentBright), Color.FromArgb(a, Theme.Accent)))
                g.FillEllipse(pb, pip);
            if (_error)
                TextRenderer.DrawText(g, "!", Theme.BodyBold, Rectangle.Round(pip), Color.FromArgb(a, Color.White), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            else
                Icons.Draw(g, "check", RectangleF.Inflate(pip, -S(4f), -S(4f)), Color.FromArgb(a, Color.White), 2f);
            TextRenderer.DrawText(g, Text, Font, new Rectangle((int)r.X + S(38), (int)r.Y, (int)r.Width - S(44), (int)r.Height),
                Theme.Mix(Color.FromArgb(9, 33, 43), Color.White, Opacity), TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
