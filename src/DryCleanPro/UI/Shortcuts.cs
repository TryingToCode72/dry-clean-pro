namespace DryCleanPro.UI;

/// <summary>
/// The app's keyboard shortcuts. Every one can be changed in Settings > Keyboard shortcuts; the defaults are Ctrl+number.
/// Saved in the settings table as "key.&lt;id&gt;" (Keys as a number, 0 = no shortcut).
/// Previous / next week are Ctrl+PgUp / Ctrl+PgDn, like moving between sheets in Excel.
/// </summary>
public static class Shortcuts
{
    public record Command(string Id, string Name, string Group, Keys Default);

    public static readonly Command[] All =
    {
        new("go.sheet", "Weekly sheet", "Pages", Keys.Control | Keys.D1),
        new("go.customers", "Customers", "Pages", Keys.Control | Keys.D2),
        new("go.books", "Books", "Pages", Keys.Control | Keys.D3),
        new("go.prices", "Price list", "Pages", Keys.Control | Keys.D4),
        new("go.settings", "Settings", "Pages", Keys.Control | Keys.D5),
        new("sheet.find", "Find a customer for a Credit line", "Weekly sheet", Keys.Control | Keys.D6),
        new("sheet.panel", "Week details panel", "Weekly sheet", Keys.Control | Keys.D7),
        new("sheet.newweek", "New week", "Weekly sheet", Keys.Control | Keys.D8),
        new("sheet.prevweek", "Previous week", "Weekly sheet", Keys.Control | Keys.PageUp),
        new("sheet.nextweek", "Next week", "Weekly sheet", Keys.Control | Keys.PageDown),
        new("sheet.print", "Check and print tags", "Weekly sheet", Keys.Control | Keys.P),
        new("edit.undo", "Undo", "Editing", Keys.Control | Keys.Z),
        new("edit.redo", "Redo", "Editing", Keys.Control | Keys.Y),
        new("app.lock", "Lock the app", "App", Keys.Control | Keys.D9),
    };

    /// <summary>Keys the spreadsheet itself uses (like Excel); a shortcut cannot take them.</summary>
    static readonly Keys[] Reserved =
    {
        Keys.Control | Keys.C, Keys.Control | Keys.V, Keys.Control | Keys.X, Keys.Control | Keys.A, Keys.Control | Keys.D,
        Keys.Control | Keys.R, Keys.Control | Keys.S, Keys.Control | Keys.Delete, Keys.Control | Keys.Home, Keys.Control | Keys.End,
        Keys.Control | Keys.Up, Keys.Control | Keys.Down, Keys.Control | Keys.Left, Keys.Control | Keys.Right, Keys.Shift | Keys.F10,
        Keys.Alt | Keys.F4, Keys.F2,
    };

    static Dictionary<string, Keys> _keys;
    /// <summary>Raised after a shortcut changes, so menus and hints can show the new keys.</summary>
    public static event Action Changed;

    static Dictionary<string, Keys> Map
    {
        get
        {
            if (_keys != null) return _keys;
            _keys = new();
            foreach (var c in All)
            {
                var saved = App.Db.Get("key." + c.Id);
                _keys[c.Id] = int.TryParse(saved, out int k) ? (Keys)k : c.Default;
            }
            return _keys;
        }
    }

    public static Keys Get(string id) => Map.TryGetValue(id, out var k) ? k : Keys.None;

    /// <summary>The command bound to these keys, or null.</summary>
    public static string Match(Keys keyData)
    {
        if (keyData == Keys.None) return null;
        foreach (var kv in Map) if (kv.Value == keyData) return kv.Key;
        return null;
    }

    /// <summary>Why these keys can't be used for this command, or null when they can.</summary>
    public static string Problem(string id, Keys keys)
    {
        if (keys == Keys.None) return null;
        var code = keys & Keys.KeyCode;
        bool fkey = code >= Keys.F1 && code <= Keys.F24;
        if (!fkey && (keys & (Keys.Control | Keys.Alt)) == 0) return "Use Ctrl or Alt with it (or an F key), so it doesn't get in the way of typing.";
        if (Reserved.Contains(keys)) return $"{Text(keys)} is used by the spreadsheet itself.";
        var other = Match(keys);
        if (other != null && other != id) return $"{Text(keys)} is already used for \"{Name(other)}\".";
        return null;
    }

    public static void Set(string id, Keys keys)
    {
        Map[id] = keys;
        App.Db.Set("key." + id, ((int)keys).ToString());
        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        foreach (var c in All) { Map[c.Id] = c.Default; App.Db.Set("key." + c.Id, ((int)c.Default).ToString()); }
        Changed?.Invoke();
    }

    public static string Name(string id) => All.FirstOrDefault(c => c.Id == id)?.Name ?? id;

    /// <summary>"Ctrl+1", "Ctrl+Shift+P", "F4"; "" for none.</summary>
    public static string Text(string id) => Text(Get(id));

    public static string Text(Keys keys)
    {
        if (keys == Keys.None) return "";
        var parts = new List<string>();
        if ((keys & Keys.Control) != 0) parts.Add("Ctrl");
        if ((keys & Keys.Shift) != 0) parts.Add("Shift");
        if ((keys & Keys.Alt) != 0) parts.Add("Alt");
        var code = keys & Keys.KeyCode;
        parts.Add(code switch
        {
            >= Keys.D0 and <= Keys.D9 => ((int)(code - Keys.D0)).ToString(),
            >= Keys.NumPad0 and <= Keys.NumPad9 => "Num " + (int)(code - Keys.NumPad0),
            Keys.OemPeriod => ".", Keys.Oemcomma => ",", Keys.OemMinus => "-", Keys.Oemplus => "=",
            Keys.OemQuestion => "/", Keys.OemSemicolon => ";", Keys.OemQuotes => "'", Keys.OemOpenBrackets => "[", Keys.OemCloseBrackets => "]",
            Keys.OemPipe => "\\", Keys.Oemtilde => "`",
            Keys.Delete => "Del", Keys.Insert => "Ins", Keys.Return => "Enter", Keys.Escape => "Esc", Keys.Back => "Backspace",
            Keys.PageUp => "PgUp", Keys.PageDown => "PgDn", Keys.Space => "Space",
            _ => code.ToString(),
        });
        return string.Join("+", parts);
    }
}
