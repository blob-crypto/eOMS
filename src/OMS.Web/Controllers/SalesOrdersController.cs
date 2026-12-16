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
        if (context.RouteData.Values["action"] is "Edit" or "Delete" or "Split" or "Join" or "Import" or "Template" or "Preview" or "Accept")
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
            // An order made from a draft hands the draft back: OPEN again, in the same save as the delete. While other parts of a split order
            // remain, the draft stays finalized and points at one of them instead.
            var draft = await Db.SalesHeaderDrafts.FirstOrDefaultAsync(d => d.CompanyId == cid && d.DocumentNo == h.DraftDocumentNo && d.SalesDocumentNo == h.DocumentNo);
            var sibling = draft == null ? null : await Db.SalesHeaders.Where(x => x.CompanyId == cid && x.DraftDocumentNo == h.DraftDocumentNo && x.DocumentNo != h.DocumentNo)
                .OrderBy(x => x.DocumentNo).Select(x => x.DocumentNo).FirstOrDefaultAsync();
            if (draft != null && sibling != null) { draft.SalesDocumentNo = sibling; draft = null; }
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

    [HttpGet("Split/{id}"), ActionName("Split")]
    public async Task<IActionResult> SplitForm(string id, string? from = null)
    {
        await Cu.LoadAsync();
        var vm = await SplitViewAsync(id, from);
        if (vm == null) return NotFound();
        if (vm.Order.Status != "OPEN") { TempData["Error"] = $"Order {id} is {vm.Order.Status}; only OPEN orders can be split."; return RedirectToAction("View", new { id, from }); }
        return View(vm);
    }

    [HttpPost("Split/{id}"), ActionName("Split")]
    public async Task<IActionResult> SplitPost(string id, Dictionary<int, int?> move, long version, string? companyId, string? from = null)
    {
        await Cu.LoadAsync();
        var cid = Cu.CurrentCompany!.CompanyId;
        if (companyId != cid) { TempData["Error"] = "The selected company changed, so the order was not split."; return LocalRedirect(ListUrl(from)); }
        var quantities = move.ToDictionary(m => m.Key, m => m.Value ?? 0);
        var (kept, created, error) = ModelState.IsValid
            ? await SalesOrderSplit.SplitAsync(Db, cid, Cu.User?.Id ?? "", id, version, quantities)
            : (null, null, "Enter whole numbers only.");
        if (error == null)
        {
            TempData["Message"] = $"Order split: {kept} keeps the rest, {created} is the new order.";
            return RedirectToAction("View", new { id = kept, from });
        }
        Db.ChangeTracker.Clear();
        var vm = await SplitViewAsync(id, from);
        if (vm == null) return NotFound();
        vm.Error = error;
        vm.Move = quantities;
        return View(vm);
    }

    private async Task<SalesOrderSplitViewModel?> SplitViewAsync(string id, string? from)
    {
        var cid = Cu.CurrentCompany!.CompanyId;
        var o = await Db.SalesHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        return o == null ? null : new SalesOrderSplitViewModel
        {
            Company = Cu.CurrentCompany!, Order = o, From = from, NextPart = await SalesOrderSplit.NextPartAsync(Db, cid, o.DocumentNo)
        };
    }

    [HttpGet("Join/{id}"), ActionName("Join")]
    public async Task<IActionResult> JoinForm(string id, string? from = null)
    {
        await Cu.LoadAsync();
        var vm = await JoinViewAsync(id, from);
        if (vm == null) return NotFound();
        if (vm.Order.Status != "OPEN") { TempData["Error"] = $"Order {id} is {vm.Order.Status}; only OPEN orders can be joined."; return RedirectToAction("View", new { id, from }); }
        return View(vm);
    }

    [HttpPost("Join/{id}"), ActionName("Join")]
    public async Task<IActionResult> JoinPost(string id, string? other, long version, string? companyId, string? from = null)
    {
        await Cu.LoadAsync();
        var cid = Cu.CurrentCompany!.CompanyId;
        if (companyId != cid) { TempData["Error"] = "The selected company changed, so the orders were not joined."; return LocalRedirect(ListUrl(from)); }
        // The chosen part is posted as "number|UpdatedOn ticks".
        var chosen = (other ?? "").Split('|');
        var (number, error) = chosen.Length == 2 && long.TryParse(chosen[1], out var otherVersion)
            ? await SalesOrderSplit.JoinAsync(Db, cid, Cu.User?.Id ?? "", id, version, chosen[0], otherVersion)
            : (null, "Choose the order to join.");
        if (error == null)
        {
            TempData["Message"] = number == id ? $"{chosen[0]} joined into {id}." : $"{chosen[0]} joined into {id}. No other parts are left, so the order is {number} again.";
            return RedirectToAction("View", new { id = number, from });
        }
        Db.ChangeTracker.Clear();
        var vm = await JoinViewAsync(id, from);
        if (vm == null) return NotFound();
        vm.Error = error;
        return View(vm);
    }

    private async Task<SalesOrderJoinViewModel?> JoinViewAsync(string id, string? from)
    {
        var cid = Cu.CurrentCompany!.CompanyId;
        var o = await Db.SalesHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        if (o == null) return null;
        var (root, part) = DocumentNumbers.Split(o.DocumentNo);
        return new SalesOrderJoinViewModel
        {
            Company = Cu.CurrentCompany!, Order = o, From = from, Others = await SalesOrderSplit.JoinableAsync(Db, cid, o.DocumentNo),
            // With a single other part, joining it leaves no parts and the suffix goes.
            RevertsTo = part > 0 && await SalesOrderSplit.Family(Db, cid, root).CountAsync(h => h.DocumentNo != o.DocumentNo) == 1 ? root : null
        };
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
        vm.CanJoin = o.Status == "OPEN" && (await SalesOrderSplit.JoinableAsync(Db, vm.Company.CompanyId, o.DocumentNo)).Count > 0;
        return View(vm);
    }
}
