using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SariSariStore.Data;
using SariSariStore.Models;
using SariSariStore.Services;

namespace SariSariStore.Pages.Sales;

public class IndexModel(AppDbContext db, StoreClock clock) : PageModel
{
    [BindProperty(SupportsGet = true)] public DateTime? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateTime? To { get; set; }

    public List<Sale> Sales { get; private set; } = new();
    public long RangeTotal { get; private set; }
    public long RangeProfit { get; private set; }
    public long RangeCredit { get; private set; }
    public long RangeKupit { get; private set; }
    public int KupitCount { get; private set; }
    public int Count { get; private set; }
    public DateTime Start { get; private set; }
    public DateTime End { get; private set; }

    public async Task OnGetAsync()
    {
        Start = (From ?? clock.Today).Date;
        End = (To ?? clock.Today).Date;
        if (End < Start)
        {
            (Start, End) = (End, Start);
        }

        var endExclusive = End.AddDays(1);

        Sales = await db.Sales
            .Include(s => s.Customer)
            .Include(s => s.Items)
            .Where(s => s.SoldAt >= Start && s.SoldAt < endExclusive)
            .OrderByDescending(s => s.SoldAt)
            .ThenByDescending(s => s.Id)
            .ToListAsync();

        // Kupit rows stay in the list so the stock trail is visible, but they are not
        // sales: money totals only count cash + utang.
        var paidSales = Sales.Where(s => !s.IsKupit).ToList();

        Count = paidSales.Count;
        RangeTotal = paidSales.Sum(s => s.TotalCentavos);
        RangeProfit = paidSales.Sum(s => s.ProfitCentavos);
        RangeCredit = paidSales.Where(s => s.IsCredit).Sum(s => s.TotalCentavos);
        RangeKupit = Sales.Where(s => s.IsKupit).Sum(s => s.TotalCentavos);
        KupitCount = Sales.Count(s => s.IsKupit);
    }
}
