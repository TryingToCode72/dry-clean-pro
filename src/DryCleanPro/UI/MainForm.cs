namespace DryCleanPro.UI;

public class MainForm : Form
{
    readonly Panel _content;
    readonly Label _title, _shopName;
    readonly List<NavButton> _nav = new();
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
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var sidebar = new Panel { Dock = DockStyle.Left, Width = 220, BackColor = Theme.Sidebar, Padding = new Padding(12, 16, 12, 12) };
        var brand = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Theme.Sidebar };
        var logo = new Label
        {
            Text = "BC", Font = new Font(Theme.FontName, 12f, FontStyle.Bold), ForeColor = Color.White, BackColor = Theme.Accent,
            Size = new Size(40, 40), TextAlign = ContentAlignment.MiddleCenter, Location = new Point(6, 4),
        };
        _shopName = new Label { Font = new Font(Theme.FontName, 12.5f, FontStyle.Bold), ForeColor = Color.White, AutoSize = false, Size = new Size(150, 26), Location = new Point(54, 4) };
        var sub = new Label { Text = "Orders · Tags · Books", Font = Theme.Small, ForeColor = Theme.SidebarText, AutoSize = true, Location = new Point(55, 28) };
        brand.Controls.AddRange(new Control[] { logo, _shopName, sub });

        var navPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Sidebar };
        void AddNav(string key, string glyph, string text, string shortcut)
        {
            var b = new NavButton(glyph, text, shortcut) { Tag = key, Width = 196 };
            b.Click += (s, e) => ShowPage(key);
            _nav.Add(b);
            navPanel.Controls.Add(b);
        }
        AddNav("sheet", "", "Weekly sheet", "F2");
        AddNav("customers", "", "Customers", "F3");
        AddNav("books", "", "Books", "F4");
        AddNav("prices", "", "Price list", "");
        AddNav("settings", "", "Settings", "");

        var help = new Label
        {
            Dock = DockStyle.Bottom, Height = 150, ForeColor = Color.FromArgb(148, 163, 184), Font = Theme.Small,
            Text = "Sheet keys\nEnter = down, Tab = right\nDel clears, Ctrl+V pastes\nIns adds a row, Ctrl+Del deletes\nF4 looks up a customer\n\nv" + Application.ProductVersion.Split('+')[0],
        };
        sidebar.Controls.Add(navPanel);
        sidebar.Controls.Add(help);
        sidebar.Controls.Add(brand);

        var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Theme.Bg };
        _title = new Label { Font = Theme.H1, ForeColor = Theme.Text, AutoSize = true, Location = new Point(24, 16) };
        header.Controls.Add(_title);

        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
        Controls.Add(_content);
        Controls.Add(header);
        Controls.Add(sidebar);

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
        _shopName.Text = string.IsNullOrWhiteSpace(n) ? "Best Clean" : n;
        Text = _shopName.Text;
    }

    public void UpdateTitle()
    {
        if (_current != null) _title.Text = _current.Title;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.F2: ShowPage("sheet"); return true;
            case Keys.F3: ShowPage("customers"); return true;
            case Keys.F4 when _current is not SheetPage: ShowPage("books"); return true;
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
        if (_current != null && _current != page)
        {
            _current.Validate();
            _current.Visible = false;
        }
        _current = page;
        page.Visible = true;
        page.BringToFront();
        foreach (var b in _nav) b.Selected = (string)b.Tag == key;
        page.OnShown();
        _title.Text = page.Title;
    }
}

/// <summary>Sidebar navigation item.</summary>
public class NavButton : Control
{
    readonly string _glyph, _shortcut;
    bool _hover, _selected;
    public bool Selected { get => _selected; set { _selected = value; Invalidate(); } }

    public NavButton(string glyph, string text, string shortcut)
    {
        _glyph = glyph; _shortcut = shortcut; Text = text;
        Height = 44;
        Margin = new Padding(0, 0, 0, 4);
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Sidebar;
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.Sidebar);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (_selected || _hover)
        {
            using var path = Theme.Rounded(new RectangleF(0, 0, Width - 1, Height - 1), 8);
            using var b = new SolidBrush(_selected ? Theme.Accent : Theme.SidebarHover);
            g.FillPath(b, path);
        }
        var fg = _selected ? Color.White : Theme.SidebarText;
        if (Theme.HasIconFont) TextRenderer.DrawText(g, _glyph, Theme.Icon, new Rectangle(10, 0, 28, Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        TextRenderer.DrawText(g, Text, _selected ? Theme.BodyBold : Theme.Body, new Rectangle(46, 0, Width - 86, Height), fg, TextFormatFlags.VerticalCenter);
        if (!string.IsNullOrEmpty(_shortcut))
            TextRenderer.DrawText(g, _shortcut, Theme.Small, new Rectangle(Width - 42, 0, 32, Height), _selected ? Color.FromArgb(191, 219, 254) : Color.FromArgb(100, 116, 139), TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
    }
}
