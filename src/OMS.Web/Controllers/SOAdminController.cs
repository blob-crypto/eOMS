using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>SO Admin (SOA001): the Sales Orders list (same view and query) plus "Undo" on COMPLETED orders. New, View, Edit, Delete and
/// Import are those of <see cref="SalesOrdersController"/>, which accepts SOA001 too; from=admin brings the user back here.</summary>
[Route("SOAdmin"), Authorize(Policy = "SOAdmin")]
public class SOAdminController(AppDbContext db, CurrentUserContext cu, InventoryService inventory, ILogger<SOAdminController> log) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? webStore, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new SalesOrderIndexViewModel { Company = cu.CurrentCompany!, Q = q, WebStore = webStore, Sort = SalesOrderList.Sort(sort, dir), IsAdmin = true };
        (vm.Message, vm.IsError) = TakeFlash();
        (vm.Items, vm.Pager, vm.WebStoreOptions) = await SalesOrderList.LoadAsync(db, vm.Company.CompanyId, q, webStore, pageNo, pageSize, sort: vm.Sort);
        return View("~/Views/SalesOrders/Index.cshtml", vm);
    }

    [HttpPost("Undo")]
    public async Task<IActionResult> Undo(string id, string? companyId)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        // Document numbers repeat across companies: never act on another company than the list was shown for.
        if (companyId != cid) Flash("The selected company changed. Nothing was undone.", true);
        else
        {
            try
            {
                var errors = await inventory.UndoIssueAsync(cid, cu.User!.Id, id);
                if (errors.Count == 0) Flash($"{id} is RELEASED again; its issued stock is back in reserved.");
                else Flash(string.Join(" ", errors), true);
            }
            catch (Exception ex)
            {
                db.ChangeTracker.Clear();
                log.LogError(ex, "Undo of {Company} {DocumentNo} failed", cid, id);
                Flash($"{id} was not undone: something went wrong. Try again.", true);
            }
        }
        // Back to the same filter and page (the form posts them in its query string).
        return RedirectToAction(nameof(Index), new RouteValueDictionary(Request.Query.ToDictionary(x => x.Key, x => (object?)x.Value.ToString())));
    }
}
