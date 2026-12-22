namespace DryClean.Core;

/// <summary>Which part of the weekly sheet a row belongs to.</summary>
public enum Section
{
    Credit = 0,
    Cash = 1,
    /// <summary>The אחראי (person in charge) line.</summary>
    Responsible = 2,
}

/// <summary>A garment type: one column on the weekly sheet.</summary>
public class Garment
{
    public long Id { get; set; }
    /// <summary>Column header, e.g. "Suits".</summary>
    public string Name { get; set; } = "";
    /// <summary>Hebrew name used on a tag when the count is 1, e.g. חליפה.</summary>
    public string HeSingular { get; set; } = "";
    /// <summary>Hebrew name used on a tag when the count is more than 1, e.g. חליפות.</summary>
    public string HePlural { get; set; } = "";
    public decimal PriceCredit { get; set; }
    public decimal PriceCash { get; set; }
    public int SortOrder { get; set; }
    public bool Active { get; set; } = true;
    /// <summary>One of the five main columns (Suits, Jackets, Shirts, Pants, Ties). Others count as "Other Services" in the books.</summary>
    public bool IsMain { get; set; } = true;

    public decimal PriceFor(Section s) => s == Section.Cash ? PriceCash : PriceCredit;
}

/// <summary>A credit customer from the personal-info list. Id is the number typed in the ID column.</summary>
public class Customer
{
    public long Id { get; set; }
    public string NameEn { get; set; } = "";
    public string NameHe { get; set; } = "";
    public string Phone { get; set; } = "";
    /// <summary>The three payment fields printed on credit tags (stored encrypted).</summary>
    public string Pay1 { get; set; } = "";
    public string Pay2 { get; set; } = "";
    public string Pay3 { get; set; } = "";
    public string Notes { get; set; } = "";

    /// <summary>Name to print on a tag: Hebrew name if there is one, else English.</summary>
    public string TagName => string.IsNullOrWhiteSpace(NameHe) ? NameEn : NameHe;
}

/// <summary>A customer whose card didn't go through. Open until it is marked paid; paid ones are kept as history.</summary>
public class CardFlag
{
    public long Id { get; set; }
    public long CustomerId { get; set; }
    /// <summary>The week of the order that couldn't be charged (0 when flagged from the customer list).</summary>
    public int WeekNumber { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal Amount { get; set; }
    public string Note { get; set; } = "";
    /// <summary>When it was marked paid; null while still open.</summary>
    public DateTime? PaidOn { get; set; }
    public bool Open => PaidOn == null;
}

/// <summary>One weekly sheet.</summary>
public class Week
{
    public long Id { get; set; }
    /// <summary>Running week number ("Week 16").</summary>
    public int Number { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public string HebrewDate { get; set; } = "";
    public string Notes { get; set; } = "";
    /// <summary>Part of the discrepancy that has an explanation ("justified discrepancy").</summary>
    public decimal JustifiedDiscrepancy { get; set; }
    public string JustifiedNote { get; set; } = "";
    /// <summary>Our cut, in percent, as it was when this week was created.</summary>
    public decimal CutPercent { get; set; } = 22m;
    public List<OrderRow> Rows { get; set; } = new();
}

/// <summary>One line of the weekly sheet: one customer's order.</summary>
public class OrderRow
{
    public long Id { get; set; }
    public long WeekId { get; set; }
    public Section Section { get; set; }
    public int Position { get; set; }
    public string Name { get; set; } = "";
    /// <summary>The ID/Phone column: customer ID for credit rows, phone for cash rows.</summary>
    public string IdPhone { get; set; } = "";
    /// <summary>Pieces per garment id.</summary>
    public Dictionary<long, int> Counts { get; set; } = new();
    /// <summary>Price typed by hand. Null means "use the calculated price".</summary>
    public decimal? PriceOverride { get; set; }
    public string Notes { get; set; } = "";
    public bool PickedUp { get; set; }

    public int Count(long garmentId) => Counts.TryGetValue(garmentId, out var n) ? n : 0;
    public int Pieces => Counts.Values.Sum();

    /// <summary>True when the row has nothing in it (like the blank rows at the end of the sheet).</summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(Name) && string.IsNullOrWhiteSpace(IdPhone) && Pieces == 0
                           && PriceOverride is null or 0 && string.IsNullOrWhiteSpace(Notes);

    public long? CustomerId => long.TryParse(IdPhone?.Trim(), out var id) ? id : null;
}

/// <summary>A settlement period ("Totals 12-16"): a run of weeks and what Best Clean paid us for them.</summary>
public class Period
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public int FromWeek { get; set; }
    public int ToWeek { get; set; }
    /// <summary>What we actually received for these weeks ("Recieved").</summary>
    public decimal? Received { get; set; }
    public DateTime? ReceivedDate { get; set; }
    public string Notes { get; set; } = "";
}
