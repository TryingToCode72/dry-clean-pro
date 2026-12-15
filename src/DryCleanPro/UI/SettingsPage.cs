using System.Diagnostics;
using System.Drawing.Printing;
using System.Globalization;

namespace DryCleanPro.UI;

public class SettingsPage : Page
{
    readonly MainForm _main;
    readonly TextBox _shop;
    readonly NumericUpDown _cut, _cols, _rows, _lw, _lh, _font, _blankCredit, _blankCash;
    readonly Toggle _incResp;
    readonly ComboBox _layout, _tagPrinter, _reportPrinter;
    readonly FlatButton _save;
    readonly Label _status;
    bool _loading, _dirty;
    public override string Title => "Settings";
    public override string Subtitle => "Business details, tags, printers and backups";

    const int LeftW = 270, CardW = 700, LabelW = 230;

    /// <summary>One settings group: title and a short explanation on the left, a card of fields on the right.</summary>
    sealed class Group
    {
        public readonly Panel Root;
        readonly CardPanel _card;
        readonly Label _desc;
        int _y = 10;
        public Group(string icon, string title, string desc)
        {
            Root = new Panel { Width = LeftW + CardW, BackColor = Theme.Bg, Margin = new Padding(0, 0, 0, 26) };
            var badge = new IconBadge(icon) { Location = new Point(0, 4) };
            var t = Theme.Label(title, Theme.H2); t.Location = new Point(44, 8);
            _desc = Theme.Label(desc, Theme.Small, Theme.Muted); _desc.MaximumSize = new Size(LeftW - 66, 0); _desc.Location = new Point(44, 38);
            _card = new CardPanel { Location = new Point(LeftW, 0), Width = CardW, Padding = new Padding(0) };
            Root.Controls.AddRange(new Control[] { badge, t, _desc, _card });
            Fit();
        }
        void Fit() { _card.Height = _y + 16; Root.Height = Math.Max(_card.Height, _desc.Bottom + 10); }
        void Divider()
        {
            if (_y <= 10) return;
            _card.Controls.Add(new Panel { BackColor = Theme.GridLine, Location = new Point(24, _y), Size = new Size(CardW - 54, 1) });
        }
        public void Field(string label, Control input, string hint = null)
        {
            Divider();
            int top = _y + 14;
            var l = Theme.Label(label, Theme.Body, Theme.Text); l.Location = new Point(26, top + 8);
            Control host = input is TextBox or NumericUpDown or ComboBox ? Theme.Box(input, input.Width + 20) : input;
            int ih = input == host ? input.GetPreferredSize(Size.Empty).Height : host.Height;
            host.Location = new Point(LabelW + 26, input == host ? top + Math.Max(0, (36 - ih) / 2) : top);
            _card.Controls.Add(l); _card.Controls.Add(host);
            int bottom = top + 36;
            if (hint != null)
            {
                var h = Theme.Label(hint, Theme.Small, Theme.Muted);
                h.MaximumSize = new Size(CardW - LabelW - 60, 0);
                h.Location = new Point(LabelW + 28, bottom + 4); _card.Controls.Add(h);
                bottom = h.Bottom;
            }
            _y = bottom + 14;
            Fit();
        }
        public void Block(Control c)
        {
            Divider();
            c.Location = new Point(26, _y + 16);
            _card.Controls.Add(c);
            _y = c.Bottom + 16;
            Fit();
        }
    }

    /// <summary>Small icon in a soft tinted circle, next to each group title.</summary>
    sealed class IconBadge : Control
    {
        readonly string _icon;
        public IconBadge(string icon)
        {
            _icon = icon; Size = new Size(34, 34);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var c = new RectangleF(1, 1, 31, 31);
            using (var b = Theme.Gradient(c, Color.White, Theme.AccentSoft, angle: 45f)) g.FillEllipse(b, c);
            using (var p = new Pen(Theme.AccentSoft)) g.DrawEllipse(p, c);
            Icons.Draw(g, _icon, RectangleF.Inflate(c, -8, -8), Theme.Accent, 1.8f);
        }
    }

    public SettingsPage(MainForm main)
    {
        _main = main;

        // ---------- action bar: save state on the left, Save on the right
        var bar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.Bg };
        _status = new Label { AutoSize = false, Size = new Size(360, 38), Location = new Point(0, 6), TextAlign = ContentAlignment.MiddleLeft, Font = Theme.Body, ForeColor = Theme.Muted };
        _status.Paint += (s, e) =>
        {
            // coloured dot before the text
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var b = new SolidBrush(_dirty ? Theme.Warning : Theme.Success);
            e.Graphics.FillEllipse(b, 2, 15, 8, 8);
        };
        _status.Padding = new Padding(16, 0, 0, 0);
        _save = Theme.Primary("Save settings", (s, e) => Save());
        _save.IconName = "check"; _save.IconColor = Color.White; _save.Width = 170;
        bar.Controls.Add(_status); bar.Controls.Add(_save);
        bar.Resize += (s, e) => _save.Location = new Point(Math.Min(bar.Width, LeftW + CardW + 4) - _save.Width - 4, 6);

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
        var stack = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Location = new Point(0, 4), BackColor = Theme.Bg, Padding = new Padding(0, 0, 0, 20) };
        scroll.Controls.Add(stack);
        Controls.Add(scroll);
        Controls.Add(bar);

        NumericUpDown Num(decimal min, decimal max, int dec = 0) => new() { Minimum = min, Maximum = max, DecimalPlaces = dec, Width = 90, Font = Theme.Body, TextAlign = HorizontalAlignment.Right };

        // business
        var biz = new Group("settings", "Business", "Your name on printouts and the partners' share.");
        _shop = new TextBox { Width = 260, Font = Theme.Body };
        biz.Field("Name on printouts", _shop);
        _cut = Num(0, 100, 2);
        biz.Field("Our cut (%)", _cut, "Used for new weeks. Each week keeps its own %. Only shown in Books.");
        _incResp = new Toggle();
        var respRow = new FlowLayoutPanel { AutoSize = false, Size = new Size(380, 28), WrapContents = false, BackColor = Color.White, Margin = new Padding(0) };
        respRow.Controls.Add(_incResp);
        var respText = Theme.Label("Count it in the week totals", Theme.Body, Theme.Text); respText.Margin = new Padding(8, 3, 0, 0);
        respText.Click += (s, e) => _incResp.Checked = !_incResp.Checked;
        respRow.Controls.Add(respText);
        biz.Field("אחראי line", respRow, "Your sheets leave it out, so this is off.");
        stack.Controls.Add(biz.Root);

        // tags
        var tags = new Group("tag", "Tags", "How the tags are laid out. Check a print preview after changing these.");
        _layout = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, Font = Theme.Body };
        _layout.Items.AddRange(new object[] { "A4 sheet of tags to cut out", "One tag per label (label printer)" });
        tags.Field("Print tags on", _layout);
        _cols = Num(1, 6); _rows = Num(1, 12);
        tags.Field("Tags across (A4)", _cols);
        tags.Field("Tags down (A4)", _rows);
        _lw = Num(20, 200); _lh = Num(20, 300);
        tags.Field("Label width (mm)", _lw);
        tags.Field("Label height (mm)", _lh);
        _font = Num(6, 24);
        tags.Field("Text size (pt)", _font, "Text shrinks by itself if a tag is too full.");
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
        stack.Controls.Add(sheet.Root);

        // data
        var data = new Group("database", "Your data", "Everything is saved as you type, in one file on this PC. Back it up now and then.");
        var file = new PathChip(App.Db.Path, CardW - 54);
        data.Block(file);
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(CardW - 50, 0), BackColor = Color.White, Margin = new Padding(0) };
        FlatButton Btn(string icon, string text, Action run) { var b = Theme.Tool(icon, text, (s, e) => run()); b.Margin = new Padding(0, 0, 8, 8); return b; }
        row.Controls.Add(Btn("save", "Back up now…", Backup));
        row.Controls.Add(Btn("restore", "Restore a backup…", Restore));
        row.Controls.Add(Btn("folder", "Open data folder", () => Process.Start(new ProcessStartInfo { FileName = App.DataFolder, UseShellExecute = true })));
        data.Block(row);
        var row2 = new FlowLayoutPanel { AutoSize = true, WrapContents = true, MaximumSize = new Size(CardW - 50, 0), BackColor = Color.White, Margin = new Padding(0) };
        row2.Controls.Add(Btn("export", "Export everything to Excel…", () => WorkbookIO.Export(FindForm())));
        row2.Controls.Add(Btn("import", "Import a workbook…", () => WorkbookIO.Import(FindForm())));
        data.Block(row2);
        stack.Controls.Add(data.Root);

        // anything changed: show "unsaved changes"
        foreach (var n in new[] { _cut, _cols, _rows, _lw, _lh, _font, _blankCredit, _blankCash }) n.ValueChanged += (s, e) => Dirty();
        foreach (var c in new[] { _layout, _tagPrinter, _reportPrinter }) c.SelectedIndexChanged += (s, e) => Dirty();
        _shop.TextChanged += (s, e) => Dirty();
        _incResp.CheckedChanged += (s, e) => Dirty();
        SetDirty(false);
    }

    /// <summary>The data file's path in a soft grey box with a file icon.</summary>
    sealed class PathChip : Control
    {
        public PathChip(string path, int width)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = path; Size = new Size(width, 44); Font = Theme.Body; AccessibleName = "Data file " + path;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 9))
            using (var b = new SolidBrush(Theme.HeaderBg))
            using (var p = new Pen(Theme.GridLine)) { g.FillPath(b, path); g.DrawPath(p, path); }
            Icons.Draw(g, "file", new RectangleF(13, 12, 20, 20), Theme.Accent, 1.7f);
            TextRenderer.DrawText(g, "DATA FILE", Theme.Caption, new Point(42, 6), Theme.Muted);
            TextRenderer.DrawText(g, Text, Theme.Small, new Rectangle(42, 22, Width - 52, 18), Theme.Text, TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix);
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
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Font = Theme.Body };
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
        _layout.SelectedIndex = db.Get("tag_layout") == "label" ? 1 : 0;
        _cols.Value = Clamp(_cols, db.GetDecimal("tag_columns"));
        _rows.Value = Clamp(_rows, db.GetDecimal("tag_rows"));
        _lw.Value = Clamp(_lw, db.GetDecimal("label_width_mm"));
        _lh.Value = Clamp(_lh, db.GetDecimal("label_height_mm"));
        _font.Value = Clamp(_font, db.GetDecimal("tag_font_size"));
        Select(_tagPrinter, db.Get("tag_printer"));
        Select(_reportPrinter, db.Get("report_printer"));
        _blankCredit.Value = Clamp(_blankCredit, db.GetDecimal("blank_credit_rows"));
        _blankCash.Value = Clamp(_blankCash, db.GetDecimal("blank_cash_rows"));
    }

    void Save()
    {
        var db = App.Db;
        string N(NumericUpDown n) => n.Value.ToString(CultureInfo.InvariantCulture);
        db.Set("shop_name", _shop.Text.Trim());
        db.Set("cut_percent", N(_cut));
        db.Set("include_responsible", _incResp.Checked ? "1" : "0");
        db.Set("tag_layout", _layout.SelectedIndex == 1 ? "label" : "sheet");
        db.Set("tag_columns", N(_cols));
        db.Set("tag_rows", N(_rows));
        db.Set("label_width_mm", N(_lw));
        db.Set("label_height_mm", N(_lh));
        db.Set("tag_font_size", N(_font));
        db.Set("tag_printer", _tagPrinter.SelectedIndex <= 0 ? "" : (string)_tagPrinter.SelectedItem);
        db.Set("report_printer", _reportPrinter.SelectedIndex <= 0 ? "" : (string)_reportPrinter.SelectedItem);
        db.Set("blank_credit_rows", N(_blankCredit));
        db.Set("blank_cash_rows", N(_blankCash));
        App.Reload();
        _main.RefreshShopName();
        SetDirty(false);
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
            App.Reload();
            Ask.Show(FindForm(), "Backup restored.", "Restore", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            Ask.Show(FindForm(), "Could not restore: " + ex.Message, "Restore", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
