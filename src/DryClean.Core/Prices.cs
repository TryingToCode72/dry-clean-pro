namespace DryClean.Core;

/// <summary>A price that starts on a date: from <see cref="From"/> on, the garment costs Credit / Cash.</summary>
public class PriceChange
{
    public long GarmentId { get; set; }
    public DateTime From { get; set; }
    public decimal Credit { get; set; }
    public decimal Cash { get; set; }
    public PriceChange Copy() => new() { GarmentId = GarmentId, From = From, Credit = Credit, Cash = Cash };
}

/// <summary>
/// What every garment cost on any day. A garment without dated changes always has its price-list price.
/// With changes, a week is billed at the latest change on or before the week's date, so raising a price
/// never changes the totals of weeks that were already done.
/// </summary>
public class PriceBook
{
    /// <summary>Date of the "price before any change" entry (the first change keeps the old price from here).</summary>
    public static readonly DateTime Beginning = new(2000, 1, 1);

    public List<Garment> Garments { get; }
    public List<PriceChange> Changes { get; }

    public PriceBook(List<Garment> garments, List<PriceChange> changes)
    {
        Garments = garments;
        Changes = changes;
    }

    public bool HasChanges => Changes.Count > 0;

    public IEnumerable<PriceChange> For(long garmentId) => Changes.Where(c => c.GarmentId == garmentId).OrderBy(c => c.From);

    /// <summary>The change in force on that day, or null when the price-list price applies.</summary>
    public PriceChange InForce(long garmentId, DateTime date) =>
        Changes.Where(c => c.GarmentId == garmentId && c.From.Date <= date.Date).OrderByDescending(c => c.From).FirstOrDefault();

    /// <summary>The garments with the prices of that day (copies; the price list itself is not changed).</summary>
    public List<Garment> At(DateTime date)
    {
        if (!HasChanges) return Garments;
        return Garments.Select(g =>
        {
            var c = InForce(g.Id, date);
            if (c == null && For(g.Id).Any()) c = For(g.Id).First();   // a week before the first entry: the oldest known price
            return c == null ? g : Copy(g, c.Credit, c.Cash);
        }).ToList();
    }

    public (decimal credit, decimal cash) PriceOn(long garmentId, DateTime date)
    {
        var g = At(date).FirstOrDefault(x => x.Id == garmentId);
        return g == null ? (0, 0) : (g.PriceCredit, g.PriceCash);
    }

    /// <summary>The next change after that day, if one is planned (e.g. a new price from next week).</summary>
    public PriceChange NextAfter(long garmentId, DateTime date) =>
        Changes.Where(c => c.GarmentId == garmentId && c.From.Date > date.Date).OrderBy(c => c.From).FirstOrDefault();

    /// <summary>
    /// Sets a new price from a date on. Weeks before that date keep the price they had.
    /// The first time, the old price is kept as the price "from the beginning".
    /// </summary>
    public void ChangeFrom(long garmentId, DateTime from, decimal? credit, decimal? cash)
    {
        var g = Garments.First(x => x.Id == garmentId);
        if (!For(garmentId).Any())
            Changes.Add(new PriceChange { GarmentId = garmentId, From = Beginning, Credit = g.PriceCredit, Cash = g.PriceCash });
        var (oldCredit, oldCash) = PriceOn(garmentId, from);
        var same = Changes.FirstOrDefault(c => c.GarmentId == garmentId && c.From.Date == from.Date);
        if (same == null) Changes.Add(same = new PriceChange { GarmentId = garmentId, From = from.Date, Credit = oldCredit, Cash = oldCash });
        if (credit.HasValue) same.Credit = credit.Value;
        if (cash.HasValue) same.Cash = cash.Value;
        Tidy(garmentId);
    }

    /// <summary>Sets the price for every week, old ones too (the books of past weeks change).</summary>
    public void ChangeAll(long garmentId, decimal? credit, decimal? cash)
    {
        var g = Garments.First(x => x.Id == garmentId);
        if (credit.HasValue) g.PriceCredit = credit.Value;
        if (cash.HasValue) g.PriceCash = cash.Value;
        foreach (var c in Changes.Where(c => c.GarmentId == garmentId))
        {
            if (credit.HasValue) c.Credit = credit.Value;
            if (cash.HasValue) c.Cash = cash.Value;
        }
        Tidy(garmentId);
    }

    public void Remove(PriceChange change)
    {
        Changes.Remove(change);
        Tidy(change.GarmentId);
    }

    /// <summary>Drops entries that change nothing, so a garment with one price has no dated entries at all.</summary>
    void Tidy(long garmentId)
    {
        var list = For(garmentId).ToList();
        for (int i = list.Count - 1; i >= 1; i--)
            if (list[i].Credit == list[i - 1].Credit && list[i].Cash == list[i - 1].Cash) { Changes.Remove(list[i]); list.RemoveAt(i); }
        if (list.Count == 1)
        {
            var g = Garments.First(x => x.Id == garmentId);
            g.PriceCredit = list[0].Credit; g.PriceCash = list[0].Cash;
            Changes.Remove(list[0]);
        }
    }

    /// <summary>The price list's own price = the price in force today (what a new week uses).</summary>
    public void SyncListPrices(DateTime today)
    {
        foreach (var g in Garments)
        {
            var c = InForce(g.Id, today) ?? (For(g.Id).Any() ? For(g.Id).First() : null);
            if (c != null) { g.PriceCredit = c.Credit; g.PriceCash = c.Cash; }
        }
    }

    static Garment Copy(Garment g, decimal credit, decimal cash) => new()
    {
        Id = g.Id, Name = g.Name, HeSingular = g.HeSingular, HePlural = g.HePlural, PriceCredit = credit, PriceCash = cash,
        SortOrder = g.SortOrder, Active = g.Active, IsMain = g.IsMain,
    };
}
