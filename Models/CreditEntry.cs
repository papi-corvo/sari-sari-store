namespace SariSariStore.Models;

public enum CreditEntryType
{
    Charge = 0,
    Payment = 1
}

/// <summary>
/// One line of a customer's utang list. AmountCentavos is signed: a charge (utang
/// taken) is positive, a payment reduces it. BalanceAfterCentavos is the running total.
/// </summary>
public class CreditEntry
{
    public int Id { get; set; }

    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    public int? SaleId { get; set; }
    public Sale? Sale { get; set; }

    public CreditEntryType Type { get; set; }

    public long AmountCentavos { get; set; }

    public long BalanceAfterCentavos { get; set; }

    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; }
}
