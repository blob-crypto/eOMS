using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Draft sales orders (offline web stores only): list, view, finalize and delete here; create/edit in <see cref="OrderControllerBase"/>.</summary>
[Route("DraftOrders"), Authorize(Policy = "DraftOrders")]
public class DraftOrdersController(AppDbContext db, CurrentUserContext cu, InventoryService inventory, DraftOrderService draftOrders) : OrderControllerBase(db, cu, inventory)
{
    protected override string ListUrl(string? from) => "/DraftOrders";
    protected override string Noun => "draft sales order";
    protected override bool UsesShipTo => false;
    // Drafts are for offline orders only: marketplace web stores are not offered or accepted.
    protected override bool AllowsWebStore(CompanyWebStore webStore) => webStore.Portal == WebStorePortals.Offline;
    protected override string NumberCode => "DSO";
    protected override string ActionSuffix => "Draft SO";
    protected override SalesHeaderBase NewHeader() => new SalesHeaderDraft();
    protected override SalesLineBase CreateLine() => new SalesLineDraft();
    protected override IEnumerable<SalesLineBase> LinesOf(SalesHeaderBase header) => ((SalesHeaderDraft)header).Lines;

    protected override async Task<SalesHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.SalesHeaderDrafts.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(SalesHeaderBase header, List<SalesLineBase> lines)
    {
        var h = (SalesHeaderDraft)header;
        Db.SalesLineDrafts.RemoveRange(h.Lines);
        Db.SalesLineDrafts.AddRange(lines.Cast<SalesLineDraft>().ToList());
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) =>
        Db.SalesHeaderDrafts.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? webStore, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await Cu.LoadAsync();
        var vm = new DraftOrderIndexViewModel { Company = Cu.CurrentCompany!, Q = q, WebStore = webStore };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        vm.WebStoreOptions = await Db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid && w.Portal == WebStorePortals.Offline).OrderBy(w => w.WebStoreId).ToListAsync();
        var query = Db.SalesHeaderDrafts.AsNoTracking().Where(h => h.CompanyId == cid);
        var sorts = new SortMap<SalesHeaderDraft>("date", true)
            .Add("documentno", h => h.DocumentNo).Add("salesdocumentno", h => h.SalesDocumentNo).Add("date", h => h.OrderDate).Add("documentdate", h => h.DocumentDate)
            .Add("webstore", h => h.WebStoreId).Add("customer", h => h.CustomerName1).Add("carrier", h => h.CarrierName).Add("tracking", h => h.PackageTrackingNo)
            .Add("amount", h => h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m)
            .Add("status", h => h.Status)
            .TieBreak(h => h.DocumentNo);
        vm.Sort = sorts.Resolve(sort, dir);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalDocumentNo!.Contains(q) || h.CustomerName1!.Contains(q));
        if (!string.IsNullOrEmpty(webStore)) query = query.Where(h => h.WebStoreId == webStore);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(h => new DraftOrderIndexViewModel.Row(h.DocumentNo, h.OrderDate, h.WebStoreId, h.ExternalDocumentNo, h.CustomerName1, h.Status, h.SalesDocumentNo,
                h.DocumentDate, h.CarrierName, h.PackageTrackingNo, h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m))
            .ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpPost("Finalize")]
    public async Task<IActionResult> Finalize(string id, string? companyId)
    {
        await Cu.LoadAsync();
        var cid = Cu.CurrentCompany!.CompanyId;
        // The list was shown for one company; never act on another (company switched in a second tab).
        if (companyId != cid) { Flash("The selected company changed. Reload the page and try again.", true); return RedirectToAction(nameof(Index)); }
        var (documentNo, errors) = await draftOrders.FinalizeAsync(cid, Cu.User!.Id, id);
        Flash(documentNo != null ? $"{id} finalized: sales order {documentNo} created." : $"{id} was not finalized. {string.Join(" ", errors)}", documentNo == null);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await Cu.LoadAsync();
        var cid = Cu.CurrentCompany!.CompanyId;
        var h = await Db.SalesHeaderDrafts.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) Flash("Draft sales order not found.", true);
        else if (h.Status != "OPEN") Flash($"Draft '{id}' is {h.Status} and can no longer be deleted.", true);
        else
        {
            Db.SalesHeaderDrafts.Remove(h);
            try { await Db.SaveChangesAsync(); Flash($"Draft sales order '{id}' deleted."); }
            catch (DbUpdateConcurrencyException) { Flash($"Draft '{id}' was changed by someone else and was not deleted.", true); }
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("View/{id}"), ActionName("View")]
    public async Task<IActionResult> Details(string id)
    {
        await Cu.LoadAsync();
        var vm = new DraftOrderDetailsViewModel { Company = Cu.CurrentCompany! };
        var o = await Db.SalesHeaderDrafts.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == vm.Company.CompanyId && h.DocumentNo == id);
        if (o == null) return NotFound();
        vm.Order = o;
        vm.Portal = await Db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == o.WebStoreId).Select(w => w.Portal).FirstOrDefaultAsync();
        return View(vm);
    }
}
