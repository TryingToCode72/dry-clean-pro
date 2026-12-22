using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text.RegularExpressions;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// Colours, fonts and the shared controls. One place, so every page gets the same look.
/// The look ("fresh press"): deep teal-navy sidebar, cyan → teal gradients for anything important, soft white cards on a cool grey page.
/// </summary>
public static class Theme
{
    // brand: "fresh press". Deep ink, clean water cyan → teal, a hint of mint. Chosen for a cleaner, not a generic purple SaaS.
    public static Color Accent = Color.FromArgb(14, 116, 144);     // cyan 700 (white text 5.4:1)
    public static Color Accent2 = Color.FromArgb(15, 118, 110);    // teal 700
    public static Color Accent3 = Color.FromArgb(5, 150, 105);     // emerald 600 (edge of the hero gradient)
    public static Color AccentBright = Color.FromArgb(6, 182, 212);// cyan 500 (glows, focus rings)
    public static Color AccentDark = Color.FromArgb(21, 94, 117);  // cyan 800
    public static Color AccentLight = Color.FromArgb(236, 254, 255);
    public static Color AccentSoft = Color.FromArgb(207, 250, 254);
    public static Color Money = Color.FromArgb(4, 120, 87);        // emerald 700, for cash

    // surfaces
    public static Color Bg = Color.FromArgb(243, 247, 249);
    public static Color Card = Color.White;
    public static Color Border = Color.FromArgb(222, 231, 236);
    public static Color GridLine = Color.FromArgb(232, 238, 242);
    public static Color HeaderBg = Color.FromArgb(246, 250, 251);

    // sidebar
    public static Color Sidebar = Color.FromArgb(9, 33, 43);
    public static Color SidebarTop = Color.FromArgb(7, 24, 33);
    public static Color SidebarBottom = Color.FromArgb(10, 52, 62);
    public static Color SidebarHover = Color.FromArgb(20, 58, 70);
    public static Color SidebarText = Color.FromArgb(178, 206, 214);

    // text and states
    public static Color Text = Color.FromArgb(12, 30, 40);
    public static Color Muted = Color.FromArgb(90, 112, 124);      // 5:1 on white
    public static Color Faint = Color.FromArgb(190, 204, 211);
    // status colours that red-green colour-blind people can tell apart too (checked with the dataviz validator, all pairs):
    // blue = ok / paid, amber = to check, berry = problem. Never green against red.
    public static Color Success = Color.FromArgb(0, 105, 158);
    public static Color Warning = Color.FromArgb(176, 113, 0);
    public static Color Danger = Color.FromArgb(155, 29, 90);

    // manual (hand-typed) price cells, missing info, rows to look at
    public static Color ManualBg = Color.FromArgb(255, 241, 222);
    public static Color ManualInk = Color.FromArgb(194, 65, 12);
    public static Color NoteBg = Color.FromArgb(255, 251, 235);

    /// <summary>Settings > Look: stronger colours that stay apart for red-green colour blindness, plus symbols next to them.</summary>
    public static bool ColorBlind { get; private set; }

    /// <summary>
    /// Picks the colours before any window is made. The colour-blind set swaps green/red (which look alike to most colour-blind
    /// people) for blue/orange-red, darkens grey text and lines, and makes the selection stand out. Checked with a deuteranopia
    /// simulation: success, warning and danger stay clearly different.
    /// </summary>
    public static void ApplyPalette(bool colorBlind)
    {
        ColorBlind = colorBlind;
        if (!colorBlind)
        {
            Accent = Color.FromArgb(14, 116, 144); Accent2 = Color.FromArgb(15, 118, 110); Accent3 = Color.FromArgb(5, 150, 105);
            AccentBright = Color.FromArgb(6, 182, 212); AccentDark = Color.FromArgb(21, 94, 117);
            AccentLight = Color.FromArgb(236, 254, 255); AccentSoft = Color.FromArgb(207, 250, 254);
            Money = Color.FromArgb(4, 120, 87);
            Border = Color.FromArgb(222, 231, 236); GridLine = Color.FromArgb(232, 238, 242);
            Muted = Color.FromArgb(90, 112, 124); Faint = Color.FromArgb(190, 204, 211);
            Success = Color.FromArgb(0, 105, 158); Warning = Color.FromArgb(176, 113, 0); Danger = Color.FromArgb(155, 29, 90);
            ManualBg = Color.FromArgb(255, 241, 222); ManualInk = Color.FromArgb(194, 65, 12); NoteBg = Color.FromArgb(255, 251, 235);
            return;
        }
        // stronger: deep blue for good / money in, dark berry for problems, dark gold for "look at this", darker text and lines
        Accent = Color.FromArgb(0, 90, 181);         // strong blue (white text 7:1)
        Accent2 = Color.FromArgb(0, 70, 150);
        Accent3 = Color.FromArgb(0, 114, 178);
        AccentBright = Color.FromArgb(0, 132, 255);
        AccentDark = Color.FromArgb(0, 56, 122);
        AccentLight = Color.FromArgb(232, 242, 255);
        AccentSoft = Color.FromArgb(196, 222, 255);
        Money = Color.FromArgb(0, 90, 181);
        Border = Color.FromArgb(176, 190, 200);
        GridLine = Color.FromArgb(200, 210, 218);
        Muted = Color.FromArgb(62, 78, 88);          // 8:1 on white
        Faint = Color.FromArgb(140, 156, 166);
        Success = Color.FromArgb(0, 76, 153);
        Warning = Color.FromArgb(138, 90, 0);         // dark gold
        Danger = Color.FromArgb(139, 22, 80);         // dark berry (vermilion and gold looked the same to protans)
        ManualBg = Color.FromArgb(255, 226, 160);
        ManualInk = Color.FromArgb(110, 60, 0);
        NoteBg = Color.FromArgb(255, 240, 190);
    }

    /// <summary>The status colours of either set, for the preview in Settings.</summary>
    public static (Color success, Color warning, Color danger, Color manualBg, Color manualInk) Swatches(bool colorBlind) => colorBlind
        ? (Color.FromArgb(0, 76, 153), Color.FromArgb(138, 90, 0), Color.FromArgb(139, 22, 80), Color.FromArgb(255, 226, 160), Color.FromArgb(110, 60, 0))
        : (Color.FromArgb(0, 105, 158), Color.FromArgb(176, 113, 0), Color.FromArgb(155, 29, 90), Color.FromArgb(255, 241, 222), Color.FromArgb(194, 65, 12));

    /// <summary>A coloured figure also gets a symbol, so it never depends on colour alone: ▲ up/ok, ▼ down/problem, ● to check.</summary>
    public static string Flag(string text, int sign) => string.IsNullOrEmpty(text) ? text : (sign > 0 ? "▲ " : sign < 0 ? "▼ " : "● ") + text;

    // chart series (dataviz reference slots 1-3, validated for colour blindness): credit, cash, our cut
    public static readonly Color SeriesCredit = Color.FromArgb(37, 125, 224), SeriesCash = Color.FromArgb(244, 114, 48), SeriesCut = Color.FromArgb(0, 184, 148);

    public const string FontName = "Segoe UI";
    public static readonly string SemiName = FontFamily.Families.Any(f => f.Name == "Segoe UI Semibold") ? "Segoe UI Semibold" : FontName;
    public static readonly Font Body = new(FontName, 10f);
    public static readonly Font BodyBold = new(SemiName, 10f, SemiName == FontName ? FontStyle.Bold : FontStyle.Regular);
    public static readonly Font Small = new(FontName, 8.75f);
    public static readonly Font Caption = new(FontName, 8f, FontStyle.Bold);
    public static readonly Font H1 = new(FontName, 21f, FontStyle.Bold);
    public static readonly Font H2 = new(FontName, 12.5f, FontStyle.Bold);
    public static readonly Font Big = new(FontName, 22f, FontStyle.Bold);
    public static readonly Font Icon = new("Segoe MDL2 Assets", 12f);
    /// <summary>The icon font ships with Windows 10/11; elsewhere (e.g. Wine) the icons are left out instead of showing boxes.</summary>
    public static readonly bool HasIconFont = FontFamily.Families.Any(f => f.Name == "Segoe MDL2 Assets");

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// <summary>Indigo → violet (→ pink) brush across a rectangle.</summary>
    public static LinearGradientBrush Gradient(RectangleF r, Color a, Color b, Color? c = null, float angle = 20f)
    {
        if (r.Width < 1) r.Width = 1;
        if (r.Height < 1) r.Height = 1;
        var br = new LinearGradientBrush(r, a, b, angle);
        if (c is Color cc)
            br.InterpolationColors = new ColorBlend { Colors = new[] { a, b, cc }, Positions = new[] { 0f, 0.55f, 1f } };
        return br;
    }

    /// <summary>Soft drop shadow under a rounded rectangle: a few faint layers, no blur needed.</summary>
    public static void Shadow(Graphics g, RectangleF r, float radius, int strength = 10, Color? tint = null)
    {
        var t = tint ?? Color.FromArgb(16, 42, 54);
        for (int i = 4; i >= 1; i--)
        {
            float d = i * Dpi.Scale;
            using var path = Rounded(new RectangleF(r.X - d * 0.5f, r.Y + d, r.Width + d, r.Height + d * 0.6f), radius + d);
            using var b = new SolidBrush(Color.FromArgb(Math.Max(1, strength - i * 2), t));
            g.FillPath(b, path);
        }
    }

    // ---------- factories ----------
    public static FlatButton Primary(string text, EventHandler onClick = null)
    {
        var b = MakeButton(text, Accent, AccentDark, Color.White, onClick);
        b.Gradient = true;
        return b;
    }
    public static FlatButton Secondary(string text, EventHandler onClick = null) => MakeButton(text, Color.White, AccentLight, Text, onClick, Border);
    public static FlatButton DangerButton(string text, EventHandler onClick = null) => MakeButton(text, Color.White, Color.FromArgb(255, 241, 244), Danger, onClick, Color.FromArgb(254, 205, 211));
    static readonly ToolTip Tips = new() { InitialDelay = 350, ReshowDelay = 100 };
    public static void Tip(Control c, string text) => Tips.SetToolTip(c, text);

    /// <summary>Secondary button with a line icon. With no text it is a square icon button with a tooltip.</summary>
    public static FlatButton Tool(string icon, string text, EventHandler onClick = null, string tip = null, bool drop = false)
    {
        var b = Secondary(text ?? "", onClick);
        b.IconName = icon; b.IconColor = Accent; b.DropArrow = drop; b.Height = S(38);
        int tw = string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, BodyBold).Width;
        b.Width = string.IsNullOrEmpty(text) ? S(40) : tw + S(18 + 8 + 30 + (drop ? 18 : 0));
        b.AccessibleName = tip ?? text;
        if (tip != null) Tip(b, tip);
        return b;
    }

    public static FlatButton SuccessButton(string text, EventHandler onClick = null) => MakeButton(text, Success, Mix(Success, Color.Black, 0.15f), Color.White, onClick);

    static FlatButton MakeButton(string text, Color back, Color hover, Color fore, EventHandler onClick, Color? border = null)
    {
        var b = new FlatButton
        {
            Text = text, BaseColor = back, HoverColor = hover, ForeColor = fore,
            BorderColor = border ?? back, Font = BodyBold, Height = S(38), AutoSize = false,
            Cursor = Cursors.Hand, Margin = Pad(0, 0, 8, 0),
        };
        b.Width = Math.Max(S(96), TextRenderer.MeasureText(text.Replace("&&", "&"), BodyBold).Width + S(40));
        if (onClick != null) b.Click += onClick;
        return b;
    }

    public static Label Label(string text, Font font = null, Color? color = null) => new()
    {
        Text = text, Font = font ?? Body, ForeColor = color ?? Text, AutoSize = true, BackColor = Color.Transparent,
    };

    public static Label FieldLabel(string text) => new()
    {
        Text = text.ToUpperInvariant(), Font = Caption, ForeColor = Muted,
        AutoSize = true, Margin = Pad(0, 8, 0, 3), BackColor = Color.Transparent,
    };

    public static TextBox TextBox(string placeholder = "") => new()
    {
        Font = new Font(FontName, 11f), BorderStyle = BorderStyle.FixedSingle, PlaceholderText = placeholder,
        BackColor = Color.White, ForeColor = Text,
    };

    /// <summary>Puts a borderless input inside a rounded box that lights up indigo while you type in it.</summary>
    public static InputBox Box(Control input, int width) => new(input, width);

    /// <summary>Draws the grid's check boxes as rounded teal boxes with a tick (instead of the tiny Windows ones).</summary>
    public static void PaintChecks(DataGridView grid)
    {
        grid.CellPainting += (s, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || grid.Columns[e.ColumnIndex] is not DataGridViewCheckBoxColumn) return;
            e.PaintBackground(e.CellBounds, true);
            bool on = e.Value is true;
            var g = e.Graphics;
            var st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float bs = S(20f);
            var box = new RectangleF(e.CellBounds.X + (e.CellBounds.Width - bs) / 2f, e.CellBounds.Y + (e.CellBounds.Height - bs) / 2f, bs, bs);
            using (var path = Rounded(box, S(6f)))
            {
                if (on) { using var b = Gradient(box, Accent, Accent2, angle: 45f); g.FillPath(b, path); }
                else { using var b = new SolidBrush(Color.White); g.FillPath(b, path); using var p = new Pen(Color.FromArgb(188, 204, 212), S(1.2f)); g.DrawPath(p, path); }
            }
            if (on) Icons.Draw(g, "check", RectangleF.Inflate(box, -S(3f), -S(3f)), Color.White, 2.2f);
            g.Restore(st);
            e.Handled = true;
        };
    }

    public static void StyleGrid(DataGridView g)
    {
        g.BackgroundColor = Card;
        g.BorderStyle = BorderStyle.None;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.GridColor = GridLine;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = HeaderBg, ForeColor = Muted, Font = Caption,
            SelectionBackColor = HeaderBg, SelectionForeColor = Muted,
            Padding = Pad(8, 0, 6, 0), Alignment = DataGridViewContentAlignment.MiddleLeft,
        };
        g.ColumnHeadersHeight = S(40);
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Card, ForeColor = Text, Font = Body, SelectionBackColor = AccentLight,
            SelectionForeColor = Text, Padding = Pad(8, 0, 8, 0),
        };
        g.RowTemplate.Height = S(40);
        g.RowHeadersVisible = false;
        g.AllowUserToResizeRows = false;
        g.AllowUserToAddRows = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.MultiSelect = false;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.Font = Body;
        typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(g, true);
        // hover row tint
        int hot = -1;
        g.CellMouseEnter += (s, e) => { if (e.RowIndex == hot) return; int old = hot; hot = e.RowIndex; if (old >= 0 && old < g.RowCount) g.InvalidateRow(old); if (hot >= 0) g.InvalidateRow(hot); };
        g.MouseLeave += (s, e) => { int old = hot; hot = -1; if (old >= 0 && old < g.RowCount) g.InvalidateRow(old); };
        g.RowPrePaint += (s, e) =>
        {
            if (e.RowIndex == hot && !g.Rows[e.RowIndex].Selected)
                using (var b = new SolidBrush(Color.FromArgb(248, 252, 253))) e.Graphics.FillRectangle(b, e.RowBounds);
        };
    }
}

/// <summary>
/// One shared animation clock. It only ticks while something is moving, so an idle window costs nothing.
/// Animations are skipped on remote desktop sessions and when Windows has animations turned off.
/// </summary>
public static class Anim
{
    public static bool Enabled { get; set; } = SystemInformation.UIEffectsEnabled && !SystemInformation.TerminalServerSession && WindowsAnimationsOn();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool SystemParametersInfo(int action, int param, out bool value, int winIni);
    /// <summary>Windows Settings > Accessibility > Visual effects > "Animation effects".</summary>
    static bool WindowsAnimationsOn()
    {
        try { return !SystemParametersInfo(0x1042 /* SPI_GETCLIENTAREAANIMATION */, 0, out bool on, 0) || on; }
        catch { return true; }
    }
    static readonly System.Windows.Forms.Timer Clock = new() { Interval = 15 };
    static readonly List<Tween> Running = new();
    sealed class Tween { public object Key; public Stopwatch Watch; public int Ms; public Action<float> Step; public Action Done; }

    static Anim()
    {
        Clock.Tick += (s, e) =>
        {
            foreach (var t in Running.ToArray())
            {
                float p = Math.Min(1f, (float)t.Watch.Elapsed.TotalMilliseconds / t.Ms);
                try { t.Step(EaseOut(p)); } catch (ObjectDisposedException) { p = 1; }
                if (p >= 1) { Running.Remove(t); t.Done?.Invoke(); }
            }
            if (Running.Count == 0) Clock.Stop();
        };
    }

    /// <summary>Runs step(0..1, eased) over ms. A new run with the same key replaces the old one.</summary>
    public static void Run(object key, int ms, Action<float> step, Action done = null)
    {
        if (key != null) Running.RemoveAll(t => ReferenceEquals(t.Key, key));
        if (!Enabled || ms <= 0) { step(1); done?.Invoke(); return; }
        Running.Add(new Tween { Key = key, Watch = Stopwatch.StartNew(), Ms = ms, Step = step, Done = done });
        step(0);
        if (!Clock.Enabled) Clock.Start();
    }

    public static float EaseOut(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
}

/// <summary>Rounded button. Primary buttons are an indigo → violet gradient with a soft glow; hover fades in smoothly.</summary>
public class FlatButton : Control
{
    public Color BaseColor { get; set; } = Theme.Accent;
    public Color HoverColor { get; set; } = Theme.AccentDark;
    public Color BorderColor { get; set; } = Theme.Accent;
    public bool Gradient { get; set; }
    public float Radius { get; set; } = S(10f);
    float _hot;
    bool _hover, _down;

    public FlatButton()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        TabStop = true;
    }

    void Fade(bool on)
    {
        _hover = on;
        float from = _hot;
        Anim.Run(this, 160, p => { _hot = from + ((on ? 1 : 0) - from) * p; if (!IsDisposed) Invalidate(); });
    }
    protected override void OnMouseEnter(EventArgs e) { Fade(true); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _down = false; Fade(false); base.OnMouseLeave(e); }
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
        float lift = _down ? 0 : _hot * S(1f);
        // primary buttons sit on a soft coloured glow that grows on hover
        var r = Gradient ? new RectangleF(1, 1 - lift, Width - 2, Height - S(5f)) : new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (Gradient && Enabled)
            Theme.Shadow(g, r, Radius, (int)(14 + 14 * _hot), Theme.AccentBright);
        using var path = Theme.Rounded(r, Radius);
        if (Bare)
        {
            // inside a ButtonGroup: no frame of its own, just a soft tint on hover
            if (Enabled && (_hot > 0 || _down || Focused))
            {
                using var hp = Theme.Rounded(RectangleF.Inflate(r, -S(3f), -S(3f)), Radius - S(3f));
                using var hb = new SolidBrush(Color.FromArgb((int)(255 * Math.Max(_hot, _down || Focused ? 1 : 0)), _down ? Theme.AccentSoft : Theme.AccentLight));
                g.FillPath(hb, hp);
            }
        }
        else if (!Enabled && Gradient)
            using (var b = new SolidBrush(Color.FromArgb(214, 228, 233))) g.FillPath(b, path);
        else if (!Enabled)
        {
            // disabled: same shape as normal, lighter content, so it reads as "not now" instead of broken
            using (var b = new SolidBrush(Color.FromArgb(250, 252, 253))) g.FillPath(b, path);
            using (var p = new Pen(Theme.GridLine)) g.DrawPath(p, path);
        }
        else if (Gradient)
        {
            var a = Theme.Mix(Theme.Accent, Color.FromArgb(8, 145, 178), _hot);
            var b2 = Theme.Mix(Theme.Accent2, Color.FromArgb(13, 148, 136), _hot);
            if (_down) { a = Theme.AccentDark; b2 = Color.FromArgb(17, 94, 89); }
            using var br = Theme.Gradient(r, a, b2, angle: 0f);
            g.FillPath(br, path);
            // glossy top highlight
            using var hl = new LinearGradientBrush(r, Color.FromArgb(40, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f);
            g.FillPath(hl, path);
        }
        else
        {
            using var b = new SolidBrush(Theme.Mix(BaseColor, HoverColor, _down ? 1 : _hot));
            g.FillPath(b, path);
            using var p = new Pen(Theme.Mix(BorderColor, Focused ? Theme.Accent : Theme.Mix(BorderColor, Theme.Accent, 0.35f), Focused ? 1 : _hot), 1);
            g.DrawPath(p, path);
        }
        if (Focused && Gradient)
            using (var p = new Pen(Color.FromArgb(160, 255, 255, 255), S(1.5f))) g.DrawPath(p, Theme.Rounded(RectangleF.Inflate(r, -S(2f), -S(2f)), Radius - S(2f)));
        var tr = Rectangle.Round(r);
        var fg = Enabled ? (IconColor ?? ForeColor) : Gradient ? Color.White : DisabledInk;
        if (IconName == null && !DropArrow)
        {
            TextRenderer.DrawText(g, Text, Font, tr, Enabled ? ForeColor : Gradient ? Color.White : DisabledInk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return;
        }
        // icon + text (+ chevron), centred as one group
        int ic = S(18), gap = S(8), chev = S(12);
        int tw = string.IsNullOrEmpty(Text) ? 0 : TextRenderer.MeasureText(Text, Font).Width - S(6);
        int groupW = (IconName != null ? ic : 0) + (tw > 0 && IconName != null ? gap : 0) + tw + (DropArrow ? gap - 2 + chev : 0);
        float x = r.X + (r.Width - groupW) / 2f, cy = r.Y + r.Height / 2f;
        if (IconName != null) { Icons.Draw(g, IconName, new RectangleF(x, cy - ic / 2f, ic, ic), fg, 1.8f); x += ic + (tw > 0 ? gap : 0); }
        if (tw > 0)
        {
            TextRenderer.DrawText(g, Text, Font, new Rectangle((int)x - S(3), (int)r.Y, tw + S(8), (int)r.Height), Enabled ? ForeColor : Gradient ? Color.White : DisabledInk,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            x += tw;
        }
        if (DropArrow) Icons.Draw(g, "chevron", new RectangleF(x + gap - S(2), cy - chev / 2f, chev, chev), Enabled ? Theme.Mix(ForeColor, Color.White, 0.25f) : Theme.Faint, 2f);
    }

    static readonly Color DisabledInk = Color.FromArgb(160, 178, 188);
    /// <summary>Drawn without its own frame (used inside a <see cref="ButtonGroup"/>).</summary>
    public bool Bare { get; set; }
    /// <summary>Optional line icon (see <see cref="Icons"/>) drawn before the text.</summary>
    public string IconName { get; set; }
    public Color? IconColor { get; set; }
    /// <summary>Shows a small chevron after the text: the button opens a pop-out menu.</summary>
    public bool DropArrow { get; set; }
}

/// <summary>White rounded card with a soft shadow.</summary>
public class CardPanel : Panel
{
    public float Radius { get; set; } = S(14f);
    public CardPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Padding = Pad(20);
    }

    /// <summary>The card itself, inside the control (the edges hold the shadow).</summary>
    protected RectangleF Body => new(S(2.5f), S(1.5f), Width - S(5.5f), Height - S(7f));

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Theme.Shadow(g, Body, Radius, 9);
        using var path = Theme.Rounded(Body, Radius);
        using (var b = new SolidBrush(BackColor)) g.FillPath(b, path);
        using var p = new Pen(Theme.Border);
        g.DrawPath(p, path);
    }
}

/// <summary>A KPI tile: caption, a big number that counts up when it changes, and a small note. Coloured gradient strip on top.</summary>
public class StatTile : CardPanel
{
    readonly Label _caption, _value, _sub;
    static readonly Regex Number = new(@"-?[\d,]+(\.\d+)?", RegexOptions.Compiled);
    string _target = "0";
    public StatTile(string caption, Color accent)
    {
        Height = S(118);
        Padding = Pad(20, 16, 20, 12);
        _caption = Theme.Label(caption.ToUpperInvariant(), Theme.Caption, Theme.Muted);
        _value = Theme.Label("0", Theme.Big);
        _sub = Theme.Label("", Theme.Small, Theme.Muted);
        _caption.Location = Pt(22, 22);
        _value.Location = Pt(18, 42);
        _sub.Location = Pt(22, 86);
        _fullCaption = _caption.Text;
        _caption.AutoSize = false; _caption.AutoEllipsis = true; _caption.Height = S(16);
        _sub.AutoSize = false; _sub.AutoEllipsis = true; _sub.Height = S(20);
        Controls.AddRange(new Control[] { _caption, _value, _sub });
        AccentColor = accent;
    }
    static readonly Font[] ValueFonts = { Theme.Big, new(Theme.FontName, 18f, FontStyle.Bold), new(Theme.FontName, 15f, FontStyle.Bold), new(Theme.FontName, 13f, FontStyle.Bold) };
    readonly string _fullCaption;
    /// <summary>Caption used when the tile is too narrow for the full one (e.g. on a 1366 px laptop).</summary>
    public string ShortCaption { get; set; }
    protected override void OnResize(EventArgs e) { base.OnResize(e); FitText(); }
    /// <summary>Keeps everything inside the tile: a shorter caption and a smaller figure when space is tight.</summary>
    void FitText()
    {
        if (_caption == null) return;
        _sub.Width = Math.Max(S(20), Width - S(40));
        int step = NeededStep();
        bool shortCap = NeedsShort();
        if (_row != null)
        {
            // tiles in one row share a figure size and a caption style, so they line up
            step = _row.Max(t => t.NeededStep());
            shortCap = _row.Any(t => t.NeedsShort());
            foreach (var t in _row) if (t != this) { t.SetStep(step); t.SetCaption(shortCap); }
        }
        SetStep(step);
        SetCaption(shortCap);
    }
    int CaptionRoom => Width - S(22) - S(IconName != null ? 66 : 44);
    bool NeedsShort() => ShortCaption != null && TextRenderer.MeasureText(_fullCaption, Theme.Caption).Width > CaptionRoom;
    void SetCaption(bool shortCap)
    {
        _caption.Text = shortCap && ShortCaption != null ? ShortCaption.ToUpperInvariant() : _fullCaption;
        _caption.Width = Math.Max(S(20), CaptionRoom);
    }
    int NeededStep()
    {
        int room = Width - S(38);
        for (int i = 0; i < ValueFonts.Length; i++) if (TextRenderer.MeasureText(_target ?? "", ValueFonts[i]).Width <= room) return i;
        return ValueFonts.Length - 1;
    }
    void SetStep(int i)
    {
        var font = ValueFonts[i];
        if (_value.Font != font) { _value.Font = font; _value.Top = S(42) + (int)((Theme.Big.Height - font.Height) * 0.6f); }
    }
    StatTile[] _row;
    /// <summary>Makes the tiles of one row always use the same figure size.</summary>
    public static void SameSize(params StatTile[] tiles) { foreach (var t in tiles) t._row = tiles; }
    public Color AccentColor { get; set; }
    /// <summary>Optional line icon (see Icons) shown top right.</summary>
    public string IconName { get; set; }
    public string Value
    {
        get => _target;
        set
        {
            var old = _value.Text;
            _target = value;
            FitText();
            var mNew = Number.Match(value ?? "");
            var mOld = Number.Match(old ?? "");
            if (!mNew.Success || !decimal.TryParse(mNew.Value.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var to))
            { _value.Text = value; return; }
            decimal.TryParse(mOld.Success ? mOld.Value.Replace(",", "") : "0", NumberStyles.Number, CultureInfo.InvariantCulture, out var from);
            int decimals = mNew.Groups[1].Success ? mNew.Groups[1].Value.Length - 1 : 0;
            string fmt = "#,0" + (decimals > 0 ? "." + new string('0', decimals) : "");
            Anim.Run(_value, from == to ? 0 : 700, p =>
            {
                if (_value.IsDisposed) return;
                var v = from + (to - from) * (decimal)p;
                _value.Text = p >= 1 ? _target : value.Substring(0, mNew.Index) + v.ToString(fmt, CultureInfo.InvariantCulture) + value[(mNew.Index + mNew.Length)..];
            });
        }
    }
    public string Sub { get => _sub.Text; set => _sub.Text = value; }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var b = Body;
        // gradient strip along the top, clipped to the card's rounded corners
        using var clip = Theme.Rounded(b, Radius);
        g.SetClip(clip);
        using (var br = Theme.Gradient(new RectangleF(b.X, b.Y, b.Width, S(4f)), AccentColor, Theme.Mix(AccentColor, Theme.Accent2, 0.6f), angle: 0f))
            g.FillRectangle(br, b.X, b.Y, b.Width, S(4f));
        g.ResetClip();
        if (IconName != null)
        {
            // line icon in a tinted circle, top right
            var c = new RectangleF(b.Right - S(52f), b.Y + S(16f), S(34f), S(34f));
            using (var halo = Theme.Gradient(c, Color.FromArgb(28, AccentColor), Color.FromArgb(56, AccentColor), angle: 45f)) g.FillEllipse(halo, c);
            Icons.Draw(g, IconName, RectangleF.Inflate(c, -S(9f), -S(9f)), AccentColor, 1.8f);
        }
        else
        {
            using (var dot = new SolidBrush(AccentColor)) g.FillEllipse(dot, b.Right - S(30f), b.Y + S(18f), S(10f), S(10f));
            using (var halo = new SolidBrush(Color.FromArgb(40, AccentColor))) g.FillEllipse(halo, b.Right - S(35f), b.Y + S(13f), S(20f), S(20f));
        }
    }
}

/// <summary>A rounded input frame for a borderless TextBox / NumericUpDown / ComboBox, glowing indigo while focused.</summary>
public class InputBox : Panel
{
    readonly Control _input;
    float _focus;
    public InputBox(Control input, int width)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _input = input;
        if (input is TextBox tb) tb.BorderStyle = BorderStyle.None;
        if (input is NumericUpDown nu) nu.BorderStyle = BorderStyle.None;
        if (input is ComboBox cb) cb.FlatStyle = FlatStyle.Flat;
        input.BackColor = Color.White;
        Width = width;
        bool tall = input is TextBox { Multiline: true };
        Height = tall ? Math.Max(S(54), input.Height + S(14)) : Math.Max(S(36), input.PreferredSize.Height + S(10));
        Padding = Pad(10, 0, 8, 0);
        input.Width = width - S(20);
        if (tall) { input.Location = Pt(10, 7); input.Height = Height - S(14); }
        else input.Location = new Point(S(10), (Height - input.PreferredSize.Height) / 2 + (input is TextBox ? S(1) : 0));
        if (input is DateTimePicker dtp)
        {
            // hide the picker's own 3D border so only our rounded box shows
            dtp.Location = new Point(S(6), (Height - dtp.Height) / 2);
            dtp.Width = width - S(12);
            int e2 = S(2);
            dtp.Region = new Region(new Rectangle(e2, e2, dtp.Width - 2 * e2, dtp.Height - 2 * e2));
            dtp.SizeChanged += (s, e) => dtp.Region = new Region(new Rectangle(e2, e2, dtp.Width - 2 * e2, dtp.Height - 2 * e2));
        }
        input.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        Controls.Add(input);
        Margin = input.Margin;
        input.Enter += (s, e) => Glow(true);
        input.Leave += (s, e) => Glow(false);
    }
    public Control Input => _input;
    /// <summary>Colour around the rounded corners when the box sits on something painted (not its parent's colour).</summary>
    public Color? Surround { get; set; }
    string _icon;
    /// <summary>A line icon at the left of the box (e.g. "search"); the text moves right to make room.</summary>
    public string IconName
    {
        get => _icon;
        set { if (_icon == null && value != null) { _input.Left += S(24); _input.Width -= S(24); } _icon = value; Invalidate(); }
    }
    void Glow(bool on) { float from = _focus; Anim.Run(this, 140, p => { _focus = from + ((on ? 1 : 0) - from) * p; if (!IsDisposed) Invalidate(); }); }
    protected override void OnClick(EventArgs e) { _input.Focus(); base.OnClick(e); }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Surround ?? Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float e1 = S(1.5f);
        var r = new RectangleF(e1, e1, Width - 2 * e1 - 0.5f, Height - 2 * e1 - 0.5f);
        if (_focus > 0)
            using (var ring = Theme.Rounded(RectangleF.Inflate(r, S(1.2f), S(1.2f)), S(10f)))
            using (var p = new Pen(Color.FromArgb((int)(80 * _focus), Theme.AccentBright), S(3f))) g.DrawPath(p, ring);
        using var path = Theme.Rounded(r, S(9f));
        using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
        using (var p = new Pen(Theme.Mix(Theme.Border, Theme.Accent, _focus), Math.Max(1f, S(1f)))) g.DrawPath(p, path);
        if (_icon != null) Icons.Draw(g, _icon, new RectangleF(S(11f), (Height - S(18f)) / 2f, S(18f), S(18f)), Theme.Mix(Theme.Muted, Theme.Accent, _focus), 1.8f);
    }
}

/// <summary>Base class for pages shown in the main window.</summary>
public class Page : UserControl
{
    public virtual string Title => "";
    public virtual string Subtitle => "";
    /// <summary>Figures shown on the right of the page header (empty for most pages).</summary>
    public virtual IReadOnlyList<HeaderStat> HeaderStats => null;
    public virtual void OnShown() { }
    public Page()
    {
        BackColor = Theme.Bg;
        Font = Theme.Body;
        DoubleBuffered = true;
        Padding = Pad(28, 8, 28, 24);
        AutoScaleMode = AutoScaleMode.None;   // sizes are scaled by the app itself (see Dpi)
    }

    /// <summary>Runs a page command from a keyboard shortcut (see Shortcuts). Returns true when the page handled it.</summary>
    public virtual bool RunCommand(string id) => false;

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

/// <summary>Friendly empty state: an icon in a soft circle, a title and one line of help.</summary>
public class EmptyState : Control
{
    string _icon = "sheet", _title = "", _text = "";
    static readonly Font TitleFont = new(Theme.FontName, 13f, FontStyle.Bold);
    public EmptyState()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
    }
    public void Set(string icon, string title, string text) { _icon = icon; _title = title; _text = text; AccessibleName = title + ". " + text; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cx = Width / 2f, cy = Height / 2f - S(40f);
        var circle = new RectangleF(cx - S(36f), cy - S(36f), S(72f), S(72f));
        using (var b = Theme.Gradient(circle, Theme.AccentLight, Theme.AccentSoft, angle: 45f)) g.FillEllipse(b, circle);
        Icons.Draw(g, _icon, RectangleF.Inflate(circle, -S(20f), -S(20f)), Theme.Accent, 2f);
        var tr = new Rectangle(0, (int)(cy + S(48f)), Width, S(28));
        TextRenderer.DrawText(g, _title, TitleFont, tr, Theme.Text, TextFormatFlags.HorizontalCenter);
        int tw = Math.Min(S(520), Width - S(40));
        var br = new Rectangle((Width - tw) / 2, (int)(cy + S(80f)), tw, S(66));
        TextRenderer.DrawText(g, _text, Theme.Body, br, Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
    }
}


/// <summary>
/// Several buttons joined in one rounded frame with thin dividers (like undo | redo | history).
/// Labels can sit in it too (page number, zoom %).
/// </summary>
public class ButtonGroup : Panel
{
    public ButtonGroup(params Control[] items)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
        Height = S(38);
        Margin = Pad(0, 0, 8, 0);
        int x = 1;
        foreach (var c in items)
        {
            if (c is FlatButton b) { b.Bare = true; b.Radius = S(9f); b.Margin = new Padding(0); }
            if (c is Label l) { l.BackColor = Color.White; l.AutoSize = false; l.TextAlign = ContentAlignment.MiddleCenter; }
            c.Location = new Point(x, 1);
            c.Height = Height - 2;
            Controls.Add(c);
            x += c.Width + 1;
        }
        Width = x;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Theme.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using var path = Theme.Rounded(r, S(10f));
        using (var b = new SolidBrush(Color.White)) g.FillPath(b, path);
        g.SmoothingMode = SmoothingMode.None;
        using (var p = new Pen(Theme.GridLine))
            for (int i = 0; i < Controls.Count - 1; i++) { int dx = Controls[i].Right; g.DrawLine(p, dx, S(8), dx, Height - S(9)); }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var p = new Pen(Theme.Border)) g.DrawPath(p, path);
    }
}

/// <summary>An on/off switch with a sliding knob.</summary>
public class Toggle : Control
{
    bool _on;
    float _t;
    public event EventHandler CheckedChanged;
    public Toggle()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = Sz(44, 24);
        Cursor = Cursors.Hand;
        TabStop = true;
    }
    public bool Checked
    {
        get => _on;
        set
        {
            if (_on == value) return;
            _on = value;
            float from = _t;
            Anim.Run(this, 160, p => { _t = from + ((_on ? 1 : 0) - from) * p; if (!IsDisposed) Invalidate(); });
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }
    protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) { Checked = !Checked; e.Handled = true; } base.OnKeyDown(e); }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float m = S(2f);
        var track = new RectangleF(m, m, Width - 2 * m, Height - 2 * m);
        if (Focused)
            using (var ring = Theme.Rounded(RectangleF.Inflate(track, S(1.5f), S(1.5f)), track.Height / 2 + S(1.5f)))
            using (var p = new Pen(Color.FromArgb(90, Theme.AccentBright), S(2.5f))) g.DrawPath(p, ring);
        using (var path = Theme.Rounded(track, track.Height / 2))
        using (var b = new SolidBrush(Theme.Mix(Color.FromArgb(203, 215, 222), Theme.Accent, _t))) g.FillPath(b, path);
        float d = track.Height - 2 * m, x = track.X + m + _t * (track.Width - d - 2 * m);
        using (var sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillEllipse(sh, x, track.Y + m * 1.5f, d, d);
        using (var k = new SolidBrush(Color.White)) g.FillEllipse(k, x, track.Y + m, d, d);
    }
}

/// <summary>A soft tinted note with an icon: tips, warnings.</summary>
public class Callout : Control
{
    readonly string _icon;
    readonly Color _tone;
    public Callout(string icon, string text, Color tone, int width)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _icon = icon; _tone = tone; Text = text; Width = width; Font = Theme.Small;
        Height = TextRenderer.MeasureText(text, Font, new Size(width - S(52), 0), TextFormatFlags.WordBreak).Height + S(22);
        AccessibleName = text;
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Dock == DockStyle.Fill || Dock == DockStyle.None)
        {
            int h = TextRenderer.MeasureText(Text, Font, new Size(Math.Max(S(60), Width - S(52)), 0), TextFormatFlags.WordBreak).Height + S(22);
            if (Dock == DockStyle.None) Height = h;
            else if (Parent != null && Parent.Height != h + Parent.Padding.Vertical) Parent.Height = h + Parent.Padding.Vertical;
        }
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Color.White);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        using (var path = Theme.Rounded(r, S(9f)))
        {
            using (var b = new SolidBrush(Theme.Mix(Color.White, _tone, 0.07f))) g.FillPath(b, path);
            using (var p = new Pen(Theme.Mix(Color.White, _tone, 0.25f))) g.DrawPath(p, path);
        }
        Icons.Draw(g, _icon, RcF(12, 11, 18, 18), _tone, 1.8f);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(S(40), S(11), Width - S(52), Height - S(18)), Theme.Mix(_tone, Theme.Text, 0.35f), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
    }
}

/// <summary>Keyboard hints as little key caps: [Enter] Print  [Esc] Close.</summary>
public class KeyHints : Control
{
    readonly (string key, string what)[] _items;
    public KeyHints(int width, params (string key, string what)[] items)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        _items = items; Width = width; Font = Theme.Small;
        Height = Layout(null);
        AccessibleName = string.Join(", ", items.Select(i => i.key + " " + i.what));
    }
    int Layout(Graphics g)
    {
        int x = 0, y = 0;
        foreach (var (key, what) in _items)
        {
            int kw = TextRenderer.MeasureText(key, Theme.Caption).Width + S(8), ww = TextRenderer.MeasureText(what, Font).Width;
            if (x > 0 && x + kw + ww + S(6) > Width) { x = 0; y += S(28); }
            if (g != null)
            {
                var chip = new RectangleF(x + 0.5f, y + S(2.5f), kw, S(20f));
                using (var path = Theme.Rounded(chip, S(5f)))
                {
                    using (var b = new SolidBrush(Theme.HeaderBg)) g.FillPath(b, path);
                    using (var p = new Pen(Theme.Border)) g.DrawPath(p, path);
                    using (var p = new Pen(Theme.Border, S(2f))) g.DrawLine(p, chip.X + S(4f), chip.Bottom, chip.Right - S(4f), chip.Bottom);
                }
                TextRenderer.DrawText(g, key, Theme.Caption, Rectangle.Round(chip), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, what, Font, new Point(x + kw + S(5), y + S(5)), Theme.Muted, TextFormatFlags.NoPrefix);
            }
            x += kw + ww + S(16);
        }
        return y + S(26);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Color.White);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Layout(e.Graphics);
    }
}

/// <summary>
/// Keeps a Fill grid's text from being cut off ("₪ 4,18…"): every column gets at least the width of its header and its
/// widest cell, spare room is shared out by FillWeight. When even that is too wide, the columns named in dropOrder are
/// hidden one by one (least important first), and only then does the grid scroll sideways.
/// Call Refresh() after the rows change; resizing only re-runs the cheap part.
/// </summary>
public sealed class ColumnFitter
{
    readonly DataGridView _g;
    readonly string[] _drop;
    readonly Dictionary<DataGridViewColumn, int> _need = new();
    readonly Dictionary<DataGridViewColumn, float> _weight = new();
    bool _busy;
    /// <summary>A column that should take more (or less) of the spare room than its content alone asks for.</summary>
    public ColumnFitter Weight(string column, float factor) { if (_g.Columns[column] is { } c) _weight[c] = factor; return this; }
    public ColumnFitter(DataGridView g, params string[] dropOrder)
    {
        _g = g; _drop = dropOrder;
        g.Resize += (s, e) => Apply();
    }
    public void Refresh()
    {
        _need.Clear();
        foreach (DataGridViewColumn c in _g.Columns)
        {
            int w = TextRenderer.MeasureText(c.HeaderText, Theme.Caption).Width + S(22);
            int n = 0;
            foreach (DataGridViewRow r in _g.Rows)
            {
                if (r.IsNewRow || n++ > 400) break;
                var cell = r.Cells[c.Index];
                var text = cell.FormattedValue?.ToString();
                if (string.IsNullOrEmpty(text) || cell is DataGridViewCheckBoxCell) continue;
                w = Math.Max(w, TextRenderer.MeasureText(text, cell.InheritedStyle.Font ?? Theme.Body).Width + S(22));
            }
            _need[c] = w;
        }
        Apply();
    }
    void Apply()
    {
        if (_busy || _need.Count == 0 || _g.ClientSize.Width <= 0) return;
        _busy = true;
        try
        {
            int room = _g.ClientSize.Width - (_g.RowHeadersVisible ? _g.RowHeadersWidth : 0) - SystemInformation.VerticalScrollBarWidth - 2;
            foreach (var name in _drop) if (_g.Columns[name] is { } c) c.Visible = true;
            int total = _g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).Sum(c => _need.GetValueOrDefault(c, S(40)));
            foreach (var name in _drop)
            {
                if (total <= room) break;
                if (_g.Columns[name] is { Visible: true } c) { c.Visible = false; total -= _need.GetValueOrDefault(c, S(40)); }
            }
            // weights follow what each column needs, so the grid's fill never squeezes a column below its minimum
            // (it overflows into a sideways scrollbar when it has to clamp one)
            foreach (DataGridViewColumn c in _g.Columns)
            {
                int need = Math.Max(S(20), _need.GetValueOrDefault(c, S(40)));
                c.MinimumWidth = need;
                if (c.AutoSizeMode is DataGridViewAutoSizeColumnMode.Fill or DataGridViewAutoSizeColumnMode.NotSet && _g.AutoSizeColumnsMode == DataGridViewAutoSizeColumnsMode.Fill)
                    c.FillWeight = need * (_weight.TryGetValue(c, out var w) ? w : 1f);
            }
        }
        finally { _busy = false; }
    }
}

/// <summary>A scrolling panel that doesn't jump when something inside it is clicked (WinForms scrolls the clicked control's top into view).</summary>
public class SteadyScrollPanel : Panel
{
    // a click keeps the page still; Tab still brings the next field into view
    protected override Point ScrollToControl(Control activeControl) =>
        MouseButtons != MouseButtons.None ? DisplayRectangle.Location : base.ScrollToControl(activeControl);
}
