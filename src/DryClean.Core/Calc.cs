namespace DryClean.Core;

/// <summary>Totals for one section (Credit, Cash or אחראי) or for the whole week.</summary>
public class Totals
{
    public Dictionary<long, int> Counts { get; } = new();
    /// <summary>Pieces × unit price, per garment (the "Multiplier" row).</summary>
    public Dictionary<long, decimal> Multiplier { get; } = new();
    /// <summary>Sum of the Price column.</summary>
    public decimal Price { get; set; }
    public int Orders { get; set; }
    /// <summary>Multiplier of the non-main garments (Tallit, Tzitzit, ...): the "Other Services" column in the books.</summary>
    public decimal OtherServices { get; set; }

    public int Count(long garmentId) => Counts.TryGetValue(garmentId, out var n) ? n : 0;
    public decimal MultiplierFor(long garmentId) => Multiplier.TryGetValue(garmentId, out var v) ? v : 0;
    public int Pieces => Counts.Values.Sum();
    public decimal MultiplierSum => Multiplier.Values.Sum();

    public void Add(OrderRow r, IReadOnlyList<Garment> garments)
    {
        if (r.IsEmpty) return;
        Orders++;
        foreach (var g in garments)
        {
            int n = r.Count(g.Id);
            Counts[g.Id] = Count(g.Id) + n;
            Multiplier[g.Id] = MultiplierFor(g.Id) + n * g.PriceFor(r.Section);
            if (!g.IsMain) OtherServices += n * g.PriceFor(r.Section);
        }
        Price += Calc.Price(r, garments);
    }
}

/// <summary>Everything the bottom of the weekly sheet shows.</summary>
public class WeekSummary
{
    public Totals Credit { get; } = new();
    public Totals Cash { get; } = new();
    public Totals Responsible { get; } = new();
    /// <summary>Credit + Cash (+ אחראי when that setting is on).</summary>
    public Totals All { get; } = new();
    public bool ResponsibleIncluded { get; set; }

    /// <summary>Price column total minus the Multiplier total. Non-zero means a price was typed by hand.</summary>
    public decimal Discrepancy => All.Price - All.MultiplierSum;
    public decimal Justified { get; set; }
    /// <summary>Discrepancy left after the justified part ("sum").</summary>
    public decimal Unexplained => Discrepancy - Justified;
    public decimal Total => All.Price;
    public decimal CutPercent { get; set; }
    public decimal OurCut => Math.Round(Total * CutPercent / 100m, 2, MidpointRounding.AwayFromZero);

    public Totals For(Section s) => s switch { Section.Credit => Credit, Section.Cash => Cash, _ => Responsible };
}

public static class Calc
{
    /// <summary>Pieces × price list, using cash prices for cash rows.</summary>
    public static decimal Calculated(OrderRow r, IReadOnlyList<Garment> garments) =>
        garments.Sum(g => r.Count(g.Id) * g.PriceFor(r.Section));

    /// <summary>The price in the Price column: the hand-typed price if there is one, else the calculated price.</summary>
    public static decimal Price(OrderRow r, IReadOnlyList<Garment> garments) => r.PriceOverride ?? Calculated(r, garments);

    public static bool HasManualPrice(OrderRow r, IReadOnlyList<Garment> garments) =>
        r.PriceOverride.HasValue && r.PriceOverride.Value != Calculated(r, garments);

    public static WeekSummary Summarize(Week w, IReadOnlyList<Garment> garments, bool includeResponsible)
    {
        var s = new WeekSummary { Justified = w.JustifiedDiscrepancy, CutPercent = w.CutPercent, ResponsibleIncluded = includeResponsible };
        foreach (var r in w.Rows)
        {
            s.For(r.Section).Add(r, garments);
            if (r.Section != Section.Responsible || includeResponsible) s.All.Add(r, garments);
        }
        return s;
    }

    /// <summary>Money as the sheet shows it: "₪ 70.00".</summary>
    public static string Money(decimal v, string currency = "₪") =>
        (v < 0 ? "-" : "") + currency + " " + Math.Abs(v).ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Money as a tag shows it: "₪70" (no decimals unless needed).</summary>
    public static string TagMoney(decimal v, string currency = "₪") =>
        currency + v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
}
