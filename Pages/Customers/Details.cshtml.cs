using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Customers;

public class DetailsModel(AppDbContext db, CreditService credit) : PageModel
{
    [BindProperty(SupportsGet = true)] public int Id { get; set; }

    public Customer? Customer { get; private set; }
    public List<CreditEntry> Entries { get; private set; } = new();

    [BindProperty, Range(0.01, 1_000_000, ErrorMessage = "Enter the amount paid.")]
    public decimal Amount { get; set; }

    [BindProperty, StringLength(120)]
    public string? PaymentNote { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync())
        {
            return NotFound();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostPayAsync()
    {
        if (!await LoadAsync())
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var centavos = (long)Math.Round(Amount * 100m, MidpointRounding.AwayFromZero);
        var result = await credit.RecordPaymentAsync(Id, centavos, PaymentNote);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadAsync();
            return Page();
        }

        TempData["Message"] = $"Payment of {Money.Peso(centavos)} recorded.";
        return RedirectToPage(new { id = Id });
    }

    private async Task<bool> LoadAsync()
    {
        Customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == Id);
        if (Customer is null)
        {
            return false;
        }

        Entries = await db.CreditEntries
            .Where(e => e.CustomerId == Id)
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .ToListAsync();

        return true;
    }
}
