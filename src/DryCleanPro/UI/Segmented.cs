using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

/// <summary>A row of choices where one is picked (Periods & weeks | History). The picked one is a raised white pill
/// in bold, so it reads without colour. Left / Right move the choice; it slides with a short animation.</summary>
public class Segmented : Control
{
    readonly string[] _items;
    readonly string[] _icons;
    int _index;
    float _pos;            // animated position of the pill, in items
    int _hot = -1;
    public event Action Changed;

    public Segmented(string[] items, string[] icons = null, int height = 38)
    {
        _items = items; _icons = icons;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Height = S(height);
        Font = Theme.BodyBold;
        TabStop = true;
        AccessibleRole = AccessibleRole.PageTabList;
        Width = Widths().Sum() + S(8);
        Cursor = Cursors.Hand;
    }

    int[] Widths() => _items.Select((t, i) => TextRenderer.MeasureText(t, Font, Size.Empty, TextFormatFlags.NoPrefix).Width + S(_icons?[i] != null ? 52 : 32)).ToArray();

    public int Index
    {
        get => _index;
        set
        {
            value = Math.Clamp(value, 0, _items.Length - 1);
            if (value == _index) return;
            float from = _pos; _index = value;
            AccessibleName = _items[_index];
            if (IsHandleCreated) Anim.Run(this, 160, p => { _pos = from + (_index - from) * p; if (!IsDisposed) Invalidate(); });
            else _pos = value;
            Invalidate();
            Changed?.Invoke();
        }
    }

    RectangleF Seg(float at)
    {
        var w = Widths();
        int i = (int)Math.Floor(at); float f = at - i;
        i = Math.Clamp(i, 0, w.Length - 1);
        float x = S(4f) + w.Take(i).Sum(), width = w[i];
        if (f > 0 && i + 1 < w.Length) { x += w[i] * f; width = w[i] + (w[i + 1] - w[i]) * f; }
        return new RectangleF(x, S(4f), width, Height - S(8f));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var outer = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var p = Theme.Rounded(outer, S(11f)))
        {
            using var b = new SolidBrush(Theme.Mix(Theme.Border, Theme.Bg, 0.35f));
            g.FillPath(b, p);
        }
        var pill = Seg(_pos);
        Theme.Shadow(g, pill, S(8f), 6);
        using (var p = Theme.Rounded(pill, S(8f)))
        {
            g.FillPath(Brushes.White, p);
            using var pen = new Pen(Focused ? Theme.Accent : Theme.Border);
            g.DrawPath(pen, p);
        }
        var w = Widths();
        float x = S(4f);
        for (int i = 0; i < _items.Length; i++)
        {
            var r = new RectangleF(x, S(4f), w[i], Height - S(8f));
            bool on = i == _index;
            var col = on ? Theme.Text : i == _hot ? Theme.Text : Theme.Muted;
            var font = on ? Theme.BodyBold : Theme.Body;
            int tx = (int)r.X + S(16);
            if (_icons?[i] != null)
            {
                Icons.Draw(g, _icons[i], new RectangleF(r.X + S(14), r.Y + (r.Height - S(16)) / 2, S(16), S(16)), on ? Theme.Accent : Theme.Muted);
                tx += S(22);
            }
            TextRenderer.DrawText(g, _items[i], font, new Rectangle(tx, (int)r.Y, (int)r.Right - tx - S(10), (int)r.Height), col,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            x += w[i];
        }
    }

    int HitTest(Point p)
    {
        var w = Widths(); float x = S(4f);
        for (int i = 0; i < w.Length; i++) { if (p.X >= x && p.X < x + w[i]) return i; x += w[i]; }
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = HitTest(e.Location); if (h != _hot) { _hot = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hot = -1; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); int h = HitTest(e.Location); if (h >= 0) Index = h; Focus(); }
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left) Index--;
        else if (e.KeyCode == Keys.Right) Index++;
    }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnCreateControl() { base.OnCreateControl(); _pos = _index; AccessibleName = _items[_index]; }
}
