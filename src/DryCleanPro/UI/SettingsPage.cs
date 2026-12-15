using System.Diagnostics;
using System.Drawing.Printing;
using System.Globalization;

namespace DryCleanPro.UI;

public class SettingsPage : Page
{
    readonly MainForm _main;
    readonly TextBox _shop;
    readonly NumericUpDown _cut, _cols, _rows, _lw, _lh, _font, _blankCredit, _blankCash;
    readonly CheckBox _incResp;
    readonly ComboBox _layout, _tagPrinter, _reportPrinter;
    public override string Title => "Settings";
    public override string Subtitle => "Business details, backups and printing";

    public SettingsPage(MainForm main)
    {
        _main = main;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
        Controls.Add(scroll);
        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Location = new Point(0, 0), BackColor = Theme.Bg };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 540));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 540));
        scroll.Controls.Add(grid);

        CardPanel Card(string title, int height)
        {
            var c = new CardPanel { Width = 520, Height = height, Margin = new Padding(0, 0, 20, 20) };
            var t = Theme.Label(title, Theme.H2); t.Location = new Point(20, 14);
            c.Controls.Add(t);
            return c;
        }
        int y;
        void Field(CardPanel c, string label, Control input, string hint = null)
        {
            var l = Theme.Label(label, Theme.Body, Theme.Muted); l.Location = new Point(20, y + 5);
            Control host = input is TextBox or NumericUpDown or ComboBox ? Theme.Box(input, input.Width + 20) : input;
            host.Location = new Point(250, input == host ? y : y - 5);
            c.Controls.Add(l); c.Controls.Add(host);
            if (hint != null)
            {
                var h = Theme.Label(hint, Theme.Small, Theme.Muted);
                h.MaximumSize = new Size(Math.Max(120, c.Width - 270), 0); // wrap instead of running off the card
                h.Location = new Point(250, y + 30); c.Controls.Add(h); y += h.PreferredHeight + 4;
            }
            y += 40;
        }
        NumericUpDown Num(decimal min, decimal max, int dec = 0) => new() { Minimum = min, Maximum = max, DecimalPlaces = dec, Width = 90, Font = Theme.Body, TextAlign = HorizontalAlignment.Right };

        // business
        var biz = Card("Business", 250);
        y = 56;
        _shop = new TextBox { Width = 240, Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle };
        Field(biz, "Name (on printouts)", _shop);
        _cut = Num(0, 100, 2);
        Field(biz, "Our cut (%)", _cut, "Used for new weeks. Each week keeps its own %.");
        _incResp = new CheckBox { Text = "Count the אחראי line in totals", AutoSize = true, Font = Theme.Body };
        Field(biz, "אחראי line", _incResp, "Your sheets leave it out, so this is off.");
        grid.Controls.Add(biz, 0, 0);

        // tags
        var tags = Card("Tags", 380);
        y = 56;
        _layout = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240, Font = Theme.Body };
        _layout.Items.AddRange(new object[] { "A4 sheet of tags to cut out", "One tag per label (label printer)" });
        Field(tags, "Print tags on", _layout);
        _cols = Num(1, 6); _rows = Num(1, 12);
        Field(tags, "Tags across (A4)", _cols);
        Field(tags, "Tags down (A4)", _rows);
        _lw = Num(20, 200); _lh = Num(20, 300);
        Field(tags, "Label width (mm)", _lw);
        Field(tags, "Label height (mm)", _lh);
        _font = Num(6, 24);
        Field(tags, "Text size (pt)", _font, "Text shrinks automatically if a tag is too full.");
        grid.Controls.Add(tags, 1, 0);

        // printers
        var pr = Card("Printers", 200);
        y = 56;
        _tagPrinter = Printers(); _reportPrinter = Printers();
        Field(pr, "Tags", _tagPrinter);
        Field(pr, "Week summary / statements", _reportPrinter, "\"Windows default\" uses whatever printer is default.");
        grid.Controls.Add(pr, 0, 1);

        // sheet
        var sheet = Card("Weekly sheet", 200);
        y = 56;
        _blankCredit = Num(1, 60); _blankCash = Num(1, 60);
        Field(sheet, "Credit rows (at least)", _blankCredit);
        Field(sheet, "Cash rows (at least)", _blankCash, "Like the empty rows in your template.");
        grid.Controls.Add(sheet, 1, 1);

        // data
        var data = Card("Your data", 270);
        var info = Theme.Label("Everything is saved automatically, as you type, in one file:\n" + App.Db.Path, Theme.Small, Theme.Muted);
        info.Location = new Point(20, 50); info.MaximumSize = new Size(480, 0);
        data.Controls.Add(info);
        var row = new FlowLayoutPanel { Location = new Point(20, 100), Size = new Size(490, 150), BackColor = Color.White };
        row.Controls.Add(Theme.Secondary("Back up now…", (s, e) => Backup()));
        row.Controls.Add(Theme.Secondary("Restore a backup…", (s, e) => Restore()));
        row.Controls.Add(Theme.Secondary("Open data folder", (s, e) => Process.Start(new ProcessStartInfo { FileName = App.DataFolder, UseShellExecute = true })));
        row.Controls.Add(Theme.Tool("export", "Export everything…", (s, e) => WorkbookIO.Export(FindForm())));
        row.Controls.Add(Theme.Tool("import", "Import workbook…", (s, e) => WorkbookIO.Import(FindForm())));
        data.Controls.Add(row);
        grid.Controls.Add(data, 0, 2);

        var save = Theme.Primary("Save settings", (s, e) => Save());
        save.Margin = new Padding(0, 0, 0, 30);
        grid.Controls.Add(save, 1, 2);
        save.Anchor = AnchorStyles.Top | AnchorStyles.Left;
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
