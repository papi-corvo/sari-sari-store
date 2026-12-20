namespace SariSariStore.Models;

public enum PaymentMethod
{
    /// <summary>Paid in cash at the counter.</summary>
    Cash = 0,

    /// <summary>Charged to a customer's utang ledger.</summary>
    Utang = 1,

    /// <summary>Household take-home. Stock leaves the store, but no money changes hands,
    /// so it never counts as sales or profit.</summary>
    Kupit = 2
}

/// <summary>
/// A completed sale. Immutable once saved — corrections are done with a return/changed
/// stock movement, never by editing history.
/// </summary>
public class Sale
{
    public int Id { get; set; }

    /// <summary>Human-friendly sale number, e.g. S-000042.</summary>
    public string Reference { get; set; } = "";

    public DateTime SoldAt { get; set; }

    public long TotalCentavos { get; set; }

    /// <summary>Cost of goods at the time of sale, used for profit reporting.</summary>
    public long CostCentavos { get; set; }

    public long CashTenderedCentavos { get; set; }
    public long ChangeCentavos { get; set; }

    public PaymentMethod Method { get; set; }

    /// <summary>True when the whole sale was charged to a customer's utang ledger.</summary>
    public bool IsCredit => Method == PaymentMethod.Utang;

    /// <summary>True when the household took the goods instead of a paying customer.</summary>
    public bool IsKupit => Method == PaymentMethod.Kupit;

    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public string? Note { get; set; }

    public List<SaleItem> Items { get; set; } = new();

    public long ProfitCentavos => TotalCentavos - CostCentavos;
}
