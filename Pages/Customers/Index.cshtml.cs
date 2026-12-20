using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Customers;

public class IndexModel(AppDbContext db, StoreClock clock) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }

    public List<Customer> Customers { get; private set; } = new();
    public long TotalOutstanding { get; private set; }
    public int OwingCount { get; private set; }

    [BindProperty, Required(ErrorMessage = "Enter the customer's name."), StringLength(80)]
    public string NewName { get; set; } = "";

    [BindProperty, StringLength(30)]
    public string? NewPhone { get; set; }

    [BindProperty, StringLength(200)]
    public string? NewNote { get; set; }

    public async Task OnGetAsync() => await LoadAsync();

    public async Task<IActionResult> OnPostAddAsync()
    {
        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        var name = InputText.SingleLine(NewName, 80);
        if (name is null)
        {
            ModelState.AddModelError(nameof(NewName), "Enter the customer's name.");
            await LoadAsync();
            return Page();
        }

        if (!InputText.IsAllowed(name, TextKind.PersonName))
        {
            ModelState.AddModelError(nameof(NewName), InputText.AllowedError(TextKind.PersonName));
            await LoadAsync();
            return Page();
        }

        var phone = InputText.SingleLine(NewPhone, 30);
        if (!InputText.IsAllowed(phone, TextKind.Phone))
        {
            ModelState.AddModelError(nameof(NewPhone), InputText.AllowedError(TextKind.Phone));
            await LoadAsync();
            return Page();
        }

        var note = InputText.SingleLine(NewNote, 200);
        if (!InputText.IsAllowed(note, TextKind.Note))
        {
            ModelState.AddModelError(nameof(NewNote), InputText.AllowedError(TextKind.Note));
            await LoadAsync();
            return Page();
        }

        var exists = await db.Customers.AnyAsync(c => c.Name.ToLower() == name.ToLower());
        if (exists)
        {
            ModelState.AddModelError(nameof(NewName), "A customer with that name already exists.");
            await LoadAsync();
            return Page();
        }

        var customer = new Customer
        {
            Name = name,
            Phone = phone,
            Note = note,
            CreatedAt = clock.Now,
            IsActive = true
        };

        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        TempData["Message"] = $"{customer.Name} added to the utang list.";
        return RedirectToPage(new { Q });
    }

    private async Task LoadAsync()
    {
        var query = db.Customers.Where(c => c.IsActive).AsQueryable();
        Q = InputText.CleanAllowed(Q, 80, TextKind.CustomerSearch);

        if (!string.IsNullOrWhiteSpace(Q))
        {
            var term = Q;
            query = query.Where(c => c.Name.Contains(term) || (c.Phone != null && c.Phone.Contains(term)));
        }

        Customers = await query
            .OrderByDescending(c => c.BalanceCentavos)
            .ThenBy(c => c.Name)
            .ToListAsync();

        TotalOutstanding = await db.Customers.SumAsync(c => (long?)c.BalanceCentavos) ?? 0;
        OwingCount = await db.Customers.CountAsync(c => c.BalanceCentavos > 0);
    }
}
