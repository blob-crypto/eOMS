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
        vm.Range = range is "today" or "7d" or "30d" or "month" or "custom" ? range : "30d";
        (vm.From, vm.To) = vm.Range switch
        {
            "today" => (today, today),
            "7d" => (today.AddDays(-6), today),
            "month" => (new DateOnly(today.Year, today.Month, 1), today),
            "custom" => (from ?? today.AddDays(-29), to ?? today),
            _ => (today.AddDays(-29), today)
        };
        if (vm.To < vm.From) (vm.From, vm.To) = (vm.To, vm.From);
        if (vm.To.DayNumber - vm.From.DayNumber > 366) vm.From = vm.To.AddDays(-366);

        var counts = await db.Items.AsNoTracking().Where(i => i.CompanyId == vm.Company.CompanyId)
            .GroupBy(i => i.IsActive).Select(g => new { Active = g.Key, N = g.Count() }).ToListAsync();
        vm.ActiveItems = counts.Where(c => c.Active).Sum(c => c.N);
        vm.InactiveItems = counts.Where(c => !c.Active).Sum(c => c.N);

        // Open orders card: only for users who can open the sales order View page (its policy SalesOrderView).
        vm.ShowOpenOrders = cu.HasModule(Modules.Orders) || cu.HasModule(Modules.OrdersView) || cu.HasModule(Modules.SOOverview) || cu.HasModule(Modules.SOAdmin);
        if (vm.ShowOpenOrders)
        {
            var open = db.SalesHeaders.AsNoTracking().Where(h => h.CompanyId == vm.Company.CompanyId && h.Status == "OPEN");
            vm.OpenOrderCount = await open.CountAsync();
            vm.OpenOrders = await open.OrderByDescending(h => h.OrderDate).ThenByDescending(h => h.DocumentNo).Take(DashboardViewModel.OpenOrderLimit)
                .Select(h => new OpenOrderRow(h.DocumentNo, h.OrderDate, h.ExternalDocumentNo ?? "", h.WebStoreId, h.CustomerName1 ?? ""))
                .ToListAsync();
        }

        vm.Data = await dashboard.GetAsync(vm.Company.CompanyId, vm.From, vm.To);
        vm.DataJson = JsonSerializer.Serialize(new
        {
            daily = vm.Data.Daily.Select(d => new { label = d.Date.ToString("d MMM"), sales = d.Sales }),
            channels = vm.Data.ByChannel.Select(c => new { channel = c.Channel, sales = c.Sales }),
            items = new { active = vm.ActiveItems, inactive = vm.InactiveItems }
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
