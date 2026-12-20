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
    /// <summary>The page a rebuilt window opens on (e.g. Settings after the colours changed).</summary>
    public static string StartPage;
    static (Rectangle Bounds, FormWindowState State)? _keep;

    public MainForm()
    {
        Text = "Best Clean";
        Font = Theme.Body;
        BackColor = Theme.Bg;
        AutoScaleMode = AutoScaleMode.None;   // sizes are scaled by the app itself (see Dpi)
        // small enough for a 1366 x 768 laptop, or a 1920 x 1080 one at 150 % (1280 x 720 in Windows' terms)
        MinimumSize = Sz(980, 600);
        Size = Sz(1500, 900);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        if (_keep is { } k)
        {
            // rebuilt (e.g. new colours): same place and size as before
            StartPosition = FormStartPosition.Manual;
            Bounds = k.Bounds;
            WindowState = k.State;
            _keep = null;
        }
        KeyPreview = true;
        DoubleBuffered = true;
        if (Brand.AppIcon != null) Icon = Brand.AppIcon;

        _sidebar = new Sidebar { Location = new Point(0, 0) };
        _sidebar.Navigate += ShowPage;
        _sidebar.Add("sheet", "sheet", "Weekly sheet", "go.sheet");
        _sidebar.Add("customers", "customers", "Customers", "go.customers");
        _sidebar.Add("books", "books", "Books", "go.books");
        _sidebar.Add("prices", "prices", "Price list", "go.prices");
        _sidebar.Add("settings", "settings", "Settings", "go.settings");
        _sidebar.LockRequested += Lock;
        _sidebar.BooksRequested += p => BooksMenu(p);
        Shortcuts.Changed += () => _sidebar.Invalidate();
        // the rail's space; the menu itself floats on top and pops out over the page
        _railSpace = new Panel { Dock = DockStyle.Left, Width = Sidebar.Rail, BackColor = Theme.SidebarTop };
        _sidebar.PinnedChanged += pinned =>
        {
            App.Db.Set("menu_pinned", pinned ? "1" : "0");
            _railSpace.Width = pinned ? Sidebar.Full : Sidebar.Rail;
        };
        Resize += (s, e) => _sidebar.SetBounds(0, 0, _sidebar.Width, ClientSize.Height);

        _header = new HeaderBar { Dock = DockStyle.Top, Height = S(74) };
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
            var start = StartPage ?? "sheet";
            StartPage = null;
            ShowPage(start);
            if (start == "sheet") ((SheetPage)_pages["sheet"]).FocusSheet();
            else Toast.Show(this, "Settings saved, colours changed");
            Security.WatchIdle(Lock);
        };
    }

    bool _locked;
    /// <summary>Hides everything behind the PIN screen until the PIN is typed again. Card info locks too.</summary>
    public void Lock()
    {
        if (_locked || IsDisposed) return;
        _locked = true;
        Security.LockCard();
        _content.Visible = false;
        _header.Visible = false;
        try
        {
            if (!LockScreen.Run(this)) { Close(); return; }
        }
        finally { _locked = false; }
        _content.Visible = true;
        _header.Visible = true;
        Activate();
        _current?.OnShown();
    }

    public void RefreshShopName()
    {
        _sidebar.ShopName = App.ShopName;
        _sidebar.BooksName = App.BooksName;
        Text = App.WindowTitle;
    }

    /// <summary>Builds the window again (same session, no PIN), e.g. after the colours changed.</summary>
    public void Rebuild()
    {
        _current?.Validate();
        _keep = (WindowState == FormWindowState.Normal ? Bounds : RestoreBounds, WindowState == FormWindowState.Minimized ? FormWindowState.Normal : WindowState);
        Program.RebuildWindow = true;
        Close();
    }

    /// <summary>The "Other books" menu: open another set of books in its own window, or make a new one.</summary>
    public void BooksMenu(Point screen)
    {
        var items = new List<Menus.Item>();
        if (App.BooksName != null)
            items.Add(new Menus.Item("Open the main books", "books", null, () => App.OpenBooksWindow(null), Hint: "In a new window"));
        foreach (var name in App.OtherBooks().Where(n => n != App.BooksName))
            items.Add(new Menus.Item($"Open {name} books", "folder", null, () => App.OpenBooksWindow(name), Hint: "In a new window, with its own data"));
        if (items.Count > 0) items.Add(Menus.Sep);
        items.Add(new Menus.Item("New books…", "plus", null, NewBooks, Hint: "E.g. Mayfair: its own weeks, customers and totals"));
        Menus.ShowAt(this, screen, items);
    }

    void NewBooks()
    {
        var name = new TextBox { Width = S(220), Font = Theme.Body, PlaceholderText = "e.g. Mayfair", MaxLength = 40 };
        while (true)
        {
            if (!Ask.Fields(this, "New books", "Another set of books with its own weeks, customers and totals, in its own window. " +
                    "Both windows can be open at the same time. It starts with this price list, PIN and settings.", "Create and open", ("Name", name))) return;
            var n = name.Text.Trim();
            if (n.Length == 0) continue;
            if (App.OtherBooks().Any(x => x.Equals(n, StringComparison.CurrentCultureIgnoreCase)) || Directory.Exists(App.BooksFolder(n)))
            {
                if (Ask.Show(this, $"There are already books called {n}. Open them?", "New books", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    App.OpenBooksWindow(Path.GetFileName(App.BooksFolder(n)));
                return;
            }
            App.CreateBooks(n);
            App.OpenBooksWindow(Path.GetFileName(App.BooksFolder(n)));
            Toast.Show(this, $"{n} books open in a new window");
            return;
        }
    }

    public void UpdateTitle()
    {
        if (_current == null) return;
        _header.Set(_current.Title, _current.Subtitle);
        _header.SetStats(_current.HeaderStats);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // every shortcut can be changed in Settings (see Shortcuts); defaults are Ctrl+number
        var cmd = Shortcuts.Match(keyData);
        if (cmd != null)
        {
            if (cmd.StartsWith("go.")) { ShowPage(cmd[3..]); return true; }
            if (cmd == "app.lock") { Lock(); return true; }
            if (cmd.StartsWith("sheet.") && _current is not SheetPage)
            {
                if (cmd == "sheet.find") return base.ProcessCmdKey(ref msg, keyData);
                ShowPage("sheet");
            }
            if (_current != null && _current.RunCommand(cmd)) return true;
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
        var clock = System.Diagnostics.Stopwatch.StartNew();
        page.OnShown();
        _header.Set(page.Title, page.Subtitle);
        _header.SetStats(page.HeaderStats);

        // Instant: the page is already built, so it is just shown. (A fade used to snapshot the whole page first,
        // which cost more than the switch itself on a slow PC.)
        _content.SuspendLayout();
        page.Visible = true;
        page.BringToFront();
        if (old != null) old.Visible = false;
        _content.ResumeLayout();
        Perf.Log("page " + key, clock);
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
            path.AddEllipse(Width - S(520), -S(260), S(760), S(420));
            using var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb(30, Theme.AccentBright), SurroundColors = new[] { Color.FromArgb(0, Theme.AccentBright) } };
            g.FillPath(pb, path);
        }
        int x = S(30), dx = (int)((1 - _in) * S(10));
        var titleColor = Theme.Mix(Theme.Bg, Theme.Text, _in);
        TextRenderer.DrawText(g, _title, Theme.H1, new Point(x - S(4) + dx, S(14)), titleColor);
        var tw = TextRenderer.MeasureText(_title, Theme.H1).Width;
        // gradient underline under the title
        float uw = Math.Max(S(40f), tw * 0.35f);
        using (var br = Theme.Gradient(new RectangleF(x, S(58f), uw, S(4f)), Theme.Accent, Theme.Accent2, angle: 0f))
        using (var bar = Theme.Rounded(new RectangleF(x, S(58f), uw * _in, S(4f)), S(2f)))
            g.FillPath(br, bar);
        int subW = 0;
        if (_sub.Length > 0)
        {
            // the subtitle gives way to the figures on narrow screens
            int room = Width - (x + tw + S(4)) - S(24) - StatsWidth();
            subW = Math.Max(0, Math.Min(room, TextRenderer.MeasureText(_sub, Theme.Body).Width));
            if (subW > S(60))
                TextRenderer.DrawText(g, _sub, Theme.Body, new Rectangle(x + tw + S(4), S(27), subW, S(24)), Theme.Mix(Theme.Bg, Theme.Muted, _in), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        // live figures on the right (e.g. the week's total): white chips with a coloured edge
        int right = Width - S(24);
        for (int i = _stats.Count - 1; i >= 0; i--)
        {
            var st = _stats[i];
            int w = ChipWidth(st);
            var r = new RectangleF(right - w, S(14), w, S(48));
            if (r.X < x + tw + S(24)) break; // never cover the title
            Theme.Shadow(g, r, S(10f), 6);
            using (var p = Theme.Rounded(r, S(10f)))
            {
                using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
            using (var tb = new SolidBrush(st.Tone)) using (var tp = Theme.Rounded(new RectangleF(r.X + S(8), r.Y + S(12), S(3f), r.Height - S(24)), S(1.5f))) g.FillPath(tb, tp);
            TextRenderer.DrawText(g, st.Label.ToUpperInvariant(), Theme.Caption, new Point((int)r.X + S(17), (int)r.Y + S(7)), Theme.Muted);
            TextRenderer.DrawText(g, st.Value, StatFont, new Point((int)r.X + S(15), (int)r.Y + S(22)), st.ValueColor ?? Theme.Text);
            right = (int)r.X - S(10);
        }
    }
    static int ChipWidth(HeaderStat st) =>
        Math.Max(TextRenderer.MeasureText(st.Value, StatFont).Width, TextRenderer.MeasureText(st.Label.ToUpperInvariant(), Theme.Caption).Width) + S(30);
    int StatsWidth() => _stats.Sum(st => ChipWidth(st) + S(10));
}

/// <summary>
/// Navigation as a slim icon rail that pops out to a full menu when the mouse rests on it (or it gets keyboard focus).
/// The pop-out floats over the page, so the page never re-lays out: cheap on slow PCs and the sheet keeps the full width.
/// "Keep open" pins it as a normal sidebar. A lock button at the bottom hides everything behind the PIN screen.
/// </summary>
public class Sidebar : Control
{
    public static readonly int Rail = S(68), Full = S(244);
    record Item(string Key, string Icon, string Text, string Command);
    readonly List<Item> _items = new();
    int _selected = -1, _hover = -1;
    float _indicatorY = -1, _hoverAlpha;
    string _shop = "Best Clean";
    bool _pinned, _open, _lockHot, _booksHot;
    string _books;
    readonly object _hoverKey = new();
    readonly System.Windows.Forms.Timer _hoverTimer = new() { Interval = 140 };
    public event Action<string> Navigate;
    public event Action<bool> PinnedChanged;
    public event Action LockRequested;
    public event Action<Point> BooksRequested;
    static int Top0 => S(104);
    static int ItemH => S(46);
    static int Gap => S(4);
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
    /// <summary>Name of the other books this window has open (null for the main books): shown under the shop name.</summary>
    public string BooksName { get => _books; set { _books = value; Invalidate(); } }
    public void Add(string key, string icon, string text, string command) => _items.Add(new Item(key, icon, text, command));

    Rectangle ItemRect(int i) => new(S(10), Top0 + i * (ItemH + Gap), Width - S(20), ItemH);
    Rectangle PinRect => new(S(14), Height - S(44), Width - S(28), S(30));
    Rectangle LockRect => new(S(10), Height - S(96), Width - S(20), S(42));
    Rectangle BooksRect => new(S(10), Height - S(142), Width - S(20), S(42));
    RectangleF KeysCard => new(S(14), Height - S(352), Width - S(28), S(194));
    bool KeysCardFits => KeysCard.Y > ItemRect(_items.Count - 1).Bottom + S(12);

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
        bool lockHot = LockRect.Contains(e.Location), booksHot = BooksRect.Contains(e.Location);
        Cursor = h >= 0 || lockHot || booksHot || (T > 0.9f && PinRect.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
        if (lockHot != _lockHot || booksHot != _booksHot) { _lockHot = lockHot; _booksHot = booksHot; Invalidate(); }
        if (h != _hover)
        {
            _hover = h;
            Anim.Run(_hoverKey, 150, p => { _hoverAlpha = p; Invalidate(); });
        }
        base.OnMouseMove(e);
    }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; _lockHot = false; _booksHot = false; Invalidate(); _hoverTimer.Stop(); _hoverTimer.Start(); base.OnMouseLeave(e); }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        for (int i = 0; i < _items.Count; i++)
            if (ItemRect(i).Contains(e.Location))
            {
                Navigate?.Invoke(_items[i].Key);
                if (!_pinned) { _open = false; Expand(false); }
            }
        if (LockRect.Contains(e.Location)) { if (!_pinned) { _open = false; Expand(false); } LockRequested?.Invoke(); return; }
        if (BooksRect.Contains(e.Location))
        {
            var at = PointToScreen(new Point((_pinned ? Width : Rail) + S(6), BooksRect.Y));
            if (!_pinned) { _open = false; Expand(false); }
            BooksRequested?.Invoke(at);
            return;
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
            path.AddEllipse(-S(160), Height - S(300), S(420), S(380));
            using var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb(60, Theme.Accent3), SurroundColors = new[] { Color.FromArgb(0, Theme.Accent3) } };
            g.FillPath(pb, path);
        }
        // when popped out over the page: a hairline edge so it reads as a layer
        if (!_pinned && t > 0) using (var edge = new Pen(Color.FromArgb((int)(90 * t), Theme.AccentBright))) g.DrawLine(edge, Width - 1, 0, Width - 1, Height);

        // logo
        var logo = RcF(12, 22, 44, 44);
        Theme.Shadow(g, logo, S(12f), 30, Theme.AccentBright);
        Brand.DrawMark(g, RectangleF.Inflate(logo, S(2f), S(2f)));   // the tile has a small inset of its own
        if (t > 0.05f)
        {
            TextRenderer.DrawText(g, _shop, LogoFont, new Rectangle(S(66), S(22), Width - S(72), S(24)), Fade(Color.White, t), TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _books == null ? "Orders · Tags · Books" : "Other books · own data", Theme.Small, new Rectangle(S(68), S(46), Width - S(74), S(20)),
                Fade(_books == null ? Theme.SidebarText : Theme.AccentBright, t), TextFormatFlags.EndEllipsis);
        }

        // hover and the sliding gradient highlight
        if (_hover >= 0 && _hover != _selected)
            using (var hp = Theme.Rounded(ItemRect(_hover), S(10f)))
            using (var hb = new SolidBrush(Color.FromArgb((int)(40 * _hoverAlpha), 255, 255, 255))) g.FillPath(hb, hp);
        if (_selected >= 0)
        {
            var ir = ItemRect(_selected);
            var r = new RectangleF(ir.X, _indicatorY < 0 ? ir.Y : _indicatorY, ir.Width, ir.Height);
            Theme.Shadow(g, r, S(10f), 30, Theme.AccentBright);
            using var ip = Theme.Rounded(r, S(10f));
            using var ib = Theme.Gradient(r, Theme.Accent, Theme.Accent2, angle: 0f);
            g.FillPath(ib, ip);
            using var hl = new LinearGradientBrush(r, Color.FromArgb(36, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            g.FillPath(hl, ip);
        }
        if (_focusItem >= 0 && Focused)
            using (var fp = Theme.Rounded(RectangleF.Inflate(ItemRect(_focusItem), S(2f), S(2f)), S(12f)))
            using (var pen = new Pen(Theme.AccentBright, S(2f))) g.DrawPath(pen, fp);
        float ic = S(20f);
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            var r = ItemRect(i);
            bool sel = i == _selected;
            var fg = sel || i == _hover ? Color.White : Theme.SidebarText;
            Icons.Draw(g, it.Icon, new RectangleF(Rail / 2f - ic / 2, r.Y + r.Height / 2f - ic / 2, ic, ic), fg, 1.9f);
            string keys = Shortcuts.Text(it.Command);
            int kw = keys.Length == 0 ? 0 : TextRenderer.MeasureText(keys, ShortcutFont).Width + S(8);
            if (t > 0.15f)
                TextRenderer.DrawText(g, it.Text, sel ? Theme.BodyBold : Theme.Body, new Rectangle(S(58), r.Y, r.Right - S(58) - kw - S(14), r.Height), Fade(fg, (t - 0.15f) / 0.85f),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (kw > 0 && t > 0.6f)
            {
                var kr = new Rectangle(r.Right - kw - S(10), r.Y + (r.Height - S(20)) / 2, kw, S(20));
                float a = (t - 0.6f) / 0.4f;
                using (var kp = Theme.Rounded(kr, S(5f)))
                using (var kb = new SolidBrush(Color.FromArgb((int)((sel ? 50 : 28) * a), 255, 255, 255))) g.FillPath(kb, kp);
                TextRenderer.DrawText(g, keys, ShortcutFont, kr, Fade(sel ? Color.White : Color.FromArgb(150, 180, 190), a),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        // other books: always there, also on the slim rail
        var br = BooksRect;
        if (_booksHot) using (var hp = Theme.Rounded(br, S(10f))) using (var hb = new SolidBrush(Color.FromArgb(34, 255, 255, 255))) g.FillPath(hb, hp);
        var booksFg = _booksHot ? Color.White : Theme.SidebarText;
        Icons.Draw(g, "folder", new RectangleF(Rail / 2f - ic / 2, br.Y + br.Height / 2f - ic / 2, ic, ic), booksFg, 1.9f);
        if (t > 0.15f)
            TextRenderer.DrawText(g, "Other books…", Theme.Body, new Rectangle(S(58), br.Y, br.Right - S(58), br.Height), Fade(booksFg, (t - 0.15f) / 0.85f),
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // lock button: always there, also on the slim rail
        var lr = LockRect;
        if (_lockHot) using (var hp = Theme.Rounded(lr, S(10f))) using (var hb = new SolidBrush(Color.FromArgb(34, 255, 255, 255))) g.FillPath(hb, hp);
        var lockFg = _lockHot ? Color.White : Theme.SidebarText;
        Icons.Draw(g, "lock", new RectangleF(Rail / 2f - ic / 2, lr.Y + lr.Height / 2f - ic / 2, ic, ic), lockFg, 1.9f);
        if (t > 0.15f)
        {
            var lk = Shortcuts.Text("app.lock");
            TextRenderer.DrawText(g, "Lock" + (lk.Length > 0 ? "  ·  " + lk : ""), Theme.Body, new Rectangle(S(58), lr.Y, lr.Right - S(58), lr.Height), Fade(lockFg, (t - 0.15f) / 0.85f),
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        if (t < 0.7f) return;
        float ca = (t - 0.7f) / 0.3f;
        if (KeysCardFits)
        {
            // keyboard help card
            var card = KeysCard;
            using (var cp = Theme.Rounded(card, S(12f)))
            {
                using (var cb = new SolidBrush(Color.FromArgb((int)(18 * ca), 255, 255, 255))) g.FillPath(cb, cp);
                using (var pen = new Pen(Color.FromArgb((int)(30 * ca), 255, 255, 255))) g.DrawPath(pen, cp);
            }
            TextRenderer.DrawText(g, "SHEET KEYS", Theme.Caption, new Point((int)card.X + S(14), (int)card.Y + S(12)), Fade(Color.FromArgb(140, 178, 190), ca));
            var keys = new List<(string, string)> { ("Enter", "move down"), ("Tab", "move right"), ("Del", "clear cell"), ("Ctrl+D", "fill down"), ("Ctrl+V", "paste from Excel") };
            foreach (var (id, what) in new[] { ("edit.undo", "undo"), ("sheet.find", "find a customer") })
                if (Shortcuts.Text(id) is { Length: > 0 } k) keys.Add((k, what));
            int ky = (int)card.Y + S(34);
            foreach (var (k, what) in keys.Take(7))
            {
                TextRenderer.DrawText(g, k, KeyFont, new Point((int)card.X + S(14), ky), Fade(Color.White, ca), TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, what, Theme.Small, new Point((int)card.X + S(74), ky), Fade(Theme.SidebarText, ca), TextFormatFlags.NoPrefix);
                ky += S(21);
            }
        }
        // pin toggle + version
        var pr = PinRect;
        using (var pp = Theme.Rounded(pr, S(8f)))
        using (var pb = new SolidBrush(Color.FromArgb((int)((_pinned ? 40 : 16) * ca), 255, 255, 255))) g.FillPath(pb, pp);
        var box = new Rectangle(pr.X + S(10), pr.Y + S(8), S(14), S(14));
        using (var bp = Theme.Rounded(box, S(4f)))
        {
            if (_pinned) using (var fb = new SolidBrush(Theme.AccentBright)) g.FillPath(fb, bp);
            using var bpen = new Pen(Fade(_pinned ? Theme.AccentBright : Theme.SidebarText, ca), S(1.4f));
            g.DrawPath(bpen, bp);
        }
        if (_pinned) Icons.Draw(g, "check", box, Color.White, 2.2f);
        TextRenderer.DrawText(g, "Keep menu open", Theme.Small, new Rectangle(pr.X + S(32), pr.Y, pr.Width - S(80), pr.Height), Fade(Theme.SidebarText, ca), TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, "v" + Application.ProductVersion.Split('+')[0], Theme.Small, new Rectangle(pr.Right - S(50), pr.Y, S(44), pr.Height), Fade(Color.FromArgb(100, 136, 148), ca),
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }
}
