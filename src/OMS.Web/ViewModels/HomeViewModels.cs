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
}

public class ErrorViewModel
{
    public string? RequestId { get; set; }
    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
