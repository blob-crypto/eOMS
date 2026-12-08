using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using static OMS.Web.ViewModels.SOOverviewViewModel;

namespace OMS.Web.Controllers;

/// <summary>Open and released sales orders with bulk actions (Release, Re-Open). Uses the Sales Orders module.</summary>
[Route("SOOverview"), Authorize(Policy = "Orders")]
public class SOOverviewController(AppDbContext db, CurrentUserContext cu, InventoryService inventory, ILogger<SOOverviewController> log) : OmsController
{
    private const int MaxMessages = 30;

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? webStore, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new SOOverviewViewModel { Company = cu.CurrentCompany!, Q = q, WebStore = webStore,
            Message = TempData["Message"] as string, Errors = TempData["Errors"] as string[] };
        (vm.Items, vm.Pager, vm.WebStoreOptions) = await SalesOrderList.LoadAsync(db, vm.Company.CompanyId, q, webStore, pageNo, pageSize, ["OPEN", "RELEASED"]);
        return View(vm);
    }

    [HttpPost("Run")]
    public async Task<IActionResult> Run(string? bulkAction, string[] selected, string? companyId)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var userId = cu.User!.Id;
        var orders = selected.Where(s => !string.IsNullOrEmpty(s)).Distinct().OrderBy(s => s).ToList();   // oldest order gets stock first
        string[]? errorList = null;

        // The list was shown for one company; document numbers repeat across companies, so never run it against another.
        if (companyId != cid) errorList = ["The selected company changed. Tick the orders again."];
        else if (!Actions.Contains(bulkAction)) errorList = ["Choose an action."];
        else if (orders.Count == 0) errorList = ["Tick at least one order."];
        else if (bulkAction is not (Release or ReOpen)) errorList = [$"{bulkAction} is not available yet."];
        else
        {
            var (done, verb) = bulkAction == Release ? ("Released", "released") : ("Re-opened", "re-opened");
            var changed = new List<string>();
            var errors = new List<string>();
            foreach (var no in orders)   // each order on its own: a failure leaves the others alone
            {
                try
                {
                    var problems = bulkAction == Release
                        ? await inventory.ReleaseOrderAsync(cid, userId, no)
                        : await inventory.ReopenOrderAsync(cid, userId, no);
                    if (problems.Count == 0) changed.Add(no);
                    else errors.AddRange(problems.Select(p => $"{no} not {verb}, {p}"));
                }
                catch (Exception ex)
                {
                    db.ChangeTracker.Clear();
                    log.LogError(ex, "{Action} of {Company} {DocumentNo} failed", bulkAction, cid, no);
                    errors.Add($"{no} not {verb}: something went wrong. Try again.");
                }
            }
            if (changed.Count > 0) TempData["Message"] = $"{done} {changed.Count} order{(changed.Count == 1 ? "" : "s")}: {string.Join(", ", changed.Take(MaxMessages))}{(changed.Count > MaxMessages ? ", ..." : "")}.";
            if (errors.Count > MaxMessages) errors = [.. errors.Take(MaxMessages), $"... and {errors.Count - MaxMessages} more."];
            if (errors.Count > 0) errorList = [.. errors];
        }
        if (errorList != null) TempData["Errors"] = errorList;
        // Back to the same filter and page (the form posts them in its query string).
        var back = new RouteValueDictionary(Request.Query.ToDictionary(x => x.Key, x => (object?)x.Value.ToString()));
        return RedirectToAction(nameof(Index), back);
    }
}
