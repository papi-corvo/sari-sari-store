namespace SariSariStore.Models;

/// <summary>
/// One line on a sale. Name/unit/price are snapshotted so old sales still read
/// correctly after a product is renamed or repriced.
/// </summary>
public class SaleItem
{
    public int Id { get; set; }

    public int SaleId { get; set; }
    public Sale? Sale { get; set; }

    public int ProductId { get; set; }
    public Product? Product { get; set; }

    public string ProductName { get; set; } = "";
    public string Unit { get; set; } = "pc";
    public int Quantity { get; set; }
    public long UnitPriceCentavos { get; set; }
    public long UnitCostCentavos { get; set; }

    public long LineTotalCentavos => UnitPriceCentavos * Quantity;
}
