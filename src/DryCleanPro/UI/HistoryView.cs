using System.Drawing.Drawing2D;
using System.Globalization;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// Books > History: the figures over time at a glance. Four figures with their share and the change from the
/// previous stretch of the same length, income by week (credit and cash stacked), our cut received vs still owed per
/// settlement period, and the partners' figures. Drawn in one control (no child controls), so it is quick on a weak PC.
/// Colour never carries a meaning alone: every change has ▲ ▼, every state has a word, and the chart has a legend.
/// </summary>
public class HistoryView : Control
{
    public record WeekPoint(int Number, DateTime Date, decimal Credit, decimal Cash, decimal Cut, int Pieces)
    {
        public decimal Total => Credit + Cash;
    }
    public record PeriodPoint(string Name, int From, int To, decimal ToUs, decimal? Received);

    List<WeekPoint> _weeks = new();          // oldest first
    List<PeriodPoint> _periods = new();      // oldest first
    decimal _historic, _paid, _cutPct;
    int _range = 13;                         // weeks shown; 0 = all
    int _hover = -1;
    Point _mouse;
    Rectangle _plot;
    float _slot;
    int _first;                              // index in _weeks of the first bar shown

    static readonly Font Title = new(Theme.FontName, 11.5f, FontStyle.Bold);
    static readonly Font Value = new(Theme.FontName, 17f, FontStyle.Bold);
    static readonly Font Axis = new(Theme.FontName, 8f);
    static readonly Font TipBold = new(Theme.SemiName, 9f, Theme.SemiName == Theme.FontName ? FontStyle.Bold : FontStyle.Regular);
    static readonly Font RingFont = new(Theme.FontName, 14f, FontStyle.Bold);

    public HistoryView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Theme.Bg;
        TabStop = true;
        AccessibleRole = AccessibleRole.Chart;
        AccessibleName = "Books history";
    }

    /// <summary>Weeks to show (4, 13, 52), or 0 for all of them.</summary>
    public int Range { get => _range; set { _range = value; _hover = -1; Describe(); Invalidate(); } }

    public void SetData(List<WeekPoint> weeks, List<PeriodPoint> periods, decimal historic, decimal paid, decimal cutPct)
    {
        _weeks = weeks.OrderBy(w => w.Number).ThenBy(w => w.Date).ToList();
        _periods = periods.OrderBy(p => p.From).ToList();
        _historic = historic; _paid = paid; _cutPct = cutPct;
        _hover = -1;
        Describe();
        Invalidate();
    }

    // ------------------------------------------------------------------ figures

    (List<WeekPoint> now, List<WeekPoint> before) Split()
    {
        if (_range <= 0 || _range >= _weeks.Count) return (_weeks, new List<WeekPoint>());
        int start = _weeks.Count - _range;
        return (_weeks.Skip(start).ToList(), _weeks.Skip(Math.Max(0, start - _range)).Take(Math.Min(_range, start)).ToList());
    }

    string RangeName => _range <= 0 ? "all weeks" : _range == 1 ? "the last week" : $"the last {_range} weeks";
    string PrevName => _range <= 0 ? "" : $"the {_range} weeks before";

    /// <summary>"▲ 12% vs the 13 weeks before", or nothing to compare with.</summary>
    string Change(decimal now, decimal before, bool hasBefore, out int sign)
    {
        sign = 0;
        if (!hasBefore) return _range <= 0 ? "all the weeks on file" : "nothing earlier to compare with";
        if (before == 0) { sign = now > 0 ? 1 : 0; return now > 0 ? $"▲ new vs {PrevName}" : $"● same as {PrevName}"; }
        var pct = (now - before) / before * 100m;
        sign = Math.Abs(pct) < 0.5m ? 0 : Math.Sign(pct);
        return sign == 0 ? $"● same as {PrevName}" : $"{(sign > 0 ? "▲" : "▼")} {Math.Abs(pct):0}% vs {PrevName}";
    }

    static string Pct(decimal part, decimal whole) => whole == 0 ? "—" : $"{part / whole * 100m:0}%";

    // a short text of the same figures for screen readers
    void Describe()
    {
        var (now, _) = Split();
        decimal t = now.Sum(w => w.Total), c = now.Sum(w => w.Credit);
        AccessibleDescription = now.Count == 0 ? "No weeks yet." :
            $"{RangeName}: taken in {App.Money(t)}, credit {Pct(c, t)}, cash {Pct(t - c, t)}, our cut {App.Money(now.Sum(w => w.Cut))}.";
    }

    // ------------------------------------------------------------------ painting

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        int gap = S(14);
        int kpiH = S(114);
        var (now, before) = Split();

        // 1. four figures
        decimal tNow = now.Sum(w => w.Total), tBefore = before.Sum(w => w.Total);
        decimal crNow = now.Sum(w => w.Credit), crBefore = before.Sum(w => w.Credit);
        decimal caNow = tNow - crNow, caBefore = tBefore - crBefore;
        decimal cutNow = now.Sum(w => w.Cut), cutBefore = before.Sum(w => w.Cut);
        bool has = before.Count > 0;
        int kw = (Width - 3 * gap) / 4;
        var kpis = new (string cap, string value, string share, Color mark, decimal a, decimal b)[]
        {
            ("TAKEN IN", App.Money(tNow), now.Count == 0 ? "no weeks yet" : $"{now.Count} {(now.Count == 1 ? "week" : "weeks")} · avg {App.Money(now.Count == 0 ? 0 : Math.Round(tNow / now.Count, 0))}", Theme.Accent, tNow, tBefore),
            ("CREDIT", App.Money(crNow), $"{Pct(crNow, tNow)} of what was taken in", Theme.SeriesCredit, crNow, crBefore),
            ("CASH", App.Money(caNow), $"{Pct(caNow, tNow)} of what was taken in", Theme.SeriesCash, caNow, caBefore),
            ("OUR CUT", App.Money(cutNow), $"{_cutPct:0.##}% of what was taken in", Theme.Accent2, cutNow, cutBefore),
        };
        for (int i = 0; i < 4; i++)
        {
            var r = new Rectangle(i * (kw + gap), 0, kw, kpiH);
            Card(g, r);
            var k = kpis[i];
            // the swatch matches the chart's legend for credit and cash
            using (var p = Theme.Rounded(new RectangleF(r.X + S(16), r.Y + S(17), S(10), S(10)), S(3f)))
            using (var b = new SolidBrush(k.mark)) g.FillPath(b, p);
            TextRenderer.DrawText(g, k.cap, Theme.Caption, new Point(r.X + S(32), r.Y + S(14)), Theme.Muted, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, k.value, Value, new Rectangle(r.X + S(14), r.Y + S(32), r.Width - S(24), S(34)), Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            var ch = Change(k.a, k.b, has, out int sign);
            TextRenderer.DrawText(g, k.share, Theme.Small, new Rectangle(r.X + S(16), r.Y + S(66), r.Width - S(26), S(18)), Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, ch, Theme.Small, new Rectangle(r.X + S(16), r.Y + S(84), r.Width - S(26), S(18)),
                sign > 0 ? Theme.Success : sign < 0 ? Theme.Danger : Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        // 2. income by week (left), received vs owed and partners (right)
        int top = kpiH + gap, h = Height - top - S(2);
        int rightW = Math.Clamp(Width * 36 / 100, S(360), S(560));
        var left = new Rectangle(0, top, Width - rightW - gap, h);
        Card(g, left);
        Income(g, left, now);
        int partnersH = Math.Min(S(196), h / 2);
        var owed = new Rectangle(left.Right + gap, top, rightW, h - partnersH - gap);
        var partners = new Rectangle(left.Right + gap, owed.Bottom + gap, rightW, partnersH);
        Card(g, owed); Owed(g, owed);
        Card(g, partners); Partners(g, partners);
        if (Focused && !_plot.IsEmpty)
        {
            // keyboard focus: the chart card gets an accent edge (Left / Right walk the bars)
            using var fp = Theme.Rounded(new RectangleF(left.X + S(2.5f), left.Y + S(1.5f), left.Width - S(5.5f), left.Height - S(7f)), S(14f));
            using var pen = new Pen(Theme.Accent, S(2f));
            g.DrawPath(pen, fp);
        }
    }

    static void Card(Graphics g, Rectangle r)
    {
        var body = new RectangleF(r.X + S(2.5f), r.Y + S(1.5f), r.Width - S(5.5f), r.Height - S(7f));
        Theme.Shadow(g, body, S(14f), 9);
        using var p = Theme.Rounded(body, S(14f));
        g.FillPath(Brushes.White, p);
        using var pen = new Pen(Theme.Border);
        g.DrawPath(pen, p);
    }

    static void Heading(Graphics g, Rectangle r, string title, string sub)
    {
        TextRenderer.DrawText(g, title, Title, new Point(r.X + S(18), r.Y + S(14)), Theme.Text, TextFormatFlags.NoPrefix);
        if (sub != null)
            TextRenderer.DrawText(g, sub, Theme.Small, new Rectangle(r.X + S(19), r.Y + S(36), r.Width - S(36), S(18)), Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }

    // the top of the scale: four steps of a round size (1, 2, 2.5 or 5 x 10^n), so the grid reads 0 / 500 / 1,000 ...
    static decimal Nice(decimal max)
    {
        if (max <= 0) return 100;
        double quarter = (double)max / 4, p = Math.Pow(10, Math.Floor(Math.Log10(quarter)));
        foreach (var f in new[] { 1, 2, 2.5, 5, 10 })
            if (f * p >= quarter) return (decimal)(f * p * 4);
        return (decimal)(40 * p);
    }

    void Income(Graphics g, Rectangle card, List<WeekPoint> now)
    {
        Heading(g, card, "Income by week", now.Count == 0 ? null : "Credit and cash stacked · point at a bar for its figures");
        if (now.Count > 0) Legend(g, card);
        _first = _weeks.Count - now.Count;
        if (now.Count == 0)
        {
            TextRenderer.DrawText(g, "No weeks yet. Each week you fill in shows up here as a bar.", Theme.Body, card, Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak);
            _plot = Rectangle.Empty;
            return;
        }
        Bars(g, card, now);
    }

    static void Legend(Graphics g, Rectangle card)
    {
        // legend (identity is never colour alone: the names are written beside the swatches)
        int lx = card.Right - S(20);
        foreach (var (name, col, dashed) in new[] { ("Average", Theme.Muted, true), ("Cash", Theme.SeriesCash, false), ("Credit", Theme.SeriesCredit, false) })
        {
            var tw = TextRenderer.MeasureText(name, Theme.Small).Width;
            lx -= tw;
            TextRenderer.DrawText(g, name, Theme.Small, new Point(lx, card.Y + S(16)), Theme.Text, TextFormatFlags.NoPrefix);
            lx -= S(dashed ? 22 : 16);
            if (dashed)
            {
                using var dp = new Pen(col, S(1.5f)) { DashStyle = DashStyle.Dash };
                g.DrawLine(dp, lx, card.Y + S(24), lx + S(16), card.Y + S(24));
            }
            else
            {
                using var p = Theme.Rounded(new RectangleF(lx, card.Y + S(18), S(10), S(10)), S(3f));
                using var b = new SolidBrush(col); g.FillPath(b, p);
            }
            lx -= S(14);
        }
    }

    void Bars(Graphics g, Rectangle card, List<WeekPoint> now)
    {
        decimal top = Nice(now.Max(w => w.Total));
        string topLabel = App.Money(top);
        int axisW = TextRenderer.MeasureText(topLabel, Axis).Width + S(10);
        _plot = new Rectangle(card.X + S(18) + axisW, card.Y + S(66), card.Width - S(40) - axisW, card.Height - S(66) - S(44));
        if (_plot.Width < S(60) || _plot.Height < S(40)) { _plot = Rectangle.Empty; return; }

        // recessive grid: 4 lines with their figures
        using (var gp = new Pen(Theme.GridLine))
            for (int i = 0; i <= 4; i++)
            {
                int y = _plot.Bottom - (int)(_plot.Height * i / 4f);
                g.DrawLine(gp, _plot.X, y, _plot.Right, y);
                var lab = App.Money(top * i / 4);
                if (lab.EndsWith(".00")) lab = lab[..^3];
                TextRenderer.DrawText(g, lab, Axis, new Rectangle(card.X + S(10), y - S(8), axisW, S(16)), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

        _slot = _plot.Width / (float)now.Count;
        float bw = Math.Clamp(_slot * 0.62f, S(3f), S(34f));
        float k = _plot.Height / (float)top;
        int labelEvery = Math.Max(1, (int)Math.Ceiling(S(44f) / _slot));
        for (int i = 0; i < now.Count; i++)
        {
            var w = now[i];
            float cx = _plot.X + _slot * (i + 0.5f), x = cx - bw / 2;
            if (i + _first == _hover)
                using (var hb = new SolidBrush(Theme.Mix(Theme.Accent, Color.White, 0.93f)))
                    g.FillRectangle(hb, _plot.X + _slot * i, _plot.Y, _slot, _plot.Height);
            float hc = (float)w.Credit * k, hk = (float)w.Cash * k;
            float sep = hc > 0 && hk > 0 ? S(2f) : 0;        // a 2 px gap between the stacked parts
            float radius = Math.Min(S(4f), bw / 2);
            if (hc > 0)
                using (var b = new SolidBrush(Theme.SeriesCredit))
                using (var p = TopRounded(new RectangleF(x, _plot.Bottom - hc, bw, hc), hk > 0 ? 0 : radius)) g.FillPath(b, p);
            if (hk > 0)
                using (var b = new SolidBrush(Theme.SeriesCash))
                using (var p = TopRounded(new RectangleF(x, _plot.Bottom - hc - hk, bw, Math.Max(0, hk - sep)), radius)) g.FillPath(b, p);
            if (i % labelEvery == 0 || i == now.Count - 1)
            {
                if (i == now.Count - 1 && i % labelEvery != 0 && _slot * (i % labelEvery) < S(36)) { }
                else TextRenderer.DrawText(g, w.Number.ToString(), Axis, new Rectangle((int)(cx - S(20)), _plot.Bottom + S(6), S(40), S(16)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            }
        }
        TextRenderer.DrawText(g, "week", Axis, new Rectangle(_plot.X, _plot.Bottom + S(22), _plot.Width, S(16)), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);

        // selective direct labels: the latest week and the best one
        int best = now.Select((w, i) => (w, i)).OrderByDescending(t => t.w.Total).First().i;
        foreach (var i in new[] { now.Count - 1, best }.Distinct())
        {
            if (i + _first == _hover) continue;
            var w = now[i];
            float cx = _plot.X + _slot * (i + 0.5f), y = _plot.Bottom - (float)w.Total * k;
            var txt = (i == best && i != now.Count - 1 ? "best " : "") + App.Money(Math.Round(w.Total, 0));
            if (txt.EndsWith(".00")) txt = txt[..^3];
            var sz = TextRenderer.MeasureText(txt, Axis);
            var lr = new Rectangle((int)(cx - sz.Width / 2f), (int)y - sz.Height - S(4), sz.Width, sz.Height);
            lr.X = Math.Clamp(lr.X, _plot.X, _plot.Right - lr.Width);
            TextRenderer.DrawText(g, txt, Axis, lr, Theme.Text, TextFormatFlags.NoPrefix);
        }

        // the average as a dashed line with its figure at the end
        decimal avg = now.Average(w => w.Total);
        float ay = _plot.Bottom - (float)avg * k;
        using (var ap = new Pen(Theme.Muted, S(1.5f)) { DashStyle = DashStyle.Dash }) g.DrawLine(ap, _plot.X, ay, _plot.Right, ay);
        var avgText = "avg " + App.Money(Math.Round(avg, 0));
        var asz = TextRenderer.MeasureText(avgText, Axis);
        var ar = new Rectangle(_plot.Right - asz.Width - S(6), (int)ay - asz.Height - S(2), asz.Width + S(4), asz.Height);
        if (ar.Y < _plot.Y) ar.Y = (int)ay + S(3);
        using (var wb = new SolidBrush(Color.FromArgb(225, Color.White))) g.FillRectangle(wb, ar);
        TextRenderer.DrawText(g, avgText, Axis, ar, Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter);

        if (_hover >= _first && _hover < _weeks.Count) Tip(g, _weeks[_hover], card);
    }

    static GraphicsPath TopRounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        if (r.Height <= 0 || r.Width <= 0) { p.AddRectangle(new RectangleF(r.X, r.Y, Math.Max(r.Width, 0.1f), Math.Max(r.Height, 0.1f))); return p; }
        radius = Math.Min(radius, Math.Min(r.Width / 2, r.Height));
        if (radius <= 0.5f) { p.AddRectangle(r); return p; }
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddLine(r.Right, r.Y + radius, r.Right, r.Bottom);
        p.AddLine(r.Right, r.Bottom, r.X, r.Bottom);
        p.CloseFigure();
        return p;
    }

    void Tip(Graphics g, WeekPoint w, Rectangle bounds)
    {
        var lines = new (string a, string b, Color? sw)[]
        {
            ("Credit", $"{App.Money(w.Credit)}  ({Pct(w.Credit, w.Total)})", Theme.SeriesCredit),
            ("Cash", $"{App.Money(w.Cash)}  ({Pct(w.Cash, w.Total)})", Theme.SeriesCash),
            ("Total", App.Money(w.Total), null),
            ("Our cut", App.Money(w.Cut), null),
            ("Pieces", w.Pieces.ToString(), null),
        };
        string head = $"Week {w.Number} · {w.Date.ToString("ddd d MMM yyyy", CultureInfo.InvariantCulture)}";
        int lw = S(64), vw = lines.Max(l => TextRenderer.MeasureText(l.b, Theme.Small).Width);
        int width = Math.Max(TextRenderer.MeasureText(head, TipBold).Width, lw + vw) + S(28);
        int height = S(36) + lines.Length * S(19) + S(8);
        int x = _mouse.X + S(16), y = _mouse.Y - height / 2;
        if (x + width > bounds.Right - S(6)) x = _mouse.X - width - S(16);
        y = Math.Clamp(y, bounds.Y + S(6), bounds.Bottom - height - S(10));
        var r = new Rectangle(x, y, width, height);
        Theme.Shadow(g, r, S(10f), 8);
        using (var p = Theme.Rounded(r, S(10f)))
        {
            using var b = new SolidBrush(Theme.Sidebar);
            g.FillPath(b, p);
        }
        TextRenderer.DrawText(g, head, TipBold, new Point(x + S(14), y + S(10)), Color.White, TextFormatFlags.NoPrefix);
        int ly = y + S(34);
        foreach (var (a, b2, sw) in lines)
        {
            if (sw is Color c)
                using (var sb = new SolidBrush(c)) g.FillRectangle(sb, x + S(14), ly + S(4), S(8), S(8));
            TextRenderer.DrawText(g, a, Theme.Small, new Point(x + S(sw != null ? 27 : 14), ly), Theme.SidebarText, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, b2, Theme.Small, new Rectangle(x + S(14) + lw, ly, vw + S(2), S(18)), Color.White, TextFormatFlags.NoPrefix | TextFormatFlags.Right);
            ly += S(19);
        }
    }

    // our cut vs what Best Clean paid, per settlement period (newest first)
    void Owed(Graphics g, Rectangle card)
    {
        decimal toUs = _periods.Sum(p => p.ToUs), rec = _periods.Sum(p => p.Received ?? 0);
        var lastWeek = _weeks.Count == 0 ? 0 : _weeks.Max(w => w.Number);
        var unsettled = _weeks.Where(w => !_periods.Any(p => w.Number >= p.From && w.Number <= p.To)).ToList();
        decimal waiting = unsettled.Sum(w => w.Cut);
        decimal allCut = toUs + waiting, owedNow = Math.Max(0, allCut - rec);
        Heading(g, card, "Our cut: received vs still owed",
            allCut == 0 ? "Nothing yet" : $"{App.Money(rec)} received of {App.Money(allCut)} ({Pct(rec, allCut)}) · {App.Money(owedNow)} still owed");
        var paidOnes = _periods.Where(p => p.Received.HasValue && p.ToUs > 0).ToList();
        int y = card.Y + S(60);
        if (allCut > 0)
        {
            // one bar for all of it: received, short on settled periods, waiting (no period yet or not paid)
            decimal shortP = _periods.Where(p => p.Received.HasValue).Sum(p => Math.Max(0, p.ToUs - p.Received.Value));
            decimal unpaid = _periods.Where(p => !p.Received.HasValue).Sum(p => p.ToUs) + waiting;
            var bar = new RectangleF(card.X + S(18), y, card.Width - S(36), S(14));
            using (var bp = Theme.Rounded(bar, S(7f)))
            {
                var clip = g.Clip; g.SetClip(bp);
                float x0 = bar.X, full = bar.Width;
                decimal total = Math.Max(allCut, rec + shortP + unpaid);
                void Part(decimal v, Brush b) { if (v <= 0) return; float w = full * (float)(v / total); g.FillRectangle(b, x0, bar.Y, w, bar.Height); x0 += w + S(2f); }
                using var b1 = new SolidBrush(Theme.Accent2);
                using var b2 = new HatchBrush(HatchStyle.WideUpwardDiagonal, Theme.Mix(Theme.Danger, Color.White, 0.35f), Theme.Mix(Theme.Danger, Color.White, 0.8f));
                using var b3 = new HatchBrush(HatchStyle.WideUpwardDiagonal, Theme.Faint, Theme.GridLine);
                using (var tb = new SolidBrush(Theme.GridLine)) g.FillRectangle(tb, bar);
                Part(Math.Min(rec, total), b1); Part(shortP, b2); Part(unpaid, b3);
                g.Clip = clip;
            }
            // legend in words, with the same fills
            int lx = (int)bar.X, ly = (int)bar.Bottom + S(6);
            foreach (var (txt, kind) in new[] { ($"received {Pct(rec, allCut)}", 1), ($"short {App.Money(shortP)}", 2), ($"waiting {App.Money(unpaid)}", 3) })
            {
                if (kind == 2 && shortP == 0) continue;
                var sw = new Rectangle(lx, ly + S(3), S(10), S(10));
                using (Brush sb = kind == 1 ? new SolidBrush(Theme.Accent2) : kind == 2
                    ? new HatchBrush(HatchStyle.WideUpwardDiagonal, Theme.Mix(Theme.Danger, Color.White, 0.35f), Theme.Mix(Theme.Danger, Color.White, 0.8f))
                    : new HatchBrush(HatchStyle.WideUpwardDiagonal, Theme.Faint, Theme.GridLine)) g.FillRectangle(sb, sw);
                TextRenderer.DrawText(g, txt, Theme.Small, new Point(lx + S(14), ly), Theme.Text, TextFormatFlags.NoPrefix);
                lx += S(14) + TextRenderer.MeasureText(txt, Theme.Small).Width + S(14);
            }
            y = ly + S(28);
            using (var lp = new Pen(Theme.GridLine)) g.DrawLine(lp, card.X + S(18), y - S(8), card.Right - S(18), y - S(8));
        }
        if (paidOnes.Count >= 2)
        {
            decimal a = paidOnes[^1].Received.Value / paidOnes[^1].ToUs * 100m, b = paidOnes[^2].Received.Value / paidOnes[^2].ToUs * 100m;
            var d = a - b;
            int s = Math.Abs(d) < 0.5m ? 0 : Math.Sign(d);
            TextRenderer.DrawText(g, $"Last period {a:0}% received · {(s > 0 ? "▲" : s < 0 ? "▼" : "●")} {Math.Abs(d):0} pts vs the one before", Theme.Small,
                new Rectangle(card.X + S(18), y, card.Width - S(36), S(18)), s > 0 ? Theme.Success : s < 0 ? Theme.Danger : Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            y += S(26);
        }
        int rowH = S(40), bottom = card.Bottom - S(14);
        var rows = new List<(string name, decimal toUs, decimal? rec, bool waiting)>();
        if (unsettled.Count > 0) rows.Add(($"Weeks {unsettled.Min(w => w.Number)}–{unsettled.Max(w => w.Number)} (no period yet)", waiting, null, true));
        foreach (var p in Enumerable.Reverse(_periods)) rows.Add((p.Name, p.ToUs, p.Received, false));
        if (rows.Count > 0) rowH = Math.Clamp((bottom - y) / rows.Count, S(40), S(50));
        int fit = Math.Max(0, (bottom - y) / rowH);
        if (rows.Count == 0)
        {
            TextRenderer.DrawText(g, "Group weeks into a settlement period (Periods & weeks > New period) and type what Best Clean paid.",
                Theme.Small, new Rectangle(card.X + S(18), y, card.Width - S(36), bottom - y), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            return;
        }
        int nameW = S(118);
        for (int i = 0; i < Math.Min(fit, rows.Count); i++)
        {
            var (name, due, got, wait) = rows[i];
            int ry = y + i * rowH;
            TextRenderer.DrawText(g, name, Theme.Small, new Rectangle(card.X + S(18), ry, card.Width - S(36), S(18)), Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            string state; Color tone;
            if (wait) { state = $"● {App.Money(due)} to settle"; tone = Theme.Muted; }
            else if (got == null) { state = $"● not paid yet · {App.Money(due)}"; tone = Theme.Warning; }
            else
            {
                var diff = got.Value - due;
                state = diff == 0 ? "paid in full" : diff < 0 ? $"▼ {App.Money(-diff)} short" : $"▲ {App.Money(diff)} over";
                tone = diff < 0 ? Theme.Danger : Theme.Success;
            }
            var sw = TextRenderer.MeasureText(state, Theme.Small).Width;
            TextRenderer.DrawText(g, state, Theme.Small, new Rectangle(card.Right - S(18) - sw, ry, sw, S(18)), tone, TextFormatFlags.NoPrefix);
            // the bar: the whole track is what is due, the filled part what came in
            var track = new RectangleF(card.X + S(18), ry + S(21), card.Width - S(36), S(9));
            using (var tp = Theme.Rounded(track, S(4.5f)))
            using (var tb = new SolidBrush(Theme.GridLine)) g.FillPath(tb, tp);
            if (wait)
            {
                using var hatch = new HatchBrush(HatchStyle.WideUpwardDiagonal, Theme.Faint, Theme.GridLine);
                using var tp = Theme.Rounded(track, S(4.5f));
                g.FillPath(hatch, tp);
            }
            else if (got is decimal gv && due > 0 && gv > 0)
            {
                float f = (float)Math.Min(1m, gv / due);
                var fill = new RectangleF(track.X, track.Y, Math.Max(track.Height, track.Width * f), track.Height);
                using var fp = Theme.Rounded(fill, S(4.5f));
                using var fb = new SolidBrush(Theme.Accent2);
                g.FillPath(fb, fp);
            }
        }
        if (rows.Count > fit && fit > 0)
            TextRenderer.DrawText(g, $"+ {rows.Count - fit} older in Periods & weeks", Axis, new Rectangle(card.X + S(18), card.Bottom - S(22), card.Width - S(36), S(14)), Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.Right);
        _ = nameW; _ = lastWeek;
    }

    // what the partners put in and what has come back
    void Partners(Graphics g, Rectangle card)
    {
        decimal rec = _periods.Sum(p => p.Received ?? 0), back = _historic + rec;
        Heading(g, card, "Partners", _paid == 0 ? null : "What we paid in, and what has come back");
        if (_paid == 0)
        {
            TextRenderer.DrawText(g, "Type WE PAID and HISTORIC RECEIVED at the top of Periods & weeks to see how much has come back.", Theme.Small,
                new Rectangle(card.X + S(18), card.Y + S(42), card.Width - S(36), card.Height - S(56)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            return;
        }
        // ring: share paid back (capped at a full ring; the figure says the real share)
        int d = Math.Min(S(104), card.Height - S(76));
        var ring = new RectangleF(card.X + S(22), card.Y + S(62), d, d);
        float t = S(11f);
        var inner = RectangleF.Inflate(ring, -t / 2, -t / 2);
        using (var tp = new Pen(Theme.GridLine, t)) g.DrawEllipse(tp, inner);
        float share = (float)Math.Min(1m, back / _paid);
        if (share > 0)
            using (var fp = new Pen(Theme.Accent2, t) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(fp, inner, -90, Math.Max(1f, 360f * share));
        var pctText = $"{back / _paid * 100m:0}%";
        TextRenderer.DrawText(g, pctText, RingFont, Rectangle.Round(new RectangleF(ring.X, ring.Y + d / 2f - S(16), d, S(24))), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "paid back", Axis, Rectangle.Round(new RectangleF(ring.X, ring.Y + d / 2f + S(7), d, S(14))), Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);

        int x = (int)ring.Right + S(22), y = card.Y + S(60), w = card.Right - S(18) - x;
        var profit = back - _paid;
        var rows = new (string a, string b, Color col)[]
        {
            ("We paid", App.Money(_paid), Theme.Text),
            ("Come back", App.Money(back), Theme.Text),
            ("  historic", App.Money(_historic), Theme.Muted),
            ("  in the app", App.Money(rec), Theme.Muted),
            (profit >= 0 ? "Profit" : "Still to earn", Theme.Flag(App.Money(Math.Abs(profit)), profit >= 0 ? 1 : -1), profit >= 0 ? Theme.Success : Theme.Danger),
        };
        foreach (var (a, b, col) in rows)
        {
            TextRenderer.DrawText(g, a, Theme.Small, new Rectangle(x, y, w, S(18)), Theme.Muted, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, b, Theme.Small, new Rectangle(x, y, w, S(18)), col, TextFormatFlags.NoPrefix | TextFormatFlags.Right);
            y += S(19);
            if (y > card.Bottom - S(30)) break;
        }
        // the change the last payment made
        var last = _periods.LastOrDefault(p => p.Received is > 0);
        if (last != null && y <= card.Bottom - S(30))
        {
            var pts = last.Received.Value / _paid * 100m;
            TextRenderer.DrawText(g, $"▲ {pts:0.#} pts from {last.Name}", Theme.Small, new Rectangle(x, y + S(2), w, S(18)), Theme.Success, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // ------------------------------------------------------------------ hover

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouse = e.Location;
        int h = -1;
        if (!_plot.IsEmpty && _slot > 0 && e.X >= _plot.X && e.X < _plot.Right && e.Y >= _plot.Y - S(20) && e.Y <= _plot.Bottom + S(20))
            h = _first + Math.Clamp((int)((e.X - _plot.X) / _slot), 0, _weeks.Count - _first - 1);
        if (h != _hover || h >= 0) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (_hover >= 0) { _hover = -1; Invalidate(); } }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    // the keyboard can walk the bars too: Left / Right
    protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_plot.IsEmpty || _weeks.Count == 0) return;
        if (e.KeyCode is not (Keys.Left or Keys.Right)) return;
        int h = _hover < _first ? _weeks.Count - 1 : Math.Clamp(_hover + (e.KeyCode == Keys.Left ? -1 : 1), _first, _weeks.Count - 1);
        _hover = h;
        _mouse = new Point((int)(_plot.X + _slot * (h - _first + 0.5f)), _plot.Y + _plot.Height / 2);
        var w = _weeks[h];
        AccessibleDescription = $"Week {w.Number}: credit {App.Money(w.Credit)}, cash {App.Money(w.Cash)}, total {App.Money(w.Total)}.";
        AccessibilityNotifyClients(AccessibleEvents.DescriptionChange, -1);
        Invalidate();
    }
}
