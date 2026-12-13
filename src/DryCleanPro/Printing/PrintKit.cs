using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;

namespace DryCleanPro.Printing;

/// <summary>Shared printing helpers. All layout is in millimetres.</summary>
public static class PrintKit
{
    public const string Font = "Arial"; // has Hebrew on every Windows install

    public static bool IsHebrew(string s) => !string.IsNullOrEmpty(s) && s.Any(ch => ch >= '֐' && ch <= '׿');

    public static PaperSize Paper(string name, float wMm, float hMm) =>
        new(name, (int)Math.Round(wMm / 25.4f * 100), (int)Math.Round(hMm / 25.4f * 100));

    public static void Prepare(Graphics g)
    {
        g.PageUnit = GraphicsUnit.Millimeter;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode = SmoothingMode.AntiAlias;
    }

    /// <summary>Shows the print preview, from which the user prints. Uses the printer chosen in Settings.</summary>
    public static void Preview(PrintDocument doc, string printerSettingKey, IWin32Window owner)
    {
        var printer = App.Db.Get(printerSettingKey);
        if (!string.IsNullOrWhiteSpace(printer))
        {
            var keep = doc.DefaultPageSettings.PaperSize;
            doc.PrinterSettings.PrinterName = printer;
            if (!doc.PrinterSettings.IsValid) doc.PrinterSettings = new PrinterSettings();
            if (keep != null && keep.Kind == PaperKind.Custom) doc.DefaultPageSettings.PaperSize = keep;
        }
        var renderDir = Environment.GetEnvironmentVariable("BESTCLEAN_RENDER_DIR");
        if (!string.IsNullOrEmpty(renderDir)) { RenderToPngs(doc, renderDir); return; }
        if (PrinterSettings.InstalledPrinters.Count == 0)
        {
            DryCleanPro.UI.Ask.Show(owner, "No printer is installed on this computer. Add a printer in Windows Settings (or turn on \"Microsoft Print to PDF\") and try again.",
                "Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        using var dlg = new PrintPreviewDialog
        {
            Document = doc, Width = 1100, Height = 850, StartPosition = FormStartPosition.CenterParent,
            Text = "Print preview — click the printer button (top left) to print", UseAntiAlias = true,
        };
        try { dlg.ShowDialog(owner); }
        catch (InvalidPrinterException)
        {
            DryCleanPro.UI.Ask.Show(owner, "No printer is installed. Add a printer in Windows (or \"Microsoft Print to PDF\") and try again.",
                "Print", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>Draws text in a box; Hebrew is laid out right-to-left. align: -1 left, 0 centre, 1 right.</summary>
    public static void Text(Graphics g, string s, System.Drawing.Font f, RectangleF r, int align = -1, Brush brush = null, bool wrap = false)
    {
        if (string.IsNullOrEmpty(s)) return;
        var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
        if (!wrap) fmt.FormatFlags |= StringFormatFlags.NoWrap;
        bool rtl = IsHebrew(s);
        if (rtl) fmt.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
        // with RTL, Near is the right edge
        fmt.Alignment = align switch
        {
            0 => StringAlignment.Center,
            1 => rtl ? StringAlignment.Near : StringAlignment.Far,
            _ => rtl ? StringAlignment.Far : StringAlignment.Near,
        };
        g.DrawString(s, f, brush ?? Brushes.Black, r, fmt);
    }

    /// <summary>A list of fixed-height blocks laid out down the page and split across pages.</summary>
    /// <summary>Test hook: draws every page to PNG files (200 dpi) instead of showing the preview. Used to check layouts without a printer.</summary>
    static void RenderToPngs(PrintDocument doc, string dir)
    {
        Directory.CreateDirectory(dir);
        int w = 827, h = 1169; // A4 in 1/100 inch
        try { var ps = doc.DefaultPageSettings.PaperSize; w = ps.Width; h = ps.Height; if (doc.DefaultPageSettings.Landscape) (w, h) = (h, w); } catch { }
        var begin = typeof(PrintDocument).GetMethod("OnBeginPrint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        begin?.Invoke(doc, new object[] { new PrintEventArgs() });
        var onPage = typeof(PrintDocument).GetMethod("OnPrintPage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        const float dpi = 200;
        for (int page = 1; page <= 50; page++)
        {
            using var bmp = new Bitmap((int)(w * dpi / 100), (int)(h * dpi / 100));
            bmp.SetResolution(dpi, dpi);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.White);
            var bounds = new Rectangle(0, 0, w, h);
            var args = new PrintPageEventArgs(g, new Rectangle(40, 40, w - 80, h - 80), bounds, new PageSettings());
            onPage.Invoke(doc, new object[] { args });
            bmp.Save(Path.Combine(dir, $"{doc.DocumentName}-{page}.png"));
            if (!args.HasMorePages) break;
        }
    }

    public class PagedDoc
    {
        readonly List<(float h, Action<Graphics, float, float, float> draw)> _blocks = new();
        public string FooterLeft { get; set; } = "";
        public void Add(float heightMm, Action<Graphics, float, float, float> draw) => _blocks.Add((heightMm, draw)); // (g, x, y, width)

        public PrintDocument Build(string name, bool landscape = false)
        {
            var doc = new PrintDocument { DocumentName = name };
            doc.DefaultPageSettings.Landscape = landscape;
            doc.DefaultPageSettings.Margins = new Margins(40, 40, 40, 40);
            int next = 0, page = 0;
            doc.BeginPrint += (s, e) => { next = 0; page = 0; };
            doc.PrintPage += (s, e) =>
            {
                var g = e.Graphics;
                Prepare(g);
                float pw = e.PageBounds.Width * 0.254f, ph = e.PageBounds.Height * 0.254f;
                float x = 12, y = 12, w = pw - 24, bottom = ph - 16;
                page++;
                bool first = true;
                while (next < _blocks.Count && (y + _blocks[next].h <= bottom || first))
                {
                    _blocks[next].draw(g, x, y, w);
                    y += _blocks[next].h;
                    next++;
                    first = false;
                }
                using var ff = new System.Drawing.Font(Font, 7.5f);
                g.DrawLine(Pens.Gainsboro, x, ph - 12, x + w, ph - 12);
                Text(g, FooterLeft, ff, new RectangleF(x, ph - 11.5f, w / 2, 5), -1, Brushes.Gray);
                Text(g, $"Page {page}  ·  printed {DateTime.Now:dd/MM/yyyy HH:mm}", ff, new RectangleF(x + w / 2, ph - 11.5f, w / 2, 5), 1, Brushes.Gray);
                e.HasMorePages = next < _blocks.Count;
            };
            return doc;
        }
    }

    /// <summary>Draws one table row. widths are fractions of the full width; aligns: -1/0/1 per column.</summary>
    public static void Row(Graphics g, float x, float y, float w, float h, string[] cells, float[] widths, int[] aligns,
        System.Drawing.Font f, Color? fill = null, bool topRule = false, Brush brush = null)
    {
        if (fill.HasValue) using (var b = new SolidBrush(fill.Value)) g.FillRectangle(b, x, y, w, h);
        float cx = x;
        using var pen = new Pen(Color.FromArgb(205, 210, 218), 0.15f);
        for (int i = 0; i < cells.Length && i < widths.Length; i++)
        {
            float cw = widths[i] * w;
            Text(g, cells[i], f, new RectangleF(cx + 1.2f, y, cw - 2.4f, h), aligns[i], brush);
            g.DrawLine(pen, cx, y, cx, y + h);
            cx += cw;
        }
        g.DrawLine(pen, x + w, y, x + w, y + h);
        g.DrawLine(pen, x, y + h, x + w, y + h);
        if (topRule) { using var p2 = new Pen(Color.Black, 0.3f); g.DrawLine(p2, x, y, x + w, y); }
        else g.DrawLine(pen, x, y, x + w, y);
    }
}
