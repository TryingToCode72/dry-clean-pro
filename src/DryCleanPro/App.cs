using DryClean.Core;

namespace DryCleanPro;

/// <summary>Shared state: the database and cached lookups.</summary>
public static class App
{
    public static Db Db { get; private set; }
    public static string DataFolder { get; private set; }

    static List<Garment> _garments;
    static Dictionary<long, Customer> _customers;

    /// <summary>Raised after the price list or customer list changes, so open pages can refresh.</summary>
    public static event Action DataChanged;

    public static void Init()
    {
        DataFolder = Environment.GetEnvironmentVariable("BESTCLEAN_DATA_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BestCleanManager");
        Directory.CreateDirectory(DataFolder);
        Db = new Db(Path.Combine(DataFolder, "bestclean.db"));
    }

    /// <summary>All garments, including hidden ones (old weeks may use them).</summary>
    public static List<Garment> Garments => _garments ??= Db.Garments();
    public static Dictionary<long, Customer> Customers => _customers ??= Db.Customers();
    public static string Currency => Db.Get("currency");
    public static string Money(decimal v) => Calc.Money(v, Currency);

    public static void Reload()
    {
        _garments = null;
        _customers = null;
        DataChanged?.Invoke();
    }

    /// <summary>Garments to show as columns for a week: the active ones, plus any hidden one this week uses.</summary>
    public static List<Garment> ColumnsFor(Week w) =>
        Garments.Where(g => g.Active || (w != null && w.Rows.Any(r => r.Count(g.Id) != 0))).ToList();
}
