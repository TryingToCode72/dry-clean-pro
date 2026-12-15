using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

/// <summary>
/// Small line icons drawn with GDI+ (no icon font needed, so they look the same on every PC).
/// Each icon is drawn on a 24×24 grid and scaled into the given box.
/// </summary>
public static class Icons
{
    public static void Draw(Graphics g, string name, RectangleF box, Color color, float stroke = 1.8f)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Math.Min(box.Width, box.Height) / 24f;
        g.TranslateTransform(box.X + (box.Width - 24 * s) / 2, box.Y + (box.Height - 24 * s) / 2);
        g.ScaleTransform(s, s);
        using var pen = new Pen(color, stroke / s) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(color);
        switch (name)
        {
            case "sheet":
                using (var p = Theme.Rounded(new RectangleF(3.5f, 4, 17, 16), 2.5f)) g.DrawPath(pen, p);
                g.DrawLine(pen, 3.5f, 9.5f, 20.5f, 9.5f);
                g.DrawLine(pen, 3.5f, 14.75f, 20.5f, 14.75f);
                g.DrawLine(pen, 9.5f, 9.5f, 9.5f, 20);
                break;
            case "customers":
                g.DrawEllipse(pen, 8.5f, 3.5f, 7, 7);
                g.DrawArc(pen, 4.5f, 13, 15, 14, 200, 140);
                break;
            case "books":
                g.DrawLine(pen, 4, 20, 20, 20);
                g.DrawLine(pen, 7, 17, 7, 12);
                g.DrawLine(pen, 12, 17, 12, 6);
                g.DrawLine(pen, 17, 17, 17, 9);
                break;
            case "prices":
            case "tag":
            {
                using var p = new GraphicsPath();
                p.AddLines(new[] { new PointF(12.5f, 3.5f), new PointF(20.5f, 3.5f), new PointF(20.5f, 11.5f), new PointF(11.5f, 20.5f), new PointF(3.5f, 12.5f) });
                p.CloseFigure();
                g.DrawPath(pen, p);
                g.FillEllipse(fill, 15.2f, 6.8f, 2.6f, 2.6f);
                break;
            }
            case "settings":
                g.DrawLine(pen, 4, 7, 20, 7); g.DrawLine(pen, 4, 12, 20, 12); g.DrawLine(pen, 4, 17, 20, 17);
                DrawKnob(g, pen, 9, 7); DrawKnob(g, pen, 15.5f, 12); DrawKnob(g, pen, 8, 17);
                break;
            case "undo":
                g.DrawArc(pen, 5, 7, 14, 12, 180, 200);
                g.DrawLines(pen, new[] { new PointF(5, 7.5f), new PointF(5, 13), new PointF(10.5f, 13) });
                break;
            case "redo":
                g.DrawArc(pen, 5, 7, 14, 12, 0, -200);
                g.DrawLines(pen, new[] { new PointF(19, 7.5f), new PointF(19, 13), new PointF(13.5f, 13) });
                break;
            case "print":
                g.DrawRectangle(pen, 7, 3.5f, 10, 5);
                using (var p = Theme.Rounded(new RectangleF(3.5f, 8.5f, 17, 9), 2)) g.DrawPath(pen, p);
                g.DrawRectangle(pen, 7, 14, 10, 6.5f);
                g.FillEllipse(fill, 16.6f, 10.6f, 1.8f, 1.8f);
                break;
            case "export":
                g.DrawLines(pen, new[] { new PointF(4, 14), new PointF(4, 20), new PointF(20, 20), new PointF(20, 14) });
                g.DrawLine(pen, 12, 15, 12, 4);
                g.DrawLines(pen, new[] { new PointF(7.5f, 8.5f), new PointF(12, 4), new PointF(16.5f, 8.5f) });
                break;
            case "import":
                g.DrawLines(pen, new[] { new PointF(4, 14), new PointF(4, 20), new PointF(20, 20), new PointF(20, 14) });
                g.DrawLine(pen, 12, 4, 12, 15);
                g.DrawLines(pen, new[] { new PointF(7.5f, 10.5f), new PointF(12, 15), new PointF(16.5f, 10.5f) });
                break;
            case "panel":
                using (var p = Theme.Rounded(new RectangleF(3.5f, 4.5f, 17, 15), 2.5f)) g.DrawPath(pen, p);
                g.DrawLine(pen, 14.5f, 4.5f, 14.5f, 19.5f);
                g.DrawLine(pen, 16.8f, 8.5f, 18.2f, 8.5f); g.DrawLine(pen, 16.8f, 11.5f, 18.2f, 11.5f);
                break;
            case "history":
                g.DrawEllipse(pen, 4, 4, 16, 16);
                g.DrawLines(pen, new[] { new PointF(12, 7.5f), new PointF(12, 12), new PointF(15, 14) });
                break;
            case "plus":
                g.DrawLine(pen, 12, 5, 12, 19); g.DrawLine(pen, 5, 12, 19, 12);
                break;
            case "close":
                g.DrawLine(pen, 6.5f, 6.5f, 17.5f, 17.5f); g.DrawLine(pen, 17.5f, 6.5f, 6.5f, 17.5f);
                break;
            case "chevron":
                g.DrawLines(pen, new[] { new PointF(7, 10), new PointF(12, 15), new PointF(17, 10) });
                break;
            case "left":
                g.DrawLines(pen, new[] { new PointF(14.5f, 6), new PointF(8.5f, 12), new PointF(14.5f, 18) });
                break;
            case "right":
                g.DrawLines(pen, new[] { new PointF(9.5f, 6), new PointF(15.5f, 12), new PointF(9.5f, 18) });
                break;
            case "up":      // arrow up
                g.DrawLine(pen, 12, 19, 12, 5.5f);
                g.DrawLines(pen, new[] { new PointF(6.5f, 11), new PointF(12, 5.5f), new PointF(17.5f, 11) });
                break;
            case "down":    // arrow down
                g.DrawLine(pen, 12, 5, 12, 18.5f);
                g.DrawLines(pen, new[] { new PointF(6.5f, 13), new PointF(12, 18.5f), new PointF(17.5f, 13) });
                break;
            case "search":
                g.DrawEllipse(pen, 4.5f, 4.5f, 11, 11);
                g.DrawLine(pen, 14, 14, 19.5f, 19.5f);
                break;
            case "trash":
                g.DrawLine(pen, 4, 6.5f, 20, 6.5f);
                g.DrawLines(pen, new[] { new PointF(9, 6.5f), new PointF(9.5f, 4), new PointF(14.5f, 4), new PointF(15, 6.5f) });
                g.DrawLines(pen, new[] { new PointF(6, 6.5f), new PointF(7, 20), new PointF(17, 20), new PointF(18, 6.5f) });
                break;
            case "text":
                g.DrawLines(pen, new[] { new PointF(14, 3.5f), new PointF(6, 3.5f), new PointF(6, 20.5f), new PointF(18, 20.5f), new PointF(18, 7.5f), new PointF(14, 3.5f), new PointF(14, 7.5f), new PointF(18, 7.5f) });
                g.DrawLine(pen, 9, 12, 15, 12); g.DrawLine(pen, 9, 16, 15, 16);
                break;
            case "table":
                using (var p = Theme.Rounded(new RectangleF(3.5f, 4.5f, 17, 15), 2)) g.DrawPath(pen, p);
                g.DrawLine(pen, 3.5f, 9.5f, 20.5f, 9.5f); g.DrawLine(pen, 12, 9.5f, 12, 19.5f);
                break;
            case "zoomin":
                g.DrawEllipse(pen, 4.5f, 4.5f, 11, 11); g.DrawLine(pen, 14, 14, 19.5f, 19.5f);
                g.DrawLine(pen, 10, 7.5f, 10, 12.5f); g.DrawLine(pen, 7.5f, 10, 12.5f, 10);
                break;
            case "zoomout":
                g.DrawEllipse(pen, 4.5f, 4.5f, 11, 11); g.DrawLine(pen, 14, 14, 19.5f, 19.5f);
                g.DrawLine(pen, 7.5f, 10, 12.5f, 10);
                break;
            case "check":
                g.DrawLines(pen, new[] { new PointF(5, 12.5f), new PointF(10, 17.5f), new PointF(19, 7) });
                break;
            case "menu":
                g.DrawLine(pen, 5, 7, 19, 7); g.DrawLine(pen, 5, 12, 19, 12); g.DrawLine(pen, 5, 17, 19, 17);
                break;
            case "minus":
                g.DrawLine(pen, 6, 12, 18, 12);
                break;
            case "folder":
                g.DrawLines(pen, new[] { new PointF(3.5f, 18), new PointF(3.5f, 6.5f), new PointF(9, 6.5f), new PointF(11, 9), new PointF(20.5f, 9), new PointF(20.5f, 18), new PointF(3.5f, 18) });
                break;
            case "database":
                g.DrawEllipse(pen, 5, 3.5f, 14, 5);
                g.DrawLine(pen, 5, 6, 5, 18); g.DrawLine(pen, 19, 6, 19, 18);
                g.DrawArc(pen, 5, 9.5f, 14, 5, 0, 180);
                g.DrawArc(pen, 5, 15.5f, 14, 5, 0, 180);
                break;
            case "save":     // arrow into a tray: keep a copy
                g.DrawLines(pen, new[] { new PointF(4, 14), new PointF(4, 19.5f), new PointF(20, 19.5f), new PointF(20, 14) });
                g.DrawLine(pen, 12, 4, 12, 14.5f);
                g.DrawLines(pen, new[] { new PointF(8, 10.5f), new PointF(12, 14.5f), new PointF(16, 10.5f) });
                break;
            case "restore":  // circular arrow
                g.DrawArc(pen, 4.5f, 4.5f, 15, 15, 200, 290);
                g.DrawLines(pen, new[] { new PointF(4, 5.5f), new PointF(4.6f, 10.2f), new PointF(9.2f, 9.4f) });
                break;
            case "file":
                g.DrawLines(pen, new[] { new PointF(14, 3.5f), new PointF(6, 3.5f), new PointF(6, 20.5f), new PointF(18, 20.5f), new PointF(18, 7.5f), new PointF(14, 3.5f), new PointF(14, 7.5f), new PointF(18, 7.5f) });
                g.DrawLine(pen, 9, 12, 15, 12); g.DrawLine(pen, 9, 16, 15, 16);
                break;
            case "alert":
                g.DrawLines(pen, new[] { new PointF(12, 3.5f), new PointF(21, 19.5f), new PointF(3, 19.5f), new PointF(12, 3.5f) });
                g.DrawLine(pen, 12, 9.5f, 12, 13.5f);
                g.FillEllipse(fill, 10.9f, 15.6f, 2.2f, 2.2f);
                break;
            case "info":
                g.DrawEllipse(pen, 3.5f, 3.5f, 17, 17);
                g.DrawLine(pen, 12, 11, 12, 16.5f);
                g.FillEllipse(fill, 10.9f, 6.9f, 2.2f, 2.2f);
                break;
            case "keyboard":
                using (var p = Theme.Rounded(new RectangleF(2.5f, 6, 19, 12.5f), 2.5f)) g.DrawPath(pen, p);
                g.DrawLine(pen, 8, 15, 16, 15);
                foreach (var kx in new[] { 6.5f, 10, 13.5f, 17 }) g.FillEllipse(fill, kx - 0.9f, 9.6f, 1.8f, 1.8f);
                break;
        }
        g.Restore(state);
    }

    static void DrawKnob(Graphics g, Pen pen, float x, float y)
    {
        using var b = new SolidBrush(pen.Color);
        g.FillEllipse(b, x - 2.4f, y - 2.4f, 4.8f, 4.8f);
    }

    /// <summary>An icon as a small bitmap, for menus. Cached per name, size and colour.</summary>
    static readonly Dictionary<(string, int, int), Bitmap> Cache = new();
    public static Bitmap Bitmap(string name, int size, Color color)
    {
        var key = (name, size, color.ToArgb());
        if (Cache.TryGetValue(key, out var bmp)) return bmp;
        bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Transparent); Draw(g, name, new RectangleF(0, 0, size, size), color, 1.7f); }
        Cache[key] = bmp;
        return bmp;
    }
}
