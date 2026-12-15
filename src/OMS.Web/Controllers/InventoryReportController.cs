using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using Row = OMS.Web.ViewModels.InventoryReportViewModel.Row;

namespace OMS.Web.Controllers;

/// <summary>Inventory Report (module RPT004): the current company's stock as it is now, one row per item (locations, bins and lots
/// added together; the location filter narrows them). Available = tblQuantityRemaining outside MRB locations (ID starting "MRB"), MRB = the
/// rest of it, Reserved = tblQuantityReserved (released sales orders not yet posted), On hand = Available + Reserved + MRB,
/// On order = BaseQuantity of OPEN purchase order lines (drafts not included). Export gives the same rows, in the same
/// order, as an .xlsx (all pages).</summary>
[Route("InventoryReport"), Authorize(Policy = "InventoryReport")]
public class InventoryReportController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    private const string MrbPrefix = SOOverviewController.NoImportLocationPrefix;

    private static readonly SortMap<Row> Sorts = new SortMap<Row>("item", false)
        .Add("item", r => r.ItemId).Add("mrb", r => r.Mrb)
        .Add("available", r => r.Available).Add("reserved", r => r.Reserved).Add("onhand", r => r.OnHand).Add("onorder", r => r.OnOrder)
        .TieBreak(r => r.ItemId);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? item, string? location, string? sort, string? dir,
        int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var (vm, rows) = await PrepareAsync(item, location, sort, dir);
        vm.TotalAvailable = await rows.SumAsync(r => r.Available);
        vm.TotalReserved = await rows.SumAsync(r => r.Reserved);
        vm.TotalOnOrder = await rows.SumAsync(r => r.OnOrder);
        vm.TotalMrb = await rows.SumAsync(r => r.Mrb);
        (vm.Items, vm.Pager) = await Order(rows, vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.ItemInfo = await ItemInfoAsync(vm.Company.CompanyId, vm.Items);
        var cid = vm.Company.CompanyId;
        vm.LocationOptions = await db.RemainingQuantities.Where(x => x.CompanyId == cid).Select(x => x.LocationId)
            .Union(db.ReservedQuantities.Where(x => x.CompanyId == cid).Select(x => x.LocationId))
            .Union(db.PurchaseLines.Where(x => x.CompanyId == cid && x.Header.Status == "OPEN").Select(x => x.Header.LocationId!)).OrderBy(x => x).ToListAsync();
        return View(vm);
    }

    [HttpGet("Export")]
    public async Task<IActionResult> Export(string? item, string? location, string? sort, string? dir)
    {
        var (vm, rows) = await PrepareAsync(item, location, sort, dir);
        if (await rows.CountAsync() > ExcelExport.MaxRows)
        {
            TempData["Error"] = $"More than {ExcelExport.MaxRows:N0} stock lines match. Narrow the filter to export.";
            return RedirectToAction(nameof(Index), new { item, location, sort, dir });
        }
        var list = await Order(rows, vm.Sort).ToListAsync();
        var items = await ItemInfoAsync(vm.Company.CompanyId, list);
        var info = new List<(string, string)> { ("Company", $"{vm.Company.CompanyId} {vm.Company.Name}") };
        if (!string.IsNullOrEmpty(vm.Item)) info.Add(("Item ID or name contains", vm.Item));
        if (!string.IsNullOrEmpty(vm.Location)) info.Add(("Location", vm.Location));
        info.Add(("Exported", $"{DateTime.Now:d MMM yyyy HH:mm} by {cu.User!.Id}"));
        info.Add(("Total available", list.Sum(r => r.Available).ToString("N0")));
        info.Add(("Total reserved", list.Sum(r => r.Reserved).ToString("N0")));
        info.Add(("Total MRB", list.Sum(r => r.Mrb).ToString("N0")));
        info.Add(("Total on hand", list.Sum(r => r.OnHand).ToString("N0")));
        info.Add(("Total on order", list.Sum(r => r.OnOrder).ToString("N0")));
        ExcelExport.Column<Row>[] cols =
        [
            new("Item ID", r => r.ItemId), new("Description", r => items.GetValueOrDefault(r.ItemId).Name ?? ""),
            new("Available", r => r.Available, "#,##0"),
            new("Reserved", r => r.Reserved, "#,##0"), new("MRB", r => r.Mrb, "#,##0"), new("On Hand", r => r.OnHand, "#,##0"),
            new("On Order", r => r.OnOrder, "#,##0"),
            new("Base UOM", r => items.GetValueOrDefault(r.ItemId).Uom ?? "")
        ];
        var file = ExcelExport.Build("Inventory", "Inventory Report", info, cols, list);
        return File(file, ExcelExport.ContentType, $"inventory-{vm.Company.CompanyId}-{DateTime.Today:yyyyMMdd}.xlsx");
    }

    /// <summary>The records behind one quantity of a report row (an item, at the filtered location if any): the tblQuantityRemaining records
    /// (Available, MRB, or both for On hand), the reservations of released sales orders (Reserved; also for On hand) or the open purchase order lines.</summary>
    [HttpGet("Details")]
    public async Task<IActionResult> Details(string? measure, string? itemId, string? location, string? back)
    {
        await cu.LoadAsync();
        var vm = new InventoryDetailViewModel
        {
            Company = cu.CurrentCompany!, Measure = measure ?? "", ItemId = itemId ?? "", LocationId = location ?? "",
            Back = back?.StartsWith('?') == true ? back : ""
        };
        if (vm.Measure is not ("available" or "reserved" or "onhand" or "onorder" or "mrb")) return NotFound();
        var cid = vm.Company.CompanyId;
        var item = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.ItemId == vm.ItemId).Select(i => new { i.ItemId, i.Description, i.UOM }).FirstOrDefaultAsync();
        if (item == null) return NotFound();
        (vm.ItemId, vm.ItemName, vm.BaseUom) = (item.ItemId, item.Description ?? "", item.UOM);
        var loc = vm.LocationId;   // empty = every location

        if (vm.ShowStock)
            vm.Stock = await db.RemainingQuantities.AsNoTracking().Where(x => x.CompanyId == cid && x.ItemId == item.ItemId && (loc == "" || x.LocationId == loc)
                    && (vm.Measure == "onhand" || x.LocationId.StartsWith(MrbPrefix) == vm.ShowMrb))
                .OrderBy(x => x.LocationId).ThenBy(x => x.BinCode).ThenBy(x => x.LotNo).ThenBy(x => x.CustomerLotRef)
                .Select(x => new InventoryDetailViewModel.StockRow(x.LocationId, x.BinCode, x.LotNo, x.CustomerLotRef, x.ExpirationDate, x.UpdatedOn, x.UpdatedBy, x.Quantity)).ToListAsync();
        if (vm.ShowReserved)
            vm.Reservations = await db.ReservedQuantities.AsNoTracking().Where(x => x.CompanyId == cid && x.ItemId == item.ItemId && (loc == "" || x.LocationId == loc))
                .OrderBy(x => x.DocumentNo).ThenBy(x => x.DocumentLineNo)
                .Select(x => new InventoryDetailViewModel.ReservedRow(x.DocumentNo, x.DocumentLineNo, x.LocationId, x.BinCode, x.LotNo, x.CustomerLotRef, x.UpdatedOn, x.UpdatedBy, x.Quantity)).ToListAsync();
        if (vm.ShowOnOrder)
            vm.Orders = await db.PurchaseLines.AsNoTracking().Where(x => x.CompanyId == cid && x.ItemId == item.ItemId
                    && x.Header.Status == "OPEN" && (loc == "" || x.Header.LocationId == loc))
                .OrderBy(x => x.DocumentNo).ThenBy(x => x.DocumentLineNo)
                .Select(x => new InventoryDetailViewModel.OrderRow(x.DocumentNo, x.DocumentLineNo, x.Header.LocationId!, x.Header.OrderDate, x.Header.ExpectedDate,
                    x.Header.SupplierName1, x.Quantity, x.UOM, x.BaseQuantity)).ToListAsync();
        return View(vm);
    }

    /// <summary>The view model, and the grouped stock lines of the current company that match the filters.</summary>
    private async Task<(InventoryReportViewModel Vm, IQueryable<Row> Rows)> PrepareAsync(string? item, string? location, string? sort, string? dir)
    {
        await cu.LoadAsync();
        var vm = new InventoryReportViewModel
        {
            Company = cu.CurrentCompany!, Item = item?.Trim(), Location = location?.Trim(),
            Sort = Sorts.Resolve(sort, dir)
        };
        var cid = vm.Company.CompanyId;

        var free = db.RemainingQuantities.AsNoTracking().Where(x => x.CompanyId == cid)
            .Select(x => new { x.ItemId, x.LocationId, Available = x.LocationId.StartsWith(MrbPrefix) ? 0L : (long)x.Quantity, Reserved = 0L, OnOrder = 0L,
                Mrb = x.LocationId.StartsWith(MrbPrefix) ? (long)x.Quantity : 0L });
        var held = db.ReservedQuantities.AsNoTracking().Where(x => x.CompanyId == cid)
            .Select(x => new { x.ItemId, x.LocationId, Available = 0L, Reserved = (long)x.Quantity, OnOrder = 0L, Mrb = 0L });
        var coming = db.PurchaseLines.AsNoTracking().Where(x => x.CompanyId == cid && x.Header.Status == "OPEN")
            .Select(x => new { x.ItemId, LocationId = x.Header.LocationId!, Available = 0L, Reserved = 0L, OnOrder = (long)x.BaseQuantity, Mrb = 0L });
        var stock = free.Concat(held).Concat(coming);
        if (!string.IsNullOrEmpty(vm.Location)) stock = stock.Where(x => x.LocationId == vm.Location);

        // One row for every item of the company (zeros when it has no stock); the location filter only narrows the figures.
        var items = db.Items.AsNoTracking().Where(i => i.CompanyId == cid);
        if (!string.IsNullOrEmpty(vm.Item)) items = items.Where(i => i.ItemId.Contains(vm.Item) || i.Description!.Contains(vm.Item));
        var rows = items.Select(i => new Row
        {
            ItemId = i.ItemId,
            Available = stock.Where(x => x.ItemId == i.ItemId).Sum(x => (long?)x.Available) ?? 0,
            Reserved = stock.Where(x => x.ItemId == i.ItemId).Sum(x => (long?)x.Reserved) ?? 0,
            Mrb = stock.Where(x => x.ItemId == i.ItemId).Sum(x => (long?)x.Mrb) ?? 0,
            OnHand = stock.Where(x => x.ItemId == i.ItemId).Sum(x => (long?)(x.Available + x.Reserved + x.Mrb)) ?? 0,
            OnOrder = stock.Where(x => x.ItemId == i.ItemId).Sum(x => (long?)x.OnOrder) ?? 0
        });
        return (vm, rows);
    }

    /// <summary>The chosen sort, then item (unique) so paging is stable.</summary>
    private static IQueryable<Row> Order(IQueryable<Row> rows, SortState sort) => Sorts.Apply(rows, sort).ThenBy(r => r.ItemId);

    /// <summary>Item names and base units for the given lines.</summary>
    private async Task<Dictionary<string, (string Name, string Uom)>> ItemInfoAsync(string cid, List<Row> lines)
    {
        var ids = lines.Select(r => r.ItemId).Distinct().ToList();
        return (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemId)).Select(i => new { i.ItemId, i.Description, i.UOM }).ToListAsync())
            .ToDictionary(i => i.ItemId, i => (i.Description ?? "", i.UOM), StringComparer.OrdinalIgnoreCase);
    }
}
