using System.Drawing.Drawing2D;
using DryClean.Core;

namespace DryCleanPro.UI;

public static class Theme
{
    public static readonly Color Sidebar = Color.FromArgb(15, 23, 42);
    public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);
    public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);
    public static readonly Color AccentDark = Color.FromArgb(29, 78, 216);
    public static readonly Color AccentLight = Color.FromArgb(219, 234, 254);
    public static readonly Color Bg = Color.FromArgb(241, 245, 249);
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color Success = Color.FromArgb(22, 163, 74);
    public static readonly Color Warning = Color.FromArgb(217, 119, 6);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);

    public const string FontName = "Segoe UI";
    public static readonly Font Body = new(FontName, 10f);
    public static readonly Font BodyBold = new(FontName, 10f, FontStyle.Bold);
    public static readonly Font Small = new(FontName, 8.75f);
    public static readonly Font H1 = new(FontName, 18f, FontStyle.Bold);
    public static readonly Font H2 = new(FontName, 12.5f, FontStyle.Bold);
    public static readonly Font Big = new(FontName, 22f, FontStyle.Bold);
    public static readonly Font Icon = new("Segoe MDL2 Assets", 12f);
    /// <summary>The icon font ships with Windows 10/11; elsewhere (e.g. Wine) the icons are left out instead of showing boxes.</summary>
    public static readonly bool HasIconFont = FontFamily.Families.Any(f => f.Name == "Segoe MDL2 Assets");

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // ---------- factories ----------
    public static FlatButton Primary(string text, EventHandler onClick = null) => MakeButton(text, Accent, AccentDark, Color.White, onClick);
    public static FlatButton Secondary(string text, EventHandler onClick = null) => MakeButton(text, Color.White, Color.FromArgb(241, 245, 249), Text, onClick, Border);
    public static FlatButton DangerButton(string text, EventHandler onClick = null) => MakeButton(text, Color.White, Color.FromArgb(254, 242, 242), Danger, onClick, Color.FromArgb(254, 202, 202));
    public static FlatButton SuccessButton(string text, EventHandler onClick = null) => MakeButton(text, Success, Color.FromArgb(21, 128, 61), Color.White, onClick);

    static FlatButton MakeButton(string text, Color back, Color hover, Color fore, EventHandler onClick, Color? border = null)
    {
        var b = new FlatButton
        {
            Text = text, BaseColor = back, HoverColor = hover, ForeColor = fore,
            BorderColor = border ?? back, Font = BodyBold, Height = 38, AutoSize = false,
            Cursor = Cursors.Hand, Margin = new Padding(0, 0, 8, 0),
        };
        using (var g = b.CreateGraphics())
            b.Width = Math.Max(96, (int)g.MeasureString(text, BodyBold).Width + 36);
        if (onClick != null) b.Click += onClick;
        return b;
    }

    public static Label Label(string text, Font font = null, Color? color = null) => new()
    {
        Text = text, Font = font ?? Body, ForeColor = color ?? Text, AutoSize = true, BackColor = Color.Transparent,
    };

    public static Label FieldLabel(string text) => new()
    {
        Text = text.ToUpperInvariant(), Font = new Font(FontName, 8f, FontStyle.Bold), ForeColor = Muted,
        AutoSize = true, Margin = new Padding(0, 8, 0, 3), BackColor = Color.Transparent,
    };

    public static TextBox TextBox(string placeholder = "") => new()
    {
        Font = new Font(FontName, 11f), BorderStyle = BorderStyle.FixedSingle, PlaceholderText = placeholder,
        BackColor = Color.White, ForeColor = Text,
    };

    public static void StyleGrid(DataGridView g)
    {
        g.BackgroundColor = Card;
        g.BorderStyle = BorderStyle.None;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.GridColor = Border;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(248, 250, 252), ForeColor = Muted, Font = new Font(FontName, 8.25f, FontStyle.Bold),
            SelectionBackColor = Color.FromArgb(248, 250, 252), SelectionForeColor = Muted,
            Padding = new Padding(3, 0, 3, 0), Alignment = DataGridViewContentAlignment.MiddleLeft,
        };
        g.ColumnHeadersHeight = 40;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Card, ForeColor = Text, Font = Body, SelectionBackColor = AccentLight,
            SelectionForeColor = Text, Padding = new Padding(8, 0, 8, 0),
        };
        g.RowTemplate.Height = 42;
        g.RowHeadersVisible = false;
        g.AllowUserToResizeRows = false;
        g.AllowUserToAddRows = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.MultiSelect = false;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.Font = Body;
        typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(g, true);
    }

}

/// <summary>Flat, rounded button with hover color.</summary>
public class FlatButton : Control
{
    public Color BaseColor { get; set; } = Theme.Accent;
    public Color HoverColor { get; set; } = Theme.AccentDark;
    public Color BorderColor { get; set; } = Theme.Accent;
    bool _hover, _down;

    public FlatButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        TabStop = true;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Enter or Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; }
        base.OnKeyDown(e);
    }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        var fill = !Enabled ? Color.FromArgb(226, 232, 240) : (_hover || _down ? HoverColor : BaseColor);
        using (var path = Theme.Rounded(r, 8))
        {
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            using var p = new Pen(Focused ? Theme.Accent : BorderColor, Focused ? 2 : 1);
            g.DrawPath(p, path);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}

/// <summary>White rounded card container.</summary>
public class CardPanel : Panel
{
    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Padding = new Padding(20);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var parentBg = Parent?.BackColor ?? Theme.Bg;
        e.Graphics.Clear(parentBg);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Rounded(r, 12);
        using (var b = new SolidBrush(BackColor)) e.Graphics.FillPath(b, path);
        using var p = new Pen(Theme.Border);
        e.Graphics.DrawPath(p, path);
    }
}

/// <summary>A KPI tile: small caption and a big number.</summary>
public class StatTile : CardPanel
{
    readonly Label _caption, _value, _sub;
    public StatTile(string caption, Color accent)
    {
        Height = 112;
        Padding = new Padding(20, 16, 20, 12);
        _caption = Theme.Label(caption.ToUpperInvariant(), new Font(Theme.FontName, 8.5f, FontStyle.Bold), Theme.Muted);
        _value = Theme.Label("0", Theme.Big);
        _sub = Theme.Label("", Theme.Small, Theme.Muted);
        _caption.Location = new Point(22, 16);
        _value.Location = new Point(18, 36);
        _sub.Location = new Point(22, 80);
        Controls.AddRange(new Control[] { _caption, _value, _sub });
        AccentColor = accent;
    }
    public Color AccentColor { get; set; }
    public string Value { get => _value.Text; set => _value.Text = value; }
    public string Sub { get => _sub.Text; set => _sub.Text = value; }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var b = new SolidBrush(AccentColor);
        e.Graphics.FillRectangle(b, 0, 18, 4, Height - 36);
    }
}

/// <summary>Base class for pages shown in the main window.</summary>
public class Page : UserControl
{
    public virtual string Title => "";
    public virtual void OnShown() { }
    public Page()
    {
        BackColor = Theme.Bg;
        Font = Theme.Body;
        DoubleBuffered = true;
        Padding = new Padding(28, 8, 28, 24);
    }

    protected static FlowLayoutPanel Row(params Control[] controls)
    {
        var f = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false,
            BackColor = Color.Transparent, Margin = new Padding(0),
        };
        f.Controls.AddRange(controls);
        return f;
    }
}
