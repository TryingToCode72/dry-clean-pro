namespace DryCleanPro.UI;

/// <summary>Short confirmation message at the bottom-right of the window.</summary>
public static class Toast
{
    public static void Show(Form owner, string text, bool error = false)
    {
        if (owner == null || owner.IsDisposed) return;
        var lbl = new Label
        {
            Text = text, AutoSize = false, Font = Theme.BodyBold, ForeColor = Color.White,
            BackColor = error ? Theme.Danger : Color.FromArgb(30, 41, 59), TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 16, 0),
        };
        using (var g = lbl.CreateGraphics())
            lbl.Size = new Size((int)g.MeasureString(lbl.Text, lbl.Font).Width + 48, 46);
        var cs = owner.ClientSize;
        lbl.Location = new Point(cs.Width - lbl.Width - 28, cs.Height - lbl.Height - 28);
        lbl.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        owner.Controls.Add(lbl);
        lbl.BringToFront();
        var t = new System.Windows.Forms.Timer { Interval = 2600 };
        t.Tick += (s, e) => { t.Stop(); t.Dispose(); owner.Controls.Remove(lbl); lbl.Dispose(); };
        t.Start();
    }
}
