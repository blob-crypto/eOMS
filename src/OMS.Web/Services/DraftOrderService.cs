using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>Finalizing a draft sales order: it is copied to tblSalesHeader/tblSalesLine as an OPEN sales order and the draft becomes FINALIZED.</summary>
public class DraftOrderService(AppDbContext db, InventoryService inventory)
{
    /// <summary>Status of a finalized draft, sales and purchase alike.</summary>
    public const string Finalized = "FINALIZED";

    /// <summary>Returns the new sales order number, or the reasons nothing was changed.</summary>
    public async Task<(string? DocumentNo, List<string> Errors)> FinalizeAsync(string companyId, string userId, string draftNo)
    {
        for (var attempt = 0; ; attempt++)
        {
            db.ChangeTracker.Clear();
            var draft = await db.SalesHeaderDrafts.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == draftNo);
            if (draft == null) return (null, ["Draft sales order not found."]);
            if (draft.Status != "OPEN") return (null, [$"{draftNo} is {draft.Status} and cannot be finalized."]);
            var errors = await CheckAsync(draft);
            if (errors.Count > 0) return (null, errors);

            var prefix = DocumentNumbers.Prefix("SO");
            var documentNo = DocumentNumbers.Next(prefix, await DocumentNumbers.LastSalesOrderAsync(db, companyId, prefix));
            var now = DateTime.UtcNow;

            // Every draft column exists on the sales order too, so they are copied by name; the rest is filled below.
            var order = new SalesHeader();
            db.Entry(order).CurrentValues.SetValues(draft);
            order.DocumentNo = documentNo;
            order.Status = "OPEN";
            order.DocumentDate = DateTime.Now;
            order.ActionTaken = "Finalize Draft SO";
            order.UpdatedOn = now; order.UpdatedBy = userId;
            // A draft has no Ship-To link and no weights: its typed address makes the order ad hoc, and the weights are worked out now.
            order.IsAdHoc = true;
            order.ShipToId = "";
            order.DraftDocumentNo = draft.DocumentNo;
            var itemIds = draft.Lines.Select(l => l.ItemNo).Distinct().ToList();
            var weights = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && itemIds.Contains(i.ItemNo))
                .Select(i => new { i.ItemNo, i.WeightKg, i.ShipmentWeightKg }).ToDictionaryAsync(i => i.ItemNo);
            order.TotalItemWeightKg = draft.Lines.Sum(l => weights[l.ItemNo].WeightKg * l.BaseQuantity);
            order.TotalShipWeight = draft.Lines.Sum(l => weights[l.ItemNo].ShipmentWeightKg * l.BaseQuantity);
            order.LocalExport = (await LocalExport.LoadAsync(db)).For(order.Country);
            db.SalesHeaders.Add(order);
            var no = 0;
            foreach (var l in draft.Lines.OrderBy(l => l.DocumentLineNo))
            {
                var line = new SalesLine();
                db.Entry(line).CurrentValues.SetValues(l);
                line.DocumentNo = documentNo;
                line.DocumentLineNo = no += DocumentLines.Step;
                line.DraftDocumentNo = draft.DocumentNo;
                line.DraftDocumentLineNo = l.DocumentLineNo.ToString();
                db.SalesLines.Add(line);
            }

            draft.Status = Finalized;
            draft.SalesDocumentNo = documentNo;
            draft.ActionTaken = "Finalize Draft SO";
            draft.UpdatedOn = now; draft.UpdatedBy = userId;

            // One save: the order is created and the draft closed together. Status is a concurrency token, so a draft cannot be finalized twice.
            try { await db.SaveChangesAsync(); return (documentNo, []); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return (null, [$"{draftNo} was changed by someone else and was not finalized."]); }
            catch (DbUpdateException) when (attempt < 3) { }   // someone else took this order number: try the next
        }
    }

    // A draft may be old, so what the sales order depends on is checked again.
    private async Task<List<string>> CheckAsync(SalesHeaderDraft d)
    {
        var errors = new List<string>();
        var cid = d.CompanyId;
        if (!await db.CompanyWebStores.AnyAsync(w => w.CompanyId == cid && w.WebStoreId == d.WebStoreId && w.Portal == WebStorePortals.Offline)) errors.Add($"Web store '{d.WebStoreId}' is not an offline web store. Edit the draft and choose one.");
        if (!await inventory.NonMrbLocationIds(cid).AnyAsync(l => l == d.LocationId)) errors.Add($"Location '{d.LocationId}' cannot be used on a sales order of this company. Edit the draft and choose one.");
        if (new[] { d.CustomerName1, d.Address1, d.PostalCode, d.Country }.Any(string.IsNullOrWhiteSpace)) errors.Add("Customer name, address line 1, postal code and country are required.");
        if (d.Lines.Count == 0) errors.Add("There are no item lines.");

        var ids = d.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemNo)).ToListAsync()).ToDictionary(i => i.ItemNo);
        var units = (await db.ItemUoms.AsNoTracking().Where(u => u.CompanyId == cid && ids.Contains(u.ItemNo)).ToListAsync()).ToDictionary(u => (u.ItemNo, u.UOM), u => u.Factor);
        foreach (var l in d.Lines.OrderBy(l => l.DocumentLineNo))
        {
            if (!items.TryGetValue(l.ItemNo, out var item)) { errors.Add($"Line {l.DocumentLineNo}: item {l.ItemNo} no longer exists."); continue; }
            var factor = l.UOM == item.UOM ? 1 : units.GetValueOrDefault((l.ItemNo, l.UOM ?? ""));
            if (l.BaseUOM != item.UOM || factor == 0 || (long)l.Quantity * factor != l.BaseQuantity)
                errors.Add($"Line {l.DocumentLineNo}: the units of item {l.ItemNo} have changed. Edit and save the draft, then finalize.");
        }
        return errors;
    }
}
