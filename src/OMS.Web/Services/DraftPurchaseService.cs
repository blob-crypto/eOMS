using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>Finalizing a draft purchase order: it is copied to tblPurchaseHeader/tblPurchaseLine as an OPEN purchase order and the draft becomes FINALIZED.
/// Stock does not change until the purchase order is received.</summary>
public class DraftPurchaseService(AppDbContext db, InventoryService inventory)
{

    /// <summary>Returns the new purchase order number, or the reasons nothing was changed.</summary>
    public async Task<(string? DocumentNo, List<string> Errors)> FinalizeAsync(string companyId, string userId, string draftNo)
    {
        for (var attempt = 0; ; attempt++)
        {
            db.ChangeTracker.Clear();
            var draft = await db.PurchaseHeaderDrafts.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == draftNo);
            if (draft == null) return (null, ["Draft purchase order not found."]);
            if (draft.Status != "OPEN") return (null, [$"{draftNo} is {draft.Status} and cannot be finalized."]);
            var errors = await CheckAsync(draft);
            if (errors.Count > 0) return (null, errors);

            var prefix = DocumentNumbers.Prefix("PO");
            var documentNo = DocumentNumbers.Next(prefix, await DocumentNumbers.LastPurchaseOrderAsync(db, companyId, prefix));
            var now = DateTime.UtcNow;

            // Every draft column exists on the purchase order too, so they are copied by name.
            var order = new PurchaseHeader();
            db.Entry(order).CurrentValues.SetValues(draft);
            order.DocumentNo = documentNo;
            order.DraftDocumentNo = draft.DocumentNo;
            order.Status = "OPEN";
            order.DocumentDate = DateTime.Now;
            order.ActionTaken = "Finalize Draft PO";
            order.UpdatedOn = now; order.UpdatedBy = userId;
            db.PurchaseHeaders.Add(order);
            var no = 0;
            foreach (var l in draft.Lines.OrderBy(l => l.DocumentLineNo))
            {
                var line = new PurchaseLine();
                db.Entry(line).CurrentValues.SetValues(l);
                line.DocumentNo = documentNo;
                line.DocumentLineNo = no += DocumentLines.Step;
                line.DraftDocumentNo = draft.DocumentNo;
                line.DraftDocumentLineNo = l.DocumentLineNo.ToString();
                db.PurchaseLines.Add(line);
            }

            draft.Status = DraftOrderService.Finalized;
            draft.PurchaseDocumentNo = documentNo;
            draft.ActionTaken = "Finalize Draft PO";
            draft.UpdatedOn = now; draft.UpdatedBy = userId;

            // One save: the order is created and the draft closed together. Status is a concurrency token, so a draft cannot be finalized twice.
            try { await db.SaveChangesAsync(); return (documentNo, []); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return (null, [$"{draftNo} was changed by someone else and was not finalized."]); }
            catch (DbUpdateException) when (attempt < 3) { }   // someone else took this order number: try the next
        }
    }

    // A draft may be old, so what the purchase order depends on is checked again.
    private async Task<List<string>> CheckAsync(PurchaseHeaderDraft d)
    {
        var errors = new List<string>();
        var cid = d.CompanyId;
        if (!await inventory.NonMrbLocationIds(cid).AnyAsync(l => l == d.LocationId)) errors.Add($"Location '{d.LocationId}' is not a receiving location of this company's stores. Edit the draft and choose one.");
        if (new[] { d.SupplierName, d.Address1, d.PostalCode, d.Country }.Any(string.IsNullOrWhiteSpace)) errors.Add("Supplier name, address line 1, postal code and country are required.");
        if (d.Lines.Count == 0) errors.Add("There are no item lines.");

        var ids = d.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemNo)).ToListAsync()).ToDictionary(i => i.ItemNo);
        var units = (await db.ItemUoms.AsNoTracking().Where(u => u.CompanyId == cid && ids.Contains(u.ItemNo)).ToListAsync()).ToDictionary(u => (u.ItemNo, u.UOM), u => u.Factor);
        foreach (var l in d.Lines.OrderBy(l => l.DocumentLineNo))
        {
            if (!items.TryGetValue(l.ItemNo, out var item) || !item.IsActive) { errors.Add($"Line {l.DocumentLineNo}: item {l.ItemNo} is no longer active."); continue; }
            var factor = l.UOM == item.UOM ? 1 : units.GetValueOrDefault((l.ItemNo, l.UOM ?? ""));
            if (l.BaseUOM != item.UOM || factor == 0 || (long)l.Quantity * factor != l.BaseQuantity)
                errors.Add($"Line {l.DocumentLineNo}: the units of item {l.ItemNo} have changed. Edit and save the draft, then finalize.");
        }
        return errors;
    }
}
