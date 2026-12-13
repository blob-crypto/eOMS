using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>One lot (location + bin + lot + customer lot ref) of a picklist line's item. Pick = reserved for this order line (tblQuantityReserved);
/// AvailableQty = what is still free in tblQuantityRemaining. Quantities are in the item's base unit.</summary>
public record PickLot(string LocationId, string BinCode, string LotNo, DateTime ExpirationDate, string CustomerLotRef, int PickQty, int AvailableQty)
{
    public bool Pick => PickQty > 0;
}

public record PickLine(SalesLine Line, string Barcode, List<PickLot> Lots);

public record PickOrder(SalesHeader Order, List<PickLine> Lines);

/// <summary>One row of the summary: everything to take of one item from one location + bin + lot + customer lot ref, over all the orders
/// (base unit), with how much of it each order gets.</summary>
public record PickTotal(string LocationId, string BinCode, string ItemId, string ItemName, string LotNo, DateTime ExpirationDate, string CustomerLotRef,
    int Quantity, string Uom, List<(string DocumentNo, int Quantity)> Orders);

/// <summary>The picklist of some sales orders; Problems names the requested orders that were left out.</summary>
public record Picklist(List<PickOrder> Orders, List<string> Problems)
{
    /// <summary>The summary of all orders' lots to pick, in walking order: location, bin, item, lot.</summary>
    public List<PickTotal> Totals() => Orders
        .SelectMany(o => o.Lines.SelectMany(l => l.Lots.Where(x => x.Pick).Select(x => (o.Order.DocumentNo, l.Line, Lot: x))))
        .GroupBy(t => (Item: t.Line.ItemId.ToUpperInvariant(), Location: t.Lot.LocationId.ToUpperInvariant(), Bin: t.Lot.BinCode.ToUpperInvariant(),
            Lot: t.Lot.LotNo.ToUpperInvariant(), Ref: t.Lot.CustomerLotRef.ToUpperInvariant()))
        .OrderBy(g => g.Key.Location).ThenBy(g => g.Key.Bin).ThenBy(g => g.Key.Item).ThenBy(g => g.Key.Lot).ThenBy(g => g.Key.Ref)
        .Select(g =>
        {
            var (_, line, lot) = g.First();
            return new PickTotal(lot.LocationId, lot.BinCode, line.ItemId, line.ItemName ?? "", lot.LotNo, lot.ExpirationDate, lot.CustomerLotRef,
                g.Sum(t => t.Lot.PickQty), line.BaseUOM ?? "",
                g.GroupBy(t => t.DocumentNo).OrderBy(x => x.Key).Select(x => (x.Key, x.Sum(t => t.Lot.PickQty))).ToList());
        }).ToList();
}

/// <summary>Builds the picklist (screen and PDF) of released sales orders. Read only.</summary>
public class PicklistService(AppDbContext db)
{
    public async Task<Picklist> LoadAsync(string companyId, IEnumerable<string> documentNos)
    {
        var wanted = documentNos.Where(n => !string.IsNullOrEmpty(n)).Distinct().OrderBy(n => n).ToList();
        var orders = await db.SalesHeaders.AsNoTracking().Include(h => h.Lines)
            .Where(h => h.CompanyId == companyId && wanted.Contains(h.DocumentNo)).OrderBy(h => h.DocumentNo).ToListAsync();
        var problems = wanted.Where(n => !orders.Any(o => string.Equals(o.DocumentNo, n, StringComparison.OrdinalIgnoreCase)))
            .Select(n => $"{n} was not found.").ToList();
        problems.AddRange(orders.Where(o => o.Status != "RELEASED")
            .Select(o => $"{o.DocumentNo} is {o.Status}; only RELEASED orders have lots to pick."));
        orders = orders.Where(o => o.Status == "RELEASED").ToList();

        var numbers = orders.Select(o => o.DocumentNo).ToList();
        var itemIds = orders.SelectMany(o => o.Lines).Select(l => l.ItemId).Distinct().ToList();
        var reserved = (await db.ReservedQuantities.AsNoTracking().Where(r => r.CompanyId == companyId && numbers.Contains(r.DocumentNo)).ToListAsync())
            .ToLookup(r => (Up(r.DocumentNo), r.DocumentLineNo));
        var free = (await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == companyId && itemIds.Contains(r.ItemId) && r.Quantity > 0).ToListAsync())
            .ToLookup(r => Up(r.ItemId));
        var barcodes = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && itemIds.Contains(i.ItemId))
            .ToDictionaryAsync(i => i.ItemId, i => i.Barcode ?? "", StringComparer.OrdinalIgnoreCase);

        var result = orders.Select(o => new PickOrder(o, o.Lines.OrderBy(l => l.DocumentLineNo).Select(line =>
        {
            var lots = new Dictionary<(string, string, string, string), PickLot>();
            foreach (var r in reserved[(Up(o.DocumentNo), line.DocumentLineNo)])
            {
                var key = (Up(r.LocationId), Up(r.BinCode), Up(r.LotNo), Up(r.CustomerLotRef));
                lots[key] = lots.TryGetValue(key, out var lot) ? lot with { PickQty = lot.PickQty + r.Quantity }
                    : new PickLot(r.LocationId, r.BinCode, r.LotNo, r.ExpirationDate, r.CustomerLotRef, r.Quantity, 0);
            }
            foreach (var r in free[Up(line.ItemId)])
            {
                var key = (Up(r.LocationId), Up(r.BinCode), Up(r.LotNo), Up(r.CustomerLotRef));
                lots[key] = lots.TryGetValue(key, out var lot) ? lot with { AvailableQty = r.Quantity }
                    : new PickLot(r.LocationId, r.BinCode, r.LotNo, r.ExpirationDate, r.CustomerLotRef, 0, r.Quantity);
            }
            // Lots to pick first, then the others: the order's location first, earliest expiry (no date last), lot, bin.
            var sorted = lots.Values.OrderByDescending(l => l.Pick)
                .ThenByDescending(l => string.Equals(l.LocationId, o.LocationId, StringComparison.OrdinalIgnoreCase))
                .ThenBy(l => l.LocationId)
                .ThenBy(l => l.ExpirationDate.Year <= 1900 ? DateTime.MaxValue : l.ExpirationDate)
                .ThenBy(l => l.LotNo).ThenBy(l => l.BinCode).ThenBy(l => l.CustomerLotRef).ToList();
            return new PickLine(line, barcodes.GetValueOrDefault(line.ItemId) ?? "", sorted);
        }).ToList())).ToList();
        return new Picklist(result, problems);
    }

    private static string Up(string s) => s.ToUpperInvariant();
}
