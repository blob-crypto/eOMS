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
    public string? LotNo { get; set; }       // always an existing lot: adjustments never create one
    public string? CustomerLotRef { get; set; }   // part of the stock row's key; "" = no ref
    public int? Quantity { get; set; }
    public string? Remarks { get; set; }
}

/// <summary>One line of a transfer: Quantity (base unit) of the stock row (item, LocationId, BinCode, LotNo, CustomerLotRef) moves to ToLocationId / ToBinCode.</summary>
public class TransferLine
{
    public string? ItemId { get; set; }
    public string? LocationId { get; set; }
    public string? BinCode { get; set; }
    public string? LotNo { get; set; }
    public string? CustomerLotRef { get; set; }
    public string? ToLocationId { get; set; }
    public string? ToBinCode { get; set; }
    public int? Quantity { get; set; }
    public string? Remarks { get; set; }
}

/// <summary>Where one purchase order line goes when it is received. The lot number is assigned by the system.</summary>
public class ReceiptLine
{
    public int DocumentLineNo { get; set; }
    public DateTime? ExpirationDate { get; set; }
    public string? CustomerLotRef { get; set; }   // the supplier's own lot number, if any
}

/// <summary>Which stock a release takes before the normal sequence: none, the item's primary bin, or the active bins of the location.</summary>
public enum ReleasePreference { None, PrimaryBin, ActiveBin, DraftLotRef }

/// <summary>The only place that changes stock: tblQuantityRemaining and tblItemLedger are written together in one transaction.</summary>
public class InventoryService(AppDbContext db)
{
    /// <summary>Locations of a company: those granted to its stores.</summary>
    public IQueryable<string> GrantedLocationIds(string companyId) =>
        db.LocationStores.Where(ls => db.CompanyStores.Any(s => s.StoreId == ls.StoreId && s.CompanyId == companyId)).Select(ls => ls.LocationId);

    /// <summary>Locations that sales and purchase orders (and their drafts) may use: the company's, except those whose ID starts with MRB.</summary>
    public IQueryable<string> NonMrbLocationIds(string companyId) => GrantedLocationIds(companyId).Where(l => !l.StartsWith("MRB"));

    /// <summary>Posts all lines or none. Returns the document number, or the reasons nothing was posted.
    /// <paramref name="dryRun"/>: check only (the Excel import's review), nothing is saved; <paramref name="byLine"/> also gets each error with its 1-based line.</summary>
    public async Task<(string? DocumentNo, List<string> Errors)> PostAdjustmentAsync(string companyId, string userId, IReadOnlyList<AdjustmentLine> lines,
        bool dryRun = false, List<(int Line, string Message)>? byLine = null)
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
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemId) && r.Quantity > 0).ToListAsync();

        var documentNo = await NextDocumentNoAsync(companyId, "ADJ");
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();

        for (var n = 1; n <= lines.Count; n++)
        {
            var l = lines[n - 1];
            void Fail(string m) { errors.Add($"Line {n}: {m}"); byLine?.Add((n, m)); }
            if (!items.TryGetValue((l.ItemId ?? "").Trim(), out var item)) { Fail($"'{l.ItemId}' is not an item of this company."); continue; }
            if (l.Direction is not ("+" or "-")) { Fail("choose Increase or Decrease."); continue; }
            if (l.Quantity is null or < 1) { Fail("quantity must be at least 1."); continue; }
            var qty = l.Quantity.Value;
            var location = (l.LocationId ?? "").Trim();
            var bin = (l.BinCode ?? "").Trim();
            var lot = (l.LotNo ?? "").Trim();
            var lotRef = (l.CustomerLotRef ?? "").Trim();
            var remarks = (l.Remarks ?? "").Trim();
            if (location.Length == 0 || bin.Length == 0 || lot.Length == 0) { Fail("choose an existing lot."); continue; }
            if (remarks.Length > 50) { Fail("remarks are limited to 50 characters."); continue; }

            var row = stock.FirstOrDefault(r => Same(r.ItemId, item.ItemId) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot) && Same(r.CustomerLotRef, lotRef));
            // Only stock that is already there can be adjusted, up or down.
            if (row == null) { Fail(NoStock(stock, item.ItemId, location, bin, lot, lotRef)); continue; }

            if (l.Direction == "-")
            {
                if (qty > row.Quantity) { Fail($"only {row.Quantity} {item.UOM} of {item.ItemId} in {location} / {bin} / {LotName(lot, lotRef)}; cannot remove {qty}."); continue; }
                row.Quantity -= qty;
            }
            else
            {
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
        if (errors.Count > 0 || dryRun) { db.ChangeTracker.Clear(); return (errors.Count > 0 ? null : documentNo, errors); }   // disposing the transaction rolls back

        await SaveStockAsync(stock, ledger);
        await tx.CommitAsync();
        return (documentNo, errors);
    }

    /// <summary>Moves stock between bins and/or locations. Posts all lines or none. Each line writes a NEGATIVE TRANSFER (source) and a POSITIVE TRANSFER (destination) ledger entry.
    /// <paramref name="dryRun"/> and <paramref name="byLine"/> as for <see cref="PostAdjustmentAsync"/>.</summary>
    public async Task<(string? DocumentNo, List<string> Errors)> PostTransferAsync(string companyId, string userId, IReadOnlyList<TransferLine> lines,
        bool dryRun = false, List<(int Line, string Message)>? byLine = null)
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
            void Fail(string m) { errors.Add($"Line {n}: {m}"); byLine?.Add((n, m)); }
            if (!items.TryGetValue((l.ItemId ?? "").Trim(), out var item)) { Fail($"'{l.ItemId}' is not an item of this company."); continue; }
            if (l.Quantity is null or < 1) { Fail("quantity must be at least 1."); continue; }
            var qty = l.Quantity.Value;
            var fromLocation = (l.LocationId ?? "").Trim();
            var fromBin = (l.BinCode ?? "").Trim();
            var lot = (l.LotNo ?? "").Trim();
            var lotRef = (l.CustomerLotRef ?? "").Trim();
            var toLocation = (l.ToLocationId ?? "").Trim();
            var toBin = (l.ToBinCode ?? "").Trim();
            var remarks = (l.Remarks ?? "").Trim();
            if (fromLocation.Length == 0 || fromBin.Length == 0) { Fail("choose the location and bin to move from."); continue; }
            if (toLocation.Length == 0 || toBin.Length == 0) { Fail("choose the destination bin."); continue; }
            if (remarks.Length > 50) { Fail("remarks are limited to 50 characters."); continue; }
            if (Same(fromLocation, toLocation) && Same(fromBin, toBin)) { Fail("the destination is the same as the source."); continue; }
            if (!granted.Any(g => Same(g, toLocation))) { Fail($"{toLocation} is not a location of this company's stores."); continue; }

            RemainingQuantity? Find(string location, string bin) =>
                stock.FirstOrDefault(r => Same(r.ItemId, item.ItemId) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot) && Same(r.CustomerLotRef, lotRef));
            var from = Find(fromLocation, fromBin);
            if (from == null) { Fail(lot.Length == 0 ? "choose the lot to move." : NoStock(stock, item.ItemId, fromLocation, fromBin, lot, lotRef)); continue; }
            if (qty > from.Quantity) { Fail($"only {from.Quantity} {item.UOM} of {item.ItemId} in {fromLocation} / {fromBin} / {LotName(lot, lotRef)}; cannot move {qty}."); continue; }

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
            { Fail($"{LotName(lot, lotRef)} in {toLocation} / {toBin} has a different expiry date, so the two cannot be combined."); continue; }
            else if (to.Quantity == 0) to.ExpirationDate = from.ExpirationDate;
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
        if (errors.Count > 0 || dryRun) { db.ChangeTracker.Clear(); return (errors.Count > 0 ? null : documentNo, errors); }

        await SaveStockAsync(stock, ledger);
        await tx.CommitAsync();
        return (documentNo, errors);
    }

    /// <summary>Releases one OPEN sales order: moves the base quantity of every line from tblQuantityRemaining to tblQuantityReserved,
    /// taking stock only from the order's location, lowest lot number (oldest) first, and sets the order to RELEASED.
    /// All lines or nothing. Returns the reasons nothing was changed; empty = released.</summary>
    public async Task<List<string>> ReleaseOrderAsync(string companyId, string userId, string documentNo, ReleasePreference prefer = ReleasePreference.None)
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
        var items = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemId))
            .Select(i => new { i.ItemId, i.UOM, i.IsExpiry, i.PrimaryBinCode }).ToListAsync();
        var units = items.ToDictionary(i => i.ItemId, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var expiring = items.Where(i => i.IsExpiry).Select(i => i.ItemId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && r.LocationId == order.LocationId && ids.Contains(r.ItemId)).ToListAsync();
        var primaryBins = items.ToDictionary(i => i.ItemId, i => i.PrimaryBinCode ?? "", StringComparer.OrdinalIgnoreCase);
        var activeBins = prefer != ReleasePreference.ActiveBin ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : (await db.LocationBins.AsNoTracking().Where(b => b.LocationId == order.LocationId && b.IsActiveBin).Select(b => b.BinCode).ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Preferred(RemainingQuantity r) => prefer switch
        {
            ReleasePreference.PrimaryBin => primaryBins.GetValueOrDefault(r.ItemId) is { Length: > 0 } bin && Same(bin, r.BinCode),
            ReleasePreference.ActiveBin => activeBins.Contains(r.BinCode),
            _ => false
        };
        // Preferred stock first (if any was asked for). Then, within it and within the rest:
        // Items that can expire: earliest expiry date first (stock without a date, 1900-01-01, after the dated stock), then lot, then bin.
        // Other items: lot, then bin.
        var oldestFirst = stock
            .OrderByDescending(Preferred)
            .ThenBy(r => !expiring.Contains(r.ItemId) ? DateTime.MinValue : r.ExpirationDate.Year <= 1900 ? DateTime.MaxValue : r.ExpirationDate.Date)
            .ThenBy(r => r.LotNo, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.BinCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.CustomerLotRef, StringComparer.OrdinalIgnoreCase).ToList();
        // Release (Draft Expiry) only: a line finalized from a draft line with a customer lot ref may take only stock carrying that ref.
        // Lines without one release as usual; no other release looks at the ref.
        // The same for the draft line's expiration date (1900-01-01 = none): the line takes only stock with that date.
        var lotRefs = new Dictionary<int, string>();
        var expiryDates = new Dictionary<int, DateTime>();
        if (prefer == ReleasePreference.DraftLotRef)
        {
            var draftNos = order.Lines.Select(l => l.DraftDocumentNo).Where(n => n != "").Distinct().ToList();
            var draftLines = await db.SalesLineDrafts.AsNoTracking().Where(d => d.CompanyId == companyId && draftNos.Contains(d.DocumentNo) && (d.CustomerLotRef != "" || d.ExpirationDate > new DateTime(1900, 1, 1))).ToListAsync();
            foreach (var l in order.Lines)
                if (draftLines.FirstOrDefault(d => d.DocumentNo == l.DraftDocumentNo && d.DocumentLineNo.ToString() == l.DraftDocumentLineNo && Same(d.ItemId, l.ItemId)) is { } d)
                {
                    if (d.CustomerLotRef != "") lotRefs[l.DocumentLineNo] = d.CustomerLotRef;
                    if (d.ExpirationDate.Year > 1900) expiryDates[l.DocumentLineNo] = d.ExpirationDate.Date;
                }
        }
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();
        var storeId = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == order.WebStoreId).Select(w => w.StoreId).FirstOrDefaultAsync() ?? "";

        // Lines restricted to a lot ref or expiry date pick first, so an unrestricted line of the same item cannot use up their stock.
        foreach (var line in order.Lines.OrderByDescending(l => lotRefs.ContainsKey(l.DocumentLineNo) || expiryDates.ContainsKey(l.DocumentLineNo)).ThenBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"line {line.DocumentLineNo} ({line.ItemId}): {m}");
            var unit = units.GetValueOrDefault(line.ItemId) ?? "";
            // BaseQuantity was worked out in the item's base unit at the time the order was saved.
            if (!string.IsNullOrEmpty(line.BaseUOM) && !Same(line.BaseUOM, unit)) { Fail($"the item's base unit is now {unit}, not {line.BaseUOM}. Edit and save the order again."); continue; }
            var needed = line.BaseQuantity;
            if (needed < 1) { Fail("the quantity is not valid. Edit and save the order again."); continue; }

            var lotRef = lotRefs.GetValueOrDefault(line.DocumentLineNo);
            DateTime? expiry = expiryDates.TryGetValue(line.DocumentLineNo, out var ed) ? ed : null;
            var taken = 0;
            foreach (var row in oldestFirst.Where(r => r.Quantity > 0 && Same(r.ItemId, line.ItemId) && (lotRef == null || Same(r.CustomerLotRef ?? "", lotRef))
                         && (expiry == null || r.ExpirationDate.Date == expiry.Value)))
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
            if (taken < needed) Fail($"not enough stock{(lotRef == null ? "" : $" of customer lot ref {lotRef}")}{(expiry == null ? "" : $" expiring {expiry.Value:yyyy-MM-dd}")} in {order.LocationId}: needs {needed} {unit}, only {taken} available.");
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
            var row = stock.FirstOrDefault(s => Same(s.ItemId, r.ItemId) && Same(s.LocationId, r.LocationId) && Same(s.BinCode, r.BinCode) && Same(s.LotNo, r.LotNo) && Same(s.CustomerLotRef, r.CustomerLotRef));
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
            { errors.Add($"line {r.DocumentLineNo} ({r.ItemId}): {LotName(r.LotNo, r.CustomerLotRef)} in {r.LocationId} / {r.BinCode} now has a different expiry date, so the stock cannot be put back."); continue; }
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

    /// <summary>Posts the scan of one RELEASED sales order: <paramref name="scanned"/> (item id → base units scanned) must equal, item by item,
    /// both the order lines' BaseQuantity and its tblQuantityReserved rows. The reserved rows then move unchanged to tblQuantityIssued and
    /// the order becomes COMPLETED. tblQuantityRemaining is not touched (the stock left it at release), so no ledger rows are written.
    /// All or nothing. Returns the reasons nothing was posted; empty = posted.</summary>
    public async Task<List<string>> IssueOrderAsync(string companyId, string userId, string documentNo, IReadOnlyDictionary<string, int> scanned)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var order = await db.SalesHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) { errors.Add("Order not found."); return errors; }
        if (order.Status != "RELEASED") { errors.Add($"{documentNo} is {order.Status}; only RELEASED orders can be scanned and posted."); return errors; }

        var reserved = await db.ReservedQuantities.Where(r => r.CompanyId == companyId && r.DocumentNo == documentNo).OrderBy(r => r.ReservedId).ToListAsync();
        var ordered = order.Lines.GroupBy(l => l.ItemId, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Sum(l => l.BaseQuantity), StringComparer.OrdinalIgnoreCase);
        var held = reserved.GroupBy(r => r.ItemId, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity), StringComparer.OrdinalIgnoreCase);
        var counted = scanned.Where(s => s.Value != 0).GroupBy(s => s.Key.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Value), StringComparer.OrdinalIgnoreCase);
        if (reserved.Count == 0) { errors.Add("No reserved stock was found for this order. Re-open and release it again."); return errors; }

        foreach (var (itemId, qty) in ordered.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var reservedQty = held.GetValueOrDefault(itemId);
            if (reservedQty != qty) { errors.Add($"{itemId}: {reservedQty} reserved but {qty} ordered. Re-open and release the order again."); continue; }
            var scannedQty = counted.GetValueOrDefault(itemId);
            if (scannedQty != qty) errors.Add($"{itemId}: {scannedQty} scanned, {qty} required.");
        }
        foreach (var itemId in held.Keys.Concat(counted.Keys).Where(k => !ordered.ContainsKey(k)).Distinct(StringComparer.OrdinalIgnoreCase))
            errors.Add($"{itemId}: not on this order.");
        if (errors.Count > 0) return errors;

        var now = DateTime.UtcNow;
        foreach (var r in reserved)
        {
            db.IssuedQuantities.Add(new IssuedQuantity
            {
                ReservedId = r.ReservedId, CompanyId = r.CompanyId, DocumentNo = r.DocumentNo, DocumentLineNo = r.DocumentLineNo, ItemId = r.ItemId,
                LocationId = r.LocationId, BinCode = r.BinCode, LotNo = r.LotNo, ExpirationDate = r.ExpirationDate, Quantity = r.Quantity,
                CustomerLotRef = r.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
            });
            db.ReservedQuantities.Remove(r);
        }
        order.Status = "COMPLETED";
        order.PostingDate = DateTime.Today;
        order.ActionTaken = "Post SO Scan";
        order.UpdatedOn = now; order.UpdatedBy = userId;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return errors;
    }

    /// <summary>SO Admin "Undo": takes a COMPLETED sales order back to RELEASED. Its tblQuantityIssued rows move back to tblQuantityReserved
    /// (same line, location, bin, lot and quantity; a new ReservedId), PostingDate is cleared and ActionTaken is "Undo SO". tblQuantityRemaining
    /// is not touched (the stock stays set aside for the order), so no ledger rows are written. All or nothing. Returns the reasons nothing was done.</summary>
    public async Task<List<string>> UndoIssueAsync(string companyId, string userId, string documentNo)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var order = await db.SalesHeaders.FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) { errors.Add("Order not found."); return errors; }
        if (order.Status != "COMPLETED") { errors.Add($"{documentNo} is {order.Status}; only COMPLETED orders can be undone."); return errors; }
        var issued = await db.IssuedQuantities.Where(r => r.CompanyId == companyId && r.DocumentNo == documentNo).OrderBy(r => r.ReservedId).ToListAsync();
        if (issued.Count == 0) { errors.Add($"No issued stock was found for {documentNo}, so it cannot be undone."); return errors; }

        var now = DateTime.UtcNow;
        foreach (var r in issued)
        {
            db.ReservedQuantities.Add(new ReservedQuantity
            {
                CompanyId = r.CompanyId, DocumentNo = r.DocumentNo, DocumentLineNo = r.DocumentLineNo, ItemId = r.ItemId,
                LocationId = r.LocationId, BinCode = r.BinCode, LotNo = r.LotNo, ExpirationDate = r.ExpirationDate, Quantity = r.Quantity,
                CustomerLotRef = r.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
            });
            db.IssuedQuantities.Remove(r);
        }
        order.Status = "RELEASED";
        order.PostingDate = new DateTime(1900, 1, 1);
        order.ActionTaken = "Undo SO";
        order.UpdatedOn = now; order.UpdatedBy = userId;
        await db.SaveChangesAsync();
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

    private static string LotName(string lot, string lotRef) => lotRef.Length == 0 ? $"lot {lot}" : $"lot {lot} (customer lot ref {lotRef})";

    // The message for a stock row that does not exist; names the refs the lot does have there, as the ref is part of what identifies it.
    private static string NoStock(IEnumerable<RemainingQuantity> stock, string itemId, string location, string bin, string lot, string lotRef)
    {
        var refs = stock.Where(r => r.Quantity > 0 && Same(r.ItemId, itemId) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot))
            .Select(r => r.CustomerLotRef.Length == 0 ? "(blank)" : r.CustomerLotRef).OrderBy(x => x).ToList();
        var message = $"there is no stock of {itemId} in {location} / {bin} / {LotName(lot, lotRef)}" + (lotRef.Length == 0 && refs.Count > 0 ? " without a customer lot ref" : "") + ".";
        return refs.Count == 0 ? message : $"{message} Customer lot ref there: {string.Join(", ", refs)}.";
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Receives a whole OPEN purchase order into one location and bin chosen for the whole order (any bin, active or not,
    /// of a location granted to one of the company's stores; the order's LocationId becomes that location): every line becomes
    /// a new lot there, with a PURCHASE RECEIPT ledger entry, and the order becomes COMPLETED. All lines or nothing.
    /// Returns the reasons nothing was received.</summary>
    public async Task<List<string>> ReceivePurchaseOrderAsync(string companyId, string userId, string documentNo,
        string? locationId, string? binCode, IReadOnlyList<ReceiptLine> receipt)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var order = await db.PurchaseHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) { errors.Add("Purchase order not found."); return errors; }
        if (order.Status != "OPEN") { errors.Add($"{documentNo} is {order.Status}; only OPEN orders can be received."); return errors; }
        if (order.Lines.Count == 0) { errors.Add("There are no item lines."); return errors; }
        locationId = (locationId ?? "").Trim(); binCode = (binCode ?? "").Trim();
        var granted = NonMrbLocationIds(companyId);
        var bin = await db.LocationBins.AsNoTracking().FirstOrDefaultAsync(b => b.LocationId == locationId && b.BinCode == binCode && granted.Contains(b.LocationId));
        if (bin == null) { errors.Add("Choose a location and a bin of this company's stores."); return errors; }

        var ids = order.Lines.Select(l => l.ItemId).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemId)).ToListAsync())
            .ToDictionary(i => i.ItemId, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var lotPrefix = DateTime.Today.ToString("yyyyMMdd");
        var lotSequence = await LastLotSequenceAsync(companyId, lotPrefix);
        var added = new List<RemainingQuantity>();
        var ledger = new List<ItemLedger>();

        foreach (var line in order.Lines.OrderBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"Line {line.DocumentLineNo} ({line.ItemId}): {m}");
            if (!items.TryGetValue(line.ItemId, out var item)) { Fail("it is not an item of this company."); continue; }
            // BaseQuantity was worked out in the item's base unit at the time the order was saved.
            if (!string.IsNullOrEmpty(line.BaseUOM) && !Same(line.BaseUOM, item.UOM)) { Fail($"the item's base unit is now {item.UOM}, not {line.BaseUOM}. Edit and save the order again."); continue; }
            if (line.BaseQuantity < 1) { Fail("the quantity is not valid. Edit and save the order again."); continue; }
            var input = receipt.FirstOrDefault(r => r.DocumentLineNo == line.DocumentLineNo);
            if (input == null) { Fail("the line is missing from the form. Open the page again."); continue; }
            var expiry = NoExpiry;
            if (item.IsExpiry)
            {
                if (input.ExpirationDate is not { Year: > 1900 } date) { Fail("this item can expire: enter the expiry date."); continue; }
                expiry = date.Date;
            }
            var supplierLot = (input.CustomerLotRef ?? "").Trim();
            if (supplierLot.Length > 50) { Fail("the customer lot ref is limited to 50 characters."); continue; }

            var lot = lotPrefix + (++lotSequence).ToString("D6");
            line.BinCode = bin.BinCode; line.LotNo = lot; line.ExpirationDate = expiry; line.CustomerLotRef = supplierLot;
            added.Add(new RemainingQuantity
            {
                CompanyId = companyId, ItemId = item.ItemId, LocationId = bin.LocationId, BinCode = bin.BinCode, LotNo = lot,
                Quantity = line.BaseQuantity, ExpirationDate = expiry, CustomerLotRef = supplierLot, UpdatedBy = userId, UpdatedOn = now
            });
            ledger.Add(new ItemLedger
            {
                EntryType = EntryTypes.PurchaseReceipt, DocumentNo = order.DocumentNo, DocumentLineNo = line.DocumentLineNo.ToString(),
                CompanyId = companyId, ItemId = item.ItemId, LocationId = bin.LocationId, BinCode = bin.BinCode, LotNo = lot,
                Quantity = line.BaseQuantity, UOM = item.UOM, ExpirationDate = expiry, CustomerLotRef = supplierLot, UpdatedBy = userId, UpdatedOn = now
            });
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }   // nothing saved; disposing the transaction rolls back

        order.Status = "COMPLETED";
        order.LocationId = bin.LocationId;   // where the stock actually went
        order.PostingDate = DateTime.Today;
        order.ActionTaken = "Receive PO";
        order.UpdatedOn = now; order.UpdatedBy = userId;
        db.RemainingQuantities.AddRange(added);
        db.ItemLedgers.AddRange(ledger);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return errors;
    }

    // New lots are yyyyMMdd + 6 digits, so older receipts are released first. The ledger is checked too: an emptied lot number is not reused.
    private async Task<int> LastLotSequenceAsync(string companyId, string prefix)
    {
        var lots = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && r.LotNo.StartsWith(prefix)).Select(r => r.LotNo)
            .Union(db.ItemLedgers.Where(x => x.CompanyId == companyId && x.LotNo.StartsWith(prefix)).Select(x => x.LotNo)).ToListAsync();
        return lots.Select(x => int.TryParse(x.AsSpan(prefix.Length), out var v) ? v : 0).DefaultIfEmpty(0).Max();
    }

    private static readonly DateTime NoExpiry = new(1900, 1, 1);

    // ADJ-26-000001 / TRF-26-000001: two-digit year and a running number per company that restarts every year.
    private async Task<string> NextDocumentNoAsync(string companyId, string code)
    {
        var prefix = $"{code}-{DateTime.Today:yy}-";
        var last = await db.ItemLedgers.Where(x => x.CompanyId == companyId && x.DocumentNo.StartsWith(prefix))
            .OrderByDescending(x => x.DocumentNo).Select(x => x.DocumentNo).FirstOrDefaultAsync();
        var n = last != null && int.TryParse(last.AsSpan(prefix.Length), out var v) ? v : 0;
        return prefix + (n + 1).ToString("D6");
    }
}
