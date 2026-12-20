using System.ComponentModel.DataAnnotations;

namespace SariSariStore.Models;

/// <summary>
/// A stock-keeping unit. Money is stored as integer centavos (never decimal/float)
/// because SQLite has no decimal type and cash rounding must be exact.
/// </summary>
public class Product
{
    public int Id { get; set; }

    [Required, StringLength(120)]
    public string Name { get; set; } = "";

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }

    /// <summary>pc, sachet, bottle, pack, kilo, can...</summary>
    [StringLength(16)]
    public string Unit { get; set; } = "pc";

    public long CostCentavos { get; set; }
    public long PriceCentavos { get; set; }

    /// <summary>Cached balance of StockMovement rows, updated in the same transaction.</summary>
    public int StockOnHand { get; set; }

    public int LowStockLevel { get; set; } = 5;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    public bool IsLowStock => StockOnHand <= LowStockLevel;
}
