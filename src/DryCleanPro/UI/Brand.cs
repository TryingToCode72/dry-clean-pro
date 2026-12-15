using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

/// <summary>
/// The Best Clean mark: a white hanger on a teal gradient tile, with a small sparkle for "fresh".
/// Same drawing as app.ico (made from brand/mark.svg), so the window, taskbar and sidebar logo all match.
/// Drawn on a 256-unit grid; below 36 px the simpler, bolder version is used so it stays crisp.
/// </summary>
public static class Brand
{
    public static void DrawMark(Graphics g, RectangleF box)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float s = Math.Min(box.Width, box.Height) / 256f;
        g.TranslateTransform(box.X + (box.Width - 256 * s) / 2, box.Y + (box.Height - 256 * s) / 2);
        g.ScaleTransform(s, s);
        bool small = box.Width < 36;

        var tile = small ? new RectangleF(4, 4, 248, 248) : new RectangleF(8, 8, 240, 240);
        using (var tp = Theme.Rounded(tile, small ? 60 : 58))
        {
            using (var bg = Theme.Gradient(tile, Theme.AccentBright, Theme.Accent, Theme.Accent3, 45f)) g.FillPath(bg, tp);
            if (!small)
            {
                // soft light from the top, and a faint inner edge
                var top = new RectangleF(tile.X, tile.Y - 1, tile.Width, tile.Height / 2 + 2);
                using var hl = new LinearGradientBrush(top, Color.FromArgb(66, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
                var clip = g.Clip;
                g.SetClip(top, CombineMode.Intersect);   // the brush repeats past its box, so keep it to the top half
                g.FillPath(hl, tp);
                g.Clip = clip;
                using var edge = new Pen(Color.FromArgb(56, 255, 255, 255), 2f);
                using var ep = Theme.Rounded(RectangleF.Inflate(tile, -1, -1), 57);
                g.DrawPath(edge, ep);
            }
        }

        using var hanger = Hanger(small);
        float stroke = small ? 26 : 17;
        if (!small)
        {
            var st = g.Save();
            g.TranslateTransform(0, 6);
            using var shadow = new Pen(Color.FromArgb(71, 5, 57, 74), stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawPath(shadow, hanger);
            g.Restore(st);
        }
        using (var pen = new Pen(Color.White, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawPath(pen, hanger);

        if (!small)
        {
            using var sp = new GraphicsPath();
            sp.AddBezier(196, 40, 198, 54, 202, 58, 216, 60);
            sp.AddBezier(216, 60, 202, 62, 198, 66, 196, 80);
            sp.AddBezier(196, 80, 194, 66, 190, 62, 176, 60);
            sp.AddBezier(176, 60, 190, 58, 194, 54, 196, 40);
            sp.CloseFigure();
            using var white = new SolidBrush(Color.White);
            g.FillPath(white, sp);
            if (box.Width >= 64)   // the little dot only reads at large sizes; below that it looks like dust
            {
                using var dot = new SolidBrush(Color.FromArgb(217, 255, 255, 255));
                g.FillEllipse(dot, 216, 86, 12, 12);
            }
        }
        g.Restore(state);
    }

    static GraphicsPath Hanger(bool small)
    {
        var p = new GraphicsPath();
        if (small)
        {
            p.AddArc(108, 53.67f, 40, 40, 179.06f, 247.36f);              // hook
            p.AddBezier(136, 92, 130.67f, 95.33f, 128, 100.67f, 128, 108); // neck
            p.StartFigure();
            p.AddLine(128, 108, 46, 166);
            p.AddBezier(46, 166, 38, 172.67f, 39.33f, 177.33f, 50, 180);
            p.AddLine(50, 180, 206, 180);
            p.AddBezier(206, 180, 216.67f, 177.33f, 218, 171.33f, 210, 166);
            p.CloseFigure();
        }
        else
        {
            p.AddArc(112, 54.17f, 32, 32, 180.6f, 247.37f);
            p.AddBezier(134, 85, 130, 87.67f, 128, 92.67f, 128, 100);
            p.StartFigure();
            p.AddLine(128, 100, 50, 158);
            p.AddBezier(50, 158, 42, 164.67f, 43.33f, 169.33f, 54, 172);
            p.AddLine(54, 172, 202, 172);
            p.AddBezier(202, 172, 212.67f, 169.33f, 214, 164.67f, 206, 158);
            p.CloseFigure();
        }
        return p;
    }

    /// <summary>The app icon (all sizes, from app.ico inside the exe), for window title bars and the taskbar.</summary>
    public static Icon AppIcon
    {
        get
        {
            if (_icon != null) return _icon;
            try
            {
                using var s = typeof(Brand).Assembly.GetManifestResourceStream("DryCleanPro.app.ico");
                if (s != null) _icon = new Icon(s);
            }
            catch { }
            try { _icon ??= Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            return _icon;
        }
    }
    static Icon _icon;
}
