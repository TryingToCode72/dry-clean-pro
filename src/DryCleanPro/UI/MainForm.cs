using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

public class MainForm : Form
{
    readonly Panel _content;
    readonly HeaderBar _header;
    readonly Sidebar _sidebar;
    readonly Panel _railSpace;
    readonly Dictionary<string, Page> _pages = new();
    Page _current;

    public MainForm()
    {
        Text = "Best Clean";
        Font = Theme.Body;
        BackColor = Theme.Bg;
        MinimumSize = new Size(1200, 740);
        Size = new Size(1500, 900);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        KeyPreview = true;
        DoubleBuffered = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        _sidebar = new Sidebar { Location = new Point(0, 0) };
        _sidebar.Navigate += ShowPage;
        _sidebar.Add("sheet", "sheet", "Weekly sheet", "F2");
        _sidebar.Add("customers", "customers", "Customers", "F3");
        _sidebar.Add("books", "books", "Books", "F5");
        _sidebar.Add("prices", "prices", "Price list", "");
        _sidebar.Add("settings", "settings", "Settings", "");
        // the rail's space; the menu itself floats on top and pops out over the page
        _railSpace = new Panel { Dock = DockStyle.Left, Width = Sidebar.Rail, BackColor = Theme.SidebarTop };
        _sidebar.PinnedChanged += pinned =>
        {
            App.Db.Set("menu_pinned", pinned ? "1" : "0");
            _railSpace.Width = pinned ? Sidebar.Full : Sidebar.Rail;
        };
        Resize += (s, e) => _sidebar.SetBounds(0, 0, _sidebar.Width, ClientSize.Height);

        _header = new HeaderBar { Dock = DockStyle.Top, Height = 74 };
        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        Controls.Add(_content);
        Controls.Add(_header);
        Controls.Add(_railSpace);
        Controls.Add(_sidebar);
        _railSpace.SendToBack();   // docked first, so it takes the full height and the header starts to its right
        _sidebar.TabIndex = 99;    // start typing in the sheet, not in the menu
        _sidebar.BringToFront();
        _sidebar.SetBounds(0, 0, Sidebar.Rail, ClientSize.Height);
        if (App.Db.GetBool("menu_pinned")) { _sidebar.Pinned = true; _railSpace.Width = Sidebar.Full; }

        _pages["sheet"] = new SheetPage(this);
        _pages["customers"] = new CustomersPage();
        _pages["books"] = new BooksPage(this);
        _pages["prices"] = new PricesPage();
        _pages["settings"] = new SettingsPage(this);
        foreach (var p in _pages.Values) { p.Dock = DockStyle.Fill; p.Visible = false; _content.Controls.Add(p); }

        RefreshShopName();
        Shown += (s, e) =>
        {
            _sidebar.SetBounds(0, 0, _sidebar.Width, ClientSize.Height);
            ShowPage("sheet");
            ((SheetPage)_pages["sheet"]).FocusSheet();
        };
    }

    public void RefreshShopName()
    {
        var n = App.Db.Get("shop_name");
        _sidebar.ShopName = string.IsNullOrWhiteSpace(n) ? "Best Clean" : n;
        Text = _sidebar.ShopName;
    }

    public void UpdateTitle()
    {
        if (_current == null) return;
        _header.Set(_current.Title, _current.Subtitle);
        _header.SetStats(_current.HeaderStats);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.F2: ShowPage("sheet"); return true;
            case Keys.F3: ShowPage("customers"); return true;
            case Keys.F5: ShowPage("books"); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    public void OpenWeek(long id)
    {
        ((SheetPage)_pages["sheet"]).Open(id);
        ShowPage("sheet");
    }

    void ShowPage(string key)
    {
        var page = _pages[key];
        if (_current == page) return;
        _current?.Validate();
        var old = _current;
        _current = page;
        _sidebar.Select(key);
        page.OnShown();
        _header.Set(page.Title, page.Subtitle);
        _header.SetStats(page.HeaderStats);

        // Fade the new page in over a snapshot of it: one bitmap, a handful of frames, then the real page.
        if (old == null || !Anim.Enabled || _content.Width < 10)
        {
            if (old != null) old.Visible = false;
            page.Visible = true;
            page.BringToFront();
            return;
        }
        page.Visible = true;
        page.BringToFront();
        var shot = new Bitmap(_content.Width, _content.Height);
        page.DrawToBitmap(shot, new Rectangle(0, 0, shot.Width, shot.Height));
        old.Visible = false;
        var cover = new FadeCover(shot) { Dock = DockStyle.Fill };
        _content.Controls.Add(cover);
        cover.BringToFront();
        Anim.Run(_content, 220, p => { cover.Progress = p; cover.Invalidate(); },
            () => { _content.Controls.Remove(cover); cover.Dispose(); shot.Dispose(); });
    }

    /// <summary>Draws the page snapshot sliding up a few pixels and fading in.</summary>
    sealed class FadeCover : Control
    {
        readonly Bitmap _shot;
        public float Progress;
        public FadeCover(Bitmap shot)
        {
            _shot = shot;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Bg);
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            using var ia = new System.Drawing.Imaging.ImageAttributes();
            ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix33 = Progress });
            int dy = (int)((1 - Progress) * 14);
            g.DrawImage(_shot, new Rectangle(0, dy, _shot.Width, _shot.Height), 0, 0, _shot.Width, _shot.Height, GraphicsUnit.Pixel, ia);
        }
    }
}

public record HeaderStat(string Label, string Value, Color Tone, Color? ValueColor = null);

/// <summary>Page title with a subtitle, on a faint wash, and live figures on the right.</summary>
public class HeaderBar : Control
{
    string _title = "", _sub = "";
    float _in = 1;
    public HeaderBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }
    IReadOnlyList<HeaderStat> _stats = Array.Empty<HeaderStat>();
    static readonly Font StatFont = new(Theme.FontName, 11.5f, FontStyle.Bold);
    public void SetStats(IReadOnlyList<HeaderStat> stats)
    {
        stats ??= Array.Empty<HeaderStat>();
        if (stats.SequenceEqual(_stats)) return;
        _stats = stats;
        Invalidate();
    }
    public void Set(string title, string sub)
    {
        bool changed = title != _title;
        _title = title; _sub = sub ?? "";
        if (changed) Anim.Run(this, 260, p => { _in = p; Invalidate(); });
        else Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // soft colour wash in the top-right corner
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(Width - 520, -260, 760, 420);
            using var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb(30, Theme.AccentBright), SurroundColors = new[] { Color.FromArgb(0, Theme.AccentBright) } };
            g.FillPath(pb, path);
        }
        int x = 30, dx = (int)((1 - _in) * 10);
        var titleColor = Theme.Mix(Theme.Bg, Theme.Text, _in);
        TextRenderer.DrawText(g, _title, Theme.H1, new Point(x - 4 + dx, 14), titleColor);
        var tw = TextRenderer.MeasureText(_title, Theme.H1).Width;
        // gradient underline under the title
        using (var br = Theme.Gradient(new RectangleF(x, 58, Math.Max(40, tw * 0.35f), 4), Theme.Accent, Theme.Accent2, angle: 0f))
        using (var bar = Theme.Rounded(new RectangleF(x, 58, Math.Max(40, tw * 0.35f) * _in, 4), 2))
            g.FillPath(br, bar);
        if (_sub.Length > 0)
            TextRenderer.DrawText(g, _sub, Theme.Body, new Point(x + tw + 4, 27), Theme.Mix(Theme.Bg, Theme.Muted, _in));

        // live figures on the right (e.g. the week's total): white chips with a coloured edge
        int right = Width - 24;
        for (int i = _stats.Count - 1; i >= 0; i--)
        {
            var st = _stats[i];
            int vw = TextRenderer.MeasureText(st.Value, StatFont).Width, cw = TextRenderer.MeasureText(st.Label.ToUpperInvariant(), Theme.Caption).Width;
            int w = Math.Max(vw, cw) + 30;
            var r = new RectangleF(right - w, 14, w, 48);
            if (r.X < x + tw + 260) break; // never cover the title
            Theme.Shadow(g, r, 10, 6);
            using (var p = Theme.Rounded(r, 10))
            {
                using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            using (var tb = new SolidBrush(st.Tone)) using (var tp = Theme.Rounded(new RectangleF(r.X + 8, r.Y + 12, 3, r.Height - 24), 1.5f)) g.FillPath(tb, tp);
            TextRenderer.DrawText(g, st.Label.ToUpperInvariant(), Theme.Caption, new Point((int)r.X + 17, (int)r.Y + 7), Theme.Muted);
            TextRenderer.DrawText(g, st.Value, StatFont, new Point((int)r.X + 15, (int)r.Y + 22), st.ValueColor ?? Theme.Text);
            right = (int)r.X - 10;
        }
    }
}

/// <summary>
/// Navigation as a slim icon rail that pops out to a full menu when the mouse rests on it (or it gets keyboard focus).
/// The pop-out floats over the page, so the page never re-lays out: cheap on slow PCs and the sheet keeps the full width.
/// "Keep open" pins it as a normal sidebar.
/// </summary>
public class Sidebar : Control
{
    public const int Rail = 68, Full = 244;
    record Item(string Key, string Icon, string Text, string Shortcut);
    readonly List<Item> _items = new();
    int _selected = -1, _hover = -1;
    float _indicatorY = -1, _hoverAlpha;
    string _shop = "Best Clean";
    bool _pinned, _open;
    readonly object _hoverKey = new();
    readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 140 };
    public event Action<string> Navigate;
    public event Action<bool> PinnedChanged;
    const int Top0 = 104, ItemH = 46, Gap = 4;
    static readonly Font LogoFont = new(Theme.FontName, 13f, FontStyle.Bold), KeyFont = new(Theme.FontName, 8.25f, FontStyle.Bold), ShortcutFont = new(Theme.FontName, 7.5f, FontStyle.Bold);

    public Sidebar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Default;
        TabStop = true;
        Width = Rail;
        AccessibleRole = AccessibleRole.MenuBar;
        AccessibleName = "Main menu. Up and down arrows choose a page, Enter opens it.";
        _hoverTimer.Tick += (s, e) =>
        {
            _hoverTimer.Stop();
            bool inside = ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (inside || Focused) Expand(true); else if (!_pinned) Expand(false);
        };
    }

    public bool Pinned
    {
        get => _pinned;
        set { _pinned = value; Expand(value || _open); Invalidate(); }
    }
    /// <summary>0 = rail, 1 = full menu.</summary>
    float T => Math.Clamp((Width - Rail) / (float)(Full - Rail), 0, 1);

    void Expand(bool open)
    {
        if (_pinned) open = true;
        if (open == _open && Width == (open ? Full : Rail)) return;
        _open = open;
        if (open) BringToFront();
        int from = Width, to = open ? Full : Rail;
        Anim.Run(this, 200, p => { if (!IsDisposed) Width = (int)(from + (to - from) * p); });
    }

    // keyboard: Tab into the menu, arrows to move, Enter to open
    int _focusItem = -1;
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnGotFocus(EventArgs e) { _focusItem = Math.Max(0, _selected); Expand(true); Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { _focusItem = -1; _hoverTimer.Start(); Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Down) { _focusItem = (_focusItem + 1) % _items.Count; Invalidate(); e.Handled = true; }
        else if (e.KeyCode == Keys.Up) { _focusItem = (_focusItem + _items.Count - 1) % _items.Count; Invalidate(); e.Handled = true; }
        else if (e.KeyCode is Keys.Enter or Keys.Space && _focusItem >= 0) { Navigate?.Invoke(_items[_focusItem].Key); e.Handled = true; }
        else if (e.KeyCode == Keys.Escape) { Parent?.SelectNextControl(this, true, true, true, true); e.Handled = true; }
        if (_focusItem >= 0) AccessibilityNotifyClients(AccessibleEvents.Focus, -1);
        base.OnKeyDown(e);
    }
    public string ShopName { get => _shop; set { _shop = value; Invalidate(); } }
    public void Add(string key, string icon, string text, string shortcut) => _items.Add(new Item(key, icon, text, shortcut));

    Rectangle ItemRect(int i) => new(10, Top0 + i * (ItemH + Gap), Width - 20, ItemH);
    Rectangle PinRect => new(14, Height - 44, Width - 28, 30);

    public void Select(string key)
    {
        int i = _items.FindIndex(x => x.Key == key);
        if (i < 0) return;
        _selected = i;
        float from = _indicatorY < 0 ? ItemRect(i).Y : _indicatorY, to = ItemRect(i).Y;
        Anim.Run(_items, 280, p => { _indicatorY = from + (to - from) * p; Invalidate(); });
    }

    protected override void OnMouseEnter(EventArgs e) { _hoverTimer.Stop(); _hoverTimer.Start(); base.OnMouseEnter(e); }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = -1;
        for (int i = 0; i < _items.Count; i++) if (ItemRect(i).Contains(e.Location)) h = i;
        Cursor = h >= 0 || (T > 0.9f && PinRect.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
        if (h != _hover)
        {
            _hover = h;
            Anim.Run(_hoverKey, 150, p => { _hoverAlpha = p; Invalidate(); });
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); _hoverTimer.Stop(); _hoverTimer.Start(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        for (int i = 0; i < _items.Count; i++)
            if (ItemRect(i).Contains(e.Location))
            {
                Navigate?.Invoke(_items[i].Key);
                if (!_pinned) { _open = false; Expand(false); }
            }
        if (T > 0.9f && PinRect.Contains(e.Location)) { Pinned = !_pinned; PinnedChanged?.Invoke(_pinned); }
        base.OnMouseClick(e);
    }

    static Color Fade(Color c, float t) => Theme.Mix(Theme.SidebarTop, c, Math.Clamp(t, 0, 1));

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        float t = T;
        using (var bg = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), Theme.SidebarTop, Theme.SidebarBottom, 90f)) g.FillRectangle(bg, ClientRectangle);
        // a soft mint glow near the bottom
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(-160, Height - 300, 420, 380);
            using var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb(60, Theme.Accent3), SurroundColors = new[] { Color.FromArgb(0, Theme.Accent3) } };
            g.FillPath(pb, path);
        }
        // when popped out over the page: a hairline edge so it reads as a layer
        if (!_pinned && t > 0) using (var edge = new Pen(Color.FromArgb((int)(90 * t), Theme.AccentBright))) g.DrawLine(edge, Width - 1, 0, Width - 1, Height);

        // logo
        var logo = new RectangleF(12, 22, 44, 44);
        Theme.Shadow(g, logo, 12, 30, Theme.AccentBright);
        using (var lp = Theme.Rounded(logo, 12))
        using (var lb = Theme.Gradient(logo, Theme.AccentBright, Theme.Accent, Theme.Accent3, 45f))
        {
            g.FillPath(lb, lp);
            using var hl = new LinearGradientBrush(logo, Color.FromArgb(60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            g.FillPath(hl, lp);
        }
        TextRenderer.DrawText(g, Initials(_shop), LogoFont, Rectangle.Round(logo), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (t > 0.05f)
        {
            TextRenderer.DrawText(g, _shop, LogoFont, new Rectangle(66, 22, Width - 72, 24), Fade(Color.White, t), TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, "Orders · Tags · Books", Theme.Small, new Rectangle(68, 46, Width - 74, 20), Fade(Theme.SidebarText, t), TextFormatFlags.EndEllipsis);
        }

        // hover and the sliding gradient highlight
        if (_hover >= 0 && _hover != _selected)
            using (var hp = Theme.Rounded(ItemRect(_hover), 10))
            using (var hb = new SolidBrush(Color.FromArgb((int)(40 * _hoverAlpha), 255, 255, 255))) g.FillPath(hb, hp);
        if (_selected >= 0)
        {
            var ir = ItemRect(_selected);
            var r = new RectangleF(ir.X, _indicatorY < 0 ? ir.Y : _indicatorY, ir.Width, ir.Height);
            Theme.Shadow(g, r, 10, 30, Theme.AccentBright);
            using var ip = Theme.Rounded(r, 10);
            using var ib = Theme.Gradient(r, Theme.Accent, Theme.Accent2, angle: 0f);
            g.FillPath(ib, ip);
            using var hl = new LinearGradientBrush(r, Color.FromArgb(36, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            g.FillPath(hl, ip);
        }
        if (_focusItem >= 0 && Focused)
            using (var fp = Theme.Rounded(RectangleF.Inflate(ItemRect(_focusItem), 2, 2), 12))
            using (var pen = new Pen(Theme.AccentBright, 2f)) g.DrawPath(pen, fp);
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            var r = ItemRect(i);
            bool sel = i == _selected;
            var fg = sel || i == _hover ? Color.White : Theme.SidebarText;
            Icons.Draw(g, it.Icon, new RectangleF(Rail / 2f - 10, r.Y + r.Height / 2f - 10, 20, 20), fg, 1.9f);
            if (t > 0.15f)
                TextRenderer.DrawText(g, it.Text, sel ? Theme.BodyBold : Theme.Body, new Rectangle(58, r.Y, r.Right - 58 - 40, r.Height), Fade(fg, (t - 0.15f) / 0.85f),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (it.Shortcut.Length > 0 && t > 0.6f)
            {
                var kr = new Rectangle(r.Right - 40, r.Y + 13, 28, 20);
                float a = (t - 0.6f) / 0.4f;
                using (var kp = Theme.Rounded(kr, 5))
                using (var kb = new SolidBrush(Color.FromArgb((int)((sel ? 50 : 28) * a), 255, 255, 255))) g.FillPath(kb, kp);
                TextRenderer.DrawText(g, it.Shortcut, ShortcutFont, kr, Fade(sel ? Color.White : Color.FromArgb(150, 180, 190), a),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        if (t < 0.7f) return;
        float ca = (t - 0.7f) / 0.3f;
        // keyboard help card
        var card = new RectangleF(14, Height - 250, Width - 28, 192);
        using (var cp = Theme.Rounded(card, 12))
        {
            using (var cb = new SolidBrush(Color.FromArgb((int)(18 * ca), 255, 255, 255))) g.FillPath(cb, cp);
            using (var pen = new Pen(Color.FromArgb((int)(30 * ca), 255, 255, 255))) g.DrawPath(pen, cp);
        }
        TextRenderer.DrawText(g, "SHEET KEYS", Theme.Caption, new Point((int)card.X + 14, (int)card.Y + 12), Fade(Color.FromArgb(140, 178, 190), ca));
        var keys = new[] { ("Enter", "move down"), ("Tab", "move right"), ("Del", "clear cell"), ("Ctrl+Z", "undo"), ("Ctrl+Y", "redo"), ("Ctrl+V", "paste from Excel"), ("F4", "find a customer") };
        int ky = (int)card.Y + 34;
        foreach (var (k, what) in keys)
        {
            TextRenderer.DrawText(g, k, KeyFont, new Point((int)card.X + 14, ky), Fade(Color.White, ca));
            TextRenderer.DrawText(g, what, Theme.Small, new Point((int)card.X + 74, ky), Fade(Theme.SidebarText, ca));
            ky += 21;
        }
        // pin toggle + version
        var pr = PinRect;
        using (var pp = Theme.Rounded(pr, 8))
        using (var pb = new SolidBrush(Color.FromArgb((int)((_pinned ? 40 : 16) * ca), 255, 255, 255))) g.FillPath(pb, pp);
        var box = new Rectangle(pr.X + 10, pr.Y + 8, 14, 14);
        using (var bp = Theme.Rounded(box, 4))
        {
            if (_pinned) using (var fb = new SolidBrush(Theme.AccentBright)) g.FillPath(fb, bp);
            using var bpen = new Pen(Fade(_pinned ? Theme.AccentBright : Theme.SidebarText, ca), 1.4f);
            g.DrawPath(bpen, bp);
        }
        if (_pinned) Icons.Draw(g, "check", box, Color.White, 2.2f);
        TextRenderer.DrawText(g, "Keep menu open", Theme.Small, new Rectangle(pr.X + 32, pr.Y, pr.Width - 80, pr.Height), Fade(Theme.SidebarText, ca), TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, "v" + Application.ProductVersion.Split('+')[0], Theme.Small, new Rectangle(pr.Right - 50, pr.Y, 44, pr.Height), Fade(Color.FromArgb(100, 136, 148), ca),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }

    static string Initials(string s)
    {
        var parts = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "BC" : string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }
}
