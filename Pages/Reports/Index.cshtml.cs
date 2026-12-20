using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Reports;

public record DayRow(DateTime Day, int Count, long Total, long Profit, long Credit);
public record ReportProduct(string Name, int Quantity, long Revenue, long Profit);

public class IndexModel(AppDbContext db, StoreClock clock) : PageModel
{
    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }

    public DateTime Start { get; private set; }
    public DateTime End { get; private set; }

    public long Total { get; private set; }
    public long Profit { get; private set; }
    public long Credit { get; private set; }
    public long Kupit { get; private set; }
    public int KupitCount { get; private set; }
    public int Count { get; private set; }
    public long AverageSale => Count == 0 ? 0 : Total / Count;

    public List<DayRow> Days { get; private set; } = new();
    public List<ReportProduct> Products { get; private set; } = new();

    public async Task OnGetAsync()
    {
        End = (To ?? clock.Today).Date;
        Start = (From ?? new DateTime(End.Year, End.Month, 1)).Date;
        if (Start > End)
        {
            (Start, End) = (End, Start);
        }

        var endExclusive = End.AddDays(1);

        var sales = await db.Sales
            .Where(s => s.SoldAt >= Start && s.SoldAt < endExclusive)
            .Select(s => new { s.SoldAt, s.TotalCentavos, s.CostCentavos, s.Method })
            .ToListAsync();

        // Kupit is household take-home, not revenue — reported separately.
        Kupit = sales.Where(s => s.Method == PaymentMethod.Kupit).Sum(s => s.TotalCentavos);
        KupitCount = sales.Count(s => s.Method == PaymentMethod.Kupit);

        var paidSales = sales.Where(s => s.Method != PaymentMethod.Kupit).ToList();

        Count = paidSales.Count;
        Total = paidSales.Sum(s => s.TotalCentavos);
        Profit = paidSales.Sum(s => s.TotalCentavos - s.CostCentavos);
        Credit = paidSales.Where(s => s.Method == PaymentMethod.Utang).Sum(s => s.TotalCentavos);

        Days = paidSales
            .GroupBy(s => s.SoldAt.Date)
            .OrderByDescending(g => g.Key)
            .Select(g => new DayRow(
                g.Key,
                g.Count(),
                g.Sum(s => s.TotalCentavos),
                g.Sum(s => s.TotalCentavos - s.CostCentavos),
                g.Where(s => s.Method == PaymentMethod.Utang).Sum(s => s.TotalCentavos)))
            .ToList();

        // SQLite cannot translate SUM(price * quantity); group in memory instead.
        var lines = await db.SaleItems
            .Where(i => i.Sale!.SoldAt >= Start && i.Sale.SoldAt < endExclusive
                && i.Sale.Method != PaymentMethod.Kupit)
            .Select(i => new { i.ProductName, i.Quantity, i.UnitPriceCentavos, i.UnitCostCentavos })
            .ToListAsync();

        Products = lines
            .GroupBy(i => i.ProductName)
            .Select(g => new ReportProduct(
                g.Key,
                g.Sum(i => i.Quantity),
                g.Sum(i => i.UnitPriceCentavos * i.Quantity),
                g.Sum(i => (i.UnitPriceCentavos - i.UnitCostCentavos) * i.Quantity)))
            .OrderByDescending(p => p.Revenue)
            .Take(12)
            .ToList();
    }
}
