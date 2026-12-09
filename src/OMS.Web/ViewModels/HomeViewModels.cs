using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

public class DashboardViewModel
{
    public Company Company { get; set; } = null!;
    public DashboardData Data { get; set; } = null!;
    public string Range { get; set; } = "30d";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public int ActiveItems { get; set; }
    public int InactiveItems { get; set; }
    public string DataJson { get; set; } = "{}";

    /// <summary>The Open orders card is shown (the user may open the sales order View page: ORD001, ORD002 or SOV001).</summary>
    public bool ShowOpenOrders { get; set; }
    /// <summary>All OPEN sales orders of the company.</summary>
    public int OpenOrderCount { get; set; }
    /// <summary>The newest OPEN sales orders (at most <see cref="OpenOrderLimit"/>).</summary>
    public List<OpenOrderRow> OpenOrders { get; set; } = new();
    public const int OpenOrderLimit = 10;
}

public record OpenOrderRow(string DocumentNo, DateTime OrderDate, string ExternalDocumentNo, string WebStoreId, string Customer);

public class ErrorViewModel
{
    public string? RequestId { get; set; }
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
