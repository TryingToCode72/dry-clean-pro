using System.Drawing.Drawing2D;
using DryClean.Core;

namespace DryCleanPro.UI;

/// <summary>
/// The app PIN (asked when the app opens and after "Lock") and the card-info password (asked before Info 1-3 are shown,
/// printed on credit tags or exported). Only salted hashes are kept (see <see cref="Passwords"/>); Info 1-3 themselves
/// stay encrypted in the database with Windows DPAPI.
/// </summary>
public static class Security
{
    const string PinKey = "pin_hash", CardKey = "card_password_hash";
    /// <summary>How long card info stays unlocked after the password was typed.</summary>
    public static readonly TimeSpan CardWindow = TimeSpan.FromMinutes(5);

    public static bool HasPin => App.Db.Get(PinKey).Length > 0;
    public static bool CheckPin(string pin) => Passwords.Verify(pin, App.Db.Get(PinKey));
    public static void SetPin(string pin) => App.Db.Set(PinKey, Passwords.Hash(pin));

    public static bool HasCardPassword => App.Db.Get(CardKey).Length > 0;
    public static bool CheckCardPassword(string pw) => Passwords.Verify(pw, App.Db.Get(CardKey));
    public static void SetCardPassword(string pw) => App.Db.Set(CardKey, Passwords.Hash(pw));

    static DateTime _cardUntil = DateTime.MinValue;
    static System.Windows.Forms.Timer _relock;
    public static bool CardUnlocked => DateTime.Now < _cardUntil;
    /// <summary>Raised when card info is unlocked or locked again (pages mask or show Info 1-3).</summary>
    public static event Action CardLockChanged;

    public static void LockCard()
    {
        bool was = CardUnlocked;
        _cardUntil = DateTime.MinValue;
        _relock?.Stop();
        if (was) CardLockChanged?.Invoke();
    }

    static void Unlocked()
    {
        _cardUntil = DateTime.Now + CardWindow;
        if (_relock == null)
        {
            _relock = new System.Windows.Forms.Timer { Interval = 5000 };
            _relock.Tick += (s, e) => { if (!CardUnlocked) LockCard(); };
        }
        _relock.Start();
        CardLockChanged?.Invoke();
    }

    static TextBox PasswordBox() => new() { UseSystemPasswordChar = true, Width = S(190), Font = Theme.Body };

    /// <summary>
    /// Asks for the card-info password (or, the first time, to choose one). True when card info may be used.
    /// It then stays unlocked for a few minutes, so printing straight after showing the info doesn't ask again.
    /// </summary>
    public static bool UnlockCard(IWin32Window owner, string why)
    {
        if (CardUnlocked) { Unlocked(); return true; }
        if (!HasCardPassword)
        {
            var a = PasswordBox(); var b = PasswordBox();
            while (true)
            {
                if (!Ask.Fields(owner, "Choose a card info password", why + "\n\nCard info is protected by its own password. Choose one now (at least 4 characters). " +
                        "It can also reset the app PIN, so keep it somewhere safe.", "Save password", ("Password", a), ("Type it again", b))) return false;
                if (a.Text.Length < 4) { Ask.Show(owner, "Use at least 4 characters.", "Card info password", MessageBoxButtons.OK, MessageBoxIcon.Warning); continue; }
                if (a.Text != b.Text) { Ask.Show(owner, "The two passwords are not the same.", "Card info password", MessageBoxButtons.OK, MessageBoxIcon.Warning); b.Text = ""; continue; }
                SetCardPassword(a.Text);
                Unlocked();
                return true;
            }
        }
        var box = PasswordBox();
        for (int tries = 0; tries < 3; tries++)
        {
            box.Text = "";
            if (!Ask.Fields(owner, "Card info password", why + (tries > 0 ? "\n\nThat password was not right. Try again." : ""), "Unlock", ("Password", box))) return false;
            if (CheckCardPassword(box.Text)) { Unlocked(); return true; }
        }
        Ask.Show(owner, "Wrong password three times. Card info stays hidden.", "Card info password", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    /// <summary>Settings: change the PIN (asks for the current one).</summary>
    public static void ChangePin(IWin32Window owner)
    {
        var cur = PasswordBox(); var a = PasswordBox(); var b = PasswordBox();
        foreach (var t in new[] { cur, a, b }) { t.Width = S(120); t.MaxLength = 8; t.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; }; }
        while (true)
        {
            if (!Ask.Fields(owner, "Change the PIN", "The PIN is asked every time the app opens and after it locks. 4 to 8 digits.", "Change PIN",
                    ("Current PIN", cur), ("New PIN", a), ("New PIN again", b))) return;
            if (!CheckPin(cur.Text)) { Ask.Show(owner, "The current PIN is not right.", "Change the PIN", MessageBoxButtons.OK, MessageBoxIcon.Warning); cur.Text = ""; continue; }
            if (!Passwords.ValidPin(a.Text)) { Ask.Show(owner, "The new PIN must be 4 to 8 digits.", "Change the PIN", MessageBoxButtons.OK, MessageBoxIcon.Warning); continue; }
            if (a.Text != b.Text) { Ask.Show(owner, "The two new PINs are not the same.", "Change the PIN", MessageBoxButtons.OK, MessageBoxIcon.Warning); b.Text = ""; continue; }
            SetPin(a.Text);
            Toast.Show(owner as Form ?? Form.ActiveForm, "PIN changed");
            return;
        }
    }

    /// <summary>Settings: change (or set) the card-info password.</summary>
    public static void ChangeCardPassword(IWin32Window owner)
    {
        var cur = PasswordBox(); var a = PasswordBox(); var b = PasswordBox();
        bool has = HasCardPassword;
        while (true)
        {
            var fields = has ? new[] { ("Current password", (Control)cur), ("New password", a), ("Type it again", b) } : new[] { ("Password", (Control)a), ("Type it again", b) };
            if (!Ask.Fields(owner, has ? "Change the card info password" : "Set a card info password",
                    "Asked before card info (Info 1-3) is shown, printed on credit tags or exported. At least 4 characters. It can also reset a forgotten PIN.",
                    has ? "Change password" : "Save password", fields)) return;
            if (has && !CheckCardPassword(cur.Text)) { Ask.Show(owner, "The current password is not right.", "Card info password", MessageBoxButtons.OK, MessageBoxIcon.Warning); cur.Text = ""; continue; }
            if (a.Text.Length < 4) { Ask.Show(owner, "Use at least 4 characters.", "Card info password", MessageBoxButtons.OK, MessageBoxIcon.Warning); continue; }
            if (a.Text != b.Text) { Ask.Show(owner, "The two passwords are not the same.", "Card info password", MessageBoxButtons.OK, MessageBoxIcon.Warning); b.Text = ""; continue; }
            SetCardPassword(a.Text);
            LockCard();
            Toast.Show(owner as Form ?? Form.ActiveForm, has ? "Card info password changed" : "Card info password saved");
            return;
        }
    }

    // ------------------------------------------------------------------ lock after a while without use
    static long _lastInput = Environment.TickCount64;
    public static int AutoLockMinutes { get; set; }

    sealed class InputWatch : IMessageFilter
    {
        public bool PreFilterMessage(ref Message m)
        {
            // keys, clicks, wheel and mouse moves count as "in use"
            if (m.Msg is 0x0100 or 0x0104 or 0x0200 or 0x0201 or 0x0204 or 0x020A) _lastInput = Environment.TickCount64;
            return false;
        }
    }

    /// <summary>Locks the main window after the chosen number of idle minutes (Settings > Security).</summary>
    static Action _lockNow;
    static bool _watching;

    public static void WatchIdle(Action lockNow)
    {
        AutoLockMinutes = App.Db.GetInt("auto_lock_minutes");
        _lockNow = lockNow;                 // the window may be rebuilt: the watcher then locks the new one
        _lastInput = Environment.TickCount64;
        if (_watching) return;
        _watching = true;
        Application.AddMessageFilter(new InputWatch());
        var t = new System.Windows.Forms.Timer { Interval = 10_000 };
        t.Tick += (s, e) =>
        {
            if (AutoLockMinutes <= 0) return;
            if (Environment.TickCount64 - _lastInput >= AutoLockMinutes * 60_000L) { _lastInput = Environment.TickCount64; _lockNow?.Invoke(); }
        };
        t.Start();
    }
}

/// <summary>
/// The PIN screen: a calm teal backdrop with one white card, the logo, PIN dots and a number pad (click or type).
/// First run: choose a PIN, type it again, then (optionally) the card info password.
/// </summary>
public sealed class LockScreen : Form
{
    enum Mode { Unlock, NewPin, ConfirmPin, CardPassword }
    Mode _mode;
    string _pin = "", _firstPin = "";
    string _message = "", _error = "";
    int _fails;
    long _blockedUntil;
    float _shake;
    readonly List<FlatButton> _keys = new();
    readonly FlatButton _forgot, _quit, _skip, _finish;
    readonly InputBox _pw1, _pw2;
    readonly Label _pw1Label, _pw2Label;
    readonly System.Windows.Forms.Timer _tick = new() { Interval = 500 };
    static readonly Font NameFont = new(Theme.FontName, 16f, FontStyle.Bold), KeyFont = new(Theme.FontName, 15f), MsgFont = new(Theme.FontName, 10.5f);
    readonly bool _startup;

    static int CardW => S(392);
    static int CardH => S(566);
    Rectangle Card => new((ClientSize.Width - CardW) / 2, Math.Max(S(16), (ClientSize.Height - CardH) / 2 - S(10)), CardW, CardH);

    /// <summary>Shows the PIN screen. At start-up (owner null) it covers the screen; later it covers the main window. True = unlocked.</summary>
    public static bool Run(Form owner)
    {
        using var f = new LockScreen(owner == null);
        if (owner != null) { f.StartPosition = FormStartPosition.Manual; f.Bounds = owner.WindowState == FormWindowState.Minimized ? Screen.FromControl(owner).WorkingArea : owner.Bounds; }
        return f.ShowDialog(owner) == DialogResult.OK;
    }

    LockScreen(bool startup)
    {
        _startup = startup;
        Text = App.WindowTitle;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen.WorkingArea;
        ShowInTaskbar = startup;
        KeyPreview = true;
        DoubleBuffered = true;
        BackColor = Theme.SidebarTop;
        Font = Theme.Body;
        AutoScaleMode = AutoScaleMode.None;
        if (Brand.AppIcon != null) Icon = Brand.AppIcon;

        for (int i = 0; i < 12; i++)
        {
            string label = i switch { 9 => "", 10 => "0", 11 => "", _ => (i + 1).ToString() };
            FlatButton b;
            if (i == 9) { b = Theme.Secondary(""); b.IconName = "left"; b.IconColor = Theme.Muted; b.AccessibleName = "Delete last digit"; }
            else if (i == 11) { b = Theme.Primary(""); b.IconName = "check"; b.IconColor = Color.White; b.AccessibleName = "OK"; }
            else { b = Theme.Secondary(label); b.Font = KeyFont; b.AccessibleName = label; }
            b.Size = Sz(76, 54); b.Radius = S(14f); b.TabStop = false;
            int k = i;
            b.Click += (s, e) => Press(k);
            _keys.Add(b);
            Controls.Add(b);
        }
        _forgot = Link("Forgot your PIN?", (s, e) => Forgot());
        _quit = Link(startup ? "Close " + App.WindowTitle : "Close the app", (s, e) => { DialogResult = DialogResult.Abort; Close(); });
        _quit.ForeColor = Theme.SidebarText; _quit.BaseColor = Theme.SidebarTop; _quit.HoverColor = Theme.SidebarHover; _quit.BorderColor = Theme.SidebarTop;
        _skip = Theme.Secondary("Skip for now", (s, e) => Done());
        _finish = Theme.Primary("Finish", (s, e) => SaveCardPassword()); _finish.IconName = "check"; _finish.IconColor = Color.White;
        var t1 = new TextBox { UseSystemPasswordChar = true, Font = new Font(Theme.FontName, 11f), AccessibleName = "Card info password" };
        var t2 = new TextBox { UseSystemPasswordChar = true, Font = new Font(Theme.FontName, 11f), AccessibleName = "Card info password again" };
        _pw1 = Theme.Box(t1, S(300)); _pw2 = Theme.Box(t2, S(300));
        _pw1.Surround = _pw2.Surround = Color.White;
        _pw1Label = new Label { Text = "PASSWORD", Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, BackColor = Color.White };
        _pw2Label = new Label { Text = "TYPE IT AGAIN", Font = Theme.Caption, ForeColor = Theme.Muted, AutoSize = true, BackColor = Color.White };
        Controls.AddRange(new Control[] { _forgot, _quit, _skip, _finish, _pw1, _pw2, _pw1Label, _pw2Label });

        _tick.Tick += (s, e) => { if (_blockedUntil > 0) { if (Environment.TickCount64 >= _blockedUntil) { _blockedUntil = 0; _error = ""; } Invalidate(); } };
        _tick.Start();
        SetMode(Security.HasPin ? Mode.Unlock : Mode.NewPin);
        Resize += (s, e) => PlaceControls();
    }

    static FlatButton Link(string text, EventHandler click)
    {
        var b = Theme.Secondary(text, click);
        b.BaseColor = Color.White; b.BorderColor = Color.White; b.HoverColor = Theme.AccentLight; b.ForeColor = Theme.Accent;
        b.Height = S(32); b.TabStop = false;
        return b;
    }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; if (!_startup) cp.ExStyle |= 0x80; /* no Alt+Tab entry of its own */ return cp; } }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // while the app is locked the PIN screen can only go away by unlocking (or closing the whole app)
        if (!_startup && e.CloseReason == CloseReason.UserClosing && DialogResult is not (DialogResult.OK or DialogResult.Abort)) e.Cancel = true;
        base.OnFormClosing(e);
    }

    void SetMode(Mode m)
    {
        _mode = m; _pin = ""; _error = "";
        _message = m switch
        {
            Mode.Unlock => "Enter your PIN",
            Mode.NewPin => "Welcome! Choose a PIN of 4 to 8 digits",
            Mode.ConfirmPin => "Type the same PIN again",
            _ => "Last step: a password for card info (Info 1-3). It's asked before card info is shown or printed, and it can reset a forgotten PIN.",
        };
        bool pad = m != Mode.CardPassword;
        foreach (var k in _keys) k.Visible = pad;
        _forgot.Visible = m == Mode.Unlock;
        foreach (var c in new Control[] { _pw1, _pw2, _pw1Label, _pw2Label, _skip, _finish }) c.Visible = !pad;
        PlaceControls();
        if (!pad) BeginInvoke(() => _pw1.Input.Focus()); else ActiveControl = null;
        Invalidate();
    }

    void PlaceControls()
    {
        var c = Card;
        int padW = 3 * S(76) + 2 * S(12);
        int x0 = c.X + (c.Width - padW) / 2, y0 = c.Y + S(254);
        for (int i = 0; i < 12; i++) _keys[i].Location = new Point(x0 + i % 3 * S(88), y0 + i / 3 * S(64));
        _forgot.Width = TextRenderer.MeasureText(_forgot.Text, Theme.BodyBold).Width + S(28);
        _forgot.Location = new Point(c.X + (c.Width - _forgot.Width) / 2, c.Bottom - S(52));
        _quit.Width = TextRenderer.MeasureText(_quit.Text, Theme.BodyBold).Width + S(28);
        _quit.Location = new Point(ClientSize.Width - _quit.Width - S(20), ClientSize.Height - _quit.Height - S(16));
        int fx = c.X + (c.Width - _pw1.Width) / 2;
        _pw1Label.Location = new Point(fx + S(2), c.Y + S(258)); _pw1.Location = new Point(fx, c.Y + S(278));
        _pw2Label.Location = new Point(fx + S(2), c.Y + S(330)); _pw2.Location = new Point(fx, c.Y + S(350));
        _finish.Width = S(146); _skip.Width = S(146);
        _skip.Location = new Point(fx, c.Y + S(420)); _finish.Location = new Point(fx + _pw1.Width - _finish.Width, c.Y + S(420));
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_mode == Mode.CardPassword)
        {
            if (keyData == Keys.Enter) { SaveCardPassword(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
        var code = keyData & Keys.KeyCode;
        if ((keyData & (Keys.Control | Keys.Alt)) == 0)
        {
            if (code is >= Keys.D0 and <= Keys.D9) { Digit((char)('0' + (code - Keys.D0))); return true; }
            if (code is >= Keys.NumPad0 and <= Keys.NumPad9) { Digit((char)('0' + (code - Keys.NumPad0))); return true; }
            if (code == Keys.Back) { Press(9); return true; }
            if (code == Keys.Enter) { Press(11); return true; }
            if (code == Keys.Escape) { _pin = ""; _error = ""; Invalidate(); return true; }
        }
        if (keyData == (Keys.Alt | Keys.F4) && !_startup) return true;   // can't close the lock to get at the data
        return base.ProcessCmdKey(ref msg, keyData);
    }

    void Press(int k)
    {
        if (k == 9) { if (_pin.Length > 0) _pin = _pin[..^1]; _error = ""; Invalidate(); return; }
        if (k == 11) { Submit(true); return; }
        Digit(k == 10 ? '0' : (char)('1' + k));
    }

    void Digit(char d)
    {
        if (Blocked || _pin.Length >= 8) return;
        _pin += d; _error = "";
        Invalidate();
        // Unlock as soon as the right PIN is in (no Enter needed); a wrong one only counts when Enter is pressed.
        if (_mode == Mode.Unlock && _pin.Length >= 4 && Security.CheckPin(_pin)) { Done(); return; }
        if (_mode == Mode.Unlock && _pin.Length == 8) Submit(true);
    }

    bool Blocked => _blockedUntil > 0 && Environment.TickCount64 < _blockedUntil;

    void Submit(bool explicitly)
    {
        if (Blocked) return;
        switch (_mode)
        {
            case Mode.Unlock:
                if (_pin.Length > 0 && Security.CheckPin(_pin)) { Done(); return; }
                if (_pin.Length == 0) return;
                _fails++;
                if (_fails >= 5) { _blockedUntil = Environment.TickCount64 + 30_000; _fails = 0; }
                Fail("That PIN is not right");
                break;
            case Mode.NewPin:
                if (!Passwords.ValidPin(_pin)) { Fail("Use 4 to 8 digits"); return; }
                _firstPin = _pin;
                SetMode(Mode.ConfirmPin);
                break;
            case Mode.ConfirmPin:
                if (_pin != _firstPin) { SetMode(Mode.NewPin); Fail("The two PINs were not the same. Choose again"); return; }
                Security.SetPin(_pin);
                if (Security.HasCardPassword) Done(); else SetMode(Mode.CardPassword);
                break;
        }
    }

    void Fail(string why)
    {
        _error = why; _pin = "";
        Anim.Run(this, 360, p => { _shake = (float)Math.Sin(p * Math.PI * 6) * (1 - p) * S(10f); if (!IsDisposed) Invalidate(); });
        Invalidate();
    }

    void SaveCardPassword()
    {
        string a = _pw1.Input.Text, b = _pw2.Input.Text;
        if (a.Length < 4) { _error = "Use at least 4 characters"; Invalidate(); return; }
        if (a != b) { _error = "The two passwords are not the same"; _pw2.Input.Text = ""; _pw2.Input.Focus(); Invalidate(); return; }
        Security.SetCardPassword(a);
        Done();
    }

    void Done() { DialogResult = DialogResult.OK; Close(); }

    void Forgot()
    {
        if (!Security.HasCardPassword)
        {
            Ask.Show(this, "No card info password was set, so the PIN can't be reset here.\n\nThe PIN is kept in the data file; whoever looks after this PC can clear it there (see the README).",
                "Forgot PIN", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var box = new TextBox { UseSystemPasswordChar = true, Width = S(190), Font = Theme.Body };
        if (!Ask.Fields(this, "Reset the PIN", "Type the card info password to choose a new PIN.", "Continue", ("Password", box))) return;
        if (!Security.CheckCardPassword(box.Text)) { Ask.Show(this, "That password is not right.", "Reset the PIN", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
        SetMode(Mode.NewPin);
        _message = "Choose a new PIN (4 to 8 digits)";
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        // backdrop: the sidebar's deep teal with two soft glows
        using (var bg = new LinearGradientBrush(ClientRectangle.Width > 0 ? ClientRectangle : new Rectangle(0, 0, 1, 1), Theme.SidebarTop, Theme.SidebarBottom, 70f)) g.FillRectangle(bg, ClientRectangle);
        foreach (var (rect, col) in new[] { (new RectangleF(-S(220f), ClientSize.Height - S(420f), S(760f), S(640f)), Theme.Accent3), (new RectangleF(ClientSize.Width - S(560f), -S(300f), S(820f), S(620f)), Theme.AccentBright) })
            using (var path = new GraphicsPath())
            {
                path.AddEllipse(rect);
                using var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb(70, col), SurroundColors = new[] { Color.FromArgb(0, col) } };
                g.FillPath(pb, path);
            }

        var c = Card;
        var cf = new RectangleF(c.X, c.Y, c.Width, c.Height);
        Theme.Shadow(g, cf, S(22f), 40, Color.Black);
        using (var cp = Theme.Rounded(cf, S(22f))) using (var cb = new SolidBrush(Color.White)) g.FillPath(cb, cp);

        // logo, shop name, message
        float m = S(64f);
        Brand.DrawMark(g, new RectangleF(c.X + (c.Width - m) / 2, c.Y + S(34f), m, m));
        var shop = App.Db.Get("shop_name"); if (string.IsNullOrWhiteSpace(shop)) shop = "Best Clean";
        TextRenderer.DrawText(g, shop, NameFont, new Rectangle(c.X, c.Y + S(110), c.Width, S(34)), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, _message, MsgFont, new Rectangle(c.X + S(30), c.Y + S(146), c.Width - S(60), S(66)), Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

        if (_mode != Mode.CardPassword)
        {
            // PIN dots: one per digit typed (at least 4), filled ones in the brand gradient
            int n = Math.Max(4, Math.Min(8, _pin.Length + (_pin.Length < 8 && _pin.Length >= 4 ? 1 : 0)));
            float d = S(14f), gap = S(14f), total = n * d + (n - 1) * gap;
            float x = c.X + (c.Width - total) / 2 + _shake, y = c.Y + S(200f);
            for (int i = 0; i < n; i++)
            {
                var r = new RectangleF(x + i * (d + gap), y, d, d);
                if (i < _pin.Length) { using var b = Theme.Gradient(r, Theme.AccentBright, Theme.Accent2, angle: 45f); g.FillEllipse(b, r); }
                else using (var p = new Pen(i < 4 ? Color.FromArgb(176, 196, 205) : Theme.Border, S(1.6f))) g.DrawEllipse(p, r);
            }
        }
        string err = Blocked ? $"Too many tries. Wait {Math.Max(1, (_blockedUntil - Environment.TickCount64 + 999) / 1000)} seconds" : _error;
        if (err.Length > 0)
        {
            int ey = _mode == Mode.CardPassword ? c.Y + S(476) : c.Y + S(224);
            TextRenderer.DrawText(g, err, Theme.Small, new Rectangle(c.X + S(20), ey, c.Width - S(40), S(22)), Theme.Danger, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }
        if (_mode is Mode.NewPin or Mode.ConfirmPin)
            TextRenderer.DrawText(g, _mode == Mode.NewPin ? "Step 1 of 3" : "Step 2 of 3", Theme.Caption, new Rectangle(c.X, c.Bottom - S(44), c.Width, S(20)), Theme.Muted, TextFormatFlags.HorizontalCenter);
        if (_mode == Mode.CardPassword)
            TextRenderer.DrawText(g, "Step 3 of 3", Theme.Caption, new Rectangle(c.X, c.Bottom - S(44), c.Width, S(20)), Theme.Muted, TextFormatFlags.HorizontalCenter);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tick.Dispose();
        base.Dispose(disposing);
    }
}
