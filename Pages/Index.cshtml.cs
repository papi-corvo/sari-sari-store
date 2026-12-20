using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages;

public record TopProduct(string Name, int Quantity, long TotalCentavos);

public class IndexModel(AppDbContext db, StoreClock clock) : PageModel
{
    public long TodaySales { get; set; }
    public int TodayCount { get; set; }
    public long TodayProfit { get; set; }
    public long Outstanding { get; set; }
    public int ProductCount { get; set; }
    public int LowStockCount { get; set; }
    public long CashToday { get; set; }
    public long CreditToday { get; set; }
    public long KupitToday { get; set; }
    public int KupitCountToday { get; set; }

    public List<Sale> RecentSales { get; set; } = new();
    public List<Product> LowStock { get; set; } = new();
    public List<TopProduct> TopProducts { get; set; } = new();

    public async Task OnGetAsync()
    {
        var today = clock.Today;
        var tomorrow = today.AddDays(1);

        // Kupit is household take-home: the stock is real, the money is not. It stays out
        // of sales/profit so the day's takings still mean what they say.
        var todaySales = db.Sales.Where(s => s.SoldAt >= today && s.SoldAt < tomorrow);
        var todayPaid = todaySales.Where(s => s.Method != PaymentMethod.Kupit);

        TodayCount = await todayPaid.CountAsync();
        TodaySales = await todayPaid.SumAsync(s => (long?)s.TotalCentavos) ?? 0;
        TodayProfit = await todayPaid.SumAsync(s => (long?)(s.TotalCentavos - s.CostCentavos)) ?? 0;
        CreditToday = await todayPaid.Where(s => s.Method == PaymentMethod.Utang).SumAsync(s => (long?)s.TotalCentavos) ?? 0;
        CashToday = TodaySales - CreditToday;

        var todayKupit = todaySales.Where(s => s.Method == PaymentMethod.Kupit);
        KupitToday = await todayKupit.SumAsync(s => (long?)s.TotalCentavos) ?? 0;
        KupitCountToday = await todayKupit.CountAsync();

        Outstanding = await db.Customers.SumAsync(c => (long?)c.BalanceCentavos) ?? 0;
        ProductCount = await db.Products.CountAsync(p => p.IsActive);
        LowStockCount = await db.Products.CountAsync(p => p.IsActive && p.StockOnHand <= p.LowStockLevel);

        RecentSales = await db.Sales
            .Include(s => s.Customer)
            .OrderByDescending(s => s.SoldAt)
            .ThenByDescending(s => s.Id)
            .Take(6)
            .ToListAsync();

        LowStock = await db.Products
            .Where(p => p.IsActive && p.StockOnHand <= p.LowStockLevel)
            .OrderBy(p => p.StockOnHand)
            .Take(6)
            .ToListAsync();

        // SQLite cannot translate SUM(price * quantity), so the last week of lines is
        // fetched and grouped in memory. A week of sari-sari lines is tiny.
        var weekStart = today.AddDays(-6);
        var weekLines = await db.SaleItems
            .Where(i => i.Sale!.SoldAt >= weekStart && i.Sale.Method != PaymentMethod.Kupit)
            .Select(i => new { i.ProductName, i.Quantity, i.UnitPriceCentavos })
            .ToListAsync();

        TopProducts = weekLines
            .GroupBy(i => i.ProductName)
            .Select(g => new TopProduct(
                g.Key,
                g.Sum(i => i.Quantity),
                g.Sum(i => i.UnitPriceCentavos * i.Quantity)))
            .OrderByDescending(t => t.Quantity)
            .Take(5)
            .ToList();
    }
}
