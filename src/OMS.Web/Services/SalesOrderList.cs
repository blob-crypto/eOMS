using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>The sales order grid shared by the Sales Orders list and SO Overview: same filters, ordering and totals.</summary>
public static class SalesOrderList
{
    public record Row(string DocumentNo, DateTime OrderDate, string WebStoreId, string? Portal, string? ExternalDocumentNo, string? CustomerName,
        string Status, int Lines, int Qty, decimal Amount,
        string? Country, string CarrierName, string PackageTrackingNo, string MarketPlaceStatus, DateTime DocumentDate);

    /// <summary>Sort keys the grids accept (?sort=): the Sales Orders list and SO Overview each show a subset as headings.
    /// The default is the newest order date first; the document number breaks ties in the same direction.</summary>
    public const string SortDocumentNo = "documentno", SortDate = "date", SortDocumentDate = "documentdate", SortExternal = "external",
        SortWebStore = "webstore", SortCustomer = "customer", SortCountry = "country", SortCarrier = "carrier", SortTracking = "tracking",
        SortMarketPlaceStatus = "mpstatus", SortLines = "lines", SortQty = "qty", SortAmount = "amount", SortStatus = "status";

    private static readonly SortMap<SalesHeader> Sorts = new SortMap<SalesHeader>(SortDate, true)
        .Add(SortDocumentNo, h => h.DocumentNo).Add(SortDate, h => h.OrderDate).Add(SortDocumentDate, h => h.DocumentDate)
        .Add(SortExternal, h => h.ExternalDocumentNo).Add(SortWebStore, h => h.WebStoreId).Add(SortCustomer, h => h.CustomerName)
        .Add(SortCountry, h => h.Country).Add(SortCarrier, h => h.CarrierName).Add(SortTracking, h => h.PackageTrackingNo)
        .Add(SortMarketPlaceStatus, h => h.MarketPlaceStatus).Add(SortLines, h => h.Lines.Count)
        .Add(SortQty, h => h.Lines.Sum(l => (int?)l.Quantity) ?? 0).Add(SortAmount, h => h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m)
        .Add(SortStatus, h => h.Status)
        .TieBreak(h => h.DocumentNo);

    public static SortState Sort(string? sort, string? dir) => Sorts.Resolve(sort, dir);

    public static async Task<(List<Row> Rows, Pager Pager, List<CompanyWebStore> WebStores)> LoadAsync(
        AppDbContext db, string companyId, string? q, string? webStore, int pageNo, int pageSize, string[]? statuses = null, SortState? sort = null)
    {
        sort ??= Sort(null, null);
        var webStores = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == companyId).OrderBy(w => w.WebStoreId).ToListAsync();
        var query = db.SalesHeaders.AsNoTracking().Where(h => h.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalDocumentNo!.Contains(q) || h.CustomerName!.Contains(q));
        if (!string.IsNullOrEmpty(webStore)) query = query.Where(h => h.WebStoreId == webStore);
        if (statuses != null) query = query.Where(h => statuses.Contains(h.Status));
        var (rows, pager) = await Sorts.Apply(query, sort)
            .Select(h => new
            {
                h.DocumentNo, h.OrderDate, h.WebStoreId, h.ExternalDocumentNo, h.CustomerName, h.Status,
                h.Country, h.CarrierName, h.PackageTrackingNo, h.MarketPlaceStatus, h.DocumentDate,
                Lines = h.Lines.Count, Qty = h.Lines.Sum(l => (int?)l.Quantity) ?? 0, Amount = h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m
            }).ToPagedAsync(pageNo, pageSize);
        var portals = webStores.ToDictionary(w => w.WebStoreId, w => w.Portal);
        return (rows.Select(r => new Row(r.DocumentNo, r.OrderDate, r.WebStoreId, portals.GetValueOrDefault(r.WebStoreId), r.ExternalDocumentNo, r.CustomerName,
            r.Status, r.Lines, r.Qty, r.Amount, r.Country, r.CarrierName, r.PackageTrackingNo, r.MarketPlaceStatus, r.DocumentDate)).ToList(), pager, webStores);
    }
}
