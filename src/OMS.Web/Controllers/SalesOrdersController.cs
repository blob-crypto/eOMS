using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Sales orders: list, view and delete here; create/edit in <see cref="OrderControllerBase"/>.
/// List needs ORD001 or the view-only ORD002 (policy OrdersView); View also opens with SO Overview (SOV001, policy SalesOrderView);
/// New, Edit and Delete need ORD001. SO Admin (SOA001, <see cref="SOAdminController"/>) can do all of these too.</summary>
[Route("SalesOrders"), Authorize(Policy = "SalesOrderView")]
public class SalesOrdersController(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OrderControllerBase(db, cu, inventory)
{
    /// <summary>Edit (GET and POST, from the shared base class), Delete and the Excel import change orders: view-only users are refused.</summary>
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.RouteData.Values["action"] is "Edit" or "Delete" or "Import" or "Template" or "Preview" or "Accept")
        {
            await Cu.LoadAsync();
            if (!Cu.HasModule(Modules.Orders) && !Cu.HasModule(Modules.SOAdmin)) { context.Result = Forbid(); return; }
        }
        await next();
    }

    protected override string ListUrl(string? from) => from == "overview" ? "/SOOverview" : from == "admin" ? "/SOAdmin" : "/SalesOrders";
    protected override string Noun => "sales order";
    protected override string NumberCode => "SO";
    protected override string ActionSuffix => "SO";
    protected override SalesHeaderBase NewHeader() => new SalesHeader();
    protected override SalesLineBase CreateLine() => new SalesLine();
    protected override IEnumerable<SalesLineBase> LinesOf(SalesHeaderBase header) => ((SalesHeader)header).Lines;

    protected override async Task<SalesHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.SalesHeaders.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(SalesHeaderBase header, List<SalesLineBase> lines)
    {
        var h = (SalesHeader)header;
        Db.SalesLines.RemoveRange(h.Lines);
        Db.SalesLines.AddRange(lines.Cast<SalesLine>().ToList());
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) => DocumentNumbers.LastSalesOrderAsync(Db, companyId, prefix);

    [HttpGet(""), HttpGet("Index", Order = 1), Authorize(Policy = "OrdersView")]
    public async Task<IActionResult> Index(string? q, string? webStore, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await Cu.LoadAsync();
        var vm = new SalesOrderIndexViewModel { Company = Cu.CurrentCompany!, Q = q, WebStore = webStore, Sort = SalesOrderList.Sort(sort, dir) };
        (vm.Message, vm.IsError) = TakeFlash();
        (vm.Items, vm.Pager, vm.WebStoreOptions) = await SalesOrderList.LoadAsync(Db, vm.Company.CompanyId, q, webStore, pageNo, pageSize, sort: vm.Sort);
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id, string? from = null)
    {
        await Cu.LoadAsync();
        var cid = Cu.CurrentCompany!.CompanyId;
        var h = await Db.SalesHeaders.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) Flash("Sales order not found.", true);
        else if (h.Status != "OPEN") Flash($"Order '{id}' is {h.Status} and can no longer be deleted.", true);
        else
        {
            // An order made from a draft hands the draft back: OPEN again, in the same save as the delete.
            var draft = await Db.SalesHeaderDrafts.FirstOrDefaultAsync(d => d.CompanyId == cid && d.DocumentNo == h.DraftDocumentNo && d.SalesDocumentNo == h.DocumentNo);
            if (draft != null)
            {
                draft.Status = "OPEN"; draft.SalesDocumentNo = ""; draft.ActionTaken = "Delete SO";
                draft.UpdatedOn = DateTime.UtcNow; draft.UpdatedBy = Cu.User?.Id ?? "";
            }
            Db.SalesHeaders.Remove(h);
            try { await Db.SaveChangesAsync(); Flash($"Sales order '{id}' deleted." + (draft == null ? "" : $" Draft {draft.DocumentNo} is OPEN again.")); }
            catch (DbUpdateConcurrencyException) { Flash($"Order '{id}' was changed by someone else and was not deleted.", true); }
        }
        if (from == "overview" && TempData["IsError"] is true) { TempData["Errors"] = new[] { TempData["Message"] as string ?? "" }; TempData.Remove("Message"); }
        return LocalRedirect(ListUrl(from));
    }

    [HttpGet("View/{id}"), ActionName("View")]
    public async Task<IActionResult> Details(string id)
    {
        await Cu.LoadAsync();
        var vm = new SalesOrderDetailsViewModel { Company = Cu.CurrentCompany! };
        var o = await Db.SalesHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == vm.Company.CompanyId && h.DocumentNo == id);
        if (o == null) return NotFound();
        vm.Order = o;
        vm.Portal = await Db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == o.WebStoreId).Select(w => w.Portal).FirstOrDefaultAsync();
        return View(vm);
    }
}
