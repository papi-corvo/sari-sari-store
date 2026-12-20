using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Products;

public class EditModel(AppDbContext db, StoreClock clock) : PageModel
{
    [BindProperty(SupportsGet = true)] public int? Id { get; set; }

    public Product? Product { get; private set; }
    public List<Category> Categories { get; private set; } = new();
    public bool IsNew => Id is null;

    [BindProperty, Required(ErrorMessage = "Give the product a name."), StringLength(120)]
    public string Name { get; set; } = "";

    [BindProperty] public int? CategoryId { get; set; }

    [BindProperty, Required(ErrorMessage = "Unit is required."), StringLength(16)]
    public string Unit { get; set; } = "pc";

    [BindProperty, Range(0, 1_000_000, ErrorMessage = "Enter a valid cost.")]
    public decimal Cost { get; set; }

    [BindProperty, Range(0.01, 1_000_000, ErrorMessage = "Enter a selling price.")]
    public decimal Price { get; set; }

    [BindProperty, Range(0, 100_000)] public int LowStockLevel { get; set; } = 5;

    [BindProperty, Range(0, 100_000)] public int OpeningStock { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Categories = await db.Categories.OrderBy(c => c.SortOrder).ToListAsync();

        if (Id is not int id)
        {
            return Page();
        }

        Product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (Product is null)
        {
            return NotFound();
        }

        Name = Product.Name;
        CategoryId = Product.CategoryId;
        Unit = Product.Unit;
        Cost = Product.CostCentavos / 100m;
        Price = Product.PriceCentavos / 100m;
        LowStockLevel = Product.LowStockLevel;

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Categories = await db.Categories.OrderBy(c => c.SortOrder).ToListAsync();

        Name = InputText.SingleLine(Name, 120) ?? "";
        Unit = InputText.SingleLine(Unit, 16) ?? "pc";

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (Name.Length == 0)
        {
            ModelState.AddModelError(nameof(Name), "Give the product a name.");
            return Page();
        }

        if (!InputText.IsAllowed(Name, TextKind.ProductName))
        {
            ModelState.AddModelError(nameof(Name), InputText.AllowedError(TextKind.ProductName));
            return Page();
        }

        if (!InputText.IsAllowed(Unit, TextKind.Unit))
        {
            ModelState.AddModelError(nameof(Unit), InputText.AllowedError(TextKind.Unit));
            return Page();
        }

        if (CategoryId is int categoryId && !await db.Categories.AnyAsync(c => c.Id == categoryId))
        {
            ModelState.AddModelError(nameof(CategoryId), "Choose a valid category.");
            return Page();
        }

        var costCentavos = ToCentavos(Cost);
        var priceCentavos = ToCentavos(Price);

        if (Id is int id)
        {
            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product is null)
            {
                return NotFound();
            }

            product.Name = Name;
            product.CategoryId = CategoryId;
            product.Unit = Unit;
            product.CostCentavos = costCentavos;
            product.PriceCentavos = priceCentavos;
            product.LowStockLevel = LowStockLevel;

            await db.SaveChangesAsync();
            TempData["Message"] = $"{product.Name} updated.";
            return RedirectToPage("/Products/Index");
        }

        var created = new Product
        {
            Name = Name,
            CategoryId = CategoryId,
            Unit = Unit,
            CostCentavos = costCentavos,
            PriceCentavos = priceCentavos,
            LowStockLevel = LowStockLevel,
            StockOnHand = OpeningStock,
            IsActive = true,
            CreatedAt = clock.Now
        };

        db.Products.Add(created);
        await db.SaveChangesAsync();

        if (OpeningStock > 0)
        {
            db.StockMovements.Add(new StockMovement
            {
                ProductId = created.Id,
                Type = StockMovementType.StockIn,
                QuantityChange = OpeningStock,
                BalanceAfter = OpeningStock,
                Reference = "Opening stock",
                CreatedAt = clock.Now
            });
            await db.SaveChangesAsync();
        }

        TempData["Message"] = $"{created.Name} added to the shelf.";
        return RedirectToPage("/Products/Index");
    }

    private static long ToCentavos(decimal pesos) => (long)Math.Round(pesos * 100m, MidpointRounding.AwayFromZero);
}
