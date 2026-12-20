using System.Drawing.Drawing2D;

namespace DryCleanPro.UI;

/// <summary>
/// Themed replacement for MessageBox.Show: same arguments, same DialogResult, but drawn in the app's style
/// (white card, coloured badge, gradient strip, app buttons). Enter = the main button, Esc = cancel/no.
/// </summary>
public sealed class Ask : Form
{
    readonly string _caption, _message;
    readonly Color _tone;
    readonly char _glyph;
    readonly Rectangle _textRect;
    static readonly Font CaptionFont = new(Theme.SemiName, 13f, Theme.SemiName == Theme.FontName ? FontStyle.Bold : FontStyle.Regular);
    static readonly Font GlyphFont = new(Theme.FontName, 15f, FontStyle.Bold);
    Point _drag;

    public static DialogResult Show(IWin32Window owner, string text, string caption = "Best Clean",
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None)
    {
        using var f = new Ask(text ?? "", caption ?? "Best Clean", buttons, icon);
        return f.ShowDialog(owner);
    }

    /// <summary>
    /// The same themed card with a few labelled inputs under the text (e.g. From week / To week).
    /// Returns true when the main button (or Enter) was pressed.
    /// </summary>
    public static bool Fields(IWin32Window owner, string caption, string text, string okLabel, params (string label, Control input)[] fields)
    {
        using var f = new Ask(text ?? "", caption, MessageBoxButtons.OKCancel, MessageBoxIcon.None, okLabel, fields, '+');
        return f.ShowDialog(owner) == DialogResult.OK;
    }

    Control _firstInput;

    Ask(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon,
        string okLabel = null, (string label, Control input)[] fields = null, char glyph = '\0')
    {
        _caption = caption; _message = text;
        (_tone, _glyph) = icon switch
        {
            MessageBoxIcon.Warning => (Theme.Warning, '!'),
            MessageBoxIcon.Error => (Theme.Danger, '×'),
            MessageBoxIcon.Question => (Theme.Accent, '?'),
            _ => (Theme.Accent2, 'i'),
        };
        if (glyph != '\0') { _glyph = glyph; _tone = Theme.Accent; }
        Text = caption;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        KeyPreview = true;
        BackColor = Color.White;
        Font = Theme.Body;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;

        // Size the card to the message: 460 wide normally, up to 620 for long lists.
        int width = S(text.Length > 260 ? 620 : 460);
        int textW = width - S(96);
        var measured = TextRenderer.MeasureText(text, Theme.Body, new Size(textW, int.MaxValue), TextFormatFlags.WordBreak);
        int textH = Math.Min(measured.Height, S(420));
        _textRect = new Rectangle(S(72), S(62), textW, textH);
        int contentBottom = _textRect.Bottom;
        if (fields != null)
        {
            // one row per input: label on the left, rounded input box on the right
            int fy = _textRect.Bottom + S(16);
            int labelW = fields.Max(f => TextRenderer.MeasureText(f.label, Theme.Body).Width) + S(16);
            labelW = Math.Max(S(150), labelW);
            foreach (var (label, input) in fields)
            {
                var l = new Label { Text = label, AutoSize = true, Font = Theme.Body, ForeColor = Theme.Text, BackColor = Color.White };
                // a switch stands on its own; text inputs get the rounded box
                Control box = input is Toggle ? input : Theme.Box(input, Math.Max(S(110), input.Width + S(20)));
                if (input is Toggle) input.BackColor = Color.White;
                box.Location = new Point(S(72) + labelW, fy);
                l.Location = new Point(S(72), fy + (box.Height - l.PreferredHeight) / 2);
                Controls.Add(l); Controls.Add(box);
                _firstInput ??= input;
                fy += box.Height + S(12);
                width = Math.Max(width, box.Right + S(24));
            }
            contentBottom = fy - S(12) + S(8);
        }
        ClientSize = new Size(width, contentBottom + S(100));

        // Long lists (e.g. 25 sheet problems) scroll instead of growing past the screen.
        if (measured.Height > S(420))
        {
            var box = new TextBox
            {
                Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.Text,
                ScrollBars = ScrollBars.Vertical, Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"), Bounds = _textRect, TabStop = false,
            };
            Controls.Add(box);
            _message = "";
        }

        var labels = buttons switch
        {
            MessageBoxButtons.YesNo => new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No) },
            MessageBoxButtons.YesNoCancel => new[] { ("Yes", DialogResult.Yes), ("No", DialogResult.No), ("Cancel", DialogResult.Cancel) },
            MessageBoxButtons.OKCancel => new[] { ("OK", DialogResult.OK), ("Cancel", DialogResult.Cancel) },
            MessageBoxButtons.RetryCancel => new[] { ("Retry", DialogResult.Retry), ("Cancel", DialogResult.Cancel) },
            _ => new[] { ("OK", DialogResult.OK) },
        };
        bool destructive = caption.StartsWith("Delete", StringComparison.OrdinalIgnoreCase) || caption.StartsWith("Restore", StringComparison.OrdinalIgnoreCase);
        int x = ClientSize.Width - S(24), y = ClientSize.Height - S(21 + 38);
        for (int i = labels.Length - 1; i >= 0; i--)
        {
            var (label, result) = labels[i];
            if (i == 0 && okLabel != null) label = okLabel;
            var b = i == 0 ? (destructive ? Theme.DangerButton(label) : Theme.Primary(label)) : Theme.Secondary(label);
            b.Width = Math.Max(S(96), b.Width);
            x -= b.Width;
            b.Location = new Point(x, y);
            b.AccessibleName = label;
            b.Click += (s, e) => { DialogResult = result; Close(); };
            b.TabIndex = 100 + i;
            Controls.Add(b);
            x -= S(10);
            if (i == 0) { AcceptButtonResult = result; FirstButton = b; }
        }
        EscapeResult = labels.Length == 1 ? labels[0].Item2 : labels[^1].Item2;
        AccessibleName = caption;
        AccessibleDescription = text;
        AccessibleRole = AccessibleRole.Dialog;
    }

    DialogResult AcceptButtonResult, EscapeResult;
    Control FirstButton;

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; /* CS_DROPSHADOW */ return cp; }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_firstInput != null) { _firstInput.Focus(); if (_firstInput is NumericUpDown nu) nu.Select(0, nu.Text.Length); }
        else FirstButton?.Focus();
        if (Anim.Enabled)
        {
            Opacity = 0;
            int top = Top;
            Anim.Run(this, 180, p => { if (IsDisposed) return; Opacity = p; Top = top + (int)((1 - p) * S(10)); });
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = EscapeResult; Close(); return true; }
        if (keyData == Keys.Enter && ActiveControl is not FlatButton) { DialogResult = AcceptButtonResult; Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) _drag = e.Location; }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (e.Button == MouseButtons.Left) Location = new Point(Left + e.X - _drag.X, Top + e.Y - _drag.Y);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // gradient strip across the top, tinted by the kind of message
        using (var br = Theme.Gradient(new RectangleF(0, 0, Width, S(4f)), _tone, Theme.Mix(_tone, Color.White, 0.45f), angle: 0f))
            g.FillRectangle(br, 0, 0, Width, S(4f));

        // badge: soft circle with the glyph
        var badge = RcF(24, 24, 34, 34);
        using (var soft = new SolidBrush(Theme.Mix(_tone, Color.White, 0.86f))) g.FillEllipse(soft, badge);
        using (var ring = new Pen(Theme.Mix(_tone, Color.White, 0.6f), 1f)) g.DrawEllipse(ring, badge);
        TextRenderer.DrawText(g, _glyph.ToString(), GlyphFont, Rectangle.Round(badge), _tone,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(g, _caption, CaptionFont, new Rectangle(S(72), S(26), Width - S(96), S(30)), Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        if (_message.Length > 0)
            TextRenderer.DrawText(g, _message, Theme.Body, _textRect, Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

        // hairline above the buttons, and a 1px frame (the drop shadow does the rest)
        using var line = new Pen(Theme.GridLine);
        g.SmoothingMode = SmoothingMode.None;
        g.DrawLine(line, 0, ClientSize.Height - S(80), Width, ClientSize.Height - S(80));
        using var frame = new Pen(Theme.Border);
        g.DrawRectangle(frame, 0, 0, Width - 1, Height - 1);
    }
}
