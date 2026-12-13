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
    public string DataJson { get; set; } = "{}";

    /// <summary>All OPEN sales orders of the company.</summary>
    public int OpenOrderCount { get; set; }
    /// <summary>All RELEASED sales orders of the company.</summary>
    public int ProcessingOrderCount { get; set; }
    /// <summary>COMPLETED sales orders of the company posted in the current calendar month.</summary>
    public int CompletedThisMonthCount { get; set; }
}

public class ErrorViewModel
{
    public string? RequestId { get; set; }
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
