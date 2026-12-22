using System.Globalization;
using Microsoft.Data.Sqlite;

namespace DryClean.Core;

/// <summary>Local SQLite storage. One file; every change is written straight away.</summary>
public class Db
{
    public string Path { get; }
    readonly string _cs;

    public Db(string path)
    {
        Path = path;
        // pooled: opening a connection is then nearly free (it used to reopen the file for every read, which made pages lag)
        _cs = new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = true }.ToString();
        using var c = Open();
        Exec(c, @"
PRAGMA journal_mode=WAL;
CREATE TABLE IF NOT EXISTS settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS garments (
  id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, he_singular TEXT NOT NULL DEFAULT '', he_plural TEXT NOT NULL DEFAULT '',
  price_credit TEXT NOT NULL DEFAULT '0', price_cash TEXT NOT NULL DEFAULT '0', sort_order INTEGER NOT NULL DEFAULT 0,
  active INTEGER NOT NULL DEFAULT 1, is_main INTEGER NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS customers (
  id INTEGER PRIMARY KEY, name_en TEXT NOT NULL DEFAULT '', name_he TEXT NOT NULL DEFAULT '', phone TEXT NOT NULL DEFAULT '',
  pay1 TEXT NOT NULL DEFAULT '', pay2 TEXT NOT NULL DEFAULT '', pay3 TEXT NOT NULL DEFAULT '', notes TEXT NOT NULL DEFAULT '');
CREATE TABLE IF NOT EXISTS weeks (
  id INTEGER PRIMARY KEY AUTOINCREMENT, number INTEGER NOT NULL, date TEXT NOT NULL, hebrew_date TEXT NOT NULL DEFAULT '',
  notes TEXT NOT NULL DEFAULT '', justified TEXT NOT NULL DEFAULT '0', justified_note TEXT NOT NULL DEFAULT '',
  cut_percent TEXT NOT NULL DEFAULT '22');
CREATE TABLE IF NOT EXISTS sheet_rows (
  id INTEGER PRIMARY KEY AUTOINCREMENT, week_id INTEGER NOT NULL REFERENCES weeks(id) ON DELETE CASCADE,
  section INTEGER NOT NULL, position INTEGER NOT NULL, name TEXT NOT NULL DEFAULT '', id_phone TEXT NOT NULL DEFAULT '',
  price_override TEXT NULL, notes TEXT NOT NULL DEFAULT '', picked_up INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS row_counts (
  row_id INTEGER NOT NULL REFERENCES sheet_rows(id) ON DELETE CASCADE,
  garment_id INTEGER NOT NULL REFERENCES garments(id),
  qty INTEGER NOT NULL, PRIMARY KEY (row_id, garment_id));
CREATE TABLE IF NOT EXISTS periods (
  id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL, from_week INTEGER NOT NULL, to_week INTEGER NOT NULL,
  received TEXT NULL, received_date TEXT NULL, notes TEXT NOT NULL DEFAULT '');
CREATE INDEX IF NOT EXISTS ix_rows_week ON sheet_rows(week_id);
CREATE TABLE IF NOT EXISTS price_changes (
  id INTEGER PRIMARY KEY AUTOINCREMENT, garment_id INTEGER NOT NULL REFERENCES garments(id) ON DELETE CASCADE,
  from_date TEXT NOT NULL, price_credit TEXT NOT NULL, price_cash TEXT NOT NULL, UNIQUE(garment_id, from_date));
CREATE TABLE IF NOT EXISTS card_flags (
  id INTEGER PRIMARY KEY AUTOINCREMENT, customer_id INTEGER NOT NULL, week_number INTEGER NOT NULL DEFAULT 0, date TEXT NOT NULL,
  amount TEXT NOT NULL DEFAULT '0', note TEXT NOT NULL DEFAULT '', paid_on TEXT NULL);
CREATE INDEX IF NOT EXISTS ix_flags_customer ON card_flags(customer_id);
");
        if (Scalar<long>(c, "SELECT COUNT(*) FROM garments") == 0) SeedDefaults(c);
    }

    // Prices and Hebrew names from the shop's own sheets (Prices tab, v3.py). All editable in the app.
    static readonly (string name, string he1, string he2, decimal price, bool main)[] DefaultGarments =
    {
        ("Suits", "חליפה", "חליפות", 70, true),
        ("Jackets", "ג׳קט", "ג׳קטים", 45, true),
        ("Shirts", "חולצה", "חולצות", 18, true),
        ("Pants", "מכנס", "מכנסיים", 32, true),
        ("Ties", "עניבה", "עניבות", 23, true),
        ("Tallit", "טלית", "טליתות", 55, false),
        ("Tzitzit", "ציצית", "ציציות", 25, false),
        ("Sweater", "סוודר", "סוודרים", 35, false),
        ("Beck/Coat", "בעקיטשא", "בעקיטשעס", 65, false),
        ("Vest", "וסט", "וסטים", 20, false),
    };

    public static readonly Dictionary<string, string> DefaultSettings = new()
    {
        ["shop_name"] = "Best Clean",
        ["cut_percent"] = "22",
        ["include_responsible"] = "0",
        ["currency"] = "₪",
        ["tag_layout"] = "auto",        // "auto" = A4 sized automatically (old "sheet" too), "grid" = fixed A4 grid, "label" = one tag per label
        ["tag_columns"] = "3",
        ["tag_rows"] = "6",
        ["label_width_mm"] = "62",
        ["label_height_mm"] = "50",
        ["tag_font_size"] = "11",
        ["tag_printer"] = "",
        ["report_printer"] = "",
        ["we_paid"] = "0",
        ["historic_received"] = "0",
        ["blank_credit_rows"] = "12",
        ["blank_cash_rows"] = "9",
        ["auto_lock_minutes"] = "15",   // lock the app after this many idle minutes (0 = never)
    };

    void SeedDefaults(SqliteConnection c)
    {
        int i = 0;
        foreach (var g in DefaultGarments)
            Exec(c, "INSERT INTO garments(name,he_singular,he_plural,price_credit,price_cash,sort_order,active,is_main) VALUES($n,$s,$p,$c,$k,$o,1,$m)",
                ("$n", g.name), ("$s", g.he1), ("$p", g.he2), ("$c", D(g.price)), ("$k", D(g.price)), ("$o", i++), ("$m", g.main ? 1 : 0));
        foreach (var kv in DefaultSettings)
            Exec(c, "INSERT OR IGNORE INTO settings(key,value) VALUES($k,$v)", ("$k", kv.Key), ("$v", kv.Value));
    }

    // ------------------------------------------------------------------ plumbing
    public SqliteConnection Open()
    {
        var c = new SqliteConnection(_cs);
        c.Open();
        return c;
    }

    static SqliteCommand Cmd(SqliteConnection c, string sql, params (string, object)[] ps)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (k, v) in ps) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        return cmd;
    }

    int Exec(SqliteConnection c, string sql, params (string, object)[] ps)
    {
        using var cmd = Cmd(c, sql, ps);
        int n = cmd.ExecuteNonQuery();
        Changed();
        return n;
    }

    static T Scalar<T>(SqliteConnection c, string sql, params (string, object)[] ps)
    {
        using var cmd = Cmd(c, sql, ps);
        var r = cmd.ExecuteScalar();
        if (r == null || r is DBNull) return default;
        return (T)Convert.ChangeType(r, typeof(T), CultureInfo.InvariantCulture);
    }

    // decimals are stored as invariant text so money never picks up floating-point noise
    static string D(decimal v) => v.ToString(CultureInfo.InvariantCulture);
    static decimal M(object o) => o is null or DBNull ? 0 : decimal.Parse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture);
    static decimal? MN(object o) => o is null or DBNull ? null : M(o);
    static string Dt(DateTime d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    static DateTime PDt(string s) => DateTime.ParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ settings
    // settings are read all the time (every page, every grid redraw), so they are kept in memory and written through
    Dictionary<string, string> _settings;
    readonly object _lock = new();

    Dictionary<string, string> Settings
    {
        get
        {
            lock (_lock)
            {
                if (_settings != null) return _settings;
                var d = new Dictionary<string, string>();
                using var c = Open();
                using var cmd = Cmd(c, "SELECT key,value FROM settings");
                using var r = cmd.ExecuteReader();
                while (r.Read()) d[r.GetString(0)] = r.GetString(1);
                return _settings = d;
            }
        }
    }

    /// <summary>Bumped on every change, so pages can tell whether what they show is still current.</summary>
    public long Version { get; private set; }
    void Changed() => Version++;

    /// <summary>Forget everything kept in memory (after a backup was restored into the file).</summary>
    public void Invalidate() { lock (_lock) _settings = null; Changed(); }

    public string Get(string key)
    {
        var all = Settings;
        lock (_lock)
            return all.TryGetValue(key, out var v) ? v : (DefaultSettings.TryGetValue(key, out var d) ? d : "");
    }

    /// <summary>Every setting stored in the file.</summary>
    public List<string> SettingKeys() { var all = Settings; lock (_lock) return all.Keys.ToList(); }

    public decimal GetDecimal(string key) => Parse.Money(Get(key)) ?? 0;
    public int GetInt(string key) => (int)GetDecimal(key);
    public bool GetBool(string key) => Get(key) == "1";

    public void Set(string key, string value)
    {
        value ??= "";
        var all = Settings;
        lock (_lock) if (all.TryGetValue(key, out var old) && old == value) return;
        using var c = Open();
        Exec(c, "INSERT INTO settings(key,value) VALUES($k,$v) ON CONFLICT(key) DO UPDATE SET value=$v", ("$k", key), ("$v", value));
        lock (_lock) all[key] = value;
        Changed();
    }

    // ------------------------------------------------------------------ garments
    public List<Garment> Garments(bool activeOnly = false)
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT id,name,he_singular,he_plural,price_credit,price_cash,sort_order,active,is_main FROM garments " +
                               (activeOnly ? "WHERE active=1 " : "") + "ORDER BY sort_order, id");
        using var r = cmd.ExecuteReader();
        var list = new List<Garment>();
        while (r.Read())
            list.Add(new Garment
            {
                Id = r.GetInt64(0), Name = r.GetString(1), HeSingular = r.GetString(2), HePlural = r.GetString(3),
                PriceCredit = M(r.GetValue(4)), PriceCash = M(r.GetValue(5)), SortOrder = r.GetInt32(6),
                Active = r.GetInt64(7) == 1, IsMain = r.GetInt64(8) == 1,
            });
        return list;
    }

    /// <summary>Saves the price list in the given order. Garments left out are deleted if never used, otherwise hidden.</summary>
    public void SaveGarments(IList<Garment> items)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        var keep = new List<long>();
        for (int i = 0; i < items.Count; i++)
        {
            var g = items[i];
            var ps = new (string, object)[]
            {
                ("$n", g.Name.Trim()), ("$s", g.HeSingular.Trim()), ("$p", g.HePlural.Trim()), ("$c", D(g.PriceCredit)), ("$k", D(g.PriceCash)),
                ("$o", i), ("$a", g.Active ? 1 : 0), ("$m", g.IsMain ? 1 : 0), ("$id", g.Id),
            };
            if (g.Id == 0)
            {
                Exec(c, "INSERT INTO garments(name,he_singular,he_plural,price_credit,price_cash,sort_order,active,is_main) VALUES($n,$s,$p,$c,$k,$o,$a,$m)", ps);
                g.Id = Scalar<long>(c, "SELECT last_insert_rowid()");
            }
            else
                Exec(c, "UPDATE garments SET name=$n,he_singular=$s,he_plural=$p,price_credit=$c,price_cash=$k,sort_order=$o,active=$a,is_main=$m WHERE id=$id", ps);
            keep.Add(g.Id);
        }
        var gone = new List<long>();
        using (var cmd = Cmd(c, "SELECT id FROM garments"))
        using (var r = cmd.ExecuteReader())
            while (r.Read()) if (!keep.Contains(r.GetInt64(0))) gone.Add(r.GetInt64(0));
        foreach (var id in gone)
        {
            if (Scalar<long>(c, "SELECT COUNT(*) FROM row_counts WHERE garment_id=$id", ("$id", id)) > 0)
                Exec(c, "UPDATE garments SET active=0, sort_order=1000 WHERE id=$id", ("$id", id));
            else
                Exec(c, "DELETE FROM garments WHERE id=$id", ("$id", id));
        }
        tx.Commit();
    }

    // ------------------------------------------------------------------ customers
    public Dictionary<long, Customer> Customers()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT id,name_en,name_he,phone,pay1,pay2,pay3,notes FROM customers ORDER BY id");
        using var r = cmd.ExecuteReader();
        var d = new Dictionary<long, Customer>();
        while (r.Read())
            d[r.GetInt64(0)] = new Customer
            {
                Id = r.GetInt64(0), NameEn = r.GetString(1), NameHe = r.GetString(2), Phone = r.GetString(3),
                Pay1 = Secret.Unprotect(r.GetString(4)), Pay2 = Secret.Unprotect(r.GetString(5)), Pay3 = Secret.Unprotect(r.GetString(6)),
                Notes = r.GetString(7),
            };
        return d;
    }

    public long NextCustomerId()
    {
        using var c = Open();
        return Scalar<long>(c, "SELECT IFNULL(MAX(id),0)+1 FROM customers");
    }

    public bool CustomerExists(long id)
    {
        using var c = Open();
        return Scalar<long>(c, "SELECT COUNT(*) FROM customers WHERE id=$id", ("$id", id)) > 0;
    }

    /// <summary>Insert or update. Pass oldId when the ID number itself was changed.</summary>
    public void SaveCustomer(Customer cu, long? oldId = null)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        if (oldId.HasValue && oldId.Value != cu.Id)
        {
            Exec(c, "DELETE FROM customers WHERE id=$id", ("$id", oldId.Value));
            Exec(c, "UPDATE card_flags SET customer_id=$n WHERE customer_id=$o", ("$n", cu.Id), ("$o", oldId.Value));
        }
        Exec(c, @"INSERT INTO customers(id,name_en,name_he,phone,pay1,pay2,pay3,notes) VALUES($id,$en,$he,$ph,$p1,$p2,$p3,$no)
                  ON CONFLICT(id) DO UPDATE SET name_en=$en,name_he=$he,phone=$ph,pay1=$p1,pay2=$p2,pay3=$p3,notes=$no",
            ("$id", cu.Id), ("$en", cu.NameEn?.Trim() ?? ""), ("$he", cu.NameHe?.Trim() ?? ""), ("$ph", cu.Phone?.Trim() ?? ""),
            ("$p1", Secret.Protect(cu.Pay1?.Trim())), ("$p2", Secret.Protect(cu.Pay2?.Trim())), ("$p3", Secret.Protect(cu.Pay3?.Trim())),
            ("$no", cu.Notes ?? ""));
        tx.Commit();
    }

    public void DeleteCustomer(long id)
    {
        using var c = Open();
        Exec(c, "DELETE FROM customers WHERE id=$id", ("$id", id));
        Exec(c, "DELETE FROM card_flags WHERE customer_id=$id", ("$id", id));
    }

    // ------------------------------------------------------------------ cards that didn't go through
    /// <summary>All flags, newest first (open and paid).</summary>
    public List<CardFlag> CardFlags()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT id,customer_id,week_number,date,amount,note,paid_on FROM card_flags ORDER BY date DESC, id DESC");
        using var r = cmd.ExecuteReader();
        var list = new List<CardFlag>();
        while (r.Read())
            list.Add(new CardFlag
            {
                Id = r.GetInt64(0), CustomerId = r.GetInt64(1), WeekNumber = r.GetInt32(2),
                Date = DateTime.ParseExact(r.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Amount = decimal.Parse(r.GetString(4), CultureInfo.InvariantCulture), Note = r.GetString(5),
                PaidOn = r.IsDBNull(6) ? null : DateTime.ParseExact(r.GetString(6), "yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
        return list;
    }

    public long SaveCardFlag(CardFlag f)
    {
        using var c = Open();
        var args = new (string, object)[]
        {
            ("$cu", f.CustomerId), ("$wk", f.WeekNumber), ("$d", f.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("$a", f.Amount.ToString(CultureInfo.InvariantCulture)), ("$n", f.Note ?? ""),
            ("$p", f.PaidOn?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("$id", f.Id),
        };
        if (f.Id == 0)
        {
            Exec(c, "INSERT INTO card_flags(customer_id,week_number,date,amount,note,paid_on) VALUES($cu,$wk,$d,$a,$n,$p)", args);
            f.Id = Scalar<long>(c, "SELECT last_insert_rowid()");
        }
        else Exec(c, "UPDATE card_flags SET customer_id=$cu,week_number=$wk,date=$d,amount=$a,note=$n,paid_on=$p WHERE id=$id", args);
        return f.Id;
    }

    public void DeleteCardFlag(long id)
    {
        using var c = Open();
        Exec(c, "DELETE FROM card_flags WHERE id=$id", ("$id", id));
    }

    // ------------------------------------------------------------------ weeks
    public class WeekInfo
    {
        public long Id; public int Number; public DateTime Date;
        public override string ToString() => $"Week {Number}  ·  {Date:ddd d MMM yyyy}";
    }

    public List<WeekInfo> WeekList()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT id,number,date FROM weeks ORDER BY date DESC, number DESC");
        using var r = cmd.ExecuteReader();
        var list = new List<WeekInfo>();
        while (r.Read()) list.Add(new WeekInfo { Id = r.GetInt64(0), Number = r.GetInt32(1), Date = PDt(r.GetString(2)) });
        return list;
    }

    public int NextWeekNumber()
    {
        using var c = Open();
        return (int)Scalar<long>(c, "SELECT IFNULL(MAX(number),0)+1 FROM weeks");
    }

    /// <summary>Creates a week like the Week Template: an אחראי line with one suit.</summary>
    public Week CreateWeek(DateTime date, int? number = null, bool withResponsibleLine = true)
    {
        var w = new Week
        {
            Number = number ?? NextWeekNumber(), Date = date.Date, HebrewDate = HebrewDates.Format(date),
            CutPercent = GetDecimal("cut_percent"),
        };
        SaveWeek(w);
        if (withResponsibleLine)
        {
            var suits = Garments().FirstOrDefault(g => g.Active && g.IsMain);
            var r = new OrderRow { WeekId = w.Id, Section = Section.Responsible, Position = 0 };
            if (suits != null) r.Counts[suits.Id] = 1;
            SaveRow(r);
            w.Rows.Add(r);
        }
        return w;
    }

    public void SaveWeek(Week w)
    {
        using var c = Open();
        var ps = new (string, object)[]
        {
            ("$n", w.Number), ("$d", Dt(w.Date)), ("$h", w.HebrewDate ?? ""), ("$no", w.Notes ?? ""),
            ("$j", D(w.JustifiedDiscrepancy)), ("$jn", w.JustifiedNote ?? ""), ("$c", D(w.CutPercent)), ("$id", w.Id),
        };
        if (w.Id == 0)
        {
            Exec(c, "INSERT INTO weeks(number,date,hebrew_date,notes,justified,justified_note,cut_percent) VALUES($n,$d,$h,$no,$j,$jn,$c)", ps);
            w.Id = Scalar<long>(c, "SELECT last_insert_rowid()");
        }
        else
            Exec(c, "UPDATE weeks SET number=$n,date=$d,hebrew_date=$h,notes=$no,justified=$j,justified_note=$jn,cut_percent=$c WHERE id=$id", ps);
    }

    public Week GetWeek(long id)
    {
        using var c = Open();
        Week w = null;
        using (var cmd = Cmd(c, "SELECT id,number,date,hebrew_date,notes,justified,justified_note,cut_percent FROM weeks WHERE id=$id", ("$id", id)))
        using (var r = cmd.ExecuteReader())
            if (r.Read())
                w = new Week
                {
                    Id = r.GetInt64(0), Number = r.GetInt32(1), Date = PDt(r.GetString(2)), HebrewDate = r.GetString(3), Notes = r.GetString(4),
                    JustifiedDiscrepancy = M(r.GetValue(5)), JustifiedNote = r.GetString(6), CutPercent = M(r.GetValue(7)),
                };
        if (w == null) return null;
        var map = new Dictionary<long, OrderRow>();
        using (var cmd = Cmd(c, "SELECT id,section,position,name,id_phone,price_override,notes,picked_up FROM sheet_rows WHERE week_id=$id ORDER BY section, position, id", ("$id", id)))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
            {
                var row = new OrderRow
                {
                    Id = r.GetInt64(0), WeekId = id, Section = (Section)r.GetInt32(1), Position = r.GetInt32(2), Name = r.GetString(3),
                    IdPhone = r.GetString(4), PriceOverride = MN(r.GetValue(5)), Notes = r.GetString(6), PickedUp = r.GetInt64(7) == 1,
                };
                w.Rows.Add(row);
                map[row.Id] = row;
            }
        using (var cmd = Cmd(c, "SELECT rc.row_id, rc.garment_id, rc.qty FROM row_counts rc JOIN sheet_rows sr ON sr.id=rc.row_id WHERE sr.week_id=$id", ("$id", id)))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                if (map.TryGetValue(r.GetInt64(0), out var row)) row.Counts[r.GetInt64(1)] = r.GetInt32(2);
        return w;
    }

    /// <summary>Every week with its rows, in three queries (not one round trip per week).</summary>
    public List<Week> AllWeeks()
    {
        using var c = Open();
        var weeks = new Dictionary<long, Week>();
        using (var cmd = Cmd(c, "SELECT id,number,date,hebrew_date,notes,justified,justified_note,cut_percent FROM weeks"))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                weeks[r.GetInt64(0)] = new Week
                {
                    Id = r.GetInt64(0), Number = r.GetInt32(1), Date = PDt(r.GetString(2)), HebrewDate = r.GetString(3), Notes = r.GetString(4),
                    JustifiedDiscrepancy = M(r.GetValue(5)), JustifiedNote = r.GetString(6), CutPercent = M(r.GetValue(7)),
                };
        var rows = new Dictionary<long, OrderRow>();
        using (var cmd = Cmd(c, "SELECT id,week_id,section,position,name,id_phone,price_override,notes,picked_up FROM sheet_rows ORDER BY section, position, id"))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
            {
                if (!weeks.TryGetValue(r.GetInt64(1), out var w)) continue;
                var row = new OrderRow
                {
                    Id = r.GetInt64(0), WeekId = w.Id, Section = (Section)r.GetInt32(2), Position = r.GetInt32(3), Name = r.GetString(4),
                    IdPhone = r.GetString(5), PriceOverride = MN(r.GetValue(6)), Notes = r.GetString(7), PickedUp = r.GetInt64(8) == 1,
                };
                w.Rows.Add(row);
                rows[row.Id] = row;
            }
        using (var cmd = Cmd(c, "SELECT row_id, garment_id, qty FROM row_counts"))
        using (var r = cmd.ExecuteReader())
            while (r.Read())
                if (rows.TryGetValue(r.GetInt64(0), out var row)) row.Counts[r.GetInt64(1)] = r.GetInt32(2);
        return weeks.Values.OrderBy(w => w.Number).ThenBy(w => w.Date).ToList();
    }

    public void DeleteWeek(long id)
    {
        using var c = Open();
        Exec(c, "DELETE FROM weeks WHERE id=$id", ("$id", id));
    }

    public void SaveRow(OrderRow row)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        var ps = new (string, object)[]
        {
            ("$w", row.WeekId), ("$s", (int)row.Section), ("$p", row.Position), ("$n", row.Name ?? ""), ("$i", row.IdPhone ?? ""),
            ("$o", row.PriceOverride.HasValue ? D(row.PriceOverride.Value) : null), ("$no", row.Notes ?? ""), ("$pu", row.PickedUp ? 1 : 0), ("$id", row.Id),
        };
        if (row.Id == 0)
        {
            Exec(c, "INSERT INTO sheet_rows(week_id,section,position,name,id_phone,price_override,notes,picked_up) VALUES($w,$s,$p,$n,$i,$o,$no,$pu)", ps);
            row.Id = Scalar<long>(c, "SELECT last_insert_rowid()");
        }
        else
        {
            Exec(c, "UPDATE sheet_rows SET section=$s,position=$p,name=$n,id_phone=$i,price_override=$o,notes=$no,picked_up=$pu WHERE id=$id", ps);
            Exec(c, "DELETE FROM row_counts WHERE row_id=$id", ("$id", row.Id));
        }
        foreach (var kv in row.Counts.Where(k => k.Value != 0))
            Exec(c, "INSERT INTO row_counts(row_id,garment_id,qty) VALUES($r,$g,$q)", ("$r", row.Id), ("$g", kv.Key), ("$q", kv.Value));
        tx.Commit();
    }

    public void DeleteRow(long id)
    {
        using var c = Open();
        Exec(c, "DELETE FROM sheet_rows WHERE id=$id", ("$id", id));
    }

    public void SetPositions(IEnumerable<OrderRow> rows)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        foreach (var r in rows.Where(r => r.Id != 0))
            Exec(c, "UPDATE sheet_rows SET position=$p, section=$s WHERE id=$id", ("$p", r.Position), ("$s", (int)r.Section), ("$id", r.Id));
        tx.Commit();
    }

    /// <summary>Replaces every row of a week in one transaction (used by undo / redo). Rows get new ids.</summary>
    public void ReplaceWeekRows(long weekId, IEnumerable<OrderRow> rows)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        Exec(c, "DELETE FROM row_counts WHERE row_id IN (SELECT id FROM sheet_rows WHERE week_id=$w)", ("$w", weekId));
        Exec(c, "DELETE FROM sheet_rows WHERE week_id=$w", ("$w", weekId));
        foreach (var row in rows)
        {
            row.WeekId = weekId;
            Exec(c, "INSERT INTO sheet_rows(week_id,section,position,name,id_phone,price_override,notes,picked_up) VALUES($w,$s,$p,$n,$i,$o,$no,$pu)",
                ("$w", weekId), ("$s", (int)row.Section), ("$p", row.Position), ("$n", row.Name ?? ""), ("$i", row.IdPhone ?? ""),
                ("$o", row.PriceOverride.HasValue ? D(row.PriceOverride.Value) : null), ("$no", row.Notes ?? ""), ("$pu", row.PickedUp ? 1 : 0));
            row.Id = Scalar<long>(c, "SELECT last_insert_rowid()");
            foreach (var kv in row.Counts.Where(k => k.Value != 0))
                Exec(c, "INSERT INTO row_counts(row_id,garment_id,qty) VALUES($r,$g,$q)", ("$r", row.Id), ("$g", kv.Key), ("$q", kv.Value));
        }
        tx.Commit();
    }

    /// <summary>Saves a whole week (header and rows) in one go. Used by import.</summary>
    public void SaveWholeWeek(Week w)
    {
        SaveWeek(w);
        foreach (var r in w.Rows) { r.WeekId = w.Id; SaveRow(r); }
    }

    // ------------------------------------------------------------------ periods
    public List<Period> Periods()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT id,name,from_week,to_week,received,received_date,notes FROM periods ORDER BY from_week, id");
        using var r = cmd.ExecuteReader();
        var list = new List<Period>();
        while (r.Read())
            list.Add(new Period
            {
                Id = r.GetInt64(0), Name = r.GetString(1), FromWeek = r.GetInt32(2), ToWeek = r.GetInt32(3), Received = MN(r.GetValue(4)),
                ReceivedDate = r.IsDBNull(5) ? null : PDt(r.GetString(5)), Notes = r.GetString(6),
            });
        return list;
    }

    public void SavePeriod(Period p)
    {
        using var c = Open();
        var ps = new (string, object)[]
        {
            ("$n", p.Name ?? ""), ("$f", p.FromWeek), ("$t", p.ToWeek), ("$r", p.Received.HasValue ? D(p.Received.Value) : null),
            ("$d", p.ReceivedDate.HasValue ? Dt(p.ReceivedDate.Value) : null), ("$no", p.Notes ?? ""), ("$id", p.Id),
        };
        if (p.Id == 0)
        {
            Exec(c, "INSERT INTO periods(name,from_week,to_week,received,received_date,notes) VALUES($n,$f,$t,$r,$d,$no)", ps);
            p.Id = Scalar<long>(c, "SELECT last_insert_rowid()");
        }
        else
            Exec(c, "UPDATE periods SET name=$n,from_week=$f,to_week=$t,received=$r,received_date=$d,notes=$no WHERE id=$id", ps);
    }

    public void DeletePeriod(long id)
    {
        using var c = Open();
        Exec(c, "DELETE FROM periods WHERE id=$id", ("$id", id));
    }

    // ------------------------------------------------------------------ dated prices
    public List<PriceChange> PriceChanges()
    {
        using var c = Open();
        using var cmd = Cmd(c, "SELECT garment_id,from_date,price_credit,price_cash FROM price_changes ORDER BY garment_id, from_date");
        using var r = cmd.ExecuteReader();
        var list = new List<PriceChange>();
        while (r.Read())
            list.Add(new PriceChange { GarmentId = r.GetInt64(0), From = PDt(r.GetString(1)), Credit = M(r.GetValue(2)), Cash = M(r.GetValue(3)) });
        return list;
    }

    /// <summary>The price list with every dated change: what each garment cost on any day.</summary>
    public PriceBook PriceBook() => new(Garments(), PriceChanges());

    /// <summary>Replaces all dated price changes (the price list saves, undo / redo).</summary>
    public void SavePriceChanges(IEnumerable<PriceChange> changes)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        Exec(c, "DELETE FROM price_changes");
        var ids = new HashSet<long>();
        using (var cmd = Cmd(c, "SELECT id FROM garments"))
        using (var r = cmd.ExecuteReader())
            while (r.Read()) ids.Add(r.GetInt64(0));
        foreach (var p in changes.Where(p => ids.Contains(p.GarmentId)).GroupBy(p => (p.GarmentId, p.From.Date)).Select(g => g.Last()))
            Exec(c, "INSERT INTO price_changes(garment_id,from_date,price_credit,price_cash) VALUES($g,$d,$c,$k)",
                ("$g", p.GarmentId), ("$d", Dt(p.From)), ("$c", D(p.Credit)), ("$k", D(p.Cash)));
        tx.Commit();
    }

    // ------------------------------------------------------------------ backup
    public void BackupTo(string destPath)
    {
        if (File.Exists(destPath)) File.Delete(destPath);
        using var src = Open();
        using var dst = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destPath, Pooling = false }.ToString());
        dst.Open();
        src.BackupDatabase(dst);
    }
}
