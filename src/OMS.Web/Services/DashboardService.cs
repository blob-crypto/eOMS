using Microsoft.EntityFrameworkCore;
namespace OMS.Web.Services;

public record DailySales(DateOnly Date, decimal Sales, int Orders);
public record ChannelSales(string Channel, decimal Sales, int Orders);
public record DashboardData(decimal TotalSales, int OrderCount, IReadOnlyList<DailySales> Daily, IReadOnlyList<ChannelSales> ByChannel)
{
    public decimal AvgOrderValue => OrderCount == 0 ? 0 : TotalSales / OrderCount;
}

public interface IDashboardService
{
    Task<DashboardData> GetAsync(string companyId, DateOnly from, DateOnly to);
}

/// <summary>MVP placeholder: returns zeros with the correct shape. Replace with real order queries once the Orders module exists.</summary>
public class PlaceholderDashboardService : IDashboardService
{
    public static readonly string[] Channels = ["Manual", "Lazada", "Shopee", "Shopify"];

    public Task<DashboardData> GetAsync(string companyId, DateOnly from, DateOnly to)
    {
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(i => new DailySales(from.AddDays(i), 0, 0)).ToList();
        var channels = Channels.Select(c => new ChannelSales(c, 0, 0)).ToList();
        return Task.FromResult(new DashboardData(0, 0, days, channels));
    }
}

/// <summary>Dashboard figures from the current company's sales orders (all statuses; draft orders are not counted), by order date.
/// Amounts are the sum of the lines' TotalPrice. Sales by channel groups by the order's web store Portal (tblCompanyWebStore.Portal):
/// every known portal is listed (in <see cref="Models.WebStorePortals.All"/> order, zero when it has no orders), then any other portal value found.</summary>
public class SalesDashboardService(Data.AppDbContext db) : IDashboardService
{
    public const string NoPortal = "(no portal)";

    public async Task<DashboardData> GetAsync(string companyId, DateOnly from, DateOnly to)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var orders = await db.SalesHeaders.AsNoTracking()
            .Where(h => h.CompanyId == companyId && h.OrderDate >= start && h.OrderDate < end)
            .Select(h => new
            {
                h.OrderDate,
                Portal = db.CompanyWebStores.Where(w => w.WebStoreId == h.WebStoreId).Select(w => w.Portal).FirstOrDefault(),
                Sales = db.SalesLines.Where(l => l.CompanyId == h.CompanyId && l.DocumentNo == h.DocumentNo).Sum(l => (decimal?)l.TotalPrice) ?? 0
            }).ToListAsync();

        var byDay = orders.GroupBy(o => DateOnly.FromDateTime(o.OrderDate)).ToDictionary(g => g.Key, g => (Sales: g.Sum(o => o.Sales), Orders: g.Count()));
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => from.AddDays(i))
            .Select(d => byDay.TryGetValue(d, out var v) ? new DailySales(d, v.Sales, v.Orders) : new DailySales(d, 0, 0)).ToList();

        var byPortal = orders.GroupBy(o => string.IsNullOrWhiteSpace(o.Portal) ? NoPortal : o.Portal.Trim().ToUpperInvariant())
            .ToDictionary(g => g.Key, g => new ChannelSales(g.Key, g.Sum(o => o.Sales), g.Count()));
        var channels = Models.WebStorePortals.All.Select(p => byPortal.GetValueOrDefault(p) ?? new ChannelSales(p, 0, 0))
            .Concat(byPortal.Values.Where(c => !Models.WebStorePortals.All.Contains(c.Channel)).OrderBy(c => c.Channel)).ToList();

        return new DashboardData(orders.Sum(o => o.Sales), orders.Count, days, channels);
    }
}
