using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Purchase orders: list, view, delete and receive here; create/edit in <see cref="PurchaseControllerBase"/>.</summary>
[Route("PurchaseOrders"), Authorize(Policy = "PurchaseOrders")]
public class PurchaseOrdersController(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : PurchaseControllerBase(db, cu, inventory)
{
    private readonly InventoryService inventory = inventory;

    protected override string ListUrl => "/PurchaseOrders";
    protected override string Noun => "purchase order";
    protected override string NumberCode => "PO";
    protected override string ActionSuffix => "PO";
    protected override PurchaseHeaderBase NewHeader() => new PurchaseHeader();
    protected override PurchaseLineBase CreateLine() => new PurchaseLine();
    protected override IEnumerable<PurchaseLineBase> LinesOf(PurchaseHeaderBase header) => ((PurchaseHeader)header).Lines;

    protected override async Task<PurchaseHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked)
    {
        var q = Db.PurchaseHeaders.Include(x => x.Lines).Where(x => x.CompanyId == companyId && x.DocumentNo == documentNo);
        return await (tracked ? q : q.AsNoTracking()).FirstOrDefaultAsync();
    }

    protected override void SetLines(PurchaseHeaderBase header, List<PurchaseLineBase> lines)
    {
        var h = (PurchaseHeader)header;
        Db.PurchaseLines.RemoveRange(h.Lines);
        Db.PurchaseLines.AddRange(lines.Cast<PurchaseLine>().ToList());
    }

    protected override Task<string?> LastDocumentNoAsync(string companyId, string prefix) => DocumentNumbers.LastPurchaseOrderAsync(Db, companyId, prefix);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await Cu.LoadAsync();
        var vm = new PurchaseOrderIndexViewModel { Company = Cu.CurrentCompany!, Q = q, Status = status };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var query = Db.PurchaseHeaders.AsNoTracking().Where(h => h.CompanyId == cid);
        var sorts = new SortMap<PurchaseHeader>("date", true)
            .Add("documentno", h => h.DocumentNo).Add("expected", h => h.ExpectedDate).Add("date", h => h.OrderDate)
            .Add("supplier", h => h.SupplierName1).Add("location", h => h.LocationId).Add("lines", h => h.Lines.Count)
            .Add("qty", h => h.Lines.Sum(l => (int?)l.Quantity) ?? 0).Add("status", h => h.Status)
            .TieBreak(h => h.DocumentNo);
        vm.Sort = sorts.Resolve(sort, dir);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalDocumentNo!.Contains(q) || h.SupplierName1!.Contains(q));
        if (!string.IsNullOrEmpty(status)) query = query.Where(h => h.Status == status);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(h => new PurchaseOrderIndexViewModel.Row(h.DocumentNo, h.OrderDate, h.ExpectedDate, h.SupplierName1, h.ExternalDocumentNo, h.LocationId, h.Status,
                h.Lines.Count, h.Lines.Sum(l => (int?)l.Quantity) ?? 0))
            .ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await Cu.LoadAsync();
        var cid = Cu.CurrentCompany!.CompanyId;
        var h = await Db.PurchaseHeaders.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) Flash("Purchase order not found.", true);
        else if (h.Status != "OPEN") Flash($"Order '{id}' is {h.Status} and can no longer be deleted.", true);
        else
        {
            // An order made from a draft hands the draft back: OPEN again, in the same save as the delete.
            var draft = await Db.PurchaseHeaderDrafts.FirstOrDefaultAsync(d => d.CompanyId == cid && d.DocumentNo == h.DraftDocumentNo && d.PurchaseDocumentNo == h.DocumentNo);
            if (draft != null)
            {
                draft.Status = "OPEN"; draft.PurchaseDocumentNo = ""; draft.ActionTaken = "Delete PO";
                draft.UpdatedOn = DateTime.UtcNow; draft.UpdatedBy = Cu.User?.Id ?? "";
            }
            Db.PurchaseHeaders.Remove(h);
            try { await Db.SaveChangesAsync(); Flash($"Purchase order '{id}' deleted." + (draft == null ? "" : $" Draft {draft.DocumentNo} is OPEN again.")); }
            catch (DbUpdateConcurrencyException) { Flash($"Order '{id}' was changed by someone else and was not deleted.", true); }
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("View/{id}"), ActionName("View")]
    public async Task<IActionResult> Details(string id)
    {
        await Cu.LoadAsync();
        var vm = new PurchaseOrderDetailsViewModel { Company = Cu.CurrentCompany! };
        var o = await Db.PurchaseHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == vm.Company.CompanyId && h.DocumentNo == id);
        if (o == null) return NotFound();
        vm.Order = o;
        return View(vm);
    }

    // ---- Receive: the whole purchase order into stock, into one location and bin, with an expiry date per line, in one go.

    private async Task<PurchaseReceiveViewModel?> LoadReceiveAsync(string id, PurchaseReceiveViewModel? vm = null)
    {
        await Cu.LoadAsync();
        vm ??= new PurchaseReceiveViewModel();
        vm.Company = Cu.CurrentCompany!;
        var cid = vm.Company.CompanyId;
        var order = await Db.PurchaseHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        if (order == null) return null;
        vm.Order = order;
        // Every bin of the locations granted to the company's stores: the user picks the location, then the bin.
        var granted = inventory.NonMrbLocationIds(cid);
        vm.BinsByLocation = (await Db.LocationBins.AsNoTracking().Where(b => granted.Contains(b.LocationId))
                .OrderBy(b => b.LocationId).ThenBy(b => b.BinCode).Select(b => new { b.LocationId, b.BinCode }).ToListAsync())
            .GroupBy(b => b.LocationId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(b => b.BinCode).ToList(), StringComparer.OrdinalIgnoreCase);
        var ids = order.Lines.Select(l => l.ItemId).Distinct().ToList();
        vm.ExpiringItems = (await Db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemId) && i.IsExpiry).Select(i => i.ItemId).ToListAsync()).ToHashSet();
        return vm;
    }

    private IActionResult NotOpen(PurchaseHeader order)
    {
        TempData["Error"] = $"Order {order.DocumentNo} is {order.Status}; only OPEN orders can be received.";
        return RedirectToAction("View", new { id = order.DocumentNo });
    }

    [HttpGet("Receive/{id}")]
    public async Task<IActionResult> Receive(string id)
    {
        var vm = await LoadReceiveAsync(id);
        if (vm == null) return NotFound();
        return vm.Order.Status != "OPEN" ? NotOpen(vm.Order) : View(vm);
    }

    [HttpPost("Receive/{id}")]
    public async Task<IActionResult> Receive(string id, string? companyId, long version, PurchaseReceiveViewModel posted)
    {
        var vm = await LoadReceiveAsync(id, posted);
        if (vm == null) return NotFound();
        if (vm.Order.Status != "OPEN") return NotOpen(vm.Order);
        // The lines on screen must still be the ones stored, and belong to the same company.
        if (companyId != vm.Company.CompanyId || version != vm.Order.UpdatedOn.Ticks)
        {
            TempData["Error"] = "The order or the selected company changed since the page was opened. Nothing was received; try again.";
            return RedirectToAction("View", new { id });
        }
        vm.Errors = await inventory.ReceivePurchaseOrderAsync(vm.Company.CompanyId, Cu.User!.Id, id, vm.LocationId, vm.BinCode, vm.Lines);
        if (vm.Errors.Count > 0) return View(vm);
        TempData["Message"] = $"{id} received into stock.";
        return RedirectToAction("View", new { id });
    }
}
