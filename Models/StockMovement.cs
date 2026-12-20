namespace SariSariStore.Models;

public enum StockMovementType
{
    Sale = 0,
    StockIn = 1,
    Adjustment = 2,
    Return = 3,

    /// <summary>Household take-home ("kupit"): stock left without a paying customer.</summary>
    Kupit = 4
}

/// <summary>
/// An append-only stock ledger. Every change to stock has a row here, so
/// "why is my stock wrong?" is answerable instead of guesswork.
/// </summary>
public class StockMovement
{
    public int Id { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public StockMovementType Type { get; set; }

    /// <summary>Signed change: negative for sales, positive for deliveries.</summary>
    public int QuantityChange { get; set; }

    /// <summary>Stock on hand immediately after this movement.</summary>
    public int BalanceAfter { get; set; }

    public string? Reference { get; set; }

    public DateTime CreatedAt { get; set; }
}
