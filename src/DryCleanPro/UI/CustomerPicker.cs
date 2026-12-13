using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>Search the customer list by name, Hebrew name, phone or ID.</summary>
public class CustomerPicker : Form
{
    readonly TextBox _search;
    readonly ListView _list;
    public Customer Selected { get; private set; }

    public CustomerPicker(string initial)
    {
        Text = "Look up customer";
        Font = Theme.Body;
        Size = new Size(640, 520);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = false;
        ShowInTaskbar = false;
        KeyPreview = true;
        BackColor = Color.White;
        Padding = new Padding(14);

        _search = Theme.TextBox("Name, Hebrew name, phone or ID");
        _search.Dock = DockStyle.Top;
        _search.Text = initial ?? "";
        _list = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false,
            Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle,
        };
        _list.Columns.Add("ID", 60);
        _list.Columns.Add("Name", 200);
        _list.Columns.Add("Hebrew", 170);
        _list.Columns.Add("Phone", 140);
        var gap = new Panel { Dock = DockStyle.Top, Height = 10 };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 12, 0, 0) };
        var ok = Theme.Primary("Use this customer", (s, e) => Accept());
        var cancel = Theme.Secondary("Cancel", (s, e) => DialogResult = DialogResult.Cancel);
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
        Controls.Add(_list); Controls.Add(gap); Controls.Add(_search); Controls.Add(buttons);

        _search.TextChanged += (s, e) => Fill();
        _search.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Down && _list.Items.Count > 0) { _list.Focus(); _list.Items[0].Selected = true; e.SuppressKeyPress = true; }
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (_list.Items.Count > 0) { _list.Items[0].Selected = true; Accept(); } }
        };
        _list.DoubleClick += (s, e) => Accept();
        _list.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Accept(); } };
        KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel; };
        Shown += (s, e) => { _search.Focus(); _search.SelectAll(); };
        Fill();
    }

    void Fill()
    {
        var q = _search.Text.Trim().ToLowerInvariant();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var c in App.Customers.Values.OrderBy(c => c.Id))
        {
            if (q.Length > 0 && !(c.Id.ToString() == q || (c.NameEn ?? "").ToLowerInvariant().Contains(q) || (c.NameHe ?? "").Contains(q) || (c.Phone ?? "").Contains(q)))
                continue;
            var it = new ListViewItem(new[] { c.Id.ToString(), c.NameEn, c.NameHe, c.Phone }) { Tag = c };
            _list.Items.Add(it);
        }
        _list.EndUpdate();
    }

    void Accept()
    {
        if (_list.SelectedItems.Count == 0) return;
        Selected = (Customer)_list.SelectedItems[0].Tag;
        DialogResult = DialogResult.OK;
    }
}
