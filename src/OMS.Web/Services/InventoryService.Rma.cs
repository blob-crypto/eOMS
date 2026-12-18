using System.Data;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>Where one line of a customer return goes when it is received.</summary>
public record RmaReceipt(int DocumentLineNo, string LocationId, string BinCode, DateTime? ExpirationDate, string? CustomerLotRef);

public partial class InventoryService
{
    /// <summary>Receives a whole customer return: each line becomes a new lot in the location and bin chosen for it (any bin of a location
    /// granted to the company's stores, MRB included), with a SALES RETURN ledger row. All or nothing; empty result = received.</summary>
    public async Task<List<string>> ReceiveRmaAsync(string companyId, string userId, string documentNo, IReadOnlyList<RmaReceipt> receipt)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var rma = await db.RmaHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (rma == null) { errors.Add("Return not found."); return errors; }
        if (rma.Status != "OPEN") { errors.Add($"{documentNo} is {rma.Status}; only OPEN returns can be received."); return errors; }
        if (rma.Lines.Count == 0) { errors.Add("There are no item lines."); return errors; }

        var granted = await GrantedLocationIds(companyId).Distinct().ToListAsync();
        var bins = await db.LocationBins.AsNoTracking().Where(b => granted.Contains(b.LocationId)).ToListAsync();
        var ids = rma.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemNo)).ToListAsync())
            .ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var lotPrefix = DateTime.Today.ToString("yyyyMMdd");
        var lotSequence = await LastLotSequenceAsync(companyId, lotPrefix);
        var added = new List<RemainingQuantity>();
        var ledger = new List<ItemLedger>();

        foreach (var line in rma.Lines.OrderBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"Line {line.DocumentLineNo} ({line.ItemNo}): {m}");
            if (!items.TryGetValue(line.ItemNo, out var item)) { Fail("it is not an item of this company."); continue; }
            if (!string.IsNullOrEmpty(line.UOM) && !Same(line.UOM, item.UOM)) { Fail($"the item's base unit is now {item.UOM}, not {line.UOM}. Edit and save the return again."); continue; }
            if (line.Quantity < 1) { Fail("the quantity is not valid. Edit and save the return again."); continue; }
            var input = receipt.FirstOrDefault(r => r.DocumentLineNo == line.DocumentLineNo);
            if (input == null) { Fail("the line is missing from the form. Open the page again."); continue; }
            var bin = bins.FirstOrDefault(b => Same(b.LocationId, input.LocationId) && Same(b.BinCode, input.BinCode));
            if (bin == null) { Fail("choose a location and bin of this company's stores."); continue; }
            var expiry = NoExpiry;
            if (item.IsExpiry)
            {
                if (input.ExpirationDate is not { Year: > 1900 } date) { Fail("this item can expire: enter the expiry date."); continue; }
                expiry = date.Date;
            }
            var lotRef = (input.CustomerLotRef ?? "").Trim();
            if (lotRef.Length > 50) { Fail("the customer lot ref is limited to 50 characters."); continue; }

            var lot = lotPrefix + (++lotSequence).ToString("D6");
            line.LocationId = bin.LocationId; line.BinCode = bin.BinCode; line.LotNo = lot; line.ExpirationDate = expiry; line.CustomerLotRef = lotRef;
            added.Add(new RemainingQuantity
            {
                CompanyId = companyId, ItemNo = item.ItemNo, LocationId = bin.LocationId, BinCode = bin.BinCode, LotNo = lot,
                Quantity = line.Quantity, ExpirationDate = expiry, CustomerLotRef = lotRef, UpdatedBy = userId, UpdatedOn = now
            });
            ledger.Add(new ItemLedger
            {
                EntryType = EntryTypes.SalesReturn, DocumentNo = rma.DocumentNo, DocumentLineNo = line.DocumentLineNo.ToString(),
                RefDocumentNo = rma.SalesDocumentNo ?? "", Remarks = line.Reason ?? "",
                CompanyId = companyId, ItemNo = item.ItemNo, LocationId = bin.LocationId, BinCode = bin.BinCode, LotNo = lot,
                Quantity = line.Quantity, UOM = item.UOM, ExpirationDate = expiry, CustomerLotRef = lotRef, UpdatedBy = userId, UpdatedOn = now
            });
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }   // nothing saved; disposing the transaction rolls back

        rma.Status = "COMPLETED";
        rma.PostingDate = DateTime.Today;
        rma.ActionTaken = "Receive RMA";
        rma.UpdatedOn = now; rma.UpdatedBy = userId;
        db.RemainingQuantities.AddRange(added);
        db.ItemLedgers.AddRange(ledger);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return errors;
    }
}
