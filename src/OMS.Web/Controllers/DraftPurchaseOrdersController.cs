using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Draft purchase orders: list, view, finalize and delete here; create/edit in <see cref="PurchaseControllerBase"/>.</summary>
[Route("DraftPurchaseOrders"), Authorize(Policy = "DraftPurchaseOrders")]
public class DraftPurchaseOrdersController(AppDbContext db, CurrentUserContext cu, InventoryService inventory, DraftPurchaseService draftPurchases) : PurchaseControllerBase(db, cu, inventory)
{
    protected override string ListUrl => "/DraftPurchaseOrders";
    protected override string Noun => "draft purchase order";
    protected override string NumberCode => "DPO";
    protected override string ActionSuffix => "Draft PO";
    protected override PurchaseHeaderBase NewHeader() => new PurchaseHeaderDraft();
    protected override PurchaseLineBase CreateLine() => new PurchaseLineDraft();
    protected override IEnumerable<PurchaseLineBase> LinesOf(PurchaseHeaderBase header) => ((PurchaseHeaderDraft)header).Lines;

    protected override async Task<PurchaseHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.PurchaseHeaderDrafts.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(PurchaseHeaderBase header, List<PurchaseLineBase> lines)
    {
        var h = (PurchaseHeaderDraft)header;
        Db.PurchaseLineDrafts.RemoveRange(h.Lines);
        Db.PurchaseLineDrafts.AddRange(lines.Cast<PurchaseLineDraft>().ToList());
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) =>
        Db.PurchaseHeaderDrafts.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await Cu.LoadAsync();
        var vm = new DraftPurchaseOrderIndexViewModel { Company = Cu.CurrentCompany!, Q = q, Status = status };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var query = Db.PurchaseHeaderDrafts.AsNoTracking().Where(h => h.CompanyId == cid);
        var sorts = new SortMap<PurchaseHeaderDraft>("date", true)
            .Add("documentno", h => h.DocumentNo).Add("purchasedocumentno", h => h.PurchaseDocumentNo).Add("date", h => h.OrderDate)
            .Add("supplier", h => h.SupplierName1).Add("location", h => h.LocationId).Add("lines", h => h.Lines.Count)
            .Add("qty", h => h.Lines.Sum(l => (int?)l.Quantity) ?? 0).Add("status", h => h.Status)
            .TieBreak(h => h.DocumentNo);
        vm.Sort = sorts.Resolve(sort, dir);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalDocumentNo!.Contains(q) || h.SupplierName1!.Contains(q));
        if (!string.IsNullOrEmpty(status)) query = query.Where(h => h.Status == status);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(h => new DraftPurchaseOrderIndexViewModel.Row(h.DocumentNo, h.PurchaseDocumentNo, h.OrderDate, h.SupplierName1, h.ExternalDocumentNo, h.LocationId, h.Status,
                h.Lines.Count, h.Lines.Sum(l => (int?)l.Quantity) ?? 0))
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
        var (documentNo, errors) = await draftPurchases.FinalizeAsync(cid, Cu.User!.Id, id);
        Flash(documentNo != null ? $"{id} finalized: purchase order {documentNo} created." : $"{id} was not finalized. {string.Join(" ", errors)}", documentNo == null);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await Cu.LoadAsync();
        var cid = Cu.CurrentCompany!.CompanyId;
        var h = await Db.PurchaseHeaderDrafts.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) Flash("Draft purchase order not found.", true);
        else if (h.Status != "OPEN") Flash($"Draft '{id}' is {h.Status} and can no longer be deleted.", true);
        else
        {
            Db.PurchaseHeaderDrafts.Remove(h);
            try { await Db.SaveChangesAsync(); Flash($"Draft purchase order '{id}' deleted."); }
            catch (DbUpdateConcurrencyException) { Flash($"Draft '{id}' was changed by someone else and was not deleted.", true); }
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("View/{id}"), ActionName("View")]
    public async Task<IActionResult> Details(string id)
    {
        await Cu.LoadAsync();
        var vm = new DraftPurchaseOrderDetailsViewModel { Company = Cu.CurrentCompany! };
        var o = await Db.PurchaseHeaderDrafts.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == vm.Company.CompanyId && h.DocumentNo == id);
        if (o == null) return NotFound();
        vm.Order = o;
        return View(vm);
    }
}
