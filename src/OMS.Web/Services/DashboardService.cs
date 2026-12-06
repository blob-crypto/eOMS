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
