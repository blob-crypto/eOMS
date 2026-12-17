using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Dashboard, company switcher and error page.</summary>
public class HomeController(CurrentUserContext cu, IDashboardService dashboard, AppDbContext db) : OmsController
{
    [HttpGet("/"), HttpGet("/Index")]
    [Authorize(Policy = "Dashboard")]
    public async Task<IActionResult> Index(string? range, DateOnly? from, DateOnly? to)
    {
        await cu.LoadAsync();
        var vm = new DashboardViewModel { Company = cu.CurrentCompany! };
        var today = DateOnly.FromDateTime(DateTime.Today);
        vm.Range = range is "today" or "7d" or "30d" or "month" or "custom" ? range : "month";
        (vm.From, vm.To) = vm.Range switch
        {
            "today" => (today, today),
            "7d" => (today.AddDays(-6), today),
            "30d" => (today.AddDays(-29), today),
            "custom" => (from ?? today.AddDays(-29), to ?? today),
            _ => (new DateOnly(today.Year, today.Month, 1), today)
        };
        if (vm.To < vm.From) (vm.From, vm.To) = (vm.To, vm.From);
        if (vm.To.DayNumber - vm.From.DayNumber > 366) vm.From = vm.To.AddDays(-366);

        // The three order counts are as of now: the date range does not apply to them.
        var orders = db.SalesHeaders.AsNoTracking().Where(h => h.CompanyId == vm.Company.CompanyId);
        var open = orders.Where(h => h.Status == "OPEN");
        vm.OpenOrderCount = await open.CountAsync();
        vm.ProcessingOrderCount = await orders.CountAsync(h => h.Status == "RELEASED");
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1);
        vm.CompletedThisMonthCount = await orders.CountAsync(h => h.Status == "COMPLETED" && h.PostingDate >= monthStart && h.PostingDate < monthEnd);

        vm.Data = await dashboard.GetAsync(vm.Company.CompanyId, vm.From, vm.To);
        vm.DataJson = JsonSerializer.Serialize(new
        {
            daily = vm.Data.Daily.Select(d => new { label = d.Date.ToString("d MMM"), orders = d.Orders, by = d.ByPortal }),
            channels = vm.Data.ByChannel.Select(c => new { channel = c.Channel, orders = c.Orders })
        }).Replace("<", "<");
        return View(vm);
    }

    [HttpGet("/SwitchCompany")]
    public IActionResult SwitchCompany() => RedirectToAction(nameof(Index));

    [HttpPost("/SwitchCompany")]
    public async Task<IActionResult> SwitchCompany(string companyId, string? returnUrl)
    {
        await cu.SwitchCompanyAsync(companyId);   // validates access server-side
        // Admin edit pages are record-specific; return to their list instead.
        if (returnUrl != null && returnUrl.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase)) returnUrl = "/";
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }

    [Route("/Error")]
    [AllowAnonymous, IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
