using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using Row = OMS.Web.ViewModels.SalesReportViewModel.Row;

namespace OMS.Web.Controllers;

/// <summary>Sales Report (module RPT003): every sales order line of the current company whose order date is in the chosen range (whole days,
/// default this month), optionally one web store and one status; drafts are not included. Shows the totals of all matching lines.
/// Export gives the same rows, in the same order, as an .xlsx (all pages).</summary>
[Route("SalesReport"), Authorize(Policy = "SalesReport")]
public class SalesReportController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    private static readonly SortMap<SalesLine> Sorts = new SortMap<SalesLine>("date", true)
        .Add("date", l => l.Header.OrderDate).Add("documentno", l => l.DocumentNo).Add("status", l => l.Header.Status)
        .Add("webstore", l => l.Header.WebStoreId).Add("external", l => l.Header.ExternalDocumentNo).Add("mporderid", l => l.Header.MarketPlaceOrderId)
        .Add("customer", l => l.Header.CustomerName1).Add("country", l => l.Header.Country).Add("item", l => l.ItemNo)
        .Add("quantity", l => l.Quantity).Add("basequantity", l => l.BaseQuantity).Add("unitprice", l => l.UnitPrice).Add("amount", l => l.TotalPrice)
        .TieBreak(l => l.DocumentNo).TieBreak(l => l.DocumentLineNo);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(DateOnly? from, DateOnly? to, string? webStore, string? status, string? sort, string? dir,
        int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var (vm, query) = await PrepareAsync(from, to, webStore, status, sort, dir);
        vm.Error ??= TempData["Error"] as string;
        if (query == null) return View(vm);
        (vm.OrderCount, vm.LineCount, vm.BaseQuantity, vm.Amount) = await TotalsAsync(query);
        (vm.Items, vm.Pager) = await Rows(db, query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpGet("Export")]
    public async Task<IActionResult> Export(DateOnly? from, DateOnly? to, string? webStore, string? status, string? sort, string? dir)
    {
        var (vm, query) = await PrepareAsync(from, to, webStore, status, sort, dir);
        var back = new { from = vm.From, to = vm.To, webStore, status, sort, dir };
        if (query == null) { TempData["Error"] = vm.Error; return RedirectToAction(nameof(Index), back); }
        if (await query.CountAsync() > ExcelExport.MaxRows)
        {
            TempData["Error"] = $"More than {ExcelExport.MaxRows:N0} lines match. Narrow the filter to export.";
            return RedirectToAction(nameof(Index), back);
        }
        var rows = await Rows(db, query, vm.Sort).ToListAsync();
        var cur = await HttpContext.RequestServices.GetRequiredService<CompanyMasterStore>().CurrencyAsync();
        var info = new List<(string, string)>
        {
            ("Company", $"{vm.Company.CompanyId} {vm.Company.Name}"),
            ("Order date", $"{vm.From:d MMM yyyy} to {vm.To:d MMM yyyy}")
        };
        if (!string.IsNullOrEmpty(vm.WebStore)) info.Add(("Web store", vm.WebStore));
        info.Add(("Status", string.IsNullOrEmpty(vm.Status) ? "All" : vm.Status));
        info.Add(("Exported", $"{DateTime.Now:d MMM yyyy HH:mm} by {cu.User!.Id}"));
        info.Add(("Orders", rows.Select(r => r.DocumentNo).Distinct().Count().ToString("N0")));
        info.Add(("Lines", rows.Count.ToString("N0")));
        info.Add(("Base quantity", rows.Sum(r => (long)r.BaseQuantity).ToString("N0")));
        info.Add(($"Amount ({cur})", rows.Sum(r => r.TotalPrice).ToString("N2")));
        ExcelExport.Column<Row>[] cols =
        [
            new("Order Date", r => r.OrderDate, "d mmm yyyy"), new("Document No", r => r.DocumentNo), new("Status", r => r.Status),
            new("Web Store", r => r.WebStoreId), new("Portal", r => r.Portal ?? ""), new("External Document No", r => r.ExternalDocumentNo ?? ""),
            new("MarketPlace Order ID", r => r.MarketPlaceOrderId), new("Customer", r => r.Customer ?? ""), new("Country", r => r.Country ?? ""),
            new("Local/Export", r => r.LocalExport), new("Line", r => r.LineNo), new("Item No", r => r.ItemNo), new("Description", r => r.ItemName ?? ""),
            new("Quantity", r => r.Quantity, "#,##0"), new("UOM", r => r.UOM ?? ""), new("Base Qty", r => r.BaseQuantity, "#,##0"),
            new("Base UOM", r => r.BaseUOM ?? ""), new($"Unit Price ({cur})", r => r.UnitPrice, "#,##0.00"), new($"Amount ({cur})", r => r.TotalPrice, "#,##0.00")
        ];
        var file = ExcelExport.Build("Sales Report", "Sales Report", info, cols, rows);
        return File(file, ExcelExport.ContentType, $"sales-report-{vm.Company.CompanyId}-{vm.From:yyyyMMdd}-{vm.To:yyyyMMdd}.xlsx");
    }

    /// <summary>The view model with the filters, and the filtered query (null when the dates are reversed).</summary>
    private async Task<(SalesReportViewModel Vm, IQueryable<SalesLine>? Query)> PrepareAsync(DateOnly? from, DateOnly? to, string? webStore,
        string? status, string? sort, string? dir)
    {
        await cu.LoadAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var vm = new SalesReportViewModel
        {
            Company = cu.CurrentCompany!, From = from ?? new DateOnly(today.Year, today.Month, 1), To = to ?? today,
            WebStore = string.IsNullOrWhiteSpace(webStore) ? null : webStore.Trim(),
            Status = SalesReportViewModel.Statuses.FirstOrDefault(s => s == status?.Trim().ToUpperInvariant()),
            Sort = Sorts.Resolve(sort, dir)
        };
        var cid = vm.Company.CompanyId;
        vm.WebStoreOptions = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid).OrderBy(w => w.WebStoreId).Select(w => w.WebStoreId).ToListAsync();
        if (vm.From > vm.To) { vm.Error = "The From date is after the To date."; return (vm, null); }

        return (vm, Lines(db, cid, vm.From, vm.To, vm.WebStore, vm.Status));
    }

    /// <summary>The sales lines of one company with the order date in [from, to] (whole days), optionally one web store and one status.</summary>
    public static IQueryable<SalesLine> Lines(AppDbContext db, string companyId, DateOnly from, DateOnly to, string? webStore, string? status)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var query = db.SalesLines.AsNoTracking().Where(l => l.CompanyId == companyId && l.Header.OrderDate >= start && l.Header.OrderDate < end);
        if (webStore != null) query = query.Where(l => l.Header.WebStoreId == webStore);
        if (status != null) query = query.Where(l => l.Header.Status == status);
        return query;
    }

    /// <summary>Sorted lines → report rows (sort first: <see cref="Sorts"/>).</summary>
    public static IQueryable<Row> Rows(AppDbContext db, IQueryable<SalesLine> query, SortState sort) => Project(db, Sorts.Apply(query, sort));

    /// <summary>Orders, lines, base quantity and amount over all the given lines.</summary>
    public static async Task<(int Orders, int Lines, long BaseQuantity, decimal Amount)> TotalsAsync(IQueryable<SalesLine> query)
    {
        var t = await query.GroupBy(_ => 1).Select(g => new { Lines = g.Count(), Qty = g.Sum(l => (long)l.BaseQuantity), Amount = g.Sum(l => l.TotalPrice) }).FirstOrDefaultAsync();
        var orders = await query.Select(l => l.DocumentNo).Distinct().CountAsync();
        return (orders, t?.Lines ?? 0, t?.Qty ?? 0, t?.Amount ?? 0);
    }

    public static SortState ResolveSort(string? sort, string? dir) => Sorts.Resolve(sort, dir);

    private static IQueryable<Row> Project(AppDbContext db, IQueryable<SalesLine> ordered) => ordered.Select(l => new Row(l.Header.OrderDate, l.DocumentNo, l.Header.Status,
        l.Header.WebStoreId, db.CompanyWebStores.Where(w => w.WebStoreId == l.Header.WebStoreId).Select(w => w.Portal).FirstOrDefault(),
        l.Header.ExternalDocumentNo, l.Header.MarketPlaceOrderId, l.Header.CustomerName1, l.Header.Country, l.Header.LocalExport,
        l.DocumentLineNo, l.ItemNo, l.ItemName, l.Quantity, l.UOM, l.BaseQuantity, l.BaseUOM, l.UnitPrice, l.TotalPrice));
}
