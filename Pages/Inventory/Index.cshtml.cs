using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Inventory;

public class IndexModel(AppDbContext db, InventoryService inventory) : PageModel
{
    [BindProperty(SupportsGet = true)] public int? ProductId { get; set; }

    public List<Product> Products { get; private set; } = new();
    public List<StockMovement> Movements { get; private set; } = new();

    [BindProperty, Range(1, 100_000, ErrorMessage = "Enter a quantity.")]
    public int Quantity { get; set; } = 1;

    [BindProperty, StringLength(80)]
    public string? Note { get; set; }

    [BindProperty, Range(0, 100_000, ErrorMessage = "Enter the counted stock.")]
    public int NewStock { get; set; }

    [BindProperty, StringLength(80)]
    public string? Reason { get; set; }

    public async Task OnGetAsync()
    {
        await LoadAsync();
        if (ProductId is int id)
        {
            NewStock = Products.FirstOrDefault(p => p.Id == id)?.StockOnHand ?? 0;
        }
    }

    public async Task<IActionResult> OnPostStockInAsync()
    {
        var productId = ProductId ?? 0;
        if (productId == 0)
        {
            ModelState.AddModelError(string.Empty, "Choose a product first.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        var result = await inventory.StockInAsync(productId, Quantity, Note);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadAsync();
            return Page();
        }

        TempData["Message"] = $"Added {Quantity} to stock.";
        return RedirectToPage(new { ProductId });
    }

    public async Task<IActionResult> OnPostAdjustAsync()
    {
        var productId = ProductId ?? 0;
        if (productId == 0)
        {
            ModelState.AddModelError(string.Empty, "Choose a product first.");
        }

        if (!ModelState.IsValid)
        {
            await LoadAsync();
            return Page();
        }

        var result = await inventory.AdjustAsync(productId, NewStock, Reason ?? "Stock adjustment");
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Error!);
            await LoadAsync();
            return Page();
        }

        TempData["Message"] = "Stock count corrected.";
        return RedirectToPage(new { ProductId });
    }

    private async Task LoadAsync()
    {
        Products = await db.Products
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync();

        Movements = await db.StockMovements
            .Include(m => m.Product)
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Take(25)
            .ToListAsync();
    }
}
