using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using Row = OMS.Web.ViewModels.ItemLedgerReportViewModel.Row;

namespace OMS.Web.Controllers;

/// <summary>Item Ledger report (module RPT001): lists tblItemLedger for the current company. It runs only when the user gives at least
/// one of document no, item no, lot no, customer lot ref (all "contains") or an UpdatedOn date range (local days; stored in UTC).
/// Export gives the same rows, in the same order, as an .xlsx (all pages).</summary>
[Route("ItemLedger"), Authorize(Policy = "ItemLedger")]
public class ItemLedgerController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    private static readonly SortMap<ItemLedger> Sorts = new SortMap<ItemLedger>("date", true)
        .Add("date", l => l.UpdatedOn).Add("entrytype", l => l.EntryType).Add("documentno", l => l.DocumentNo)
        .Add("item", l => l.ItemNo).Add("location", l => l.LocationId).Add("bin", l => l.BinCode).Add("lot", l => l.LotNo)
        .Add("quantity", l => l.Quantity).Add("expiry", l => l.ExpirationDate).Add("customerlotref", l => l.CustomerLotRef)
        .Add("updatedby", l => l.UpdatedBy)
        .TieBreak(l => l.LedgerId);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? documentNo, string? itemNo, string? lotNo, string? customerLotRef, DateOnly? from, DateOnly? to,
        string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var (vm, query) = await PrepareAsync(documentNo, itemNo, lotNo, customerLotRef, from, to, sort, dir);
        if (query == null) return View(vm);
        vm.Error = TempData["Error"] as string;
        vm.NetQuantity = await query.SumAsync(l => (long)l.Quantity);
        (vm.Items, vm.Pager) = await Project(Sorts.Apply(query, vm.Sort)).ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpGet("Export")]
    public async Task<IActionResult> Export(string? documentNo, string? itemNo, string? lotNo, string? customerLotRef, DateOnly? from, DateOnly? to,
        string? sort, string? dir)
    {
        var (vm, query) = await PrepareAsync(documentNo, itemNo, lotNo, customerLotRef, from, to, sort, dir);
        var back = new { documentNo, itemNo, lotNo, customerLotRef, from, to, sort, dir };
        if (query == null) return RedirectToAction(nameof(Index), back);
        if (await query.CountAsync() > ExcelExport.MaxRows)
        {
            TempData["Error"] = $"More than {ExcelExport.MaxRows:N0} entries match. Narrow the filter to export.";
            return RedirectToAction(nameof(Index), back);
        }
        var rows = await Project(Sorts.Apply(query, vm.Sort)).ToListAsync();
        var info = new List<(string, string)> { ("Company", $"{vm.Company.CompanyId} {vm.Company.Name}") };
        if (!string.IsNullOrEmpty(vm.DocumentNo)) info.Add(("Document No contains", vm.DocumentNo));
        if (!string.IsNullOrEmpty(vm.ItemNo)) info.Add(("Item No contains", vm.ItemNo));
        if (!string.IsNullOrEmpty(vm.LotNo)) info.Add(("Lot No contains", vm.LotNo));
        if (!string.IsNullOrEmpty(vm.CustomerLotRef)) info.Add(("Customer lot ref contains", vm.CustomerLotRef));
        if (from != null || to != null) info.Add(("Updated", $"{from?.ToString("d MMM yyyy") ?? "start"} to {to?.ToString("d MMM yyyy") ?? "today"}"));
        info.Add(("Exported", $"{DateTime.Now:d MMM yyyy HH:mm} by {cu.User!.Id}"));
        info.Add(("Net quantity", rows.Sum(r => (long)r.Quantity).ToString("N0")));
        ExcelExport.Column<Row>[] cols =
        [
            new("Updated On", r => r.UpdatedOn.ToLocalTime(), "d mmm yyyy hh:mm"), new("Entry Type", r => r.EntryType), new("Document No", r => r.DocumentNo),
            new("Line", r => r.DocumentLineNo), new("Ref Document No", r => r.RefDocumentNo), new("Item No", r => r.ItemNo), new("Description", r => r.ItemName ?? ""),
            new("Location", r => r.LocationId), new("Bin", r => r.BinCode), new("Lot No", r => r.LotNo), new("Quantity", r => r.Quantity, "#,##0;-#,##0"),
            new("UOM", r => r.UOM), new("Expiry Date", r => ExcelExport.Date(r.ExpirationDate), "d mmm yyyy"), new("Customer Lot Ref", r => r.CustomerLotRef),
            new("Store", r => r.StoreId), new("Web Store", r => r.WebStoreId), new("Remarks", r => r.Remarks), new("Updated By", r => r.UpdatedBy)
        ];
        var file = ExcelExport.Build("Item Ledger", "Item Ledger", info, cols, rows);
        return File(file, ExcelExport.ContentType, $"item-ledger-{vm.Company.CompanyId}-{DateTime.Now:yyyyMMdd-HHmm}.xlsx");
    }

    /// <summary>The view model with the filters, and the filtered query; the query is null while no filter is given (or the dates are reversed).</summary>
    private async Task<(ItemLedgerReportViewModel Vm, IQueryable<ItemLedger>? Query)> PrepareAsync(string? documentNo, string? itemNo, string? lotNo,
        string? customerLotRef, DateOnly? from, DateOnly? to, string? sort, string? dir)
    {
        await cu.LoadAsync();
        var vm = new ItemLedgerReportViewModel
        {
            Company = cu.CurrentCompany!, DocumentNo = documentNo?.Trim(), ItemNo = itemNo?.Trim(), LotNo = lotNo?.Trim(),
            CustomerLotRef = customerLotRef?.Trim(), From = from, To = to, Sort = Sorts.Resolve(sort, dir)
        };
        var any = !string.IsNullOrEmpty(vm.DocumentNo) || !string.IsNullOrEmpty(vm.ItemNo) || !string.IsNullOrEmpty(vm.LotNo)
                  || !string.IsNullOrEmpty(vm.CustomerLotRef) || from != null || to != null;
        if (!any) return (vm, null);
        if (from != null && to != null && from > to) { vm.Error = "The From date is after the To date."; return (vm, null); }
        vm.Ran = true;

        var cid = vm.Company.CompanyId;
        var query = db.ItemLedgers.AsNoTracking().Where(l => l.CompanyId == cid);
        if (!string.IsNullOrEmpty(vm.DocumentNo)) query = query.Where(l => l.DocumentNo.Contains(vm.DocumentNo));
        if (!string.IsNullOrEmpty(vm.ItemNo)) query = query.Where(l => l.ItemNo.Contains(vm.ItemNo));
        if (!string.IsNullOrEmpty(vm.LotNo)) query = query.Where(l => l.LotNo.Contains(vm.LotNo));
        if (!string.IsNullOrEmpty(vm.CustomerLotRef)) query = query.Where(l => l.CustomerLotRef.Contains(vm.CustomerLotRef));
        // UpdatedOn is stored in UTC; the dates are whole local days.
        if (from != null) { var start = Utc(from.Value); query = query.Where(l => l.UpdatedOn >= start); }
        if (to != null) { var end = Utc(to.Value.AddDays(1)); query = query.Where(l => l.UpdatedOn < end); }
        return (vm, query);
    }

    private IQueryable<Row> Project(IQueryable<ItemLedger> ordered) => ordered.Select(l => new Row(l.LedgerId, l.UpdatedOn, l.EntryType, l.DocumentNo,
        l.DocumentLineNo, l.RefDocumentNo, l.ItemNo, db.Items.Where(i => i.CompanyId == l.CompanyId && i.ItemNo == l.ItemNo).Select(i => i.Description).FirstOrDefault(),
        l.LocationId, l.BinCode, l.LotNo, l.Quantity, l.UOM, l.ExpirationDate, l.CustomerLotRef, l.StoreId, l.WebStoreId, l.Remarks, l.UpdatedBy));

    /// <summary>Start of a local day, in UTC (how UpdatedOn is stored).</summary>
    internal static DateTime Utc(DateOnly day) => DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();
}
