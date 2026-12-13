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
        var info = Theme.Label("Each item is a column on the weekly sheet. The Hebrew names are printed on the tags (singular for 1, plural for 2+). " +
                               "\"Main column\" items are the five columns of your Excel sheet; the others count as Other Services in the books.", Theme.Small, Theme.Muted);
        info.Dock = DockStyle.Top; info.AutoSize = false; info.Height = 40;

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
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Credit", HeaderText = "CREDIT PRICE", FillWeight = 13 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Cash", HeaderText = "CASH PRICE", FillWeight = 13 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Main", HeaderText = "MAIN COLUMN", FillWeight = 11 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Show", HeaderText = "SHOW", FillWeight = 9 });
        _grid.Columns["He1"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns["He2"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns["Credit"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.Columns["Cash"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
        _grid.DefaultValuesNeeded += (s, e) => { e.Row.Cells["Main"].Value = false; e.Row.Cells["Show"].Value = true; };
        card.Controls.Add(_grid);

        var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 56, BackColor = Theme.Bg, Padding = new Padding(0, 12, 0, 0) };
        bar.Controls.Add(Theme.Primary("Save price list", (s, e) => Save()));
        bar.Controls.Add(Theme.Secondary("Move up", (s, e) => MoveSelected(-1)));
        bar.Controls.Add(Theme.Secondary("Move down", (s, e) => MoveSelected(1)));
        bar.Controls.Add(Theme.Secondary("Undo changes", (s, e) => OnShown()));
        var note = Theme.Label("Prices only change new calculations. A price you typed by hand on a sheet stays as typed.", Theme.Small, Theme.Muted);
        note.Margin = new Padding(12, 10, 0, 0);
        bar.Controls.Add(note);

        Controls.Add(card);
        Controls.Add(bar);
        Controls.Add(info);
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
