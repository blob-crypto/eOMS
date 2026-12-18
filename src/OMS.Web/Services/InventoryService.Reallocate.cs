using System.Data;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>Quantity (base unit) a sales order line takes from one stock row of the order's location.</summary>
public class LotPick
{
    public int DocumentLineNo { get; set; }
    public string? BinCode { get; set; }
    public string? LotNo { get; set; }
    public string? CustomerLotRef { get; set; }
    public int? Quantity { get; set; }
}

public partial class InventoryService
{
    /// <summary>Changes which bin / lot a RELEASED sales order's stock comes from: <paramref name="picks"/> replaces the order's reserved rows.
    /// Each line must still be picked in full, from the order's location. The order stays RELEASED; stock goes back to / leaves
    /// tblQuantityRemaining by the difference. All or nothing. Returns the reasons nothing was changed; empty = changed.</summary>
    public async Task<List<string>> ReallocateOrderAsync(string companyId, string userId, string documentNo, IReadOnlyList<LotPick> picks)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var order = await db.SalesHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) { errors.Add("Order not found."); return errors; }
        if (order.Status != "RELEASED") { errors.Add($"{documentNo} is {order.Status}; only RELEASED orders can have their bin / lot changed."); return errors; }

        var wanted = picks.Where(p => (p.Quantity ?? 0) != 0).ToList();
        if (wanted.Any(p => p.Quantity < 0)) { errors.Add("A quantity cannot be negative."); return errors; }
        if (wanted.Any(p => order.Lines.All(l => l.DocumentLineNo != p.DocumentLineNo))) { errors.Add("The order's lines have changed. Open the page again."); return errors; }

        var reserved = await db.ReservedQuantities.Where(r => r.CompanyId == companyId && r.DocumentNo == documentNo).ToListAsync();
        var ids = order.Lines.Select(l => l.ItemNo).Concat(reserved.Select(r => r.ItemNo)).Distinct().ToList();
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemNo)).ToListAsync();
        var now = DateTime.UtcNow;

        // What is reserved now, to tell whether anything actually changes.
        static string Key(int line, string bin, string lot, string lotRef) => $"{line}|{bin}|{lot}|{lotRef}".ToUpperInvariant();
        var before = reserved.GroupBy(r => Key(r.DocumentLineNo, r.BinCode, r.LotNo, r.CustomerLotRef)).ToDictionary(g => g.Key, g => g.Sum(r => (long)r.Quantity));
        var after = wanted.GroupBy(p => Key(p.DocumentLineNo, (p.BinCode ?? "").Trim(), (p.LotNo ?? "").Trim(), (p.CustomerLotRef ?? "").Trim()))
            .ToDictionary(g => g.Key, g => g.Sum(p => (long)p.Quantity!.Value));
        if (before.Count == after.Count && before.All(b => after.GetValueOrDefault(b.Key) == b.Value)) { errors.Add("Nothing was changed."); return errors; }

        // Put everything back first, so the order's own stock can be picked again.
        foreach (var r in reserved)
        {
            var row = stock.FirstOrDefault(s => Same(s.ItemNo, r.ItemNo) && Same(s.LocationId, r.LocationId) && Same(s.BinCode, r.BinCode)
                && Same(s.LotNo, r.LotNo) && Same(s.CustomerLotRef, r.CustomerLotRef));
            if (row == null)
            {
                row = new RemainingQuantity
                {
                    CompanyId = companyId, ItemNo = r.ItemNo, LocationId = r.LocationId, BinCode = r.BinCode, LotNo = r.LotNo,
                    ExpirationDate = r.ExpirationDate, CustomerLotRef = r.CustomerLotRef
                };
                stock.Add(row);
                db.RemainingQuantities.Add(row);
            }
            else if (row.ExpirationDate.Date != r.ExpirationDate.Date)
            { errors.Add($"{r.ItemNo}: {LotName(r.LotNo, r.CustomerLotRef)} in {r.LocationId} / {r.BinCode} now has a different expiry date, so the order cannot be changed."); continue; }
            if ((long)row.Quantity + r.Quantity > int.MaxValue) { errors.Add($"{r.ItemNo}: quantity is too large."); continue; }
            row.Quantity += r.Quantity;
            row.UpdatedBy = userId; row.UpdatedOn = now;
            db.ReservedQuantities.Remove(r);
        }

        foreach (var line in order.Lines.OrderBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"Line {line.DocumentLineNo} ({line.ItemNo}): {m}");
            var mine = wanted.Where(p => p.DocumentLineNo == line.DocumentLineNo).ToList();
            var total = mine.Sum(p => (long)p.Quantity!.Value);
            if (total != line.BaseQuantity) { Fail($"{total} picked, {line.BaseQuantity} needed."); continue; }
            foreach (var p in mine)
            {
                var bin = (p.BinCode ?? "").Trim(); var lot = (p.LotNo ?? "").Trim(); var lotRef = (p.CustomerLotRef ?? "").Trim();
                var row = stock.FirstOrDefault(s => Same(s.ItemNo, line.ItemNo) && Same(s.LocationId, order.LocationId) && Same(s.BinCode, bin)
                    && Same(s.LotNo, lot) && Same(s.CustomerLotRef, lotRef));
                if (row == null) { Fail($"there is no stock in {order.LocationId} / {bin} / {LotName(lot, lotRef)}."); continue; }
                var take = p.Quantity!.Value;
                if (take > row.Quantity) { Fail($"only {row.Quantity} available in {order.LocationId} / {bin} / {LotName(lot, lotRef)}; cannot take {take}."); continue; }
                row.Quantity -= take;
                row.UpdatedBy = userId; row.UpdatedOn = now;
                db.ReservedQuantities.Add(new ReservedQuantity
                {
                    CompanyId = companyId, DocumentNo = order.DocumentNo, DocumentLineNo = line.DocumentLineNo, ItemNo = row.ItemNo,
                    LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo, Quantity = take,
                    ExpirationDate = row.ExpirationDate, CustomerLotRef = row.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
                });
            }
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }   // nothing saved; disposing the transaction rolls back

        // Like release, this writes no ledger rows: the ledger is written when the order is completed.
        order.ActionTaken = "Change Bin/Lot SO";
        order.UpdatedOn = now; order.UpdatedBy = userId;
        db.Entry(order).Property(h => h.Status).IsModified = true;   // fails if the order was re-opened or posted meanwhile
        await SaveStockAsync(stock, []);
        await tx.CommitAsync();
        return errors;
    }
}
