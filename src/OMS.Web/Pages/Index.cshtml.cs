using OMS.Web.Models;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OMS.Web.Services;

namespace OMS.Web.Pages;

public class IndexModel(CurrentUserContext cu, IDashboardService dashboard) : PageModel
{
    public Company Company { get; private set; } = null!;
    public DashboardData Data { get; private set; } = null!;
    public string Range { get; private set; } = "30d";
    public DateOnly From { get; private set; }
    public DateOnly To { get; private set; }
    public string DataJson { get; private set; } = "{}";

    public async Task<IActionResult> OnGetAsync(string? range, DateOnly? from, DateOnly? to)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        var today = DateOnly.FromDateTime(DateTime.Today);
        Range = range is "today" or "7d" or "30d" or "month" or "custom" ? range : "30d";
        (From, To) = Range switch
        {
            "today" => (today, today),
            "7d" => (today.AddDays(-6), today),
            "month" => (new DateOnly(today.Year, today.Month, 1), today),
            "custom" => (from ?? today.AddDays(-29), to ?? today),
            _ => (today.AddDays(-29), today)
        };
        if (To < From) (From, To) = (To, From);
        if (To.DayNumber - From.DayNumber > 366) From = To.AddDays(-366);

        Data = await dashboard.GetAsync(Company.CompanyId, From, To);
        DataJson = JsonSerializer.Serialize(new
        {
            daily = Data.Daily.Select(d => new { label = d.Date.ToString("d MMM"), sales = d.Sales }),
            channels = Data.ByChannel.Select(c => new { channel = c.Channel, sales = c.Sales })
        }).Replace("<", "\u003c");
        return Page();
    }
}
