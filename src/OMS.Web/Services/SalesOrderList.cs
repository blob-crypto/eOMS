using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>The sales order grid shared by the Sales Orders list and SO Overview: same filters, ordering and totals.</summary>
public static class SalesOrderList
{
    public record Row(string DocumentNo, DateTime OrderDate, string WebStoreId, string? Portal, string? ExternalOrderNo, string? CustomerName,
        string Status, int Lines, int Qty, decimal Amount,
        string? Country, string CarrierName, string PackageTrackingNo, string MarketPlaceStatus, DateTime DocumentDate);

    public static async Task<(List<Row> Rows, Pager Pager, List<CompanyWebStore> WebStores)> LoadAsync(
        AppDbContext db, string companyId, string? q, string? webStore, int pageNo, int pageSize, string[]? statuses = null)
    {
        var webStores = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == companyId).OrderBy(w => w.WebStoreId).ToListAsync();
        var query = db.SalesHeaders.AsNoTracking().Where(h => h.CompanyId == companyId);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalOrderNo!.Contains(q) || h.CustomerName!.Contains(q));
        if (!string.IsNullOrEmpty(webStore)) query = query.Where(h => h.WebStoreId == webStore);
        if (statuses != null) query = query.Where(h => statuses.Contains(h.Status));
        var (rows, pager) = await query.OrderByDescending(h => h.OrderDate).ThenByDescending(h => h.DocumentNo)
            .Select(h => new
            {
                h.DocumentNo, h.OrderDate, h.WebStoreId, h.ExternalOrderNo, h.CustomerName, h.Status,
                h.Country, h.CarrierName, h.PackageTrackingNo, h.MarketPlaceStatus, h.DocumentDate,
                Lines = h.Lines.Count, Qty = h.Lines.Sum(l => (int?)l.Quantity) ?? 0, Amount = h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m
            }).ToPagedAsync(pageNo, pageSize);
        var portals = webStores.ToDictionary(w => w.WebStoreId, w => w.Portal);
        return (rows.Select(r => new Row(r.DocumentNo, r.OrderDate, r.WebStoreId, portals.GetValueOrDefault(r.WebStoreId), r.ExternalOrderNo, r.CustomerName,
            r.Status, r.Lines, r.Qty, r.Amount, r.Country, r.CarrierName, r.PackageTrackingNo, r.MarketPlaceStatus, r.DocumentDate)).ToList(), pager, webStores);
    }
}
