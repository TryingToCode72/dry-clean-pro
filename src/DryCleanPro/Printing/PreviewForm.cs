using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using DryCleanPro.UI;

namespace DryCleanPro.Printing;

/// <summary>
/// The print screen: the pages as paper on a soft background, page arrows and zoom on top, printer and copies on the right
/// and one clear Print button. Pages are drawn once into bitmaps, so scrolling and zooming cost nothing on a slow PC.
/// It also works with no printer installed (you can still check the pages).
/// </summary>
public sealed class PreviewForm : Form
{
    readonly PrintDocument _doc;
    readonly string _printerKey;
    readonly List<Bitmap> _pages;
    readonly PageView _view;
    readonly Label _pageLabel;
    readonly ComboBox _printer;
    readonly NumericUpDown _copies;
    readonly FlatButton _print;
    static readonly Font TitleFont = new(Theme.FontName, 15f, FontStyle.Bold);

    public PreviewForm(PrintDocument doc, string printerKey, string title)
    {
        _doc = doc;
        _printerKey = printerKey;
        Text = title + " · print";
        Font = Theme.Body;
        BackColor = Theme.Bg;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1180, 880);
        MinimumSize = new Size(820, 600);
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        _pages = RenderPages(doc, 110f);

        // ---------- right column: what, where, how many, print
        var side = new Panel { Dock = DockStyle.Right, Width = 300, BackColor = Color.White, Padding = new Padding(24, 22, 24, 20) };
        side.Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, 0, 0, side.Height); };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White };
        side.Controls.Add(flow);
        flow.Controls.Add(new Label { Text = title, Font = TitleFont, ForeColor = Theme.Text, AutoSize = true, MaximumSize = new Size(250, 0), Margin = new Padding(0, 0, 0, 2) });
        flow.Controls.Add(new Label { Text = $"{_pages.Count} {(_pages.Count == 1 ? "page" : "pages")}  ·  {PaperName(doc)}", ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 0, 0, 22) });

        flow.Controls.Add(Theme.FieldLabel("Printer"));
        _printer = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body };
        var installed = PrinterSettings.InstalledPrinters.Cast<string>().ToList();
        foreach (var p in installed) _printer.Items.Add(p);
        var saved = App.Db.Get(printerKey);
        string def = null;
        try { def = new PrinterSettings().PrinterName; } catch { }
        if (installed.Count > 0) _printer.SelectedItem = installed.Contains(saved) ? saved : installed.Contains(def) ? def : installed[0];
        var pb = Theme.Box(_printer, 252); pb.Margin = new Padding(0, 0, 0, 12);
        flow.Controls.Add(pb);

        flow.Controls.Add(Theme.FieldLabel("Copies"));
        _copies = new NumericUpDown { Minimum = 1, Maximum = 20, Value = 1, Font = Theme.Body };
        var cb = Theme.Box(_copies, 96); cb.Margin = new Padding(0, 0, 0, 24);
        flow.Controls.Add(cb);

        _print = Theme.Primary("Print", (s, e) => DoPrint());
        _print.IconName = "print"; _print.IconColor = Color.White; _print.Width = 252; _print.Height = 46; _print.Margin = new Padding(0, 0, 0, 10);
        flow.Controls.Add(_print);
        var close = Theme.Secondary("Close", (s, e) => Close()); close.Width = 252; close.Margin = new Padding(0);
        flow.Controls.Add(close);
        if (installed.Count == 0)
        {
            _print.Enabled = false; _printer.Items.Add("No printer found"); _printer.SelectedIndex = 0; _printer.Enabled = false;
            flow.Controls.Add(new Label
            {
                Text = "No printer is installed on this computer. Add one in Windows Settings (or turn on \"Microsoft Print to PDF\"), then open this again.",
                ForeColor = Theme.Warning, AutoSize = true, MaximumSize = new Size(252, 0), Margin = new Padding(0, 14, 0, 0),
            });
        }
        flow.Controls.Add(new Label { Text = "Enter prints · Esc closes · ← → change page", ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 18, 0, 0) });

        // ---------- top bar over the pages: page arrows and zoom
        var top = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.Bg, Padding = new Padding(20, 10, 20, 0) };
        var prev = Theme.Tool("left", null, (s, e) => _view.Page--, "Previous page"); prev.Location = new Point(20, 10);
        _pageLabel = new Label { AutoSize = false, Width = 120, Height = 38, Location = new Point(66, 10), TextAlign = ContentAlignment.MiddleCenter, Font = Theme.BodyBold, ForeColor = Theme.Text };
        var next = Theme.Tool("right", null, (s, e) => _view.Page++, "Next page"); next.Location = new Point(190, 10);
        var zout = Theme.Tool("zoomout", null, (s, e) => _view.Zoom /= 1.25f, "Zoom out"); zout.Location = new Point(262, 10);
        var fit = Theme.Tool(null, "Fit", (s, e) => _view.Zoom = 0); fit.Width = 64; fit.Location = new Point(306, 10);
        var zin = Theme.Tool("zoomin", null, (s, e) => _view.Zoom = (_view.Zoom == 0 ? _view.FitZoom : _view.Zoom) * 1.25f, "Zoom in"); zin.Location = new Point(374, 10);
        top.Controls.AddRange(new Control[] { prev, _pageLabel, next, zout, fit, zin });

        _view = new PageView(_pages) { Dock = DockStyle.Fill };
        _view.PageChanged += () => _pageLabel.Text = _pages.Count == 0 ? "No pages" : $"Page {_view.Page + 1} of {_pages.Count}";
        Controls.Add(_view);
        Controls.Add(top);
        Controls.Add(side);
        _pageLabel.Text = _pages.Count == 0 ? "No pages" : $"Page 1 of {_pages.Count}";
        Shown += (s, e) => { if (_print.Enabled) _print.Focus(); };
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape: Close(); return true;
            case Keys.Left: case Keys.PageUp: _view.Page--; return true;
            case Keys.Right: case Keys.PageDown: _view.Page++; return true;
            case Keys.Enter when _print.Enabled && ActiveControl is not ComboBox: DoPrint(); return true;
            case Keys.Control | Keys.P when _print.Enabled: DoPrint(); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void DoPrint()
    {
        if (_printer.SelectedItem is not string name) return;
        try
        {
            var keep = _doc.DefaultPageSettings.PaperSize;
            _doc.PrinterSettings.PrinterName = name;
            _doc.PrinterSettings.Copies = (short)_copies.Value;
            if (keep != null && keep.Kind == PaperKind.Custom) _doc.DefaultPageSettings.PaperSize = keep;
            _doc.PrintController = new StandardPrintController();
            _doc.Print();
            App.Db.Set(_printerKey, name);
            Toast.Show(Owner as Form, $"Sent to {name}");
            Close();
        }
        catch (Exception ex)
        {
            Ask.Show(this, "Could not print: " + ex.Message, "Print", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static string PaperName(PrintDocument doc)
    {
        try
        {
            var ps = doc.DefaultPageSettings.PaperSize;
            float w = ps.Width * 0.254f, h = ps.Height * 0.254f;
            if (Math.Abs(w - 210) < 3 && Math.Abs(h - 297) < 3) return "A4";
            return $"{w:0} × {h:0} mm";
        }
        catch { return "A4"; }
    }

    /// <summary>Draws every page into a bitmap. Works with or without a printer.</summary>
    internal static List<Bitmap> RenderPages(PrintDocument doc, float dpi, int maxPages = 60)
    {
        var list = new List<Bitmap>();
        int w = 827, h = 1169; // A4 in 1/100 inch
        try { var ps = doc.DefaultPageSettings.PaperSize; w = ps.Width; h = ps.Height; if (doc.DefaultPageSettings.Landscape) (w, h) = (h, w); } catch { }
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(PrintDocument).GetMethod("OnBeginPrint", flags)?.Invoke(doc, new object[] { new PrintEventArgs() });
        var onPage = typeof(PrintDocument).GetMethod("OnPrintPage", flags)!;
        for (int page = 1; page <= maxPages; page++)
        {
            var bmp = new Bitmap(Math.Max(1, (int)(w * dpi / 100)), Math.Max(1, (int)(h * dpi / 100)));
            bmp.SetResolution(dpi, dpi);
            PrintPageEventArgs args;
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                args = new PrintPageEventArgs(g, new Rectangle(40, 40, w - 80, h - 80), new Rectangle(0, 0, w, h), new PageSettings());
                onPage.Invoke(doc, new object[] { args });
            }
            list.Add(bmp);
            if (!args.HasMorePages) break;
        }
        typeof(PrintDocument).GetMethod("OnEndPrint", flags)?.Invoke(doc, new object[] { new PrintEventArgs() });
        return list;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var b in _pages) b.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>One page as paper with a soft shadow, fitted or zoomed; scrolls when larger than the window.</summary>
    sealed class PageView : Panel
    {
        readonly List<Bitmap> _pages;
        int _page;
        float _zoom; // 0 = fit
        public event Action PageChanged;
        public PageView(List<Bitmap> pages)
        {
            _pages = pages;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            AutoScroll = true;
        }
        public int Page
        {
            get => _page;
            set
            {
                int v = Math.Clamp(value, 0, Math.Max(0, _pages.Count - 1));
                if (v == _page) return;
                _page = v; AutoScrollPosition = Point.Empty; UpdateScroll(); Invalidate(); PageChanged?.Invoke();
            }
        }
        public float FitZoom
        {
            get
            {
                if (_pages.Count == 0) return 1;
                var b = _pages[_page];
                return Math.Min((ClientSize.Width - 60f) / b.Width, (ClientSize.Height - 50f) / b.Height);
            }
        }
        public float Zoom { get => _zoom; set { _zoom = value <= 0 ? 0 : Math.Clamp(value, 0.2f, 4f); UpdateScroll(); Invalidate(); } }
        float Scale => _zoom == 0 ? FitZoom : _zoom;
        void UpdateScroll()
        {
            if (_pages.Count == 0) return;
            var b = _pages[_page];
            AutoScrollMinSize = _zoom == 0 ? Size.Empty : new Size((int)(b.Width * Scale) + 60, (int)(b.Height * Scale) + 50);
        }
        protected override void OnResize(EventArgs e) { UpdateScroll(); base.OnResize(e); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if ((ModifierKeys & Keys.Control) != 0) { Zoom = Scale * (e.Delta > 0 ? 1.15f : 1 / 1.15f); return; }
            if (_zoom == 0) { Page += e.Delta > 0 ? -1 : 1; return; }
            base.OnMouseWheel(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            if (_pages.Count == 0) return;
            var b = _pages[_page];
            float s = Scale, w = b.Width * s, h = b.Height * s;
            float x = Math.Max(30, (ClientSize.Width - w) / 2) + AutoScrollPosition.X, y = Math.Max(24, (ClientSize.Height - h) / 2) + AutoScrollPosition.Y;
            var r = new RectangleF(x, y, w, h);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.Shadow(g, r, 3, 18);
            g.InterpolationMode = s < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear;
            g.DrawImage(b, r);
            using var pen = new Pen(Theme.Border);
            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
        }
    }
}
