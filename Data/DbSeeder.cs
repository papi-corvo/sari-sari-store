using SariSariStore.Models;

namespace SariSariStore.Data;

/// <summary>
/// First-run starter data: common sari-sari categories and products so the till is
/// usable immediately. Only runs when the catalogue is empty.
/// </summary>
public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        var now = DateTime.Now;

        if (!db.Settings.Any())
        {
            db.Settings.AddRange(
                new Setting { Key = "StoreName", Value = "Sari-Sari Store" },
                new Setting { Key = "OwnerPin", Value = "" });
            db.SaveChanges();
        }

        if (!db.Products.Any())
        {
            var categoryNames = new (string Name, int Order)[]
            {
                ("Beverages", 1),
                ("Snacks", 2),
                ("Canned Goods", 3),
                ("Noodles & Pasta", 4),
                ("Household", 5),
                ("Personal Care", 6),
                ("Frozen & Meat", 7),
                ("Rice & Staples", 8),
                ("Others", 99)
            };

            var categories = categoryNames
                .Select(c => new Category { Name = c.Name, SortOrder = c.Order })
                .ToList();
            db.Categories.AddRange(categories);
            db.SaveChanges();

            var byName = categories.ToDictionary(c => c.Name, c => c.Id);

            // (name, category, unit, cost ₱, price ₱, opening stock, low-stock level)
            var items = new (string Name, string Cat, string Unit, decimal Cost, decimal Price, int Stock, int Low)[]
            {
                ("Coke Mismo 300ml", "Beverages", "bottle", 18.00m, 22.00m, 24, 6),
                ("Royal Mismo 300ml", "Beverages", "bottle", 18.00m, 22.00m, 18, 6),
                ("Sprite Mismo 300ml", "Beverages", "bottle", 18.00m, 22.00m, 12, 6),
                ("C2 Green Tea 230ml", "Beverages", "bottle", 14.00m, 18.00m, 15, 5),
                ("Kopiko 3-in-1 Sachet", "Beverages", "sachet", 6.50m, 8.00m, 60, 15),
                ("Nescafe Original Sachet", "Beverages", "sachet", 8.00m, 10.00m, 48, 12),
                ("Bear Brand 33g", "Beverages", "sachet", 9.50m, 12.00m, 30, 10),
                ("Yakult 80ml", "Beverages", "bottle", 9.50m, 12.00m, 20, 6),

                ("Piattos 40g", "Snacks", "pack", 16.00m, 20.00m, 20, 6),
                ("Nova Multigrain 40g", "Snacks", "pack", 16.00m, 20.00m, 16, 6),
                ("Chippy 27g", "Snacks", "pack", 14.00m, 18.00m, 18, 6),
                ("Boy Bawang 40g", "Snacks", "pack", 12.00m, 15.00m, 14, 6),
                ("Skyflakes 2s", "Snacks", "pack", 8.00m, 10.00m, 30, 10),
                ("Rebisco Crackers 3s", "Snacks", "pack", 6.50m, 8.00m, 25, 10),

                ("555 Sardines 155g", "Canned Goods", "can", 23.00m, 28.00m, 24, 8),
                ("Argentina Corned Beef 150g", "Canned Goods", "can", 38.00m, 45.00m, 12, 5),
                ("Century Tuna Flakes 155g", "Canned Goods", "can", 36.00m, 42.00m, 10, 4),
                ("Ligo Sardines 155g", "Canned Goods", "can", 22.00m, 26.00m, 20, 6),

                ("Lucky Me Pancit Canton", "Noodles & Pasta", "pack", 14.00m, 17.00m, 40, 12),
                ("Lucky Me Beef Mami", "Noodles & Pasta", "pack", 10.00m, 12.00m, 36, 12),
                ("Payless Xtra Big", "Noodles & Pasta", "pack", 17.00m, 20.00m, 18, 6),

                ("Tide Bar 130g", "Household", "pc", 18.00m, 22.00m, 16, 5),
                ("Joy Dishwashing 45ml", "Household", "pc", 10.00m, 12.00m, 14, 5),
                ("Downy Sachet", "Household", "sachet", 6.50m, 8.00m, 40, 12),
                ("Zonrox Bleach 250ml", "Household", "bottle", 23.00m, 28.00m, 10, 4),
                ("Candle", "Household", "pc", 8.00m, 10.00m, 20, 6),
                ("Matches", "Household", "box", 2.00m, 3.00m, 25, 8),

                ("Safeguard Soap 60g", "Personal Care", "pc", 29.00m, 35.00m, 12, 4),
                ("Palmolive Shampoo Sachet", "Personal Care", "sachet", 6.50m, 8.00m, 45, 12),
                ("Colgate 25g", "Personal Care", "pc", 18.00m, 22.00m, 10, 4),
                ("Biogesic 2s", "Personal Care", "pack", 9.50m, 12.00m, 20, 8),
                ("Neozep 2s", "Personal Care", "pack", 9.50m, 12.00m, 20, 8),

                ("Hotdog Tender Juicy", "Frozen & Meat", "pc", 12.00m, 15.00m, 24, 8),
                ("Ice Candy", "Frozen & Meat", "pc", 3.50m, 5.00m, 30, 10),
                ("Ice (per bag)", "Frozen & Meat", "bag", 7.00m, 10.00m, 10, 4),

                ("Rice (per kilo)", "Rice & Staples", "kilo", 46.00m, 55.00m, 40, 10),
                ("Cooking Oil 200ml", "Rice & Staples", "pc", 24.00m, 30.00m, 12, 4),
                ("Sugar 1/4 kilo", "Rice & Staples", "pack", 18.00m, 22.00m, 15, 5),
                ("Salt 250g", "Rice & Staples", "pack", 9.00m, 12.00m, 15, 5),
                ("Egg (per pc)", "Rice & Staples", "pc", 6.50m, 8.00m, 60, 15)
            };

            db.Products.AddRange(items.Select(i => new Product
            {
                Name = i.Name,
                CategoryId = byName[i.Cat],
                Unit = i.Unit,
                CostCentavos = ToCentavos(i.Cost),
                PriceCentavos = ToCentavos(i.Price),
                StockOnHand = i.Stock,
                LowStockLevel = i.Low,
                IsActive = true,
                CreatedAt = now
            }));
            db.SaveChanges();

            // Opening balances are recorded as stock-in movements so the ledger reconciles.
            var movements = db.Products
                .Select(p => new StockMovement
                {
                    ProductId = p.Id,
                    Type = StockMovementType.StockIn,
                    QuantityChange = p.StockOnHand,
                    BalanceAfter = p.StockOnHand,
                    Reference = "Opening stock",
                    CreatedAt = now
                })
                .ToList();
            db.StockMovements.AddRange(movements);
            db.SaveChanges();
        }

        if (!db.Customers.Any())
        {
            db.Customers.AddRange(
                new Customer { Name = "Mang Tonyo", Note = "Neighbor, pays on Saturday", CreatedAt = now },
                new Customer { Name = "Aling Rosa", Note = "Sari-sari at the corner", CreatedAt = now },
                new Customer { Name = "Kuya Jomar", Note = "Tricycle driver", CreatedAt = now });
            db.SaveChanges();
        }
    }

    private static long ToCentavos(decimal pesos) => (long)Math.Round(pesos * 100m, MidpointRounding.AwayFromZero);
}
