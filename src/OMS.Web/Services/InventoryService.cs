using System.Data;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>One line of an inventory adjustment. Quantity is always positive and in the item's base unit; Direction says which way it goes.</summary>
public class AdjustmentLine
{
    public string? ItemId { get; set; }
    public string? Direction { get; set; }   // "+" increase, "-" decrease
    public string? LocationId { get; set; }
    public string? BinCode { get; set; }
    public string? LotNo { get; set; }       // increase: blank = new lot
    public int? Quantity { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string? CustomerLotRef { get; set; }
    public string? Remarks { get; set; }
}

/// <summary>One line of a transfer: Quantity (base unit) of the stock row (item, LocationId, BinCode, LotNo) moves to ToLocationId / ToBinCode.</summary>
public class TransferLine
{
    public string? ItemId { get; set; }
    public string? LocationId { get; set; }
    public string? BinCode { get; set; }
    public string? LotNo { get; set; }
    public string? ToLocationId { get; set; }
    public string? ToBinCode { get; set; }
    public int? Quantity { get; set; }
    public string? Remarks { get; set; }
}

/// <summary>The only place that changes stock: tblQuantityRemaining and tblItemLedger are written together in one transaction.</summary>
public class InventoryService(AppDbContext db)
{
    private static readonly DateTime NoExpiry = new(1900, 1, 1);

    /// <summary>Locations a company may add stock to: those granted to its stores.</summary>
    public IQueryable<string> GrantedLocationIds(string companyId) =>
        db.LocationStores.Where(ls => db.CompanyStores.Any(s => s.StoreId == ls.StoreId && s.CompanyId == companyId)).Select(ls => ls.LocationId);

    /// <summary>Posts all lines or none. Returns the document number, or the reasons nothing was posted.</summary>
    public async Task<(string? DocumentNo, List<string> Errors)> PostAdjustmentAsync(string companyId, string userId, IReadOnlyList<AdjustmentLine> lines)
    {
        var errors = new List<string>();
        if (lines.Count == 0) { errors.Add("Add at least one line."); return (null, errors); }

        // Serializable: nobody else can change the stock rows we check until we commit.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var itemIds = lines.Select(l => (l.ItemId ?? "").Trim()).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && itemIds.Contains(i.ItemId)).ToListAsync())
            .ToDictionary(i => i.ItemId, StringComparer.OrdinalIgnoreCase);
        var ids = items.Values.Select(i => i.ItemId).ToList();
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemId)).ToListAsync();
        var granted = GrantedLocationIds(companyId);
        var activeBins = await db.LocationBins.AsNoTracking().Where(b => b.IsActiveBin && granted.Contains(b.LocationId)).ToListAsync();

        var documentNo = await NextDocumentNoAsync(companyId, "ADJ");
        var lotPrefix = DateTime.Today.ToString("yyyyMMdd");
        var lotSeq = await LastLotSequenceAsync(companyId, lotPrefix);
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();

        for (var n = 1; n <= lines.Count; n++)
        {
            var l = lines[n - 1];
            void Fail(string m) => errors.Add($"Line {n}: {m}");
            if (!items.TryGetValue((l.ItemId ?? "").Trim(), out var item)) { Fail($"'{l.ItemId}' is not an item of this company."); continue; }
            if (l.Direction is not ("+" or "-")) { Fail("choose Increase or Decrease."); continue; }
            if (l.Quantity is null or < 1) { Fail("quantity must be at least 1."); continue; }
            var qty = l.Quantity.Value;
            var location = (l.LocationId ?? "").Trim();
            var bin = (l.BinCode ?? "").Trim();
            var lot = (l.LotNo ?? "").Trim();
            var remarks = (l.Remarks ?? "").Trim();
            var custRef = (l.CustomerLotRef ?? "").Trim();
            if (location.Length == 0 || bin.Length == 0) { Fail("choose a location and bin."); continue; }
            if (lot.Length > 50 || custRef.Length > 50 || remarks.Length > 50) { Fail("lot number, customer lot ref and remarks are limited to 50 characters."); continue; }

            var row = lot.Length == 0 ? null : stock.FirstOrDefault(r => Same(r.ItemId, item.ItemId) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot));

            if (l.Direction == "-")
            {
                if (row == null) { Fail($"there is no stock of {item.ItemId} in {location} / {bin} / lot {lot}."); continue; }
                if (qty > row.Quantity) { Fail($"only {row.Quantity} {item.UOM} of {item.ItemId} in {location} / {bin} / lot {lot}; cannot remove {qty}."); continue; }
                row.Quantity -= qty;
            }
            else
            {
                if (row == null)
                {
                    var target = activeBins.FirstOrDefault(b => Same(b.LocationId, location) && Same(b.BinCode, bin));
                    if (target == null) { Fail($"{location} / {bin} is not an active bin in a location of this company's stores."); continue; }
                    if (item.IsExpiry && (l.ExpirationDate == null || l.ExpirationDate.Value.Year <= 1900)) { Fail($"{item.ItemId} can expire: enter the expiry date."); continue; }
                    if (lot.Length == 0) lot = lotPrefix + (++lotSeq).ToString("D6");
                    row = new RemainingQuantity
                    {
                        CompanyId = companyId, ItemId = item.ItemId, LocationId = target.LocationId, BinCode = target.BinCode, LotNo = lot,
                        ExpirationDate = item.IsExpiry ? l.ExpirationDate!.Value.Date : NoExpiry, CustomerLotRef = custRef
                    };
                    stock.Add(row);
                    db.RemainingQuantities.Add(row);
                }
                // An existing lot keeps its own expiry date and customer lot ref.
                if ((long)row.Quantity + qty > int.MaxValue) { Fail("quantity is too large."); continue; }
                row.Quantity += qty;
            }
            row.UpdatedBy = userId; row.UpdatedOn = now;

            ledger.Add(new ItemLedger
            {
                EntryType = l.Direction == "+" ? EntryTypes.PositiveAdjustment : EntryTypes.NegativeAdjustment,
                DocumentNo = documentNo, DocumentLineNo = n.ToString(),
                CompanyId = companyId, ItemId = item.ItemId, LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo,
                Quantity = l.Direction == "+" ? qty : -qty, UOM = item.UOM, ExpirationDate = row.ExpirationDate, CustomerLotRef = row.CustomerLotRef,
                Remarks = remarks, UpdatedBy = userId, UpdatedOn = now
            });
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return (null, errors); }   // disposing the transaction rolls back

        await SaveStockAsync(stock, ledger);
        await tx.CommitAsync();
        return (documentNo, errors);
    }

    /// <summary>Moves stock between bins and/or locations. Posts all lines or none. Each line writes a NEGATIVE TRANSFER (source) and a POSITIVE TRANSFER (destination) ledger entry.</summary>
    public async Task<(string? DocumentNo, List<string> Errors)> PostTransferAsync(string companyId, string userId, IReadOnlyList<TransferLine> lines)
    {
        var errors = new List<string>();
        if (lines.Count == 0) { errors.Add("Add at least one line."); return (null, errors); }

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var itemIds = lines.Select(l => (l.ItemId ?? "").Trim()).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && itemIds.Contains(i.ItemId)).ToListAsync())
            .ToDictionary(i => i.ItemId, StringComparer.OrdinalIgnoreCase);
        var ids = items.Values.Select(i => i.ItemId).ToList();
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemId)).ToListAsync();
        // The destination is any bin (active or not) of a location granted to one of the company's stores.
        var granted = await GrantedLocationIds(companyId).Distinct().ToListAsync();
        var bins = await db.LocationBins.AsNoTracking().Where(b => granted.Contains(b.LocationId)).ToListAsync();

        var documentNo = await NextDocumentNoAsync(companyId, "TRF");
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();

        for (var n = 1; n <= lines.Count; n++)
        {
            var l = lines[n - 1];
            void Fail(string m) => errors.Add($"Line {n}: {m}");
            if (!items.TryGetValue((l.ItemId ?? "").Trim(), out var item)) { Fail($"'{l.ItemId}' is not an item of this company."); continue; }
            if (l.Quantity is null or < 1) { Fail("quantity must be at least 1."); continue; }
            var qty = l.Quantity.Value;
            var fromLocation = (l.LocationId ?? "").Trim();
            var fromBin = (l.BinCode ?? "").Trim();
            var lot = (l.LotNo ?? "").Trim();
            var toLocation = (l.ToLocationId ?? "").Trim();
            var toBin = (l.ToBinCode ?? "").Trim();
            var remarks = (l.Remarks ?? "").Trim();
            if (fromLocation.Length == 0 || fromBin.Length == 0) { Fail("choose the location and bin to move from."); continue; }
            if (toLocation.Length == 0 || toBin.Length == 0) { Fail("choose the destination bin."); continue; }
            if (remarks.Length > 50) { Fail("remarks are limited to 50 characters."); continue; }
            if (Same(fromLocation, toLocation) && Same(fromBin, toBin)) { Fail("the destination is the same as the source."); continue; }
            if (!granted.Any(g => Same(g, toLocation))) { Fail($"{toLocation} is not a location of this company's stores."); continue; }

            RemainingQuantity? Find(string location, string bin) =>
                stock.FirstOrDefault(r => Same(r.ItemId, item.ItemId) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot));
            var from = Find(fromLocation, fromBin);
            if (from == null) { Fail(lot.Length == 0 ? "choose the lot to move." : $"there is no stock of {item.ItemId} in {fromLocation} / {fromBin} / lot {lot}."); continue; }
            if (qty > from.Quantity) { Fail($"only {from.Quantity} {item.UOM} of {item.ItemId} in {fromLocation} / {fromBin} / lot {lot}; cannot move {qty}."); continue; }

            var to = Find(toLocation, toBin);
            if (to == null)
            {
                var target = bins.FirstOrDefault(b => Same(b.LocationId, toLocation) && Same(b.BinCode, toBin));
                if (target == null) { Fail($"{toLocation} / {toBin} is not a bin of that location."); continue; }
                to = new RemainingQuantity
                {
                    CompanyId = companyId, ItemId = item.ItemId, LocationId = target.LocationId, BinCode = target.BinCode, LotNo = from.LotNo,
                    ExpirationDate = from.ExpirationDate, CustomerLotRef = from.CustomerLotRef
                };
                stock.Add(to);
                db.RemainingQuantities.Add(to);
            }
            else if (to.Quantity > 0 && to.ExpirationDate.Date != from.ExpirationDate.Date)
            { Fail($"lot {lot} in {toLocation} / {toBin} has a different expiry date, so the two cannot be combined."); continue; }
            else if (to.Quantity == 0) { to.ExpirationDate = from.ExpirationDate; to.CustomerLotRef = from.CustomerLotRef; }
            if ((long)to.Quantity + qty > int.MaxValue) { Fail("quantity is too large."); continue; }

            from.Quantity -= qty;
            to.Quantity += qty;
            from.UpdatedBy = to.UpdatedBy = userId; from.UpdatedOn = to.UpdatedOn = now;

            ItemLedger Entry(string type, RemainingQuantity row, int signed) => new()
            {
                EntryType = type, DocumentNo = documentNo, DocumentLineNo = n.ToString(),
                CompanyId = companyId, ItemId = item.ItemId, LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo,
                Quantity = signed, UOM = item.UOM, ExpirationDate = row.ExpirationDate, CustomerLotRef = row.CustomerLotRef,
                Remarks = remarks, UpdatedBy = userId, UpdatedOn = now
            };
            ledger.Add(Entry(EntryTypes.NegativeTransfer, from, -qty));
            ledger.Add(Entry(EntryTypes.PositiveTransfer, to, qty));
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return (null, errors); }

        await SaveStockAsync(stock, ledger);
        await tx.CommitAsync();
        return (documentNo, errors);
    }

    /// <summary>Releases one OPEN sales order: moves the base quantity of every line from tblQuantityRemaining to tblQuantityReserved,
    /// taking stock only from the order's location, lowest lot number (oldest) first, and sets the order to RELEASED.
    /// All lines or nothing. Returns the reasons nothing was changed; empty = released.</summary>
    public async Task<List<string>> ReleaseOrderAsync(string companyId, string userId, string documentNo)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var order = await db.SalesHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) { errors.Add("order not found."); return errors; }
        if (order.Status != "OPEN") { errors.Add($"it is {order.Status}; only OPEN orders can be released."); return errors; }
        if (order.LocationId.Length == 0) { errors.Add("it has no location. Edit the order and choose one."); return errors; }
        if (order.Lines.Count == 0) { errors.Add("it has no item lines."); return errors; }

        var ids = order.Lines.Select(l => l.ItemId).Distinct().ToList();
        var units = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemId))
            .ToDictionaryAsync(i => i.ItemId, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && r.LocationId == order.LocationId && ids.Contains(r.ItemId)).ToListAsync();
        var oldestFirst = stock.OrderBy(r => r.LotNo, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.BinCode, StringComparer.OrdinalIgnoreCase).ToList();
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();
        var storeId = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == order.WebStoreId).Select(w => w.StoreId).FirstOrDefaultAsync() ?? "";

        foreach (var line in order.Lines.OrderBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"line {line.DocumentLineNo} ({line.ItemId}): {m}");
            var unit = units.GetValueOrDefault(line.ItemId) ?? "";
            // BaseQuantity was worked out in the item's base unit at the time the order was saved.
            if (!string.IsNullOrEmpty(line.BaseUOM) && !Same(line.BaseUOM, unit)) { Fail($"the item's base unit is now {unit}, not {line.BaseUOM}. Edit and save the order again."); continue; }
            var needed = line.BaseQuantity;
            if (needed < 1) { Fail("the quantity is not valid. Edit and save the order again."); continue; }

            var taken = 0;
            foreach (var row in oldestFirst.Where(r => r.Quantity > 0 && Same(r.ItemId, line.ItemId)))
            {
                var take = Math.Min(row.Quantity, needed - taken);
                row.Quantity -= take;
                row.UpdatedBy = userId; row.UpdatedOn = now;
                taken += take;
                db.ReservedQuantities.Add(new ReservedQuantity
                {
                    CompanyId = companyId, DocumentNo = order.DocumentNo, DocumentLineNo = line.DocumentLineNo, ItemId = row.ItemId,
                    LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo, Quantity = take,
                    ExpirationDate = row.ExpirationDate, CustomerLotRef = row.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
                });
                ledger.Add(new ItemLedger
                {
                    EntryType = EntryTypes.Reserved, DocumentNo = order.DocumentNo, DocumentLineNo = line.DocumentLineNo.ToString(),
                    CompanyId = companyId, StoreId = storeId, WebStoreId = order.WebStoreId, ItemId = row.ItemId,
                    LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo, Quantity = -take, UOM = unit,
                    ExpirationDate = row.ExpirationDate, CustomerLotRef = row.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
                });
                if (taken == needed) break;
            }
            if (taken < needed) Fail($"not enough stock in {order.LocationId}: needs {needed} {unit}, only {taken} available.");
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }   // nothing saved; disposing the transaction rolls back

        order.Status = "RELEASED";
        order.ActionTaken = "Release SO";
        order.UpdatedOn = now; order.UpdatedBy = userId;
        await SaveStockAsync(stock, ledger);
        await tx.CommitAsync();
        return errors;
    }

    /// <summary>Re-opens one RELEASED sales order: puts its tblQuantityReserved rows back into tblQuantityRemaining (same location, bin and lot)
    /// and sets the order to OPEN. All rows or nothing. Returns the reasons nothing was changed; empty = re-opened.</summary>
    public async Task<List<string>> ReopenOrderAsync(string companyId, string userId, string documentNo)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var order = await db.SalesHeaders.FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) { errors.Add("order not found."); return errors; }
        if (order.Status != "RELEASED") { errors.Add($"it is {order.Status}; only RELEASED orders can be re-opened."); return errors; }

        var reserved = await db.ReservedQuantities.Where(r => r.CompanyId == companyId && r.DocumentNo == documentNo).OrderBy(r => r.ReservedId).ToListAsync();
        var ids = reserved.Select(r => r.ItemId).Distinct().ToList();
        var units = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemId))
            .ToDictionaryAsync(i => i.ItemId, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemId)).ToListAsync();
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();
        var storeId = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == order.WebStoreId).Select(w => w.StoreId).FirstOrDefaultAsync() ?? "";

        foreach (var r in reserved)
        {
            var row = stock.FirstOrDefault(s => Same(s.ItemId, r.ItemId) && Same(s.LocationId, r.LocationId) && Same(s.BinCode, r.BinCode) && Same(s.LotNo, r.LotNo));
            if (row == null)
            {
                row = new RemainingQuantity
                {
                    CompanyId = companyId, ItemId = r.ItemId, LocationId = r.LocationId, BinCode = r.BinCode, LotNo = r.LotNo,
                    ExpirationDate = r.ExpirationDate, CustomerLotRef = r.CustomerLotRef
                };
                stock.Add(row);
                db.RemainingQuantities.Add(row);
            }
            else if (row.ExpirationDate.Date != r.ExpirationDate.Date)
            { errors.Add($"line {r.DocumentLineNo} ({r.ItemId}): lot {r.LotNo} in {r.LocationId} / {r.BinCode} now has a different expiry date, so the stock cannot be put back."); continue; }
            if ((long)row.Quantity + r.Quantity > int.MaxValue) { errors.Add($"line {r.DocumentLineNo} ({r.ItemId}): quantity is too large."); continue; }

            row.Quantity += r.Quantity;
            row.UpdatedBy = userId; row.UpdatedOn = now;
            db.ReservedQuantities.Remove(r);
            ledger.Add(new ItemLedger
            {
                EntryType = EntryTypes.ReOpen, DocumentNo = order.DocumentNo, DocumentLineNo = r.DocumentLineNo.ToString(),
                CompanyId = companyId, StoreId = storeId, WebStoreId = order.WebStoreId, ItemId = r.ItemId,
                LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo, Quantity = r.Quantity, UOM = units.GetValueOrDefault(r.ItemId) ?? "",
                ExpirationDate = r.ExpirationDate, CustomerLotRef = r.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
            });
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }   // nothing saved; disposing the transaction rolls back

        order.Status = "OPEN";
        order.ActionTaken = "Re-Open SO";
        order.UpdatedOn = now; order.UpdatedBy = userId;
        await SaveStockAsync(stock, ledger);
        await tx.CommitAsync();
        return errors;
    }

    // Emptied stock rows are removed; the ledger keeps the history.
    private async Task SaveStockAsync(List<RemainingQuantity> stock, List<ItemLedger> ledger)
    {
        foreach (var empty in stock.Where(r => r.Quantity == 0))
        {
            var e = db.Entry(empty);
            e.State = e.State == EntityState.Added ? EntityState.Detached : EntityState.Deleted;
        }
        db.ItemLedgers.AddRange(ledger);
        await db.SaveChangesAsync();
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // ADJ-26-000001 / TRF-26-000001: two-digit year and a running number per company that restarts every year.
    private async Task<string> NextDocumentNoAsync(string companyId, string code)
    {
        var prefix = $"{code}-{DateTime.Today:yy}-";
        var last = await db.ItemLedgers.Where(x => x.CompanyId == companyId && x.DocumentNo.StartsWith(prefix))
            .OrderByDescending(x => x.DocumentNo).Select(x => x.DocumentNo).FirstOrDefaultAsync();
        var n = last != null && int.TryParse(last.AsSpan(prefix.Length), out var v) ? v : 0;
        return prefix + (n + 1).ToString("D6");
    }

    // New lots are yyyyMMdd + 6 digits; the ledger is checked too so an emptied lot number is not reused.
    private async Task<int> LastLotSequenceAsync(string companyId, string prefix)
    {
        var lots = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && r.LotNo.StartsWith(prefix)).Select(r => r.LotNo)
            .Union(db.ItemLedgers.Where(x => x.CompanyId == companyId && x.LotNo.StartsWith(prefix)).Select(x => x.LotNo)).ToListAsync();
        return lots.Select(x => int.TryParse(x.AsSpan(prefix.Length), out var v) ? v : 0).DefaultIfEmpty(0).Max();
    }
}
