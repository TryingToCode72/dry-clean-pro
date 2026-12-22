using System.Drawing.Drawing2D;
using System.Globalization;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>Adding, paying and removing "card didn't go through" flags. A flag stays until it is marked paid; paid ones are kept.</summary>
public static class CardFlagUi
{
    /// <summary>The dialog for a new flag. Everything given is filled in; returns true when a flag was saved.</summary>
    public static bool Add(Form owner, long? customerId = null, int week = 0, DateTime? date = null, decimal amount = 0, string note = "")
    {
        var id = new TextBox { Width = S(110), Font = Theme.Body, Text = customerId?.ToString() ?? "", PlaceholderText = "e.g. 12" };
        var wk = new NumericUpDown { Minimum = 0, Maximum = 100000, Width = S(110), Font = Theme.Body, TextAlign = HorizontalAlignment.Right,
            Value = week > 0 ? week : Math.Max(0, App.Db.NextWeekNumber() - 1) };
        var amt = new TextBox { Width = S(110), Font = Theme.Body, Text = amount > 0 ? amount.ToString("0.##", CultureInfo.InvariantCulture) : "", TextAlign = HorizontalAlignment.Right };
        var nt = new TextBox { Width = S(260), Font = Theme.Body, Text = note ?? "", PlaceholderText = "e.g. declined, call before next order" };
        string why = "The customer stays on the list until you mark it paid. The sheet warns you when they come in again.";
        while (true)
        {
            if (!Ask.Fields(owner, "Card didn't go through", why, "Flag customer",
                    ("Customer ID", id), ("Week", wk), ("Amount (" + App.Currency + ")", amt), ("Note", nt))) return false;
            if (!long.TryParse(id.Text.Trim(), out var cid) || !App.Customers.ContainsKey(cid))
            { why = $"There is no customer with ID \"{id.Text.Trim()}\". Type the ID from the customer list."; continue; }
            var raw = amt.Text.Trim().Replace(App.Currency, "").Replace(",", "");
            decimal a = 0;
            if (raw.Length > 0 && (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out a) || a < 0))
            { why = "The amount must be a number, like 140 or 140.50."; continue; }
            App.Db.SaveCardFlag(new CardFlag { CustomerId = cid, WeekNumber = (int)wk.Value, Date = date ?? DateTime.Today, Amount = a, Note = nt.Text.Trim() });
            App.Reload();
            Toast.Show(owner, $"{NameOf(cid)} flagged: card didn't go through");
            return true;
        }
    }

    public static void MarkPaid(Form owner, CardFlag f)
    {
        f.PaidOn = DateTime.Today;
        App.Db.SaveCardFlag(f);
        App.Reload();
        Toast.Show(owner, $"{NameOf(f.CustomerId)} marked paid");
    }

    public static void Reopen(CardFlag f) { f.PaidOn = null; App.Db.SaveCardFlag(f); App.Reload(); }

    public static void Delete(Form owner, CardFlag f)
    {
        if (Ask.Show(owner, $"Remove this flag for {NameOf(f.CustomerId)}?\n\nUse Paid instead if the money came in: paid flags are kept as history.",
                "Remove flag", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        App.Db.DeleteCardFlag(f.Id);
        App.Reload();
    }

    public static string NameOf(long id) => App.Customers.TryGetValue(id, out var c)
        ? (string.IsNullOrWhiteSpace(c.NameEn) ? (string.IsNullOrWhiteSpace(c.NameHe) ? $"Customer {id}" : c.NameHe) : c.NameEn)
        : $"Customer {id}";

    /// <summary>"Week 15 · ₪140.00" for the sheet's warning.</summary>
    public static string Short(CardFlag f) =>
        (f.WeekNumber > 0 ? $"week {f.WeekNumber}" : f.Date.ToString("dd/MM/yyyy")) + (f.Amount > 0 ? " · " + App.Money(f.Amount) : "");
}

/// <summary>The "Card didn't go through" list on the Customers page: open flags first, paid ones on request.</summary>
public class FlagsPanel : Panel
{
    readonly CardPanel _card;
    readonly SteadyScrollPanel _list;
    readonly Toggle _showPaid;
    readonly Label _empty;
    static readonly Font TitleFont = new(Theme.FontName, 12.5f, FontStyle.Bold);
    int _open, _paid;
    public event Action<long> ShowCustomer;

    public FlagsPanel()
    {
        BackColor = Theme.Bg;
        Padding = Pad(10, 0, 0, 0);
        _card = new CardPanel { Dock = DockStyle.Fill, Padding = Pad(12, 64, 8, 12) };
        _card.Paint += PaintHeader;
        Controls.Add(_card);

        var foot = new Panel { Dock = DockStyle.Bottom, Height = S(48), BackColor = Color.White };
        _showPaid = new Toggle { Location = Pt(6, 14), AccessibleName = "Show paid flags too" };
        var paidText = Theme.Label("Show paid", Theme.Small, Theme.Text); paidText.Location = Pt(52, 16); paidText.Cursor = Cursors.Hand;
        paidText.Click += (s, e) => _showPaid.Checked = !_showPaid.Checked;
        paidText.Top = _showPaid.Top + (_showPaid.Height - paidText.PreferredHeight) / 2;
        paidText.Left = _showPaid.Right + S(8);
        var add = Theme.Tool("plus", "Flag…", (s, e) => CardFlagUi.Add(FindForm()), "Flag a customer whose card didn't go through");
        add.Anchor = AnchorStyles.Top | AnchorStyles.Right; add.Height = S(34);
        foot.Controls.AddRange(new Control[] { _showPaid, paidText, add });
        foot.Resize += (s, e) => add.Location = new Point(foot.Width - add.Width - S(6), S(8));
        _card.Controls.Add(foot);

        _list = new SteadyScrollPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
        _list.Resize += (s, e) => Layout_();
        _card.Controls.Add(_list);
        _list.BringToFront();
        _empty = new Label { Dock = DockStyle.Top, Height = S(90), Font = Theme.Small, ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleCenter,
            Text = "No open flags.\nRight-click a Credit line on the sheet,\nor a customer here, to flag one." };
        _showPaid.CheckedChanged += (s, e) => Fill();
        App.DataChanged += OnData;
        Disposed += (s, e) => App.DataChanged -= OnData;
        Fill();
    }

    void OnData() { if (!IsDisposed) Fill(); }

    void PaintHeader(object sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var tile = new RectangleF(S(16f), S(16f), S(32f), S(32f));
        using (var p = Theme.Rounded(tile, S(9f)))
        using (var b = new SolidBrush(Theme.Mix(Theme.Danger, Color.White, 0.88f))) g.FillPath(b, p);
        Icons.Draw(g, "alert", RectangleF.Inflate(tile, -S(7f), -S(7f)), Theme.Danger, 1.7f);
        TextRenderer.DrawText(g, "Card didn't go through", TitleFont, Pt(56, 13), Theme.Text, TextFormatFlags.NoPrefix);
        var sub = _open == 0 ? "nothing open" : _open == 1 ? "1 open · stays until paid" : $"{_open} open · stay until paid";
        if (_showPaid.Checked) sub += $" · {_paid} paid";
        TextRenderer.DrawText(g, sub, Theme.Small, Pt(57, 36), Theme.Muted, TextFormatFlags.NoPrefix);
    }

    void Fill()
    {
        var all = App.CardFlags;
        _open = all.Count(f => f.Open); _paid = all.Count - _open;
        var show = all.Where(f => f.Open).Concat(_showPaid.Checked ? all.Where(f => !f.Open).OrderByDescending(f => f.PaidOn) : Enumerable.Empty<CardFlag>()).ToList();
        _list.SuspendLayout();
        foreach (Control c in _list.Controls.Cast<Control>().ToList()) { _list.Controls.Remove(c); if (c != _empty) c.Dispose(); }
        if (show.Count == 0) _list.Controls.Add(_empty);
        foreach (var f in show)
        {
            var item = new FlagItem(f);
            item.Paid += () => CardFlagUi.MarkPaid(FindForm(), f);
            item.Menu += () => Menus.ShowAt(item, Cursor.Position, new[]
            {
                f.Open ? new Menus.Item("Mark paid", "check", null, () => CardFlagUi.MarkPaid(FindForm(), f))
                       : new Menus.Item("Not paid after all", "undo", null, () => CardFlagUi.Reopen(f)),
                new Menus.Item("Show in the list", "search", null, () => ShowCustomer?.Invoke(f.CustomerId)),
                new Menus.Item("", Separator: true),
                new Menus.Item("Remove flag", "trash", null, () => CardFlagUi.Delete(FindForm(), f), Danger: true),
            });
            item.DoubleClick += (s, e) => ShowCustomer?.Invoke(f.CustomerId);
            _list.Controls.Add(item);
        }
        Layout_();
        _list.ResumeLayout();
        _card.Invalidate();
    }

    void Layout_()
    {
        int w = _list.ClientSize.Width - S(4), y = 0;
        foreach (Control c in _list.Controls)
        {
            if (c == _empty) { c.SetBounds(0, 0, w, S(90)); continue; }
            c.SetBounds(0, y - _list.VerticalScroll.Value, w, c.Height);
            y += c.Height + S(8);
        }
    }
}

/// <summary>One flag: who, which week, how much, the note, and a Paid button (or the date it was paid).</summary>
class FlagItem : Control
{
    readonly CardFlag _f;
    readonly FlatButton _paid;
    bool _hover;
    public event Action Paid, Menu;
    static readonly Font NameFont = new(Theme.SemiName, 10f, Theme.SemiName == Theme.FontName ? FontStyle.Bold : FontStyle.Regular);
    static readonly Font AmountFont = new(Theme.FontName, 11f, FontStyle.Bold);

    public FlagItem(CardFlag f)
    {
        _f = f;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Height = S(string.IsNullOrWhiteSpace(f.Note) ? 88 : 108);
        var c = App.Customers.GetValueOrDefault(f.CustomerId);
        AccessibleName = $"{CardFlagUi.NameOf(f.CustomerId)}, card didn't go through, {CardFlagUi.Short(f)}" + (f.Open ? ", not paid" : ", paid");
        if (f.Open)
        {
            _paid = Theme.Secondary("Paid", (s, e) => Paid?.Invoke());
            _paid.IconName = "check"; _paid.IconColor = Theme.Accent;
            _paid.Height = S(30); _paid.Width = S(84); _paid.Font = Theme.Small;
            _paid.AccessibleName = "Mark paid";
            Theme.Tip(_paid, "The money came in: move it to the paid history");
            Controls.Add(_paid);
        }
        MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) Menu?.Invoke(); };
        Cursor = Cursors.Default;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_paid != null) _paid.Location = new Point(Width - _paid.Width - S(10), Height - _paid.Height - S(10));
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        var r = new RectangleF(S(1f), S(1f), Width - S(2f), Height - S(2f));
        var tone = _f.Open ? Theme.Danger : Theme.Success;
        using (var p = Theme.Rounded(r, S(10f)))
        {
            using (var b = new SolidBrush(_f.Open ? Theme.Mix(tone, Color.White, _hover ? 0.90f : 0.94f) : (_hover ? Theme.HeaderBg : Color.White))) g.FillPath(b, p);
            using var pen = new Pen(_f.Open ? Theme.Mix(tone, Color.White, 0.7f) : Theme.Border);
            g.DrawPath(pen, p);
        }
        // the state is in words (and ● while open), not only the tint
        var c = App.Customers.GetValueOrDefault(_f.CustomerId);
        string he = c?.NameHe ?? "", en = CardFlagUi.NameOf(_f.CustomerId);
        int x = S(14), right = Width - S(12);
        string amount = _f.Amount > 0 ? App.Money(_f.Amount) : "";
        int aw = amount.Length > 0 ? TextRenderer.MeasureText(amount, AmountFont).Width : 0;
        TextRenderer.DrawText(g, en, NameFont, new Rectangle(x, S(10), right - x - aw - S(8), S(22)), Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        if (aw > 0) TextRenderer.DrawText(g, amount, AmountFont, new Rectangle(right - aw, S(9), aw, S(24)), Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.Right);
        string line2 = $"ID {_f.CustomerId}" + (he.Length > 0 && he != en ? "  ·  " + he : "");
        TextRenderer.DrawText(g, line2, Theme.Small, new Rectangle(x, S(32), right - x, S(18)), Theme.Muted, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        int y = S(52);
        if (!string.IsNullOrWhiteSpace(_f.Note))
        {
            TextRenderer.DrawText(g, "“" + _f.Note + "”", Theme.Small, new Rectangle(x, y, right - x, S(18)), Theme.Text, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            y += S(20);
        }
        string when = (_f.WeekNumber > 0 ? $"Week {_f.WeekNumber}" : "Flagged") + " · " + _f.Date.ToString("d MMM", CultureInfo.InvariantCulture);
        string state = _f.Open ? "● Not paid" : "Paid " + _f.PaidOn.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
        int limit = _paid != null ? _paid.Left - S(6) : right;
        var sz = TextRenderer.MeasureText(state, Theme.Caption);
        var pill = new Rectangle(x, Height - S(34), sz.Width + S(12), S(22));
        using (var pp = Theme.Rounded(pill, S(11f)))
        using (var pb = new SolidBrush(Theme.Mix(tone, Color.White, 0.82f))) g.FillPath(pb, pp);
        TextRenderer.DrawText(g, state, Theme.Caption, pill, Theme.Mix(tone, Color.Black, 0.1f), TextFormatFlags.NoPrefix | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, when, Theme.Small, new Rectangle(pill.Right + S(8), pill.Y, Math.Max(0, limit - pill.Right - S(8)), pill.Height), Theme.Muted,
            TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        _ = y;
    }
}
