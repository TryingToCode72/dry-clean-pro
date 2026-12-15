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
            for (int i = 0; i < t.Summary.Count; i++) l.Add(new TagLine(t.Summary[i], i == 0 || t.Summary[i].StartsWith("Total"), 0.82f));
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

    /// <summary>Draws one tag inside rect (mm), right-aligned, shrinking the text until it fits.</summary>
    public static void DrawTag(Graphics g, Tag t, RectangleF rect, float basePt)
    {
        var lines = Lines(t);
        float pt = basePt;
        float LineH(TagLine l, float p) => l.Text.Length == 0 ? p * l.Scale * 0.3528f * 0.8f : p * l.Scale * 0.3528f * 1.45f; // pt → mm
        while (pt > 5 && lines.Sum(l => LineH(l, pt)) > rect.Height) pt -= 0.5f;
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

    public static void Print(List<Tag> tags, IWin32Window owner)
    {
        if (tags.Count == 0) return;
        var db = App.Db;
        float pt = db.GetInt("tag_font_size");
        if (pt < 5) pt = 11;
        bool labels = db.Get("tag_layout") == "label";
        var doc = new PrintDocument { DocumentName = "Tags" };
        doc.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);
        int next = 0;
        doc.BeginPrint += (s, e) => next = 0;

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
        else
        {
            int cols = Math.Max(1, db.GetInt("tag_columns")), rows = Math.Max(1, db.GetInt("tag_rows"));
            doc.PrintPage += (s, e) =>
            {
                var g = e.Graphics;
                PrintKit.Prepare(g);
                float pw = e.PageBounds.Width * 0.254f, ph = e.PageBounds.Height * 0.254f;
                float m = 8, cw = (pw - 2 * m) / cols, ch = (ph - 2 * m) / rows;
                using var cut = new Pen(Color.Silver, 0.2f) { DashPattern = new[] { 6f, 4f } };
                for (int r = 0; r < rows && next < tags.Count; r++)
                    for (int c = 0; c < cols && next < tags.Count; c++)
                    {
                        // fill right-to-left, like reading Hebrew
                        float x = m + (cols - 1 - c) * cw, y = m + r * ch;
                        g.DrawRectangle(cut, x, y, cw, ch);
                        DrawTag(g, tags[next], new RectangleF(x + 4, y + 3.5f, cw - 8, ch - 7), pt);
                        next++;
                    }
                e.HasMorePages = next < tags.Count;
            };
        }
        PrintKit.Preview(doc, "tag_printer", owner);
    }
}
