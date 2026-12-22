using DryClean.Core;

namespace DryCleanPro;

/// <summary>Shared state: the database and cached lookups.</summary>
public static class App
{
    public static Db Db { get; private set; }
    public static string DataFolder { get; private set; }

    static PriceBook _book;
    static Dictionary<long, Customer> _customers;

    /// <summary>Raised after the price list or customer list changes, so open pages can refresh.</summary>
    public static event Action DataChanged;

    /// <summary>The main data folder (the Best Clean books). Other books live in its "Other books" folder.</summary>
    public static string RootFolder => Environment.GetEnvironmentVariable("BESTCLEAN_DATA_DIR") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BestCleanManager");
    static string OtherRoot => Path.Combine(RootFolder, "Other books");

    /// <summary>Null for the main books, else the name of the other books this window has open (e.g. "Mayfair").</summary>
    public static string BooksName { get; private set; }

    public static void Init(string books = null)
    {
        BooksName = string.IsNullOrWhiteSpace(books) ? null : books.Trim();
        DataFolder = BooksName == null ? RootFolder : BooksFolder(BooksName);
        Directory.CreateDirectory(DataFolder);
        Db = new Db(Path.Combine(DataFolder, "bestclean.db"));
    }

    /// <summary>Folder of a set of other books. The name is kept as the folder name (characters Windows refuses are dropped).</summary>
    public static string BooksFolder(string name)
    {
        var safe = new string(name.Trim().Where(c => !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim(' ', '.');
        return Path.Combine(OtherRoot, safe.Length == 0 ? "Books" : safe);
    }

    /// <summary>Names of the other books made so far.</summary>
    public static List<string> OtherBooks()
    {
        if (!Directory.Exists(OtherRoot)) return new();
        return Directory.GetDirectories(OtherRoot).Where(d => File.Exists(Path.Combine(d, "bestclean.db")))
            .Select(Path.GetFileName).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>
    /// Makes a new, empty set of books: its own weeks, customers and totals. It starts with this window's price list
    /// and settings (PIN, card password, shortcuts, tag layout), so it works the same way straight away.
    /// </summary>
    public static void CreateBooks(string name)
    {
        var folder = BooksFolder(name);
        Directory.CreateDirectory(folder);
        var db = new Db(Path.Combine(folder, "bestclean.db"));
        var skip = new HashSet<string> { "shop_name", "historic_received", "we_paid", "menu_pinned" };
        foreach (var key in Db.SettingKeys().Where(k => !skip.Contains(k))) db.Set(key, Db.Get(key));
        db.Set("shop_name", name.Trim());
        var book = Db.PriceBook();
        var list = book.Garments.Select(g => new Garment
        {
            Name = g.Name, HeSingular = g.HeSingular, HePlural = g.HePlural, PriceCredit = g.PriceCredit, PriceCash = g.PriceCash,
            SortOrder = g.SortOrder, Active = g.Active, IsMain = g.IsMain,
        }).ToList();
        db.SaveGarments(list);
    }

    /// <summary>Opens other books in a new window (a second copy of the app with its own data).</summary>
    public static void OpenBooksWindow(string name)
    {
        var exe = Environment.ProcessPath ?? Application.ExecutablePath;
        var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false };
        if (name != null) { psi.ArgumentList.Add("--books"); psi.ArgumentList.Add(name); }
        System.Diagnostics.Process.Start(psi);
    }

    /// <summary>Static events are cleared when the window is rebuilt (e.g. after switching colours), so old pages don't linger.</summary>
    public static void ResetEvents() => DataChanged = null;

    /// <summary>The price list with its dated changes.</summary>
    public static PriceBook Prices => _book ??= Db.PriceBook();
    /// <summary>All garments, including hidden ones (old weeks may use them), at today's list prices.</summary>
    public static List<Garment> Garments => Prices.Garments;
    /// <summary>The garments with the prices of that week's date: a later price change never alters an old week.</summary>
    public static List<Garment> GarmentsFor(Week w) => w == null ? Garments : Prices.At(w.Date);
    public static Dictionary<long, Customer> Customers => _customers ??= Db.Customers();
    /// <summary>"Card didn't go through" flags, newest first (open and paid).</summary>
    public static List<CardFlag> CardFlags => _flags ??= Db.CardFlags();
    /// <summary>The open (unpaid) flags of one customer, newest first.</summary>
    public static List<CardFlag> OpenFlags(long customerId) => CardFlags.Where(f => f.Open && f.CustomerId == customerId).ToList();
    static List<CardFlag> _flags;
    public static string Currency => Db.Get("currency");
    public static string ShopName => Db.Get("shop_name") is { Length: > 0 } n ? n.Trim() : "Best Clean";
    /// <summary>The window title. Other books say so, so the two windows are never mixed up.</summary>
    public static string WindowTitle => BooksName == null ? ShopName : $"{BooksName} books";
    public static string Money(decimal v) => Calc.Money(v, Currency);

    public static void Reload()
    {
        _book = null;
        _customers = null;
        _flags = null;
        DataChanged?.Invoke();
    }

    /// <summary>Garments to show as columns for a week: the active ones, plus any hidden one this week uses.</summary>
    public static List<Garment> ColumnsFor(Week w) =>
        GarmentsFor(w).Where(g => g.Active || (w != null && w.Rows.Any(r => r.Count(g.Id) != 0))).ToList();
}
