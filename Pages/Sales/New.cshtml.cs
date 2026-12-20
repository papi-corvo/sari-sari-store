using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Sales;

public record PosProduct(
    int Id,
    string Name,
    string Unit,
    long PriceCentavos,
    int StockOnHand,
    string Category,
    string? ImageUrl = null);

public class NewModel(AppDbContext db, SaleService sales, ProductImages images, StoreClock clock) : PageModel
{
    /// <summary>Optional start mode from a home-screen tile: cash, utang or kupit.</summary>
    [BindProperty(SupportsGet = true)] public string? Mode { get; set; }

    public List<PosProduct> Products { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();
    public List<Customer> Customers { get; private set; } = new();
    public List<Customer> FrequentCustomers { get; private set; } = new();
    public string ProductsJson { get; private set; } = "[]";

    public async Task OnGetAsync()
    {
        // Only the three known modes are kept; anything else in the URL falls back to cash.
        var mode = InputText.SingleLine(Mode, 10)?.ToLowerInvariant();
        Mode = mode is "cash" or "utang" or "kupit" or "credit" ? mode : "cash";

        Categories = await db.Categories.OrderBy(c => c.SortOrder).ToListAsync();

        Products = (await db.Products
                .Where(p => p.IsActive)
                .OrderBy(p => p.Name)
                .Select(p => new PosProduct(
                    p.Id,
                    p.Name,
                    p.Unit,
                    p.PriceCentavos,
                    p.StockOnHand,
                    p.Category != null ? p.Category.Name : "Others"))
                .ToListAsync())
            .Select(p => p with { ImageUrl = images.UrlFor(p.Name) })
            .ToList();

        Customers = await db.Customers
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync();

        // One-tap chips: most frequent buyers first, then the biggest balances.
        FrequentCustomers = await db.Customers
            .Where(c => c.IsActive)
            .OrderByDescending(c => db.Sales.Count(s => s.CustomerId == c.Id))
            .ThenByDescending(c => c.BalanceCentavos)
            .ThenBy(c => c.Name)
            .Take(6)
            .ToListAsync();

        // camelCase explicitly so the browser contract doesn't depend on MVC defaults.
        ProductsJson = JsonSerializer.Serialize(Products, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });
    }

    public async Task<IActionResult> OnPostCheckoutAsync([FromBody] CheckoutRequest request)
    {
        if (request is null)
        {
            return new JsonResult(new { success = false, error = "Nothing to check out." });
        }

        var result = await sales.CheckoutAsync(request);

        return new JsonResult(new
        {
            success = result.Success,
            error = result.Error,
            saleId = result.SaleId,
            reference = result.Reference
        });
    }

    /// <summary>Add a customer from inside the POS without leaving the cart.</summary>
    public async Task<IActionResult> OnPostAddCustomerAsync(string? name)
    {
        if (name is { Length: > 80 })
        {
            return new JsonResult(new { success = false, error = "That name is too long." });
        }

        var cleanName = InputText.SingleLine(name, 80);
        if (cleanName is null)
        {
            return new JsonResult(new { success = false, error = "Enter the customer's name." });
        }

        if (!InputText.IsAllowed(cleanName, TextKind.PersonName))
        {
            return new JsonResult(new { success = false, error = InputText.AllowedError(TextKind.PersonName) });
        }

        var exists = await db.Customers.AnyAsync(c => c.Name.ToLower() == cleanName.ToLower());
        if (exists)
        {
            return new JsonResult(new { success = false, error = "A customer with that name already exists." });
        }

        var customer = new Customer
        {
            Name = cleanName,
            CreatedAt = clock.Now,
            IsActive = true
        };

        db.Customers.Add(customer);
        await db.SaveChangesAsync();

        return new JsonResult(new { success = true, id = customer.Id, name = customer.Name });
    }
}
