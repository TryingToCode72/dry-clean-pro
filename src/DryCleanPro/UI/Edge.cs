namespace DryCleanPro.UI;

/// <summary>
/// A draggable edge between two sections of a page. It resizes the docked section next to it (left, right, top or bottom);
/// the size is remembered (setting "split.&lt;key&gt;", in 100 % pixels), kept between a minimum and what leaves the other
/// section its minimum, and a double-click puts it back to the default. Settings > "Reset section sizes" clears them all.
/// </summary>
public sealed class Edge : Splitter
{
    readonly Control _panel;
    readonly string _key;
    readonly Func<int> _default;
    readonly int _min, _otherMin;
    bool _hover, _applying, _auto;
    int _want;
    long _lastDown, _resetAt;
    Point _lastAt;      // the size asked for (saved, default or dragged); the window may only have room for less right now
    public static event Action ResetAll;

    Edge(Control panel, string key, Func<int> defaultSize, int min, int otherMin, int thickness)
    {
        _panel = panel; _key = key; _default = defaultSize; _min = min; _otherMin = otherMin;
        Dock = panel.Dock;
        BackColor = Theme.Bg;
        Cursor = Dock is DockStyle.Left or DockStyle.Right ? Cursors.VSplit : Cursors.HSplit;
        if (Dock is DockStyle.Left or DockStyle.Right) Width = thickness; else Height = thickness;
        MinSize = min; MinExtra = otherMin;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AccessibleName = "Drag to resize";
        TabStop = false;
        SplitterMoved += (s, e) =>
        {
            if (_applying) return;
            // the first click of a double-click starts a drag that ends after the reset: keep the reset
            if (Environment.TickCount64 - _resetAt < 800) { Apply(_want); return; }
            _auto = false; _want = Size_; Save();
        };
        ResetAll += OnReset;
        Disposed += (s, e) => ResetAll -= OnReset;
    }

    /// <summary>Puts an edge on the inner side of a docked section. Call after the section and the fill control are in
    /// parent.Controls; the edge is placed between them in the docking order. Sizes are in scaled pixels.</summary>
    public static Edge Attach(Control panel, string key, int defaultSize, int min, int otherMin, int thickness = 0) =>
        Attach(panel, key, () => defaultSize, min, otherMin, thickness);

    /// <summary>The same, with a default that follows the page (e.g. 42 % of its width) until the edge is dragged.</summary>
    public static Edge Attach(Control panel, string key, Func<int> defaultSize, int min, int otherMin, int thickness = 0)
    {
        var parent = panel.Parent ?? throw new InvalidOperationException("Add the section to its parent first.");
        var e = new Edge(panel, key, defaultSize, min, otherMin, thickness > 0 ? thickness : S(12));
        parent.Controls.Add(e);
        // docking runs from the last control to the first: the section must come after the edge, the fill before it
        parent.Controls.SetChildIndex(e, parent.Controls.GetChildIndex(panel));
        var saved = App.Db.Get("split." + key);
        e._auto = !(int.TryParse(saved, out var v) && v > 0);
        e.Apply(e._auto ? defaultSize() : (int)Math.Round(v * Dpi.Scale));
        parent.Resize += (s, ev) => e.Apply(e._auto ? defaultSize() : e._want);
        return e;
    }

    bool Vertical => Dock is DockStyle.Left or DockStyle.Right;
    int Room => Vertical ? Parent?.ClientSize.Width ?? 0 : Parent?.ClientSize.Height ?? 0;
    int Size_ { get => Vertical ? _panel.Width : _panel.Height; set { if (Vertical) _panel.Width = value; else _panel.Height = value; } }

    void Apply(int size)
    {
        _want = size;
        _applying = true;
        try
        {
            int room = Room;
            int max = room > 0 ? Math.Max(_min, room - _otherMin - (Vertical ? Width : Height)) : int.MaxValue;
            Size_ = Math.Clamp(size, _min, max);
        }
        finally { _applying = false; }
    }

    void Save() => App.Db.Set("split." + _key, ((int)Math.Round(Size_ / Dpi.Scale)).ToString());

    void ResetThis()
    {
        App.Db.Set("split." + _key, "");
        _auto = true;
        Apply(_default());
    }

    void OnReset() { if (!IsDisposed) { _auto = true; Apply(_default()); } }

    /// <summary>Settings: every edge back to its default.</summary>
    public static void Reset()
    {
        foreach (var k in App.Db.SettingKeys().Where(k => k.StartsWith("split.")).ToList()) App.Db.Set(k, "");
        ResetAll?.Invoke();
    }

    // a double-click puts this one edge back (the Splitter takes the mouse on the first click, so it never sees DoubleClick)
    protected override void OnMouseDown(MouseEventArgs e)
    {
        long now = Environment.TickCount64;
        bool twice = e.Clicks >= 2 || (now - _lastDown <= SystemInformation.DoubleClickTime && Math.Abs(Cursor.Position.X - _lastAt.X) <= S(4) && Math.Abs(Cursor.Position.Y - _lastAt.Y) <= S(4));
        _lastDown = now; _lastAt = Cursor.Position;
        if (e.Button == MouseButtons.Left && twice) { _lastDown = 0; _resetAt = now; ResetThis(); return; }
        base.OnMouseDown(e);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        // a short grip in the middle, stronger under the mouse
        var c = _hover ? Theme.Accent : Theme.Faint;
        int len = S(36), t = S(_hover ? 4 : 3);
        var r = Vertical
            ? new Rectangle((Width - t) / 2, (Height - len) / 2, t, len)
            : new Rectangle((Width - len) / 2, (Height - t) / 2, len, t);
        using var p = Theme.Rounded(r, t / 2f);
        using var b = new SolidBrush(c);
        g.FillPath(b, p);
    }
}
