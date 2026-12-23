using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;

namespace OMS.Web.Services;

/// <summary>Order numbers: code, two-digit year and a running number that restarts every year (SO-26-000001, DSO-26-000001). Sales and purchase
/// order numbers are shared by all companies and unique (unique index on DocumentNo); draft sales and purchase order numbers are shared too (key DocumentNo alone); stock document numbers are per company.</summary>
public static class DocumentNumbers
{
    public static string Prefix(string code) => $"{code}-{DateTime.Today:yy}-";

    public static string Next(string prefix, string? last) =>
        prefix + ((last != null && int.TryParse(Split(last).Base.AsSpan(prefix.Length), out var n) ? n : 0) + 1).ToString("D6");

    /// <summary>A split sales order is numbered base-1 ... base-9 (SO-26-000001-2). Part is 0 for a number that was never split.</summary>
    public static (string Base, int Part) Split(string documentNo) =>
        documentNo.Length > 2 && documentNo[^2] == '-' && documentNo[^1] is >= '1' and <= '9' ? (documentNo[..^2], documentNo[^1] - '0') : (documentNo, 0);

    /// <summary>Highest sales order number in use, counting numbers a finalized draft points to, so a deleted order's number is not handed to another one.</summary>
    public static async Task<string?> LastSalesOrderAsync(AppDbContext db, string prefix)
    {
        var order = await db.SalesHeaders.Where(h => h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);
        var drafted = await db.SalesHeaderDrafts.Where(h => h.SalesDocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.SalesDocumentNo);
        return string.CompareOrdinal(order, drafted) >= 0 ? order : drafted;
    }

    /// <summary>Highest draft sales order number (DSO-yy-000001) in use; the numbers are shared by all companies.</summary>
    public static Task<string?> LastDraftSalesAsync(AppDbContext db, string prefix) =>
        db.SalesHeaderDrafts.Where(h => h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);

    /// <summary>The same for draft purchase orders (DPO-yy-000001).</summary>
    public static Task<string?> LastDraftPurchaseAsync(AppDbContext db, string prefix) =>
        db.PurchaseHeaderDrafts.Where(h => h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);

    /// <summary>The same for returns to vendor (RTV-yy-000001).</summary>
    public static Task<string?> LastReturnAsync(AppDbContext db, string prefix) =>
        db.RtvHeaders.Where(h => h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);

    /// <summary>The same for customer returns (RMA-yy-000001).</summary>
    public static Task<string?> LastRmaAsync(AppDbContext db, string prefix) =>
        db.RmaHeaders.Where(h => h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);

    /// <summary>The same for purchase orders.</summary>
    public static async Task<string?> LastPurchaseOrderAsync(AppDbContext db, string prefix)
    {
        var order = await db.PurchaseHeaders.Where(h => h.DocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.DocumentNo);
        var drafted = await db.PurchaseHeaderDrafts.Where(h => h.PurchaseDocumentNo.StartsWith(prefix)).MaxAsync(h => (string?)h.PurchaseDocumentNo);
        return string.CompareOrdinal(order, drafted) >= 0 ? order : drafted;
    }
}

/// <summary>What the shared read-only order view (_OrderView) shows.</summary>
public record OrderViewData(OMS.Web.Models.SalesHeaderBase Order, IEnumerable<OMS.Web.Models.SalesLineBase> Lines, string? Portal, string Currency);

/// <summary>What the shared read-only purchase view (_PurchaseView) shows.</summary>
public record PurchaseViewData(OMS.Web.Models.PurchaseHeaderBase Order, IEnumerable<OMS.Web.Models.PurchaseLineBase> Lines);
