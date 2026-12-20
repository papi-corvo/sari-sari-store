using SariSariStore.Data;
using SariSariStore.Models;

namespace SariSariStore.Services;

public record InventoryResult(bool Success, string? Error = null);

/// <summary>
/// Stock changes always write a ledger row and update the cached balance together.
/// </summary>
public class InventoryService(AppDbContext db, StoreClock clock)
{
    public async Task<InventoryResult> StockInAsync(int productId, int quantity, string? note)
    {
        if (quantity <= 0)
        {
            return new InventoryResult(false, "Enter a quantity of at least 1.");
        }

        if (quantity > 100000)
        {
            return new InventoryResult(false, "That quantity is too large.");
        }

        var cleanNote = InputText.SingleLine(note, 80);
        if (cleanNote is not null && !InputText.IsAllowed(cleanNote, TextKind.Note))
        {
            return new InventoryResult(false, "The note can't be saved. " + InputText.AllowedError(TextKind.Note));
        }

        var product = await db.Products.FindAsync(productId);
        if (product is null)
        {
            return new InventoryResult(false, "Product not found.");
        }

        product.StockOnHand += quantity;
        db.StockMovements.Add(new StockMovement
        {
            ProductId = product.Id,
            Type = StockMovementType.StockIn,
            QuantityChange = quantity,
            BalanceAfter = product.StockOnHand,
            Reference = cleanNote ?? "Stock in",
            CreatedAt = clock.Now
        });

        await db.SaveChangesAsync();
        return new InventoryResult(true);
    }

    /// <summary>Correct the count after a physical inventory, e.g. found 3 damaged sachets.</summary>
    public async Task<InventoryResult> AdjustAsync(int productId, int newStock, string reason)
    {
        if (newStock < 0)
        {
            return new InventoryResult(false, "Stock cannot be negative.");
        }

        if (newStock > 100000)
        {
            return new InventoryResult(false, "That quantity is too large.");
        }

        var cleanReason = InputText.SingleLine(reason, 80);
        if (cleanReason is not null && !InputText.IsAllowed(cleanReason, TextKind.Note))
        {
            return new InventoryResult(false, "The reason can't be saved. " + InputText.AllowedError(TextKind.Note));
        }

        var product = await db.Products.FindAsync(productId);
        if (product is null)
        {
            return new InventoryResult(false, "Product not found.");
        }

        var delta = newStock - product.StockOnHand;
        if (delta == 0)
        {
            return new InventoryResult(true);
        }

        product.StockOnHand = newStock;
        db.StockMovements.Add(new StockMovement
        {
            ProductId = product.Id,
            Type = StockMovementType.Adjustment,
            QuantityChange = delta,
            BalanceAfter = product.StockOnHand,
            Reference = cleanReason ?? "Stock adjustment",
            CreatedAt = clock.Now
        });

        await db.SaveChangesAsync();
        return new InventoryResult(true);
    }
}
