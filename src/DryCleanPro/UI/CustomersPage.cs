using System.Text;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>The personal-info list (credit customers by ID), edited like a spreadsheet.</summary>
public class CustomersPage : Page
{
    readonly SheetGrid _grid;
    readonly TextBox _search;
    readonly Toggle _showInfo;
    readonly Label _count;
    readonly EmptyState _empty;
    readonly FlagsPanel _flags;
    HashSet<long> _flagged = new();
    List<Customer> _rows = new();
    public override string Title => "Customers";
    public override string Subtitle => "Everyone on file, from Personal Info Main";

    enum C { Id, En, He, Phone, P1, P2, P3, Notes }

    public CustomersPage()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = S(56), BackColor = Theme.Bg };
        var left = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Padding = Pad(0, 2, 0, 0) };
        var right = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Padding = Pad(0, 2, 0, 0) };
        _search = Theme.TextBox("Search ID, name or phone"); _search.Font = Theme.Body; _search.AccessibleName = "Search customers";
        var searchBox = Theme.Box(_search, S(320)); searchBox.IconName = "search"; searchBox.Margin = Pad(0, 1, 18, 0);
        _showInfo = new Toggle { Margin = Pad(0, 7, 8, 0), AccessibleName = "Show and edit the card info fields (needs the card password)" };
        var infoText = Theme.Label("Show card info", Theme.Body, Theme.Text); infoText.Margin = Pad(0, 12, 0, 0);
        infoText.Click += (s, e) => _showInfo.Checked = !_showInfo.Checked; infoText.Cursor = Cursors.Hand;
        left.Controls.AddRange(new Control[] { searchBox, _showInfo, infoText });
        var add = Theme.Primary("New customer", (s, e) => AddCustomer()); add.IconName = "plus"; add.IconColor = Color.White; add.Width = S(158); add.Height = S(40);
        FlatButton imp = null, exp = null;
        imp = Theme.Tool("import", "Import", (s, e) => Menus.Pop(imp, new[]
        {
            new Menus.Item("Personal Info Main.csv…", "text", null, ImportCsv),
            new Menus.Item("From a workbook (choose what)…", "table", null, () => { if (WorkbookIO.Import(FindForm())) Fill(); }),
        }), drop: true);
        exp = Theme.Tool("export", "Export", (s, e) => Menus.Pop(exp, new[]
        {
            new Menus.Item("Personal Info Main.csv…", "text", null, ExportCsv),
            new Menus.Item("Workbook (choose what)…", "table", null, () => WorkbookIO.Export(FindForm())),
        }), drop: true);
        add.Margin = Pad(0, -1, 0, 0); imp.Margin = Pad(0, 0, 8, 0); exp.Margin = Pad(0, 0, 12, 0);
        right.Controls.AddRange(new Control[] { imp, exp, add });
        bar.Controls.Add(left); bar.Controls.Add(right);

        var card = new CardPanel { Dock = DockStyle.Fill, Padding = Pad(6, 8, 7, 14) };
        _grid = new SheetGrid { Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both, FooterRows = 0 };
        void Col(string h, int w, bool fill = false)
        {
            var c = new DataGridViewTextBoxColumn { HeaderText = h, Width = S(w), SortMode = DataGridViewColumnSortMode.NotSortable };
            if (fill) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns.Add(c);
        }
        Col("ID", 70); Col("Name (English)", 200); Col("Hebrew name (on tag)", 200); Col("Phone", 130);
        Col("Info 1", 170); Col("Info 2", 110); Col("Info 3", 90); Col("Notes", 200, fill: true);
        _grid.Columns[(int)C.Id].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        _grid.Columns[(int)C.He].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        card.Controls.Add(_grid);
        _empty = new EmptyState { Dock = DockStyle.Fill, Visible = false };
        card.Controls.Add(_empty);
        _empty.BringToFront();

        _count = Theme.Label("", Theme.Small, Theme.Muted);
        _count.Dock = DockStyle.Bottom; _count.AutoSize = false; _count.Height = S(26);
        // "Card didn't go through" list on the right; the edge between it and the list can be dragged
        _flags = new FlagsPanel { Dock = DockStyle.Right, Width = S(330) };
        _flags.ShowCustomer += id => { _search.Text = id.ToString(); _grid.Focus(); };
        Controls.Add(card);
        Controls.Add(_flags);
        Controls.Add(_count);
        Controls.Add(bar);
        Edge.Attach(_flags, "customers.flags", S(330), S(250), S(520), S(10));

        _search.TextChanged += (s, e) => Fill();
        _showInfo.CheckedChanged += (s, e) =>
        {
            if (_showInfo.Checked && !Security.UnlockCard(FindForm(), "Enter the card info password to show Info 1-3."))
            {
                BeginInvoke(() => _showInfo.Checked = false);
                return;
            }
            ApplyInfoVisibility(); Fill();
        };
        Security.CardLockChanged += CardLockChanged;
        Disposed += (s, e) => Security.CardLockChanged -= CardLockChanged;
        _grid.SetCellText = SetCell;
        _grid.CellsChanged = rows => { foreach (var r in rows) Save(r); };
        _grid.CellBeginEdit += (s, e) => { if (IsInfo(e.ColumnIndex) && !_showInfo.Checked) e.Cancel = true; };
        _grid.CellEndEdit += (s, e) =>
        {
            int row = e.RowIndex;
            var text = Convert.ToString(_grid.Rows[row].Cells[e.ColumnIndex].Value) ?? "";
            if (SetCell(row, e.ColumnIndex, text)) BeginInvoke(() => Save(row)); else BeginInvoke(() => Render(row));
        };
        _grid.CellMouseDown += (s, e) =>
        {
            if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.ColumnIndex >= 0 && !_grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Selected)
                _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        };
        _grid.MouseUp += (s, e) =>
        {
            if (e.Button != MouseButtons.Right || _grid.CurrentCell == null) return;
            int r = _grid.CurrentCell.RowIndex;
            if (r < 0 || r >= _rows.Count) return;
            var cust = _rows[r];
            Menus.ShowAt(_grid, Cursor.Position, new[]
            {
                new Menus.Item("Card didn't go through…", "alert", null, () => CardFlagUi.Add(FindForm(), cust.Id)),
                new Menus.Item("", Separator: true),
                new Menus.Item("Delete customer", "trash", "Ctrl+Del", DeleteSelected, Danger: true),
            });
        };
        _grid.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete && e.Control) { DeleteSelected(); e.Handled = true; } };
        _grid.CellPainting += PaintFlag;
        App.DataChanged += FlagsChanged;
        Disposed += (s, e) => App.DataChanged -= FlagsChanged;
        ApplyInfoVisibility();
    }

    // hide the card info again when the password window runs out or the app locks
    void CardLockChanged()
    {
        if (IsDisposed || Security.CardUnlocked || !_showInfo.Checked) return;
        if (_grid.IsCurrentCellInEditMode) _grid.CancelEdit();
        _showInfo.Checked = false;
    }

    static bool IsInfo(int col) => col is (int)C.P1 or (int)C.P2 or (int)C.P3;

    void ApplyInfoVisibility()
    {
        foreach (var c in new[] { C.P1, C.P2, C.P3 })
            _grid.Columns[(int)c].DefaultCellStyle.ForeColor = _showInfo.Checked ? Theme.Text : Theme.Muted;
    }

    public override void OnShown() => Fill();

    void FlagsChanged()
    {
        if (IsDisposed) return;
        var now = App.CardFlags.Where(f => f.Open).Select(f => f.CustomerId).ToHashSet();
        if (!now.SetEquals(_flagged)) { _flagged = now; _grid.Invalidate(); }
    }

    // a flagged customer gets a "● card" tag at the end of the name: words and a symbol, not just a colour
    void PaintFlag(object sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _rows.Count || e.ColumnIndex != (int)C.En || !_flagged.Contains(_rows[e.RowIndex].Id)) return;
        e.Paint(e.CellBounds, DataGridViewPaintParts.All);
        var g = e.Graphics;
        const string tag = "● card";
        var sz = TextRenderer.MeasureText(tag, Theme.Caption);
        var r = new Rectangle(e.CellBounds.Right - sz.Width - S(16), e.CellBounds.Y + (e.CellBounds.Height - S(20)) / 2, sz.Width + S(10), S(20));
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var p = Theme.Rounded(r, S(10f)))
        using (var b = new SolidBrush(Theme.Mix(Theme.Danger, Color.White, 0.86f))) g.FillPath(b, p);
        TextRenderer.DrawText(g, tag, Theme.Caption, r, Theme.Danger, TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        e.Handled = true;
    }

    void Fill()
    {
        _flagged = App.CardFlags.Where(f => f.Open).Select(f => f.CustomerId).ToHashSet();
        var q = _search.Text.Trim().ToLowerInvariant();
        _rows = App.Customers.Values.OrderBy(c => c.Id)
            .Where(c => q.Length == 0 || c.Id.ToString() == q || (c.NameEn ?? "").ToLowerInvariant().Contains(q) || (c.NameHe ?? "").Contains(q) || (c.Phone ?? "").Contains(q))
            .Select(Clone).ToList();
        _grid.Rows.Clear();
        if (_rows.Count > 0) _grid.Rows.Add(_rows.Count);
        for (int i = 0; i < _rows.Count; i++) Render(i);
        bool none = _rows.Count == 0;
        _empty.Visible = none;
        _grid.Visible = !none;
        if (none)
            _empty.Set("customers", App.Customers.Count == 0 ? "No customers yet" : $"No customer matches \"{_search.Text.Trim()}\"",
                App.Customers.Count == 0 ? "Add one with + New customer, or bring in Personal Info Main.csv or your workbook with Import." : "Try part of the name, the Hebrew name, the phone or the ID.");
        _count.Text = $"{App.Customers.Count} {(App.Customers.Count == 1 ? "customer" : "customers")}  ·  the ID is the number you type in the ID/Phone column of a Credit row  ·  Ctrl+Del deletes a customer";
    }

    static Customer Clone(Customer c) => new()
    {
        Id = c.Id, NameEn = c.NameEn, NameHe = c.NameHe, Phone = c.Phone, Pay1 = c.Pay1, Pay2 = c.Pay2, Pay3 = c.Pay3, Notes = c.Notes,
    };

    static string Mask(string s) => string.IsNullOrEmpty(s) ? "" : s.Length <= 4 ? "••••" : "••••" + s[^4..];

    void Render(int i)
    {
        if (i < 0 || i >= _rows.Count) return;
        var c = _rows[i];
        var cells = _grid.Rows[i].Cells;
        bool show = _showInfo.Checked;
        cells[(int)C.Id].Value = c.Id.ToString();
        cells[(int)C.En].Value = c.NameEn;
        cells[(int)C.He].Value = c.NameHe;
        cells[(int)C.Phone].Value = c.Phone;
        cells[(int)C.P1].Value = show ? c.Pay1 : Mask(c.Pay1);
        cells[(int)C.P2].Value = show ? c.Pay2 : Mask(c.Pay2);
        cells[(int)C.P3].Value = show ? c.Pay3 : Mask(c.Pay3);
        cells[(int)C.Notes].Value = c.Notes;
    }

    readonly Dictionary<int, long> _pendingOldId = new();

    bool SetCell(int row, int col, string text)
    {
        if (row < 0 || row >= _rows.Count) return false;
        if (IsInfo(col) && !_showInfo.Checked) return false;
        var c = _rows[row];
        text = (text ?? "").Trim();
        switch ((C)col)
        {
            case C.Id:
                if (!long.TryParse(text, out var id) || id <= 0)
                {
                    Toast.Show(FindForm(), "The ID must be a whole number", error: true);
                    return false;
                }
                if (id == c.Id) return false;
                if (App.Db.CustomerExists(id))
                {
                    Toast.Show(FindForm(), $"ID {id} is already used by {App.Customers.GetValueOrDefault(id)?.NameEn}", error: true);
                    return false;
                }
                if (!_pendingOldId.ContainsKey(row)) _pendingOldId[row] = c.Id;
                c.Id = id;
                return true;
            case C.En: if (c.NameEn == text) return false; c.NameEn = text; return true;
            case C.He: if (c.NameHe == text) return false; c.NameHe = text; return true;
            case C.Phone: if (c.Phone == text) return false; c.Phone = text; return true;
            case C.P1: if (c.Pay1 == text) return false; c.Pay1 = text; return true;
            case C.P2: if (c.Pay2 == text) return false; c.Pay2 = text; return true;
            case C.P3: if (c.Pay3 == text) return false; c.Pay3 = text; return true;
            case C.Notes: if (c.Notes == text) return false; c.Notes = text; return true;
        }
        return false;
    }

    void Save(int row)
    {
        if (row < 0 || row >= _rows.Count) return;
        var c = _rows[row];
        long? old = _pendingOldId.TryGetValue(row, out var o) ? o : null;
        _pendingOldId.Remove(row);
        App.Db.SaveCustomer(c, old);
        Render(row);
        App.Reload();
    }

    void AddCustomer()
    {
        var c = new Customer { Id = App.Db.NextCustomerId() };
        App.Db.SaveCustomer(c);
        App.Reload();
        _search.Text = "";
        Fill();
        int i = _rows.FindIndex(x => x.Id == c.Id);
        if (i >= 0) { _grid.Focus(); _grid.CurrentCell = _grid.Rows[i].Cells[(int)C.En]; _grid.BeginEdit(true); }
    }

    void DeleteSelected()
    {
        if (_grid.CurrentCell == null || _grid.CurrentCell.RowIndex >= _rows.Count) return;
        var c = _rows[_grid.CurrentCell.RowIndex];
        if (Ask.Show(FindForm(), $"Delete customer {c.Id} ({c.NameEn})?\n\nPast weeks keep the ID, but their tags would no longer find this customer.",
                "Delete customer", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        App.Db.DeleteCustomer(c.Id);
        App.Reload();
        Fill();
    }

    /// <summary>Personal Info Main.csv: line N is customer ID N; columns English name, info 1-3, phone, Hebrew name (as v3.py reads it).</summary>
    void ImportCsv()
    {
        using var dlg = new OpenFileDialog { Filter = "CSV file|*.csv|All files|*.*", Title = "Choose Personal Info Main.csv" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        var lines = File.ReadAllLines(dlg.FileName, Encoding.UTF8);
        var incoming = new List<Customer>();
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimStart('﻿');
            if (string.IsNullOrWhiteSpace(line.Replace(",", ""))) continue;
            var p = Parse.CsvLine(line);
            string Get(int k) => k < p.Count ? p[k].Trim() : "";
            incoming.Add(new Customer
            {
                Id = i + 1, NameEn = Get(0), Pay1 = Get(1), Pay2 = Get(2), Pay3 = Get(3), Phone = Get(4), NameHe = Get(5),
                Notes = string.Join(", ", p.Skip(6).Select(x => x.Trim()).Where(x => x.Length > 0)),
            });
        }
        if (incoming.Count == 0) { Ask.Show(FindForm(), "No rows found in that file.", "Import", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        int clash = incoming.Count(c => App.Customers.ContainsKey(c.Id));
        var msg = $"Found {incoming.Count} customers (line number = ID).\n\nColumns read as: English name, Info 1, Info 2, Info 3, Phone, Hebrew name.\n" +
                  $"First line: ID {incoming[0].Id}, {incoming[0].NameEn} / {incoming[0].NameHe}, phone {incoming[0].Phone}.";
        bool overwrite = true;
        if (clash > 0)
        {
            var r = Ask.Show(FindForm(), msg + $"\n\n{clash} of these IDs are already in the app.\n\nYes = replace them with the file\nNo = keep the ones in the app, add only new IDs",
                "Import customers", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            overwrite = r == DialogResult.Yes;
        }
        else if (Ask.Show(FindForm(), msg + "\n\nImport them?", "Import customers", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        int n = 0;
        foreach (var c in incoming)
        {
            if (!overwrite && App.Customers.ContainsKey(c.Id)) continue;
            App.Db.SaveCustomer(c);
            n++;
        }
        App.Reload();
        Fill();
        Toast.Show(FindForm(), $"Imported {n} customers");
    }

    void ExportCsv()
    {
        if (!Security.UnlockCard(FindForm(), "The exported file has the card info (Info 1-3). Enter the card info password to export it.")) return;
        if (Ask.Show(FindForm(), "The exported file contains the card info (Info 1-3) as plain text. Keep it somewhere safe.\n\nContinue?",
                "Export customers", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
        using var dlg = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = "Personal Info Main.csv" };
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        // same layout as the original file: line number = ID, so gaps in IDs become blank lines
        var all = App.Customers;
        long max = all.Count == 0 ? 0 : all.Keys.Max();
        var sb = new StringBuilder();
        for (long id = 1; id <= max; id++)
        {
            if (all.TryGetValue(id, out var c))
                sb.Append(string.Join(",", new[] { c.NameEn, c.Pay1, c.Pay2, c.Pay3, c.Phone, c.NameHe, c.Notes }.Select(Parse.CsvCell)));
            else sb.Append(",,,,,,");
            sb.Append('\n');
        }
        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(false));
        Toast.Show(FindForm(), "Customers exported");
    }
}
