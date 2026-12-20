using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Products;

public class IndexModel(AppDbContext db) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public int? CategoryId { get; set; }
    [BindProperty(SupportsGet = true)] public bool Low { get; set; }

    public List<Product> Products { get; private set; } = new();
    public List<Category> Categories { get; private set; } = new();

    public async Task OnGetAsync()
    {
        Categories = await db.Categories.OrderBy(c => c.SortOrder).ToListAsync();

        var query = db.Products.Include(p => p.Category).AsQueryable();

        Q = InputText.CleanAllowed(Q, 80, TextKind.ProductSearch);

        if (!string.IsNullOrWhiteSpace(Q))
        {
            query = query.Where(p => p.Name.Contains(Q));
        }

        if (CategoryId is > 0)
        {
            query = query.Where(p => p.CategoryId == CategoryId);
        }

        if (Low)
        {
            query = query.Where(p => p.StockOnHand <= p.LowStockLevel);
        }

        Products = await query
            .OrderBy(p => p.IsActive ? 0 : 1)
            .ThenBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<IActionResult> OnPostToggleAsync(int id)
    {
        var product = await db.Products.FindAsync(id);
        if (product is null)
        {
            return NotFound();
        }

        product.IsActive = !product.IsActive;
        await db.SaveChangesAsync();

        TempData["Message"] = product.IsActive
            ? $"{product.Name} is back on the shelf."
            : $"{product.Name} hidden from the POS.";

        return RedirectToPage(new { Q, CategoryId, Low });
    }
}
