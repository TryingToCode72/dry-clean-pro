using System.Globalization;
using DryClean.Core;

namespace DryCleanPro.UI;

public class PricesPage : Page
{
    readonly DataGridView _grid;
    public override string Title => "Price list";
    public override string Subtitle => "Columns, Hebrew tag words and prices in ₪";

    public PricesPage()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(6, 8, 7, 14) };
        _grid = new DataGridView { Dock = DockStyle.Fill };
        Theme.StyleGrid(_grid);
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        _grid.AllowUserToAddRows = true;
        _grid.RowTemplate.Height = 36;
        _grid.DataError += (s, e) => e.ThrowException = false;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Id", Visible = false });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "COLUMN NAME", FillWeight = 20 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "He1", HeaderText = "HEBREW (1)", FillWeight = 16 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "He2", HeaderText = "HEBREW (2+)", FillWeight = 16 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Credit", HeaderText = "CREDIT PRICE  ₪", FillWeight = 13 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cash", HeaderText = "CASH PRICE  ₪", FillWeight = 13 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Main", HeaderText = "MAIN COLUMN", FillWeight = 11 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Show", HeaderText = "SHOW", FillWeight = 9 });
        _grid.Columns["He1"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns["He2"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns["Credit"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns["Cash"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.DefaultValuesNeeded += (s, e) => { e.Row.Cells["Main"].Value = false; e.Row.Cells["Show"].Value = true; };
        card.Controls.Add(_grid);

        Theme.PaintChecks(_grid);
        var foot = new Panel { Dock = DockStyle.Bottom, Height = 74, BackColor = Color.White, Padding = new Padding(14, 12, 14, 4) };
        var tip = new Callout("info", "Each item is a column on the weekly sheet. The Hebrew words print on the tags (first for 1, second for 2 or more). " +
            "Main columns are the five columns of your Excel sheet; the rest count as other services in the books. New prices only change new calculations: " +
            "a price typed by hand on a sheet stays as typed.", Theme.Accent, 600) { Dock = DockStyle.Fill };
        foot.Controls.Add(tip);
        card.Controls.Add(foot);

        // toolbar: order and undo on the left, Save on the right
        var bar = new Panel { Dock = DockStyle.Top, Height = 56, BackColor = Theme.Bg };
        var left = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false, BackColor = Theme.Bg, Padding = new Padding(0, 4, 0, 0) };
        var up = Theme.Tool("up", null, (s, e) => MoveSelected(-1), "Move the selected item up (its column moves left on the sheet)");
        var down = Theme.Tool("down", null, (s, e) => MoveSelected(1), "Move the selected item down (its column moves right on the sheet)");
        var order = new ButtonGroup(up, down) { Margin = new Padding(0, 0, 10, 0) };
        var undo = Theme.Tool("restore", "Undo changes", (s, e) => OnShown(), "Go back to the saved price list");
        left.Controls.Add(order); left.Controls.Add(undo);
        var save = Theme.Primary("Save price list", (s, e) => Save());
        save.IconName = "check"; save.IconColor = Color.White; save.Width = 176; save.Height = 40;
        bar.Controls.Add(left); bar.Controls.Add(save);
        bar.Resize += (s, e) => save.Location = new Point(bar.Width - save.Width - 2, 3);

        Controls.Add(card);
        Controls.Add(bar);
    }

    public override void OnShown()
    {
        _grid.Rows.Clear();
        foreach (var g in App.Db.Garments())
            _grid.Rows.Add(g.Id, g.Name, g.HeSingular, g.HePlural, g.PriceCredit.ToString("0.##", CultureInfo.InvariantCulture),
                g.PriceCash.ToString("0.##", CultureInfo.InvariantCulture), g.IsMain, g.Active);
    }

    void MoveSelected(int d)
    {
        if (_grid.CurrentCell == null) return;
        int i = _grid.CurrentCell.RowIndex, j = i + d;
        if (_grid.Rows[i].IsNewRow || j < 0 || j >= _grid.Rows.Count || _grid.Rows[j].IsNewRow) return;
        var row = _grid.Rows[i];
        int col = _grid.CurrentCell.ColumnIndex;
        _grid.Rows.RemoveAt(i);
        _grid.Rows.Insert(j, row);
        _grid.CurrentCell = _grid.Rows[j].Cells[col];
    }

    void Save()
    {
        _grid.EndEdit();
        var list = new List<Garment>();
        foreach (DataGridViewRow r in _grid.Rows)
        {
            if (r.IsNewRow) continue;
            var name = Convert.ToString(r.Cells["Name"].Value)?.Trim();
            if (string.IsNullOrEmpty(name)) continue;
            var credit = Parse.Money(Convert.ToString(r.Cells["Credit"].Value)) ?? 0;
            var cash = Parse.Money(Convert.ToString(r.Cells["Cash"].Value)) ?? credit;
            list.Add(new Garment
            {
                Id = r.Cells["Id"].Value is null ? 0 : Convert.ToInt64(r.Cells["Id"].Value),
                Name = name,
                HeSingular = Convert.ToString(r.Cells["He1"].Value)?.Trim() ?? "",
                HePlural = Convert.ToString(r.Cells["He2"].Value)?.Trim() ?? "",
                PriceCredit = credit, PriceCash = cash,
                IsMain = r.Cells["Main"].Value is true,
                Active = r.Cells["Show"].Value is not false,
            });
        }
        var missing = list.Where(g => g.Active && (g.HeSingular.Length == 0 || g.HePlural.Length == 0)).Select(g => g.Name).ToList();
        if (missing.Count > 0 && Ask.Show(FindForm(), "These items have no Hebrew name, so their tag lines would be blank:\n\n" + string.Join(", ", missing) + "\n\nSave anyway?",
                "Price list", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        App.Db.SaveGarments(list);
        App.Reload();
        OnShown();
        Toast.Show(FindForm(), "Price list saved");
    }
}
