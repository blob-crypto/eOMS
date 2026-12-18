using System.Data;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>Return to vendor (RTV): OPEN -> Release (stock reserved) -> Post (stock gone). Reserved and issued rows are shared with sales
/// orders (the document number tells them apart), so returns are counted as Reserved everywhere released sales orders are.</summary>
public partial class InventoryService
{
    /// <summary>Releases one OPEN return: moves each line's quantity from exactly the stock row it names into tblQuantityReserved.
    /// All lines or nothing. Returns the reasons nothing was changed; empty = released.</summary>
    public async Task<List<string>> ReleaseReturnAsync(string companyId, string userId, string documentNo)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var rtv = await db.RtvHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (rtv == null) { errors.Add("Return not found."); return errors; }
        if (rtv.Status != "OPEN") { errors.Add($"{documentNo} is {rtv.Status}; only OPEN returns can be released."); return errors; }
        if (rtv.Lines.Count == 0) { errors.Add("There are no item lines."); return errors; }

        var ids = rtv.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var units = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemNo))
            .ToDictionaryAsync(i => i.ItemNo, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemNo)).ToListAsync();
        var now = DateTime.UtcNow;

        foreach (var line in rtv.Lines.OrderBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"Line {line.DocumentLineNo} ({line.ItemNo}): {m}");
            var unit = units.GetValueOrDefault(line.ItemNo) ?? "";
            if (!Same(line.UOM ?? "", unit)) { Fail($"the item's base unit is now {unit}, not {line.UOM}. Edit and save the return again."); continue; }
            if (line.Quantity < 1) { Fail("the quantity is not valid."); continue; }
            var row = stock.FirstOrDefault(r => Same(r.ItemNo, line.ItemNo) && Same(r.LocationId, line.LocationId) && Same(r.BinCode, line.BinCode)
                && Same(r.LotNo, line.LotNo) && Same(r.CustomerLotRef, line.CustomerLotRef));
            if (row == null) { Fail(NoStock(stock, line.ItemNo, line.LocationId, line.BinCode, line.LotNo, line.CustomerLotRef)); continue; }
            if (line.Quantity > row.Quantity) { Fail($"only {row.Quantity} {unit} in {line.LocationId} / {line.BinCode} / {LotName(line.LotNo, line.CustomerLotRef)}; cannot return {line.Quantity}."); continue; }
            row.Quantity -= line.Quantity;
            row.UpdatedBy = userId; row.UpdatedOn = now;
            line.ExpirationDate = row.ExpirationDate;
            db.ReservedQuantities.Add(new ReservedQuantity
            {
                CompanyId = companyId, DocumentNo = rtv.DocumentNo, DocumentLineNo = line.DocumentLineNo, ItemNo = row.ItemNo,
                LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo, Quantity = line.Quantity,
                ExpirationDate = row.ExpirationDate, CustomerLotRef = row.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
            });
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }   // nothing saved; disposing the transaction rolls back

        rtv.Status = "RELEASED"; rtv.ActionTaken = "Release RTV"; rtv.UpdatedOn = now; rtv.UpdatedBy = userId;
        await SaveStockAsync(stock, []);
        await tx.CommitAsync();
        return errors;
    }

    /// <summary>Re-opens one RELEASED return: its reserved rows go back into tblQuantityRemaining and it is OPEN again. All or nothing.</summary>
    public async Task<List<string>> ReopenReturnAsync(string companyId, string userId, string documentNo)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var rtv = await db.RtvHeaders.FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (rtv == null) { errors.Add("Return not found."); return errors; }
        if (rtv.Status != "RELEASED") { errors.Add($"{documentNo} is {rtv.Status}; only RELEASED returns can be re-opened."); return errors; }

        var reserved = await db.ReservedQuantities.Where(r => r.CompanyId == companyId && r.DocumentNo == documentNo).OrderBy(r => r.ReservedId).ToListAsync();
        var ids = reserved.Select(r => r.ItemNo).Distinct().ToList();
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemNo)).ToListAsync();
        var now = DateTime.UtcNow;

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
            { errors.Add($"Line {r.DocumentLineNo} ({r.ItemNo}): {LotName(r.LotNo, r.CustomerLotRef)} in {r.LocationId} / {r.BinCode} now has a different expiry date, so the stock cannot be put back."); continue; }
            if ((long)row.Quantity + r.Quantity > int.MaxValue) { errors.Add($"Line {r.DocumentLineNo} ({r.ItemNo}): quantity is too large."); continue; }
            row.Quantity += r.Quantity;
            row.UpdatedBy = userId; row.UpdatedOn = now;
            db.ReservedQuantities.Remove(r);
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }

        rtv.Status = "OPEN"; rtv.ActionTaken = "Re-Open RTV"; rtv.UpdatedOn = now; rtv.UpdatedBy = userId;
        await SaveStockAsync(stock, []);
        await tx.CommitAsync();
        return errors;
    }

    /// <summary>Posts one RELEASED return: the reserved rows move to tblQuantityIssued, one negative PURCHASE RETURN ledger row is written
    /// for each, and the return is COMPLETED. It cannot be undone. All or nothing.</summary>
    public async Task<List<string>> PostReturnAsync(string companyId, string userId, string documentNo)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var rtv = await db.RtvHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (rtv == null) { errors.Add("Return not found."); return errors; }
        if (rtv.Status != "RELEASED") { errors.Add($"{documentNo} is {rtv.Status}; only RELEASED returns can be posted."); return errors; }

        var reserved = await db.ReservedQuantities.Where(r => r.CompanyId == companyId && r.DocumentNo == documentNo).OrderBy(r => r.ReservedId).ToListAsync();
        // What is set aside must still be exactly what the return lists.
        var matches = reserved.Count == rtv.Lines.Count && rtv.Lines.All(line =>
            reserved.Where(r => r.DocumentLineNo == line.DocumentLineNo && Same(r.ItemNo, line.ItemNo)).Sum(r => (long)r.Quantity) == line.Quantity);
        if (!matches) { errors.Add("The reserved stock does not match the return. Re-open and release it again."); return errors; }

        var now = DateTime.UtcNow;
        foreach (var r in reserved)
        {
            var line = rtv.Lines.First(l => l.DocumentLineNo == r.DocumentLineNo);
            db.ItemLedgers.Add(new ItemLedger
            {
                EntryType = EntryTypes.PurchaseReturn, DocumentNo = rtv.DocumentNo, DocumentLineNo = r.DocumentLineNo.ToString(),
                RefDocumentNo = rtv.PurchaseDocumentNo ?? "", CompanyId = companyId, ItemNo = r.ItemNo, LocationId = r.LocationId, BinCode = r.BinCode,
                LotNo = r.LotNo, Quantity = -r.Quantity, UOM = line.UOM ?? "", ExpirationDate = r.ExpirationDate, CustomerLotRef = r.CustomerLotRef,
                Remarks = line.Reason ?? "", UpdatedBy = userId, UpdatedOn = now
            });
            db.IssuedQuantities.Add(new IssuedQuantity
            {
                ReservedId = r.ReservedId, CompanyId = r.CompanyId, DocumentNo = r.DocumentNo, DocumentLineNo = r.DocumentLineNo, ItemNo = r.ItemNo,
                LocationId = r.LocationId, BinCode = r.BinCode, LotNo = r.LotNo, ExpirationDate = r.ExpirationDate, Quantity = r.Quantity,
                CustomerLotRef = r.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
            });
            db.ReservedQuantities.Remove(r);
        }
        rtv.Status = "COMPLETED"; rtv.PostingDate = DateTime.Today; rtv.ActionTaken = "Post RTV"; rtv.UpdatedOn = now; rtv.UpdatedBy = userId;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return errors;
    }
}
