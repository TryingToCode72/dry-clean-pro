using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

public class MainForm : Form
{
    readonly Panel _content;
    readonly HeaderBar _header;
    readonly Sidebar _sidebar;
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

        _sidebar = new Sidebar { Dock = DockStyle.Left, Width = 232 };
        _sidebar.Navigate += ShowPage;
        _sidebar.Add("sheet", "", "Weekly sheet", "F2");
        _sidebar.Add("customers", "", "Customers", "F3");
        _sidebar.Add("books", "", "Books", "F5");
        _sidebar.Add("prices", "", "Price list", "");
        _sidebar.Add("settings", "", "Settings", "");

        _header = new HeaderBar { Dock = DockStyle.Top, Height = 74 };
        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        Controls.Add(_content);
        Controls.Add(_header);
        Controls.Add(_sidebar);

        _pages["sheet"] = new SheetPage(this);
        _pages["customers"] = new CustomersPage();
        _pages["books"] = new BooksPage(this);
        _pages["prices"] = new PricesPage();
        _pages["settings"] = new SettingsPage(this);
        foreach (var p in _pages.Values) { p.Dock = DockStyle.Fill; p.Visible = false; _content.Controls.Add(p); }

        RefreshShopName();
        Shown += (s, e) => ShowPage("sheet");
    }

    public void RefreshShopName()
    {
        var n = App.Db.Get("shop_name");
        _sidebar.ShopName = string.IsNullOrWhiteSpace(n) ? "Best Clean" : n;
        Text = _sidebar.ShopName;
    }

    public void UpdateTitle()
    {
        if (_current != null) _header.Set(_current.Title, _current.Subtitle);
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

/// <summary>Page title with a subtitle, on a faint indigo wash.</summary>
public class HeaderBar : Control
{
    string _title = "", _sub = "";
    float _in = 1;
    public HeaderBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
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
    }
}

/// <summary>Gradient sidebar with the logo, navigation and a highlight that slides to the chosen page.</summary>
public class Sidebar : Control
{
    record Item(string Key, string Glyph, string Text, string Shortcut);
    readonly List<Item> _items = new();
    int _selected = -1, _hover = -1;
    float _indicatorY = -1, _hoverAlpha;
    string _shop = "Best Clean";
    public event Action<string> Navigate;
    const int Top0 = 112, ItemH = 46, Gap = 4;
    static readonly Font LogoFont = new(Theme.FontName, 13f, FontStyle.Bold), KeyFont = new(Theme.FontName, 8.25f, FontStyle.Bold), ShortcutFont = new(Theme.FontName, 7.5f, FontStyle.Bold);

    public Sidebar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Cursor = Cursors.Default;
        TabStop = true;
        AccessibleRole = AccessibleRole.MenuBar;
        AccessibleName = "Main menu. Up and down arrows choose a page, Enter opens it.";
    }

    // keyboard: Tab into the menu, arrows to move, Enter to open
    int _focusItem = -1;
    protected override bool IsInputKey(Keys k) => k is Keys.Up or Keys.Down || base.IsInputKey(k);
    protected override void OnGotFocus(EventArgs e) { _focusItem = Math.Max(0, _selected); Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { _focusItem = -1; Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Down) { _focusItem = (_focusItem + 1) % _items.Count; Invalidate(); e.Handled = true; }
        else if (e.KeyCode == Keys.Up) { _focusItem = (_focusItem + _items.Count - 1) % _items.Count; Invalidate(); e.Handled = true; }
        else if (e.KeyCode is Keys.Enter or Keys.Space && _focusItem >= 0) { Navigate?.Invoke(_items[_focusItem].Key); e.Handled = true; }
        if (_focusItem >= 0) AccessibilityNotifyClients(AccessibleEvents.Focus, -1);
        base.OnKeyDown(e);
    }
    public string ShopName { get => _shop; set { _shop = value; Invalidate(); } }
    public void Add(string key, string glyph, string text, string shortcut) => _items.Add(new Item(key, glyph, text, shortcut));

    Rectangle ItemRect(int i) => new(14, Top0 + i * (ItemH + Gap), Width - 28, ItemH);

    public void Select(string key)
    {
        int i = _items.FindIndex(x => x.Key == key);
        if (i < 0) return;
        _selected = i;
        float from = _indicatorY < 0 ? ItemRect(i).Y : _indicatorY, to = ItemRect(i).Y;
        Anim.Run(this, 280, p => { _indicatorY = from + (to - from) * p; Invalidate(); });
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = -1;
        for (int i = 0; i < _items.Count; i++) if (ItemRect(i).Contains(e.Location)) h = i;
        Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
        if (h != _hover)
        {
            _hover = h;
            Anim.Run(_items, 150, p => { _hoverAlpha = p; Invalidate(); });
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        for (int i = 0; i < _items.Count; i++) if (ItemRect(i).Contains(e.Location)) Navigate?.Invoke(_items[i].Key);
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var bg = new LinearGradientBrush(ClientRectangle, Theme.SidebarTop, Theme.SidebarBottom, 90f)) g.FillRectangle(bg, ClientRectangle);
        // a soft violet glow near the bottom
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(-120, Height - 300, 420, 380);
            using var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb(60, Theme.Accent3), SurroundColors = new[] { Color.FromArgb(0, Theme.Accent3) } };
            g.FillPath(pb, path);
        }

        // logo
        var logo = new RectangleF(22, 26, 44, 44);
        Theme.Shadow(g, logo, 12, 30, Theme.AccentBright);
        using (var lp = Theme.Rounded(logo, 12))
        using (var lb = Theme.Gradient(logo, Theme.AccentBright, Theme.Accent, Theme.Accent3, 45f))
        {
            g.FillPath(lb, lp);
            using var hl = new LinearGradientBrush(logo, Color.FromArgb(60, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            g.FillPath(hl, lp);
        }
        TextRenderer.DrawText(g, Initials(_shop), LogoFont, Rectangle.Round(logo), Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, _shop, LogoFont, new Point(76, 26), Color.White);
        TextRenderer.DrawText(g, "Orders · Tags · Books", Theme.Small, new Point(78, 50), Theme.SidebarText);

        // section label
        TextRenderer.DrawText(g, "MENU", Theme.Caption, new Point(28, Top0 - 22), Color.FromArgb(110, 150, 162));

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
            var fg = sel ? Color.White : (i == _hover ? Color.White : Theme.SidebarText);
            int tx = r.X + 16;
            if (Theme.HasIconFont)
            {
                TextRenderer.DrawText(g, it.Glyph, Theme.Icon, new Rectangle(r.X + 8, r.Y, 30, r.Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                tx = r.X + 44;
            }
            TextRenderer.DrawText(g, it.Text, sel ? Theme.BodyBold : Theme.Body, new Rectangle(tx, r.Y, r.Width - (tx - r.X) - 40, r.Height), fg, TextFormatFlags.VerticalCenter);
            if (it.Shortcut.Length > 0)
            {
                var kr = new Rectangle(r.Right - 40, r.Y + 13, 28, 20);
                using (var kp = Theme.Rounded(kr, 5))
                using (var kb = new SolidBrush(sel ? Color.FromArgb(50, 255, 255, 255) : Color.FromArgb(28, 255, 255, 255))) g.FillPath(kb, kp);
                TextRenderer.DrawText(g, it.Shortcut, ShortcutFont, kr, sel ? Color.White : Color.FromArgb(150, 180, 190),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        // keyboard help card at the bottom
        var card = new RectangleF(14, Height - 196, Width - 28, 150);
        using (var cp = Theme.Rounded(card, 12))
        {
            using (var cb = new SolidBrush(Color.FromArgb(18, 255, 255, 255))) g.FillPath(cb, cp);
            using (var pen = new Pen(Color.FromArgb(30, 255, 255, 255))) g.DrawPath(pen, cp);
        }
        TextRenderer.DrawText(g, "SHEET KEYS", Theme.Caption, new Point((int)card.X + 14, (int)card.Y + 12), Color.FromArgb(140, 178, 190));
        var keys = new[] { ("Enter", "move down"), ("Tab", "move right"), ("Del", "clear cell"), ("Ctrl+V", "paste from Excel"), ("F4", "find a customer") };
        int ky = (int)card.Y + 34;
        foreach (var (k, what) in keys)
        {
            TextRenderer.DrawText(g, k, KeyFont, new Point((int)card.X + 14, ky), Color.White);
            TextRenderer.DrawText(g, what, Theme.Small, new Point((int)card.X + 74, ky), Theme.SidebarText);
            ky += 21;
        }
        TextRenderer.DrawText(g, "v" + Application.ProductVersion.Split('+')[0], Theme.Small, new Point(26, Height - 34), Color.FromArgb(100, 136, 148));
    }

    static string Initials(string s)
    {
        var parts = s.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "BC" : string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
    }
}
