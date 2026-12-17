using Microsoft.EntityFrameworkCore;
namespace OMS.Web.Services;

public record DailyOrders(DateOnly Date, int Orders, IReadOnlyDictionary<string, int> ByPortal);
public record ChannelOrders(string Channel, int Orders);
public record DashboardData(IReadOnlyList<DailyOrders> Daily, IReadOnlyList<ChannelOrders> ByChannel);

public interface IDashboardService
{
    Task<DashboardData> GetAsync(string companyId, DateOnly from, DateOnly to);
}

/// <summary>Dashboard figures from the current company's sales orders (all statuses; draft orders are not counted), by order date.
/// Orders by portal counts them by the order's web store Portal (tblCompanyWebStore.Portal):
/// every known portal the company has web stores in is listed (in <see cref="Models.WebStorePortals.All"/> order, zero when it has no orders), then any other portal value found.</summary>
public class SalesDashboardService(Data.AppDbContext db) : IDashboardService
{
    public const string NoPortal = "(no portal)";

    private static string PortalName(string? portal) => string.IsNullOrWhiteSpace(portal) ? NoPortal : portal.Trim().ToUpperInvariant();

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
        var byDayPortal = orders.GroupBy(o => DateOnly.FromDateTime(o.OrderDate)).ToDictionary(g => g.Key,
            g => (IReadOnlyDictionary<string, int>)g.GroupBy(o => PortalName(o.Portal)).ToDictionary(p => p.Key, p => p.Count()));
        var days = Enumerable.Range(0, to.DayNumber - from.DayNumber + 1).Select(i => from.AddDays(i))
            .Select(d => new DailyOrders(d, byDay.GetValueOrDefault(d), byDayPortal.GetValueOrDefault(d) ?? new Dictionary<string, int>())).ToList();

        var byPortal = orders.GroupBy(o => PortalName(o.Portal))
            .ToDictionary(g => g.Key, g => new ChannelOrders(g.Key, g.Count()));
        var owned = (await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == companyId).Select(w => w.Portal).ToListAsync())
            .Select(PortalName).ToHashSet();
        var channels = Models.WebStorePortals.All.Where(p => owned.Contains(p) || byPortal.ContainsKey(p)).Select(p => byPortal.GetValueOrDefault(p) ?? new ChannelOrders(p, 0))
            .Concat(byPortal.Values.Where(c => !Models.WebStorePortals.All.Contains(c.Channel)).OrderBy(c => c.Channel)).ToList();

        return new DashboardData(days, channels);
    }
}
