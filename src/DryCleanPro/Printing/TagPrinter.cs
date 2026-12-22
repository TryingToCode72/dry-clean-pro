using System.Drawing.Printing;
using DryClean.Core;

namespace DryCleanPro.Printing;

/// <summary>Prints the v3.py tags: on an A4 sheet to cut out, or one per label.</summary>
public static class TagPrinter
{
    record TagLine(string Text, bool Bold, float Scale);

    static List<TagLine> Lines(Tag t)
    {
        var l = new List<TagLine>();
        if (t.IsResponsibleMarker)
        {
            l.Add(new TagLine(Hebrew.Responsible, true, t.Summary.Count > 0 ? 1.45f : 1.8f));
            if (t.Summary.Count > 0) l.Add(new TagLine("", false, 0.6f));
            for (int i = 0; i < t.Summary.Count; i++) l.Add(new TagLine(t.Summary[i], i == 0 || t.Summary[i].StartsWith(Hebrew.Total), 0.82f));
            return l;
        }
        l.Add(new TagLine(t.Name, true, 1.25f));
        if (!string.IsNullOrEmpty(t.Phone)) l.Add(new TagLine(t.Phone, false, 1f));
        l.Add(new TagLine("", false, 0.5f));
        foreach (var i in t.Items) l.Add(new TagLine(i, false, 1f));
        l.Add(new TagLine(t.TotalLine, true, 1.1f));
        foreach (var p in t.Payment) l.Add(new TagLine(p, false, 1f));
        return l;
    }

    static float LineH(TagLine l, float p) => l.Text.Length == 0 ? p * l.Scale * 0.3528f * 0.8f : p * l.Scale * 0.3528f * 1.45f; // pt → mm

    /// <summary>The biggest font size (pt, up to maxPt) at which every line of the tag fits rect (mm), in height and width.</summary>
    public static float FitPt(Graphics g, Tag t, RectangleF rect, float maxPt)
    {
        var lines = Lines(t);
        bool Fits(float pt)
        {
            if (lines.Sum(l => LineH(l, pt)) > rect.Height) return false;
            foreach (var l in lines)
            {
                if (l.Text.Length == 0) continue;
                using var f = new Font(PrintKit.Font, pt * l.Scale, l.Bold ? FontStyle.Bold : FontStyle.Regular);
                if (g.MeasureString(l.Text, f, PointF.Empty, StringFormat.GenericTypographic).Width > rect.Width) return false;
            }
            return true;
        }
        if (Fits(maxPt)) return maxPt;
        float lo = 4f, hi = maxPt;
        if (!Fits(lo)) return lo;
        while (hi - lo > 0.25f) { float mid = (lo + hi) / 2; if (Fits(mid)) lo = mid; else hi = mid; }
        return lo;
    }

    /// <summary>Draws one tag inside rect (mm), right-aligned, at the biggest size up to maxPt that fits (no text cut off).</summary>
    public static void DrawTag(Graphics g, Tag t, RectangleF rect, float maxPt, bool fitted = false)
    {
        var lines = Lines(t);
        float pt = fitted ? maxPt : FitPt(g, t, rect, maxPt);
        float total = lines.Sum(l => LineH(l, pt));
        float y = t.IsResponsibleMarker ? rect.Y + (rect.Height - total) / 2 : rect.Y;
        foreach (var l in lines)
        {
            float h = LineH(l, pt);
            if (l.Text.Length > 0)
            {
                using var f = new Font(PrintKit.Font, pt * l.Scale, l.Bold ? FontStyle.Bold : FontStyle.Regular);
                PrintKit.Text(g, l.Text, f, new RectangleF(rect.X, y, rect.Width, h), t.IsResponsibleMarker ? 0 : 1);
            }
            y += h;
        }
    }

    /// <summary>A4 grid chosen for these tags: columns, rows, and the one font size every tag gets.</summary>
    public record AutoGrid(int Cols, int Rows, float Pt, int[] Pages);

    const float PageMargin = 7f, Gap = 4f, MaxAutoPt = 30f;

    /// <summary>Tries every column count and keeps the one where the tags' common font is biggest (then the biggest tags).</summary>
    public static AutoGrid PlanAuto(Graphics g, List<Tag> tags, float pageW, float pageH)
    {
        var pages = TagPages.Split(tags.Count);
        int k = pages.Max();
        AutoGrid best = null; float bestArea = 0;
        for (int cols = 1; cols <= Math.Min(k, 6); cols++)
        {
            int rows = (k + cols - 1) / cols;
            if (rows > 12) continue;
            var cell = Cell(cols, rows, pageW, pageH);
            if (cell.Width < 20 || cell.Height < 12) continue;
            float pt = MaxAutoPt;
            foreach (var t in tags) { pt = Math.Min(pt, FitPt(g, t, cell, pt)); if (pt <= 4) break; }
            float area = cell.Width * cell.Height;
            if (best == null || pt > best.Pt + 0.01f || Math.Abs(pt - best.Pt) <= 0.01f && area > bestArea)
            {
                best = new AutoGrid(cols, rows, pt, pages); bestArea = area;
            }
        }
        return best ?? new AutoGrid(3, 10, 8, pages);
    }

    // the text box of one tag (mm, at the page origin): the page split evenly, with a gap between tags to cut along
    static RectangleF Cell(int cols, int rows, float pageW, float pageH) =>
        new(0, 0, (pageW - 2 * PageMargin - (cols - 1) * Gap) / cols, (pageH - 2 * PageMargin - (rows - 1) * Gap) / rows);

    public static void Print(List<Tag> tags, IWin32Window owner)
    {
        if (tags.Count == 0) return;
        var db = App.Db;
        float pt = db.GetInt("tag_font_size");
        if (pt < 5) pt = 11;
        string layout = db.Get("tag_layout");
        bool labels = layout == "label", grid = layout == "grid";
        var doc = new PrintDocument { DocumentName = "Tags" };
        doc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        int next = 0, page = 0;
        AutoGrid plan = null;
        doc.BeginPrint += (s, e) => { next = 0; page = 0; };

        if (labels)
        {
            float lw = db.GetInt("label_width_mm"), lh = db.GetInt("label_height_mm");
            doc.DefaultPageSettings.PaperSize = PrintKit.Paper($"Tag {lw}x{lh}mm", lw, lh);
            doc.DefaultPageSettings.Landscape = false;
            doc.PrintPage += (s, e) =>
            {
                PrintKit.Prepare(e.Graphics);
                DrawTag(e.Graphics, tags[next], new RectangleF(3, 2.5f, lw - 6, lh - 5), pt);
                next++;
                e.HasMorePages = next < tags.Count;
            };
        }
        else if (grid)
        {
            // fixed grid from Settings (tags across × down), no borders
            int cols = Math.Max(1, db.GetInt("tag_columns")), rows = Math.Max(1, db.GetInt("tag_rows"));
            doc.PrintPage += (s, e) =>
            {
                var g = e.Graphics;
                PrintKit.Prepare(g);
                float pw = e.PageBounds.Width * 0.254f, ph = e.PageBounds.Height * 0.254f;
                float m = 8, cw = (pw - 2 * m) / cols, ch = (ph - 2 * m) / rows;
                for (int r = 0; r < rows && next < tags.Count; r++)
                    for (int c = 0; c < cols && next < tags.Count; c++)
                    {
                        // fill right-to-left, like reading Hebrew
                        float x = m + (cols - 1 - c) * cw, y = m + r * ch;
                        DrawTag(g, tags[next], new RectangleF(x + 4, y + 3.5f, cw - 8, ch - 7), pt);
                        next++;
                    }
                e.HasMorePages = next < tags.Count;
            };
        }
        else
        {
            // automatic: the biggest tags and font that fit, at most 30 a page, split evenly; no borders
            doc.PrintPage += (s, e) =>
            {
                var g = e.Graphics;
                PrintKit.Prepare(g);
                float pw = e.PageBounds.Width * 0.254f, ph = e.PageBounds.Height * 0.254f;
                plan ??= PlanAuto(g, tags, pw, ph);
                var cell = Cell(plan.Cols, plan.Rows, pw, ph);
                int onPage = plan.Pages[Math.Min(page, plan.Pages.Length - 1)];
                for (int i = 0; i < onPage && next < tags.Count; i++)
                {
                    int r = i / plan.Cols, c = i % plan.Cols;
                    float x = PageMargin + (plan.Cols - 1 - c) * (cell.Width + Gap), y = PageMargin + r * (cell.Height + Gap);
                    DrawTag(g, tags[next], new RectangleF(x, y, cell.Width, cell.Height), plan.Pt, fitted: true);
                    next++;
                }
                page++;
                e.HasMorePages = next < tags.Count;
            };
        }
        PrintKit.Preview(doc, "tag_printer", owner);
    }
}
