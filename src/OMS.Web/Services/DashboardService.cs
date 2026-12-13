using Microsoft.EntityFrameworkCore;
namespace OMS.Web.Services;

public record DailyOrders(DateOnly Date, int Orders);
public record ChannelOrders(string Channel, int Orders);
public record DashboardData(IReadOnlyList<DailyOrders> Daily, IReadOnlyList<ChannelOrders> ByChannel);

public interface IDashboardService
{
    Task<DashboardData> GetAsync(string companyId, DateOnly from, DateOnly to);
}

/// <summary>Dashboard figures from the current company's sales orders (all statuses; draft orders are not counted), by order date.
/// Orders by channel counts them by the order's web store Portal (tblCompanyWebStore.Portal):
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
                Portal = db.CompanyWebStores.Where(w => w.WebStoreId == h.WebStoreId).Select(w => w.Portal).FirstOrDefault()
            }).ToListAsync();

        // Every day of the range, zero when it has no orders.
        var byDay = orders.GroupBy(o => DateOnly.FromDateTime(o.OrderDate)).ToDictionary(g => g.Key, g => g.Count());
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => from.AddDays(i))
            .Select(d => new DailyOrders(d, byDay.GetValueOrDefault(d))).ToList();

        var byPortal = orders.GroupBy(o => string.IsNullOrWhiteSpace(o.Portal) ? NoPortal : o.Portal.Trim().ToUpperInvariant())
            .ToDictionary(g => g.Key, g => new ChannelOrders(g.Key, g.Count()));
        var channels = Models.WebStorePortals.All.Select(p => byPortal.GetValueOrDefault(p) ?? new ChannelOrders(p, 0))
            .Concat(byPortal.Values.Where(c => !Models.WebStorePortals.All.Contains(c.Channel)).OrderBy(c => c.Channel)).ToList();

        return new DashboardData(days, channels);
    }
}
