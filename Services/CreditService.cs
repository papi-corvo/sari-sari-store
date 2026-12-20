using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;

namespace SariSariStore.Services;

/// <summary>
/// Utang ledger operations. Charges are created by SaleService when a sale is
/// charged to a customer; payments are recorded here.
/// </summary>
public class CreditService(AppDbContext db, StoreClock clock)
{
    public async Task<InventoryResult> RecordPaymentAsync(int customerId, long amountCentavos, string? note)
    {
        if (amountCentavos <= 0)
        {
            return new InventoryResult(false, "Enter an amount greater than zero.");
        }

        var cleanNote = InputText.SingleLine(note, 120);
        if (cleanNote is not null && !InputText.IsAllowed(cleanNote, TextKind.Note))
        {
            return new InventoryResult(false, "The note can't be saved. " + InputText.AllowedError(TextKind.Note));
        }

        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == customerId);
        if (customer is null)
        {
            return new InventoryResult(false, "Customer not found.");
        }

        if (amountCentavos > customer.BalanceCentavos)
        {
            return new InventoryResult(false,
                $"Payment is more than the utang balance ({Money.Peso(customer.BalanceCentavos)}).");
        }

        customer.BalanceCentavos -= amountCentavos;
        db.CreditEntries.Add(new CreditEntry
        {
            CustomerId = customer.Id,
            Type = CreditEntryType.Payment,
            AmountCentavos = -amountCentavos,
            BalanceAfterCentavos = customer.BalanceCentavos,
            Note = cleanNote ?? "Payment",
            CreatedAt = clock.Now
        });

        await db.SaveChangesAsync();
        return new InventoryResult(true);
    }

    public async Task<long> TotalOutstandingAsync()
        => await db.Customers.Where(c => c.BalanceCentavos > 0).SumAsync(c => c.BalanceCentavos);
}
