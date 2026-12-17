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
    readonly Label _copiesLabel, _zoomLabel;
    readonly SummaryBox _summary;
    int _copies = 1;
    /// <summary>Pages are drawn at 110 dpi times the screen scale (sharp on high-DPI screens); 100% means real paper size.</summary>
    static readonly float RenderDpi = 110f * Dpi.Scale;
    static readonly float ScreenScale = 96f * Dpi.Scale / RenderDpi;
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
        AutoScaleMode = AutoScaleMode.None;
        var wa = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(Math.Min(S(1180), wa.Width - S(20)), Math.Min(S(880), wa.Height - S(20)));
        MinimumSize = new Size(Math.Min(S(820), wa.Width), Math.Min(S(600), wa.Height));
        ShowInTaskbar = false;
        KeyPreview = true;
        DoubleBuffered = true;
        if (UI.Brand.AppIcon != null) Icon = UI.Brand.AppIcon;

        _pages = RenderPages(doc, RenderDpi);

        string pagesText = _pages.Count == 1 ? "1 page" : $"{_pages.Count} pages";

        // ---------- right column: where, how many, what it comes to, print
        var side = new Panel { Dock = DockStyle.Right, Width = S(330), BackColor = Color.White, Padding = Pad(28, 26, 28, 20) };
        side.Paint += (s, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, 0, 0, side.Height); };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.White };
        side.Controls.Add(flow);
        int SW = S(274);

        flow.Controls.Add(new Label { Text = "PRINT TO", Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, Margin = Pad(0, 0, 0, 6) });
        _printer = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body };
        var installed = PrinterSettings.InstalledPrinters.Cast<string>().ToList();
        foreach (var p in installed) _printer.Items.Add(p);
        var saved = App.Db.Get(printerKey);
        string def = null;
        try { def = new PrinterSettings().PrinterName; } catch { }
        if (installed.Count > 0) _printer.SelectedItem = installed.Contains(saved) ? saved : installed.Contains(def) ? def : installed[0];
        var pb = Theme.Box(_printer, SW); pb.Margin = Pad(0, 0, 0, 20);
        flow.Controls.Add(pb);

        flow.Controls.Add(new Label { Text = "COPIES", Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, Margin = Pad(0, 0, 0, 6) });
        _copiesLabel = new Label { Width = S(60), Font = Theme.BodyBold, ForeColor = Theme.Text, AccessibleName = "Copies" };
        var less = Theme.Tool("minus", null, (s, e) => SetCopies(_copies - 1), "One copy less");
        var more = Theme.Tool("plus", null, (s, e) => SetCopies(_copies + 1), "One copy more");
        var stepper = new ButtonGroup(less, _copiesLabel, more) { Margin = Pad(0, 0, 0, 22) };
        flow.Controls.Add(stepper);

        _summary = new SummaryBox { Width = SW, Margin = Pad(0, 0, 0, 18) };
        flow.Controls.Add(_summary);

        _print = Theme.Primary("Print", (s, e) => DoPrint());
        _print.IconName = "print"; _print.IconColor = Color.White; _print.Width = SW; _print.Height = S(48); _print.Margin = Pad(0, 0, 0, 10);
        flow.Controls.Add(_print);
        var close = Theme.Secondary("Close", (s, e) => Close()); close.Width = SW; close.Margin = new Padding(0);
        flow.Controls.Add(close);
        if (installed.Count == 0)
        {
            _print.Enabled = false; _printer.Items.Add("No printer found"); _printer.SelectedIndex = 0; _printer.Enabled = false;
            flow.Controls.Add(new Callout("alert", "No printer is installed on this PC. Add one in Windows Settings (or turn on \"Microsoft Print to PDF\"), then open this again. You can still check the pages here.",
                Theme.Warning, SW) { Margin = Pad(0, 16, 0, 0) });
        }
        var keys = new KeyHints(SW, ("Enter", "print"), ("Esc", "close"), ("← →", "pages"), ("Ctrl+wheel", "zoom")) { Dock = DockStyle.Bottom };
        side.Controls.Add(keys);

        // ---------- top bar: what this is on the left, page arrows in the middle, zoom on the right
        var top = new Panel { Dock = DockStyle.Top, Height = S(66), BackColor = Color.White };
        top.Paint += (s, e) =>
        {
            var g = e.Graphics;
            using (var p = new Pen(Theme.Border)) g.DrawLine(p, 0, top.Height - 1, top.Width, top.Height - 1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var c = RcF(22, 15, 36, 36);
            using (var b = Theme.Gradient(c, Theme.AccentLight, Theme.AccentSoft, angle: 45f)) g.FillEllipse(b, c);
            Icons.Draw(g, "print", RectangleF.Inflate(c, -S(9f), -S(9f)), Theme.Accent, 1.8f);
            TextRenderer.DrawText(g, title, TitleFont, Pt(68, 12), Theme.Text, TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, $"{pagesText}  ·  {PaperName(doc)}", Theme.Small, Pt(70, 38), Theme.Muted, TextFormatFlags.NoPrefix);
        };
        var prev = Theme.Tool("left", null, (s, e) => _view.Page--, "Previous page");
        _pageLabel = new Label { Width = S(130), Font = Theme.BodyBold, ForeColor = Theme.Text };
        var next = Theme.Tool("right", null, (s, e) => _view.Page++, "Next page");
        var pager = new ButtonGroup(prev, _pageLabel, next);
        var zout = Theme.Tool("zoomout", null, (s, e) => _view.Zoom = _view.CurrentScale / 1.25f, "Zoom out");
        _zoomLabel = new Label { Width = S(70), Font = Theme.BodyBold, ForeColor = Theme.Text, AccessibleName = "Zoom" };
        var zin = Theme.Tool("zoomin", null, (s, e) => _view.Zoom = _view.CurrentScale * 1.25f, "Zoom in");
        var zoom = new ButtonGroup(zout, _zoomLabel, zin);
        var fit = Theme.Tool(null, "Fit page", (s, e) => _view.Zoom = 0); fit.Width = S(92); fit.Height = S(38);
        top.Controls.AddRange(new Control[] { pager, zoom, fit });
        void PlaceTop()
        {
            pager.Location = new Point((top.Width - pager.Width) / 2, S(14));
            fit.Location = new Point(top.Width - S(22) - fit.Width, S(14));
            zoom.Location = new Point(fit.Left - S(10) - zoom.Width, S(14));
            if (pager.Right > zoom.Left - S(10)) pager.Location = new Point(zoom.Left - S(16) - pager.Width, S(14));
        }
        top.Resize += (s, e) => PlaceTop();

        _view = new PageView(_pages) { Dock = DockStyle.Fill };
        _view.PageChanged += () => { _pageLabel.Text = _pages.Count == 0 ? "No pages" : $"Page {_view.Page + 1} of {_pages.Count}"; prev.Enabled = _view.Page > 0; next.Enabled = _view.Page < _pages.Count - 1; };
        _view.ZoomChanged += () => _zoomLabel.Text = $"{Math.Round(_view.CurrentScale * 100 / ScreenScale)}%";
        Controls.Add(_view);
        Controls.Add(top);
        Controls.Add(side);
        _pageLabel.Text = _pages.Count == 0 ? "No pages" : $"Page 1 of {_pages.Count}";
        prev.Enabled = false; next.Enabled = _pages.Count > 1;
        SetCopies(1);
        Shown += (s, e) => { PlaceTop(); if (_print.Enabled) _print.Focus(); else close.Focus(); _zoomLabel.Text = $"{Math.Round(_view.CurrentScale * 100 / ScreenScale)}%"; };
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

    void SetCopies(int n)
    {
        _copies = Math.Clamp(n, 1, 20);
        _copiesLabel.Text = _copies.ToString();
        int sheets = _pages.Count * _copies;
        _summary.Set(("Pages", _pages.Count.ToString()), ("Copies", _copies.ToString()), ("Total pages", sheets.ToString()));
        _print.Text = sheets == 1 ? "Print 1 page" : $"Print {sheets} pages";
    }

    void DoPrint()
    {
        if (_printer.SelectedItem is not string name) return;
        try
        {
            var keep = _doc.DefaultPageSettings.PaperSize;
            _doc.PrinterSettings.PrinterName = name;
            _doc.PrinterSettings.Copies = (short)_copies;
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

    /// <summary>A soft grey box of label / value lines (what the print comes to).</summary>
    sealed class SummaryBox : Control
    {
        (string label, string value)[] _rows = Array.Empty<(string, string)>();
        public SummaryBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        public void Set(params (string label, string value)[] rows)
        {
            _rows = rows; Height = S(16) + rows.Length * S(28); Invalidate();
            AccessibleName = string.Join(", ", rows.Select(r => r.label + " " + r.value));
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(10f)))
            using (var b = new SolidBrush(Theme.HeaderBg))
            using (var p = new Pen(Theme.GridLine)) { g.FillPath(b, path); g.DrawPath(p, path); }
            for (int i = 0; i < _rows.Length; i++)
            {
                var r = new Rectangle(S(16), S(8) + i * S(28), Width - S(32), S(28));
                bool last = i == _rows.Length - 1;
                if (last && i > 0) using (var p = new Pen(Theme.Border)) g.DrawLine(p, S(16), r.Top, Width - S(16), r.Top);
                TextRenderer.DrawText(g, _rows[i].label, last ? Theme.BodyBold : Theme.Body, r, last ? Theme.Text : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                TextRenderer.DrawText(g, _rows[i].value, Theme.BodyBold, r, Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            }
        }
    }

    /// <summary>One page as paper with a soft shadow, fitted or zoomed; scrolls when larger than the window.</summary>
    sealed class PageView : Panel
    {
        readonly List<Bitmap> _pages;
        int _page;
        float _zoom; // 0 = fit
        public event Action PageChanged, ZoomChanged;
        public float CurrentScale => Scale;
        public PageView(List<Bitmap> pages)
        {
            _pages = pages;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(234, 240, 244);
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
                return Math.Min((ClientSize.Width - S(60f)) / b.Width, (ClientSize.Height - S(50f)) / b.Height);
            }
        }
        public float Zoom { get => _zoom; set { _zoom = value <= 0 ? 0 : Math.Clamp(value, 0.2f, 4f); UpdateScroll(); Invalidate(); ZoomChanged?.Invoke(); } }
        float Scale => _zoom == 0 ? FitZoom : _zoom;
        void UpdateScroll()
        {
            if (_pages.Count == 0) return;
            var b = _pages[_page];
            AutoScrollMinSize = _zoom == 0 ? Size.Empty : new Size((int)(b.Width * Scale) + S(60), (int)(b.Height * Scale) + S(50));
        }
        protected override void OnResize(EventArgs e) { UpdateScroll(); base.OnResize(e); if (_zoom == 0) ZoomChanged?.Invoke(); }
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
            float x = Math.Max(S(30f), (ClientSize.Width - w) / 2) + AutoScrollPosition.X, y = Math.Max(S(24f), (ClientSize.Height - h) / 2) + AutoScrollPosition.Y;
            var r = new RectangleF(x, y, w, h);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.Shadow(g, r, S(3f), 18);
            g.InterpolationMode = s < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.Bilinear;
            g.DrawImage(b, r);
            using var pen = new Pen(Theme.Border);
            g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
        }
    }
}
