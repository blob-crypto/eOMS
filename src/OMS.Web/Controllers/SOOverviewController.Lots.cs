using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Change bin / lot of a RELEASED order (needs the Release right, like the release itself).</summary>
public partial class SOOverviewController
{
    [HttpGet("Lots/{id}"), Authorize(Policy = "SOOverviewRelease")]
    public async Task<IActionResult> Lots(string id)
    {
        var vm = await LoadLotsAsync(id, new LotChangeViewModel(), posted: false);
        if (vm == null) return NotFound();
        return vm.Order.Status != "RELEASED" ? NotChangeable(vm.Order) : View(vm);
    }

    [HttpPost("Lots/{id}"), Authorize(Policy = "SOOverviewRelease")]
    public async Task<IActionResult> Lots(string id, string? companyId, long version, LotChangeViewModel posted)
    {
        var vm = await LoadLotsAsync(id, posted, posted: true);
        if (vm == null) return NotFound();
        if (vm.Order.Status != "RELEASED") return NotChangeable(vm.Order);
        if (companyId != vm.Company.CompanyId || version != vm.Order.UpdatedOn.Ticks)
        {
            TempData["Error"] = "The order or the selected company changed since the page was opened. Nothing was changed; try again.";
            return RedirectToAction("View", "SalesOrders", new { id });
        }
        vm.Errors = await inventory.ReallocateOrderAsync(vm.Company.CompanyId, cu.User!.Id, id, vm.Picks);
        if (vm.Errors.Count > 0) return View(vm);
        TempData["Message"] = $"Bin / lot of {id} changed." + (vm.Order.PickListGenCount > 0 ? " A picklist was generated before; generate a new one." : "");
        return ReturnUrl is { } back ? LocalRedirect(back) : RedirectToAction("View", "SalesOrders", new { id });
    }

    private IActionResult NotChangeable(SalesHeader order)
    {
        TempData["Error"] = $"Order {order.DocumentNo} is {order.Status}; only RELEASED orders can have their bin / lot changed.";
        return RedirectToAction("View", "SalesOrders", new { id = order.DocumentNo });
    }

    private async Task<LotChangeViewModel?> LoadLotsAsync(string id, LotChangeViewModel vm, bool posted)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        var cid = vm.Company.CompanyId;
        var order = await db.SalesHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        if (order == null) return null;
        vm.Order = order;
        var ids = order.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var stock = await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.LocationId == order.LocationId && ids.Contains(r.ItemNo)).ToListAsync();
        var reserved = await db.ReservedQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.DocumentNo == id).ToListAsync();
        // What the draft the order came from asked for: shown as a note, not enforced (a change here is a manual override).
        var draftNos = order.Lines.Select(l => l.DraftDocumentNo).Where(n => n != "").Distinct().ToList();
        var drafts = draftNos.Count == 0 ? new List<SalesLineDraft>()
            : await db.SalesLineDrafts.AsNoTracking().Where(d => d.CompanyId == cid && draftNos.Contains(d.DocumentNo)).ToListAsync();

        static bool Same(string? a, string? b) => string.Equals(a ?? "", b ?? "", StringComparison.OrdinalIgnoreCase);
        foreach (var line in order.Lines.OrderBy(l => l.DocumentLineNo))
        {
            var draft = drafts.FirstOrDefault(d => d.DocumentNo == line.DraftDocumentNo && d.DocumentLineNo.ToString() == line.DraftDocumentLineNo && Same(d.ItemNo, line.ItemNo));
            var requestedRef = draft?.CustomerLotRef ?? "";
            DateTime? requestedExpiry = draft is { ExpirationDate.Year: > 1900 } ? draft.ExpirationDate.Date : null;
            var mine = reserved.Where(r => r.DocumentLineNo == line.DocumentLineNo).ToList();

            // Every stock position of the item in the order's location, plus any the line holds that is now empty on the shelf.
            var rows = stock.Where(s => Same(s.ItemNo, line.ItemNo)).Select(s => (s.BinCode, s.LotNo, s.CustomerLotRef, s.ExpirationDate))
                .Concat(mine.Select(r => (r.BinCode, r.LotNo, r.CustomerLotRef, r.ExpirationDate)))
                .DistinctBy(x => (x.BinCode.ToUpperInvariant(), x.LotNo.ToUpperInvariant(), x.CustomerLotRef.ToUpperInvariant()))
                .OrderBy(x => x.ExpirationDate.Year > 1900 ? x.ExpirationDate : DateTime.MaxValue).ThenBy(x => x.LotNo).ThenBy(x => x.BinCode).ThenBy(x => x.CustomerLotRef);
            var choices = rows.Select(x =>
            {
                bool Here(string bin, string lot, string lotRef) => Same(bin, x.BinCode) && Same(lot, x.LotNo) && Same(lotRef, x.CustomerLotRef);
                var held = mine.Where(r => Here(r.BinCode, r.LotNo, r.CustomerLotRef)).Sum(r => r.Quantity);
                // Free: on the shelf plus everything this order holds there (all its lines), which a change hands back first.
                var free = stock.Where(s => Same(s.ItemNo, line.ItemNo) && Here(s.BinCode, s.LotNo, s.CustomerLotRef)).Sum(s => s.Quantity)
                    + reserved.Where(r => Same(r.ItemNo, line.ItemNo) && Here(r.BinCode, r.LotNo, r.CustomerLotRef)).Sum(r => r.Quantity);
                var picked = posted
                    ? vm.Picks.FirstOrDefault(p => p.DocumentLineNo == line.DocumentLineNo && Here(p.BinCode ?? "", p.LotNo ?? "", p.CustomerLotRef ?? ""))?.Quantity
                    : held > 0 ? held : null;
                var matches = (requestedRef == "" || Same(requestedRef, x.CustomerLotRef)) && (requestedExpiry == null || x.ExpirationDate.Date == requestedExpiry);
                return new LotChangeViewModel.Choice(x.BinCode, x.LotNo, x.CustomerLotRef, x.ExpirationDate, free, held, picked, matches);
            }).Where(c => c.Free > 0).ToList();
            vm.Lines.Add(new LotChangeViewModel.Line(line.DocumentLineNo, line.ItemNo, line.ItemName, line.BaseQuantity, line.BaseUOM, requestedRef, requestedExpiry, choices));
        }
        return vm;
    }
}
