using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using static OMS.Web.ViewModels.SOOverviewViewModel;

namespace OMS.Web.Controllers;

/// <summary>Open and released sales orders with bulk actions (Release, Re-Open) and the Scan page of a released order. Uses the Sales Orders module.</summary>
// Own rights: SOV001 opens the screen (and order View pages); Release, Re-Open and Scan each need their own module.
[Route("SOOverview"), Authorize(Policy = "SOOverview")]
public class SOOverviewController(AppDbContext db, CurrentUserContext cu, InventoryService inventory, ILogger<SOOverviewController> log) : OmsController
{
    private const int MaxMessages = 30;

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? webStore, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new SOOverviewViewModel { Company = cu.CurrentCompany!, Q = q, WebStore = webStore, Sort = SalesOrderList.Sort(sort, dir),
            Message = TempData["Message"] as string, Errors = TempData["Errors"] as string[] };
        (vm.Items, vm.Pager, vm.WebStoreOptions) = await SalesOrderList.LoadAsync(db, vm.Company.CompanyId, q, webStore, pageNo, pageSize, ["OPEN", "RELEASED"], vm.Sort);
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
        else if (!cu.HasModule(bulkAction == Release ? Modules.SOOverviewRelease : Modules.SOOverviewReopen))
            errorList = [$"You do not have the right to {bulkAction} orders."];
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

    // ---- Scan: count the physical items of a RELEASED order by barcode (camera, scanner or typed), then Post.

    private async Task<SOScanViewModel?> LoadScanAsync(string id)
    {
        await cu.LoadAsync();
        var vm = new SOScanViewModel { Company = cu.CurrentCompany! };
        var cid = vm.Company.CompanyId;
        var order = await db.SalesHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        if (order == null) return null;
        vm.Order = order;
        var ids = order.Lines.Select(l => l.ItemId).Distinct().ToList();
        var items = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemId))
            .ToDictionaryAsync(i => i.ItemId, StringComparer.OrdinalIgnoreCase);
        vm.Items = order.Lines.GroupBy(l => l.ItemId, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var item = items.GetValueOrDefault(g.Key);
                var first = g.OrderBy(l => l.DocumentLineNo).First();
                return new SOScanViewModel.ScanItem(item?.ItemId ?? g.Key, item?.Name ?? first.ItemName ?? "", item?.Barcode ?? "",
                    first.BaseUOM ?? item?.UOM ?? "", g.Sum(l => l.BaseQuantity));
            })
            .OrderBy(x => order.Lines.Where(l => string.Equals(l.ItemId, x.ItemId, StringComparison.OrdinalIgnoreCase)).Min(l => l.DocumentLineNo))
            .ToList();
        return vm;
    }

    private IActionResult NotReleased(SalesHeader order)
    {
        TempData["Errors"] = new[] { $"{order.DocumentNo} is {order.Status}; only RELEASED orders can be scanned." };
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Scan/{id}"), Authorize(Policy = "SOOverviewScan")]
    public async Task<IActionResult> Scan(string id)
    {
        var vm = await LoadScanAsync(id);
        if (vm == null) return NotFound();
        return vm.Order.Status != "RELEASED" ? NotReleased(vm.Order) : View(vm);
    }

    [HttpPost("Scan/{id}"), Authorize(Policy = "SOOverviewScan")]
    public async Task<IActionResult> Scan(string id, string? companyId, long version, Dictionary<string, int>? scanned)
    {
        var vm = await LoadScanAsync(id);
        if (vm == null) return NotFound();
        if (vm.Order.Status != "RELEASED") return NotReleased(vm.Order);
        vm.Scanned = scanned ?? new();
        // Document numbers repeat across companies, and the order must still be the one that was scanned against.
        if (companyId != vm.Company.CompanyId) vm.Errors.Add("The selected company changed since the page was opened. Nothing was posted.");
        else if (version != vm.Order.UpdatedOn.Ticks) vm.Errors.Add("The order changed since the page was opened. Nothing was posted; check the counts and post again.");
        else
        {
            try { vm.Errors = await inventory.IssueOrderAsync(vm.Company.CompanyId, cu.User!.Id, id, vm.Scanned); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); vm.Errors.Add("The order was changed by someone else. Nothing was posted; try again."); }
        }
        if (vm.Errors.Count > 0) return View(vm);
        TempData["Message"] = $"{id} posted: reserved stock issued and the order is COMPLETED.";
        return RedirectToAction(nameof(Index));
    }
}
