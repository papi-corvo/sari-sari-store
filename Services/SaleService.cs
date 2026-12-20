using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;

namespace SariSariStore.Services;

public record CartLine(int ProductId, int Quantity);

public class CheckoutRequest
{
    public List<CartLine> Lines { get; set; } = new();
    public long CashTenderedCentavos { get; set; }
    public int? CustomerId { get; set; }

    /// <summary>"cash", "utang" or "kupit". Optional for older clients: defaults
    /// from CustomerId (a customer means utang, otherwise cash).</summary>
    public string? Method { get; set; }

    public string? Note { get; set; }
}

public record CheckoutResult(bool Success, string? Error = null, int? SaleId = null, string? Reference = null);

/// <summary>
/// Turns a cart into a sale. Everything here is server-authoritative: the browser
/// sends product ids and quantities only, and prices/totals are recalculated from
/// the database inside one transaction.
/// </summary>
public class SaleService(AppDbContext db, StoreClock clock)
{
    // ₱1,000,000: more than any single sari-sari sale, so anything above is a typo or abuse.
    private const long MaxCashCentavos = 100_000_000;

    public async Task<CheckoutResult> CheckoutAsync(CheckoutRequest request)
    {
        if (request is null || request.Lines is null || request.Lines.Count == 0)
        {
            return new CheckoutResult(false, "The cart is empty.");
        }

        if (request.Lines.Count > 100)
        {
            return new CheckoutResult(false, "Too many items in the cart. Keep it under 100 lines.");
        }

        if (request.Note is { Length: > 120 })
        {
            return new CheckoutResult(false, "The note is too long. Keep it under 120 characters.");
        }

        var note = InputText.SingleLine(request.Note, 120);
        if (note is not null && !InputText.IsAllowed(note, TextKind.Note))
        {
            return new CheckoutResult(false, "The note can't be saved. " + InputText.AllowedError(TextKind.Note));
        }

        // Merge duplicate lines and reject nonsense quantities without letting the sum overflow.
        var wanted = new Dictionary<int, int>();
        foreach (var line in request.Lines)
        {
            if (line.Quantity <= 0)
            {
                continue;
            }

            if (line.ProductId <= 0)
            {
                return new CheckoutResult(false, "One of the items is not valid.");
            }

            var already = wanted.TryGetValue(line.ProductId, out var have) ? have : 0;
            if (line.Quantity > 999 - already)
            {
                return new CheckoutResult(false, "Quantity looks wrong — check the cart.");
            }

            wanted[line.ProductId] = already + line.Quantity;
        }

        if (wanted.Count == 0)
        {
            return new CheckoutResult(false, "The cart is empty.");
        }

        var ids = wanted.Keys.ToList();
        var products = await db.Products
            .Where(p => ids.Contains(p.Id) && p.IsActive)
            .ToDictionaryAsync(p => p.Id);

        foreach (var (productId, quantity) in wanted)
        {
            if (!products.TryGetValue(productId, out var product))
            {
                return new CheckoutResult(false, "One of the items is no longer available.");
            }

            if (product.StockOnHand < quantity)
            {
                return new CheckoutResult(false,
                    $"Not enough stock for {product.Name}. Only {product.StockOnHand} {product.Unit} left.");
            }
        }

        var total = wanted.Sum(kv => products[kv.Key].PriceCentavos * kv.Value);
        var cost = wanted.Sum(kv => products[kv.Key].CostCentavos * kv.Value);

        var requestedMethod = (request.Method ?? (request.CustomerId.HasValue ? "utang" : "cash"))
            .Trim()
            .ToLowerInvariant();

        PaymentMethod? method = requestedMethod switch
        {
            "cash" => PaymentMethod.Cash,
            "utang" or "credit" => PaymentMethod.Utang,
            "kupit" => PaymentMethod.Kupit,
            _ => null
        };

        if (method is null)
        {
            return new CheckoutResult(false, "Unknown payment type.");
        }

        var isCredit = method == PaymentMethod.Utang;
        var isKupit = method == PaymentMethod.Kupit;
        Customer? customer = null;

        if (isCredit)
        {
            if (request.CustomerId is null)
            {
                return new CheckoutResult(false, "Choose which customer owes this sale.");
            }

            customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == request.CustomerId.Value);
            if (customer is null)
            {
                return new CheckoutResult(false, "That customer was not found.");
            }
        }
        else if (!isKupit)
        {
            if (request.CashTenderedCentavos < 0 || request.CashTenderedCentavos > MaxCashCentavos)
            {
                return new CheckoutResult(false, "Cash received is not a valid amount — check it.");
            }

            if (request.CashTenderedCentavos < total)
            {
                return new CheckoutResult(false, "Cash received is less than the total.");
            }
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        var sale = new Sale
        {
            SoldAt = clock.Now,
            TotalCentavos = total,
            CostCentavos = cost,
            Method = method.Value,
            CustomerId = customer?.Id,
            CashTenderedCentavos = method == PaymentMethod.Cash ? request.CashTenderedCentavos : 0,
            ChangeCentavos = method == PaymentMethod.Cash ? request.CashTenderedCentavos - total : 0,
            Note = note
        };
        db.Sales.Add(sale);
        await db.SaveChangesAsync();

        // Kupit gets its own prefix so the stock ledger reads at a glance.
        sale.Reference = isKupit ? $"K-{sale.Id:D6}" : $"S-{sale.Id:D6}";

        foreach (var (productId, quantity) in wanted)
        {
            var product = products[productId];

            sale.Items.Add(new SaleItem
            {
                SaleId = sale.Id,
                ProductId = product.Id,
                ProductName = product.Name,
                Unit = product.Unit,
                Quantity = quantity,
                UnitPriceCentavos = product.PriceCentavos,
                UnitCostCentavos = product.CostCentavos
            });

            product.StockOnHand -= quantity;
            db.StockMovements.Add(new StockMovement
            {
                ProductId = product.Id,
                Type = isKupit ? StockMovementType.Kupit : StockMovementType.Sale,
                QuantityChange = -quantity,
                BalanceAfter = product.StockOnHand,
                Reference = sale.Reference,
                CreatedAt = sale.SoldAt
            });
        }

        if (customer is not null)
        {
            customer.BalanceCentavos += total;
            db.CreditEntries.Add(new CreditEntry
            {
                CustomerId = customer.Id,
                SaleId = sale.Id,
                Type = CreditEntryType.Charge,
                AmountCentavos = total,
                BalanceAfterCentavos = customer.BalanceCentavos,
                Note = $"Utang — {sale.Reference}",
                CreatedAt = sale.SoldAt
            });
        }

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return new CheckoutResult(true, SaleId: sale.Id, Reference: sale.Reference);
    }
}
