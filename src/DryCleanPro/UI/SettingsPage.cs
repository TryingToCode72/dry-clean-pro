using System.Diagnostics;
using System.Drawing.Printing;
using System.Globalization;

namespace DryCleanPro.UI;

public class SettingsPage : Page
{
    readonly MainForm _main;
    readonly TextBox _shop;
    readonly Toggle _colorBlind;
    readonly NumericUpDown _cut, _cols, _rows, _lw, _lh, _font, _blankCredit, _blankCash, _lockAfter;
    readonly Toggle _incResp;
    readonly ComboBox _layout, _tagPrinter, _reportPrinter;
    readonly FlatButton _save;
    readonly Label _status;
    bool _loading, _dirty;
    public override string Title => "Settings";
    public override string Subtitle => "Business details, security, shortcuts, tags, printers and backups";

    static int LeftW => S(270);
    static int CardW => S(700);
    static int LabelW => S(230);

    /// <summary>One settings group: title and a short explanation on the left, a card of fields on the right.</summary>
    sealed class Group
    {
        public readonly Panel Root;
        readonly CardPanel _card;
        readonly Label _desc;
        int _y = S(10);
        public Group(string icon, string title, string desc)
        {
            Root = new Panel { Width = LeftW + CardW, BackColor = Theme.Bg, Margin = Pad(0, 0, 0, 26) };
            var badge = new IconBadge(icon) { Location = Pt(0, 4) };
            var t = Theme.Label(title, Theme.H2); t.Location = Pt(44, 8);
            _desc = Theme.Label(desc, Theme.Small, Theme.Muted); _desc.MaximumSize = new Size(LeftW - S(66), 0); _desc.Location = Pt(44, 38);
            _card = new CardPanel { Location = new Point(LeftW, 0), Width = CardW, Padding = new Padding(0) };
            Root.Controls.AddRange(new Control[] { badge, t, _desc, _card });
            Fit();
        }
        void Fit() { _card.Height = _y + S(16); Root.Height = Math.Max(_card.Height, _desc.Bottom + S(10)); }
        void Divider()
        {
            if (_y <= S(10)) return;
            _card.Controls.Add(new Panel { BackColor = Theme.GridLine, Location = new Point(S(24), _y), Size = new Size(CardW - S(54), 1) });
        }
        public void Field(string label, Control input, string hint = null)
        {
            Divider();
            int top = _y + S(14);
            var l = Theme.Label(label, Theme.Body, Theme.Text); l.Location = new Point(S(26), top + S(8));
            l.MaximumSize = new Size(LabelW - S(8), 0);
            Control host = input is TextBox or NumericUpDown or ComboBox ? Theme.Box(input, input.Width + S(20)) : input;
            int ih = input == host ? Math.Max(input.Height, input.GetPreferredSize(Size.Empty).Height) : host.Height;
            host.Location = new Point(LabelW + S(26), top + Math.Max(0, (S(36) - ih) / 2));
            _card.Controls.Add(l); _card.Controls.Add(host);
            int bottom = Math.Max(top + S(36), host.Bottom);
            if (hint != null)
            {
                var h = Theme.Label(hint, Theme.Small, Theme.Muted);
                h.MaximumSize = new Size(CardW - LabelW - S(60), 0);
                h.Location = new Point(LabelW + S(28), bottom + S(4)); _card.Controls.Add(h);
                bottom = h.Bottom;
            }
            _y = bottom + S(14);
            Fit();
        }
        public void Block(Control c)
        {
            Divider();
            c.Location = new Point(S(26), _y + S(16));
            _card.Controls.Add(c);
            _y = c.Bottom + S(16);
            Fit();
        }
    }

    /// <summary>Small icon in a soft tinted circle, next to each group title.</summary>
    sealed class IconBadge : Control
    {
        readonly string _icon;
        public IconBadge(string icon)
        {
            _icon = icon; Size = Sz(34, 34);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var c = RcF(1, 1, 31, 31);
            using (var b = Theme.Gradient(c, Color.White, Theme.AccentSoft, angle: 45f)) g.FillEllipse(b, c);
            using (var p = new Pen(Theme.AccentSoft)) g.DrawEllipse(p, c);
            Icons.Draw(g, _icon, RectangleF.Inflate(c, -S(8f), -S(8f)), Theme.Accent, 1.8f);
        }
    }

    public SettingsPage(MainForm main)
    {
        _main = main;

        // ---------- action bar: save state on the left, Save on the right
        var bar = new Panel { Dock = DockStyle.Top, Height = S(58), BackColor = Theme.Bg };
        _status = new Label { AutoSize = false, Size = Sz(360, 38), Location = Pt(0, 6), TextAlign = ContentAlignment.MiddleLeft, Font = Theme.Body, ForeColor = Theme.Muted };
        _status.Paint += (s, e) =>
        {
            // coloured dot before the text
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var b = new SolidBrush(_dirty ? Theme.Warning : Theme.Success);
            e.Graphics.FillEllipse(b, S(2), (_status.Height - S(8)) / 2, S(8), S(8));
        };
        _status.Padding = Pad(16, 0, 0, 0);
        _save = Theme.Primary("Save settings", (s, e) => Save());
        _save.IconName = "check"; _save.IconColor = Color.White; _save.Width = S(170);
        bar.Controls.Add(_status); bar.Controls.Add(_save);
        bar.Resize += (s, e) => _save.Location = new Point(Math.Min(bar.Width, LeftW + CardW + S(4)) - _save.Width - S(4), S(6));

        var scroll = new SteadyScrollPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Location = Pt(0, 4), BackColor = Theme.Bg, Padding = Pad(0, 0, 0, 20) };
        scroll.Controls.Add(stack);
        Controls.Add(scroll);
        Controls.Add(bar);

        NumericUpDown Num(decimal min, decimal max, int dec = 0) => new() { Minimum = min, Maximum = max, DecimalPlaces = dec, Width = S(90), Font = Theme.Body, TextAlign = HorizontalAlignment.Right };

        // business
        var biz = new Group("settings", "Business", "Your name on printouts and the partners' share.");
        _shop = new TextBox { Width = S(260), Font = Theme.Body };
        biz.Field("Name on printouts", _shop);
        _cut = Num(0, 100, 2);
        biz.Field("Our cut (%)", _cut, "Used for new weeks. Each week keeps its own %. Only shown in Books.");
        _incResp = new Toggle();
        var respRow = new FlowLayoutPanel { AutoSize = false, Size = Sz(380, 28), WrapContents = false, BackColor = Color.White, Margin = new Padding(0) };
        respRow.Controls.Add(_incResp);
        var respText = Theme.Label("Count it in the week totals", Theme.Body, Theme.Text); respText.Margin = Pad(8, 3, 0, 0);
        respText.Click += (s, e) => _incResp.Checked = !_incResp.Checked;
        respRow.Controls.Add(respText);
        biz.Field("אחראי panel", respRow, "Your sheets leave it out, so this is off. The אחראי always gets one suit.");
        stack.Controls.Add(biz.Root);

        // look
        var look = new Group("panel", "Look", "Colours are chosen so red-green colour-blind people can tell them apart, and figures carry ▲ ▼ ● symbols.");
        _colorBlind = new Toggle();
        var cbRow = new FlowLayoutPanel { AutoSize = false, Size = Sz(420, 28), WrapContents = false, BackColor = Color.White, Margin = new Padding(0) };
        cbRow.Controls.Add(_colorBlind);
        var cbText = Theme.Label("Stronger colour-blind colours", Theme.Body, Theme.Text); cbText.Margin = Pad(8, 3, 0, 0);
        cbText.Click += (s, e) => _colorBlind.Checked = !_colorBlind.Checked;
        cbRow.Controls.Add(cbText);
        look.Field("Colours", cbRow, "The normal colours already avoid green against red, and every coloured figure has a symbol " +
            "(▲ ok, ▼ problem, ● to check). This makes them deeper, with darker text and lines. Applies when you save.");
        look.Block(new PalettePreview(CardW - S(54)));
        stack.Controls.Add(look.Root);

        // security
        var sec = new Group("lock", "Security", "The PIN opens the app. The card info password guards Info 1-3: showing it, printing it on credit tags and exporting it.");
        sec.Field("App PIN", ActionRow(("lock", "Change PIN…", () => Security.ChangePin(FindForm())), ("lock", "Lock now", () => _main.Lock())));
        _cardBtn = Theme.Tool("lock", "Change password…", (s, e) => { Security.ChangeCardPassword(FindForm()); UpdateCardButton(); });
        sec.Field("Card info password", Wrap(_cardBtn), "Once typed, card info stays open for 5 minutes, then hides again.");
        _lockAfter = Num(0, 240);
        sec.Field("Lock after (minutes)", _lockAfter, "Locks the app when nobody uses it for this long. 0 = never.");
        stack.Controls.Add(sec.Root);

        // keyboard shortcuts
        var keys = new Group("keyboard", "Keyboard shortcuts", "Click a shortcut, then press the new keys. Backspace removes it, Esc keeps the old one. Saved straight away.");
        _keyList = new ShortcutList(CardW - S(52));
        keys.Block(_keyList);
        var keyBtns = ActionRow(("restore", "Reset to Ctrl+number", () =>
        {
            if (Ask.Show(FindForm(), "Put every shortcut back to the defaults (Ctrl+1 to Ctrl+9, Ctrl+P, Ctrl+Z, Ctrl+Y)?", "Keyboard shortcuts",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            Shortcuts.ResetAll(); _keyList.Reload(); Toast.Show(FindForm(), "Shortcuts reset");
        }));
        keys.Block(keyBtns);
        stack.Controls.Add(keys.Root);

        // tags
        var tags = new Group("tag", "Tags", "How the tags are laid out. Check a print preview after changing these.");
        _layout = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(260), Font = Theme.Body };
        _layout.Items.AddRange(new object[] { "A4, sized automatically", "A4, fixed grid (below)", "One tag per label (label printer)" });
        tags.Field("Print tags on", _layout, "Automatic: the biggest tags and text that fit, up to 30 a page; more are split evenly over pages (31 = 16 + 15).");
        _cols = Num(1, 6); _rows = Num(1, 12);
        tags.Field("Tags across (A4)", _cols);
        tags.Field("Tags down (A4)", _rows);
        _lw = Num(20, 200); _lh = Num(20, 300);
        tags.Field("Label width (mm)", _lw);
        tags.Field("Label height (mm)", _lh);
        _font = Num(6, 24);
        tags.Field("Text size (pt)", _font, "For the fixed grid and labels. Text shrinks by itself if a tag is too full.");
        stack.Controls.Add(tags.Root);

        // printers
        var pr = new Group("print", "Printers", "Which printer each kind of printout goes to. You can still change it on the print screen.");
        _tagPrinter = Printers(); _reportPrinter = Printers();
        pr.Field("Tags", _tagPrinter);
        pr.Field("Week summary and statements", _reportPrinter, "\"Windows default\" uses whatever printer Windows has as default.");
        stack.Controls.Add(pr.Root);

        // sheet
        var sheet = new Group("sheet", "Weekly sheet", "Empty lines a new week starts with, like your template.");
        _blankCredit = Num(1, 60); _blankCash = Num(1, 60);
        sheet.Field("Credit lines", _blankCredit);
        sheet.Field("Cash lines", _blankCash);
        sheet.Field("Column widths", ActionRow(("restore", "Reset column widths", () => { SheetColumns.Reset(); Toast.Show(FindForm(), "Column widths reset"); })),
            "Drag a column's edge on the sheet to change its width. It is remembered.");
        sheet.Field("Section sizes", ActionRow(("restore", "Reset section sizes", () => { Edge.Reset(); Toast.Show(FindForm(), "Section sizes reset on every page"); })),
            "Drag the edge between two sections (the sheet and אחראי, the Books lists, Customers and its card list) to resize them. " +
            "Sizes are remembered; double-click an edge to put that one back.");
        stack.Controls.Add(sheet.Root);

        // data
        var data = new Group("database", "Your data", "Everything is saved as you type, in one file on this PC. Back it up now and then.");
        var file = new PathChip(App.Db.Path, CardW - S(54));
        data.Block(file);
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(CardW - S(50), 0), BackColor = Color.White, Margin = new Padding(0) };
        FlatButton Btn(string icon, string text, Action run) { var b = Theme.Tool(icon, text, (s, e) => run()); b.Margin = Pad(0, 0, 8, 8); return b; }
        row.Controls.Add(Btn("save", "Back up now…", Backup));
        row.Controls.Add(Btn("restore", "Restore a backup…", Restore));
        row.Controls.Add(Btn("folder", "Open data folder", () => Process.Start(new ProcessStartInfo { FileName = App.DataFolder, UseShellExecute = true })));
        data.Block(row);
        var row2 = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(CardW - S(50), 0), BackColor = Color.White, Margin = new Padding(0) };
        row2.Controls.Add(Btn("export", "Export to Excel…", () => WorkbookIO.Export(FindForm())));
        row2.Controls.Add(Btn("import", "Import a workbook…", () => WorkbookIO.Import(FindForm())));
        data.Block(row2);
        stack.Controls.Add(data.Root);

        // anything changed: show "unsaved changes"
        foreach (var n in new[] { _cut, _cols, _rows, _lw, _lh, _font, _blankCredit, _blankCash, _lockAfter }) n.ValueChanged += (s, e) => Dirty();
        foreach (var c in new[] { _layout, _tagPrinter, _reportPrinter }) c.SelectedIndexChanged += (s, e) => Dirty();
        _shop.TextChanged += (s, e) => Dirty();
        _incResp.CheckedChanged += (s, e) => Dirty();
        _colorBlind.CheckedChanged += (s, e) => Dirty();
        SetDirty(false);
    }

    FlatButton _cardBtn;
    readonly ShortcutList _keyList;

    static FlowLayoutPanel Wrap(params Control[] cs)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.White, Margin = new Padding(0), Padding = new Padding(0) };
        foreach (var c in cs) { c.Margin = Pad(0, 0, 8, 0); row.Controls.Add(c); }
        row.Size = row.GetPreferredSize(Size.Empty);
        return row;
    }

    static FlowLayoutPanel ActionRow(params (string icon, string text, Action run)[] buttons) =>
        Wrap(buttons.Select(b => (Control)Theme.Tool(b.icon, b.text, (s, e) => b.run())).ToArray());

    void UpdateCardButton()
    {
        bool has = Security.HasCardPassword;
        _cardBtn.Text = has ? "Change password…" : "Set a password…";
        int tw = TextRenderer.MeasureText(_cardBtn.Text, Theme.BodyBold).Width;
        _cardBtn.Width = tw + S(18 + 8 + 30);
    }

    /// <summary>The data file's path in a soft grey box with a file icon.</summary>
    sealed class PathChip : Control
    {
        public PathChip(string path, int width)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = path; Size = new Size(width, S(44)); Font = Theme.Body; AccessibleName = "Data file " + path;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(9f)))
            using (var b = new SolidBrush(Theme.HeaderBg))
            using (var p = new Pen(Theme.GridLine)) { g.FillPath(b, path); g.DrawPath(p, path); }
            Icons.Draw(g, "file", new RectangleF(S(13f), (Height - S(20f)) / 2f, S(20f), S(20f)), Theme.Accent, 1.7f);
            TextRenderer.DrawText(g, "DATA FILE", Theme.Caption, Pt(42, 6), Theme.Muted);
            TextRenderer.DrawText(g, Text, Theme.Small, new Rectangle(S(42), S(22), Width - S(52), S(18)), Theme.Text, TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    void Dirty() { if (!_loading) SetDirty(true); }

    void SetDirty(bool dirty)
    {
        _dirty = dirty;
        _status.Text = dirty ? "Unsaved changes" : "All settings saved";
        _status.ForeColor = dirty ? Theme.Warning : Theme.Muted;
        _save.Enabled = dirty;
        _status.Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S)) { if (_dirty) Save(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    static ComboBox Printers()
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = S(240), Font = Theme.Body };
        c.Items.Add("Windows default");
        try { foreach (string p in PrinterSettings.InstalledPrinters) c.Items.Add(p); } catch { }
        c.SelectedIndex = 0;
        return c;
    }

    static void Select(ComboBox c, string name)
    {
        int i = string.IsNullOrEmpty(name) ? 0 : c.Items.IndexOf(name);
        c.SelectedIndex = i < 0 ? 0 : i;
    }

    static decimal Clamp(NumericUpDown n, decimal v) => Math.Clamp(v, n.Minimum, n.Maximum);

    public override void OnShown()
    {
        _loading = true;
        try { Load(); } finally { _loading = false; }
        SetDirty(false);
    }

    void Load()
    {
        var db = App.Db;
        _shop.Text = db.Get("shop_name");
        _cut.Value = Clamp(_cut, db.GetDecimal("cut_percent"));
        _incResp.Checked = db.GetBool("include_responsible");
        _colorBlind.Checked = db.GetBool("colorblind");
        _layout.SelectedIndex = db.Get("tag_layout") switch { "label" => 2, "grid" => 1, _ => 0 };
        _cols.Value = Clamp(_cols, db.GetDecimal("tag_columns"));
        _rows.Value = Clamp(_rows, db.GetDecimal("tag_rows"));
        _lw.Value = Clamp(_lw, db.GetDecimal("label_width_mm"));
        _lh.Value = Clamp(_lh, db.GetDecimal("label_height_mm"));
        _font.Value = Clamp(_font, db.GetDecimal("tag_font_size"));
        Select(_tagPrinter, db.Get("tag_printer"));
        Select(_reportPrinter, db.Get("report_printer"));
        _blankCredit.Value = Clamp(_blankCredit, db.GetDecimal("blank_credit_rows"));
        _blankCash.Value = Clamp(_blankCash, db.GetDecimal("blank_cash_rows"));
        _lockAfter.Value = Clamp(_lockAfter, db.GetDecimal("auto_lock_minutes"));
        UpdateCardButton();
        _keyList.Reload();
    }

    void Save()
    {
        var db = App.Db;
        string N(NumericUpDown n) => n.Value.ToString(CultureInfo.InvariantCulture);
        db.Set("shop_name", _shop.Text.Trim());
        db.Set("cut_percent", N(_cut));
        db.Set("include_responsible", _incResp.Checked ? "1" : "0");
        db.Set("tag_layout", _layout.SelectedIndex switch { 2 => "label", 1 => "grid", _ => "auto" });
        db.Set("tag_columns", N(_cols));
        db.Set("tag_rows", N(_rows));
        db.Set("label_width_mm", N(_lw));
        db.Set("label_height_mm", N(_lh));
        db.Set("tag_font_size", N(_font));
        db.Set("tag_printer", _tagPrinter.SelectedIndex <= 0 ? "" : (string)_tagPrinter.SelectedItem);
        db.Set("report_printer", _reportPrinter.SelectedIndex <= 0 ? "" : (string)_reportPrinter.SelectedItem);
        db.Set("blank_credit_rows", N(_blankCredit));
        db.Set("blank_cash_rows", N(_blankCash));
        db.Set("auto_lock_minutes", N(_lockAfter));
        Security.AutoLockMinutes = (int)_lockAfter.Value;
        bool paletteChanged = db.GetBool("colorblind") != _colorBlind.Checked;
        db.Set("colorblind", _colorBlind.Checked ? "1" : "0");
        App.Reload();
        _main.RefreshShopName();
        SetDirty(false);
        if (paletteChanged)
        {
            // every colour is picked when a window is built, so the window is built again (no PIN, nothing lost: all is saved)
            Theme.ApplyPalette(_colorBlind.Checked);
            MainForm.StartPage = "settings";
            _main.Rebuild();
            return;
        }
        Toast.Show(FindForm(), "Settings saved");
    }

    void Backup()
    {
        using var dlg = new SaveFileDialog { Filter = "Backup|*.db", FileName = $"bestclean-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.db" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        App.Db.BackupTo(dlg.FileName);
        Toast.Show(FindForm(), "Backup saved");
    }

    void Restore()
    {
        using var dlg = new OpenFileDialog { Filter = "Backup|*.db" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        if (Ask.Show(FindForm(), "Replace ALL current data with this backup?\n\nA copy of the current data is saved first, next to the data file.",
                "Restore backup", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        try
        {
            App.Db.BackupTo(Path.Combine(App.DataFolder, $"before-restore-{DateTime.Now:yyyy-MM-dd-HHmmss}.db"));
            using (var src = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={dlg.FileName};Mode=ReadOnly;Pooling=False"))
            using (var dst = App.Db.Open())
            {
                src.Open();
                src.BackupDatabase(dst);
            }
            App.Db.Invalidate();
            App.Reload();
            Ask.Show(FindForm(), "Backup restored.", "Restore", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Ask.Show(FindForm(), "Could not restore: " + ex.Message, "Restore", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}

/// <summary>
/// Settings > Keyboard shortcuts: every command with its keys drawn as key caps. Click a row (or Enter on it),
/// press the new keys and it is saved. Backspace clears it, Esc keeps the old keys.
/// </summary>
sealed class ShortcutList : Control
{
    readonly List<(string group, Shortcuts.Command cmd)> _rows = new();
    int _hover = -1, _sel = -1, _capture = -1;
    string _error;
    static int RowH => S(40);
    static int GroupH => S(30);

    public ShortcutList(int width)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        TabStop = true; Font = Theme.Body; Width = width; BackColor = Color.White;
        AccessibleName = "Keyboard shortcuts"; AccessibleRole = AccessibleRole.List;
        string last = null;
        foreach (var c in Shortcuts.All) { _rows.Add((c.Group != last ? c.Group : null, c)); last = c.Group; }
        Height = Layout().Last().Bottom + S(4);
    }

    /// <summary>Row rectangles (the group caption sits above the first row of each group).</summary>
    List<Rectangle> Layout()
    {
        var list = new List<Rectangle>();
        int y = 0;
        foreach (var (group, _) in _rows)
        {
            if (group != null) y += GroupH;
            list.Add(new Rectangle(0, y, Width, RowH));
            y += RowH;
        }
        return list;
    }

    public void Reload() { _capture = -1; _error = null; Invalidate(); }

    int RowAt(Point p) { var l = Layout(); for (int i = 0; i < l.Count; i++) if (l[i].Contains(p)) return i; return -1; }

    protected override void OnMouseMove(MouseEventArgs e) { int h = RowAt(e.Location); if (h != _hover) { _hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        int i = RowAt(e.Location);
        if (i >= 0) { _sel = i; StartCapture(i); }
        base.OnMouseDown(e);
    }
    protected override void OnLostFocus(EventArgs e) { _capture = -1; _error = null; Invalidate(); base.OnLostFocus(e); }
    protected override void OnGotFocus(EventArgs e) { if (_sel < 0) _sel = 0; Invalidate(); base.OnGotFocus(e); }

    void StartCapture(int i)
    {
        _capture = i; _error = null; Invalidate();
        AccessibilityNotifyClients(AccessibleEvents.Focus, i);
    }

    protected override bool IsInputKey(Keys keyData) => _capture >= 0 || (keyData & Keys.KeyCode) is Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!Focused) return base.ProcessCmdKey(ref msg, keyData);
        var code = keyData & Keys.KeyCode;
        if (_capture < 0)
        {
            if (keyData == Keys.Up) { _sel = Math.Max(0, _sel - 1); Invalidate(); return true; }
            if (keyData == Keys.Down) { _sel = Math.Min(_rows.Count - 1, _sel + 1); Invalidate(); return true; }
            if (keyData is Keys.Enter or Keys.Space && _sel >= 0) { StartCapture(_sel); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        // capturing: every key goes to us, nothing runs
        if (code is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin) return true;
        if (keyData == Keys.Tab || keyData == (Keys.Shift | Keys.Tab)) { _capture = -1; _error = null; Invalidate(); return base.ProcessCmdKey(ref msg, keyData); }
        var id = _rows[_capture].cmd.Id;
        if (keyData == Keys.Escape) { _capture = -1; _error = null; Invalidate(); return true; }
        if (keyData is Keys.Back or Keys.Delete)
        {
            Shortcuts.Set(id, Keys.None);
            _capture = -1; _error = null; Invalidate();
            Toast.Show(FindForm(), $"\"{Shortcuts.Name(id)}\" has no shortcut now");
            return true;
        }
        var problem = Shortcuts.Problem(id, keyData);
        if (problem != null) { _error = problem; Invalidate(); return true; }
        Shortcuts.Set(id, keyData);
        _capture = -1; _error = null; Invalidate();
        Toast.Show(FindForm(), $"{Shortcuts.Name(id)}: {Shortcuts.Text(keyData)}");
        return true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var rects = Layout();
        for (int i = 0; i < _rows.Count; i++)
        {
            var (group, cmd) = _rows[i];
            var r = rects[i];
            if (group != null)
                TextRenderer.DrawText(g, group.ToUpperInvariant(), Theme.Caption, new Rectangle(S(2), r.Top - GroupH + S(10), Width, S(18)), Theme.Muted, TextFormatFlags.NoPrefix);
            bool cap = i == _capture, hot = i == _hover || (Focused && i == _sel && _capture < 0);
            var box = new RectangleF(0.5f, r.Top + S(2) + 0.5f, Width - 1.5f, r.Height - S(4));
            if (cap || hot)
                using (var path = Theme.Rounded(box, S(8f)))
                {
                    using (var b = new SolidBrush(cap ? Theme.AccentLight : Theme.HeaderBg)) g.FillPath(b, path);
                    if (cap) using (var p = new Pen(Theme.Accent, S(1.5f))) g.DrawPath(p, path);
                    else if (Focused && i == _sel) using (var p = new Pen(Theme.Border)) g.DrawPath(p, path);
                }
            TextRenderer.DrawText(g, cmd.Name, Font, new Rectangle(S(12), r.Top, Width / 2, r.Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            int right = Width - S(12);
            if (cap)
            {
                var txt = _error ?? "Press the new keys…";
                var col = _error != null ? Theme.Danger : Theme.Accent;
                TextRenderer.DrawText(g, txt, _error != null ? Theme.Small : Theme.BodyBold, new Rectangle(Width / 2 - S(40), r.Top, right - (Width / 2 - S(40)), r.Height), col,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                continue;
            }
            var keys = Shortcuts.Get(cmd.Id);
            if (keys == Keys.None)
            {
                TextRenderer.DrawText(g, "none", Theme.Small, new Rectangle(0, r.Top, right, r.Height), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                continue;
            }
            // key caps, right-aligned: Ctrl  1
            var parts = Shortcuts.Text(keys).Split('+');
            int x = right;
            for (int k = parts.Length - 1; k >= 0; k--)
            {
                int w = Math.Max(S(26), TextRenderer.MeasureText(parts[k], Theme.Caption).Width + S(12));
                x -= w;
                var chip = new RectangleF(x + 0.5f, r.Top + (r.Height - S(24)) / 2f, w, S(22f));
                using (var path = Theme.Rounded(chip, S(5f)))
                {
                    using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
                    using (var p = new Pen(Theme.Border)) g.DrawPath(p, path);
                    using (var p = new Pen(Theme.Border, S(2f))) g.DrawLine(p, chip.X + S(4f), chip.Bottom, chip.Right - S(4f), chip.Bottom);
                }
                TextRenderer.DrawText(g, parts[k], Theme.Caption, Rectangle.Round(chip), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                x -= S(5);
            }
        }
    }
}

/// <summary>Settings > Look: the two colour sets side by side, as they show up on the pages (with their symbols in colour-blind mode).</summary>
sealed class PalettePreview : Control
{
    public PalettePreview(int width)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Size = new Size(width, S(96));
        BackColor = Color.White;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.White);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int y = 0;
        foreach (bool cb in new[] { false, true })
        {
            var sw = Theme.Swatches(cb);
            bool current = cb == Theme.ColorBlind;
            TextRenderer.DrawText(g, cb ? "Stronger" : "Normal", current ? Theme.BodyBold : Theme.Body, new Rectangle(0, y, S(170), S(40)),
                current ? Theme.Text : Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            int x = S(176);
            foreach (var (text, color, sym) in new[] { ("Paid", sw.success, "▲ "), ("Not settled", sw.warning, "● "), ("Unexplained", sw.danger, "▼ "), ("Typed price", sw.manualInk, "● ") })
            {
                var label = sym + text;
                int w = TextRenderer.MeasureText(label, Theme.BodyBold).Width + S(22);
                var r = new Rectangle(x, y + S(6), w, S(28));
                using (var p = Theme.Rounded(r, S(8f)))
                {
                    var bg = text == "Typed price" ? sw.manualBg : Theme.Mix(Color.White, color, 0.12f);
                    using var b = new SolidBrush(bg); g.FillPath(b, p);
                }
                TextRenderer.DrawText(g, label, Theme.BodyBold, r, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                x += w + S(8);
            }
            y += S(48);
        }
    }
}

