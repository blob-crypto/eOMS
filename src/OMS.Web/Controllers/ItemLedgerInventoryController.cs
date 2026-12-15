using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using Row = OMS.Web.ViewModels.ItemLedgerInventoryViewModel.Row;

namespace OMS.Web.Controllers;

/// <summary>Item Ledger Inventory report (module RPT002): stock of the current company at the end of a chosen local day, rebuilt by
/// summing tblItemLedger.Quantity (signed) per item, location, bin, lot and customer lot ref for entries up to that day; lines that net to zero are left out.
/// Stock reserved by a released sales order counts as gone (its RESERVED entry is negative), as in tblQuantityRemaining.
/// Export gives the same rows, in the same order, as an .xlsx (all pages).</summary>
[Route("ItemLedgerInventory"), Authorize(Policy = "ItemLedgerInventory")]
public class ItemLedgerInventoryController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    private static readonly SortMap<Row> Sorts = new SortMap<Row>("item", false)
        .Add("item", r => r.ItemId).Add("location", r => r.LocationId).Add("bin", r => r.BinCode).Add("lot", r => r.LotNo)
        .Add("quantity", r => r.Quantity).Add("expiry", r => r.ExpirationDate).Add("customerlotref", r => r.CustomerLotRef)
        .TieBreak(r => r.LotNo);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(DateOnly? asOf, string? q, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var (vm, rows) = await PrepareAsync(asOf, q, sort, dir);
        if (rows == null) return View(vm);
        vm.TotalQuantity = await rows.SumAsync(r => r.Quantity);
        (vm.Items, vm.Pager) = await Order(rows, vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.ItemInfo = await ItemInfoAsync(vm.Company.CompanyId, vm.Items);
        return View(vm);
    }

    [HttpGet("Export")]
    public async Task<IActionResult> Export(DateOnly? asOf, string? q, string? sort, string? dir)
    {
        var (vm, rows) = await PrepareAsync(asOf, q, sort, dir);
        if (rows == null) return RedirectToAction(nameof(Index));
        if (await rows.CountAsync() > ExcelExport.MaxRows)
        {
            TempData["Error"] = $"More than {ExcelExport.MaxRows:N0} stock lines match. Narrow the filter to export.";
            return RedirectToAction(nameof(Index), new { asOf, q, sort, dir });
        }
        var list = await Order(rows, vm.Sort).ToListAsync();
        var items = await ItemInfoAsync(vm.Company.CompanyId, list);
        var info = new List<(string, string)> { ("Company", $"{vm.Company.CompanyId} {vm.Company.Name}"), ("Inventory as at", $"end of {asOf!.Value:d MMM yyyy}") };
        if (!string.IsNullOrEmpty(vm.Q)) info.Add(("Item, location, bin or lot contains", vm.Q));
        info.Add(("Exported", $"{DateTime.Now:d MMM yyyy HH:mm} by {cu.User!.Id}"));
        info.Add(("Total quantity", list.Sum(r => r.Quantity).ToString("N0")));
        info.Add(("Note", "Stock reserved by released sales orders is not included."));
        ExcelExport.Column<Row>[] cols =
        [
            new("Item ID", r => r.ItemId), new("Description", r => items.GetValueOrDefault(r.ItemId).Name ?? ""), new("Location", r => r.LocationId),
            new("Bin", r => r.BinCode), new("Lot No", r => r.LotNo), new("Quantity", r => r.Quantity, "#,##0;-#,##0"),
            new("Base UOM", r => items.GetValueOrDefault(r.ItemId).Uom ?? ""), new("Expiry Date", r => ExcelExport.Date(r.ExpirationDate), "d mmm yyyy"),
            new("Customer Lot Ref", r => r.CustomerLotRef)
        ];
        var file = ExcelExport.Build("Inventory", "Item Ledger Inventory", info, cols, list);
        return File(file, ExcelExport.ContentType, $"item-ledger-inventory-{vm.Company.CompanyId}-{asOf.Value:yyyyMMdd}.xlsx");
    }

    /// <summary>The view model, and the grouped stock lines as at the end of the day; null until a date is chosen.</summary>
    private async Task<(ItemLedgerInventoryViewModel Vm, IQueryable<Row>? Rows)> PrepareAsync(DateOnly? asOf, string? q, string? sort, string? dir)
    {
        await cu.LoadAsync();
        var vm = new ItemLedgerInventoryViewModel { Company = cu.CurrentCompany!, AsOf = asOf, Q = q?.Trim(), Sort = Sorts.Resolve(sort, dir) };
        if (asOf == null) return (vm, null);

        var cid = vm.Company.CompanyId;
        var end = ItemLedgerController.Utc(asOf.Value.AddDays(1));   // entries up to the end of the chosen day
        var ledger = db.ItemLedgers.AsNoTracking().Where(l => l.CompanyId == cid && l.UpdatedOn < end);
        if (!string.IsNullOrEmpty(vm.Q))
            ledger = ledger.Where(l => l.ItemId.Contains(vm.Q) || l.LocationId.Contains(vm.Q) || l.BinCode.Contains(vm.Q) || l.LotNo.Contains(vm.Q));
        var rows = ledger.GroupBy(l => new { l.ItemId, l.LocationId, l.BinCode, l.LotNo, l.CustomerLotRef })
            .Select(g => new Row
            {
                ItemId = g.Key.ItemId, LocationId = g.Key.LocationId, BinCode = g.Key.BinCode, LotNo = g.Key.LotNo,
                Quantity = g.Sum(l => (long)l.Quantity), ExpirationDate = g.Max(l => l.ExpirationDate), CustomerLotRef = g.Key.CustomerLotRef
            })
            .Where(r => r.Quantity != 0);
        return (vm, rows);
    }

    /// <summary>The chosen sort, then item + location + bin + customer lot ref (with the lot tie-break, unique) so paging is stable.</summary>
    private static IQueryable<Row> Order(IQueryable<Row> rows, SortState sort) =>
        Sorts.Apply(rows, sort).ThenBy(r => r.ItemId).ThenBy(r => r.LocationId).ThenBy(r => r.BinCode).ThenBy(r => r.CustomerLotRef);

    /// <summary>Item names and base units for the given lines.</summary>
    private async Task<Dictionary<string, (string Name, string Uom)>> ItemInfoAsync(string cid, List<Row> lines)
    {
        var ids = lines.Select(r => r.ItemId).Distinct().ToList();
        return (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemId)).Select(i => new { i.ItemId, i.Description, i.UOM }).ToListAsync())
            .ToDictionary(i => i.ItemId, i => (i.Description ?? "", i.UOM), StringComparer.OrdinalIgnoreCase);
    }
}
