using System.Data;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>One line of an inventory adjustment. Quantity is always positive and in the item's base unit; Direction says which way it goes.</summary>
public class AdjustmentLine
{
    public string? ItemNo { get; set; }
    /// <summary>Drafts saved before the column was renamed carry "itemId".</summary>
    [System.Text.Json.Serialization.JsonPropertyName("itemId"), System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? LegacyItemId { get => null; set { if (!string.IsNullOrEmpty(value)) ItemNo ??= value; } }
    public string? Direction { get; set; }   // "+" increase, "-" decrease
    public string? LocationId { get; set; }
    public string? BinCode { get; set; }
    public string? LotNo { get; set; }       // an existing lot; empty when NewLot
    public bool NewLot { get; set; }         // increase only: creates a new lot (numbered when posted) in the bin; ExpirationDate and CustomerLotRef then describe it
    public string? ExpirationDate { get; set; }   // yyyy-MM-dd, for a new lot of an item that can expire
    public string? CustomerLotRef { get; set; }   // part of the stock row's key; "" = no ref
    public int? Quantity { get; set; }
    public string? Remarks { get; set; }
}

/// <summary>One line of a transfer: Quantity (base unit) of the stock row (item, LocationId, BinCode, LotNo, CustomerLotRef) moves to ToLocationId / ToBinCode.</summary>
public class TransferLine
{
    public string? ItemNo { get; set; }
    /// <summary>Drafts saved before the column was renamed carry "itemId".</summary>
    [System.Text.Json.Serialization.JsonPropertyName("itemId"), System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] public string? LegacyItemId { get => null; set { if (!string.IsNullOrEmpty(value)) ItemNo ??= value; } }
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
public enum ReleasePreference { None, PrimaryBin, ActiveBin, DraftLotRef, DraftExpiry }

/// <summary>The only place that changes stock: tblQuantityRemaining and tblItemLedger are written together in one transaction.</summary>
public partial class InventoryService(AppDbContext db)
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

        var itemIds = lines.Select(l => (l.ItemNo ?? "").Trim()).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && itemIds.Contains(i.ItemNo)).ToListAsync())
            .ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);
        var ids = items.Values.Select(i => i.ItemNo).ToList();
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemNo) && r.Quantity > 0).ToListAsync();

        var documentNo = await NextDocumentNoAsync(companyId, "ADJ");
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();
        // New lots: same numbering as a receipt (yyyyMMdd + 6 digits), one lot per line; the bin must be one of the company's stores' bins.
        var lotPrefix = DateTime.Today.ToString("yyyyMMdd");
        var lotSequence = lines.Any(l => l.NewLot) ? await LastLotSequenceAsync(companyId, lotPrefix) : 0;
        var granted = lines.Any(l => l.NewLot) ? await db.LocationBins.AsNoTracking().Where(b => GrantedLocationIds(companyId).Contains(b.LocationId)).Select(b => b.LocationId + "|" + b.BinCode).ToListAsync() : new List<string>();
        var grantedBins = granted.ToHashSet(StringComparer.OrdinalIgnoreCase);

        for (var n = 1; n <= lines.Count; n++)
        {
            var l = lines[n - 1];
            void Fail(string m) { errors.Add($"Line {n}: {m}"); byLine?.Add((n, m)); }
            if (!items.TryGetValue((l.ItemNo ?? "").Trim(), out var item)) { Fail($"'{l.ItemNo}' is not an item of this company."); continue; }
            if (l.Direction is not ("+" or "-")) { Fail("choose Increase or Decrease."); continue; }
            if (l.Quantity is null or < 1) { Fail("quantity must be at least 1."); continue; }
            var qty = l.Quantity.Value;
            var location = (l.LocationId ?? "").Trim();
            var bin = (l.BinCode ?? "").Trim();
            var lot = (l.LotNo ?? "").Trim();
            var lotRef = (l.CustomerLotRef ?? "").Trim();
            var remarks = (l.Remarks ?? "").Trim();
            if (remarks.Length > 50) { Fail("remarks are limited to 50 characters."); continue; }
            if (lotRef.Length > 50) { Fail("the customer lot ref is limited to 50 characters."); continue; }
            RemainingQuantity? row;
            if (l.NewLot)
            {
                // A new lot: increase only, in a bin of one of the company's stores; an item that can expire needs its expiry date.
                if (l.Direction != "+") { Fail("a new lot can only be created by an increase."); continue; }
                if (location.Length == 0 || bin.Length == 0) { Fail("choose a location and a bin for the new lot."); continue; }
                if (!grantedBins.Contains(location + "|" + bin)) { Fail($"{location} / {bin} is not a bin of this company's stores."); continue; }
                var expiry = NoExpiry;
                if (item.IsExpiry)
                {
                    if (!DateTime.TryParseExact((l.ExpirationDate ?? "").Trim(), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date) || date.Year <= 1900)
                    { Fail("this item can expire: enter the expiry date of the new lot."); continue; }
                    expiry = date.Date;
                }
                var newLotNo = lotPrefix + (++lotSequence).ToString("D6");
                row = new RemainingQuantity
                {
                    CompanyId = companyId, ItemNo = item.ItemNo, LocationId = location, BinCode = bin, LotNo = newLotNo,
                    ExpirationDate = expiry, CustomerLotRef = lotRef, Quantity = 0
                };
                stock.Add(row); db.RemainingQuantities.Add(row);
            }
            else
            {
                if (location.Length == 0 || bin.Length == 0 || lot.Length == 0) { Fail("choose an existing lot, or New Lot."); continue; }
                row = stock.FirstOrDefault(r => Same(r.ItemNo, item.ItemNo) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot) && Same(r.CustomerLotRef, lotRef));
                // Without New Lot only stock that is already there can be adjusted, up or down.
                if (row == null) { Fail(NoStock(stock, item.ItemNo, location, bin, lot, lotRef)); continue; }
            }
            if (l.Direction == "-")
            {
                if (qty > row.Quantity) { Fail($"only {row.Quantity} {item.UOM} of {item.ItemNo} in {location} / {bin} / {LotName(lot, lotRef)}; cannot remove {qty}."); continue; }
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
                DocumentNo = documentNo, DocumentLineNo = (n * DocumentLines.Step).ToString(),
                CompanyId = companyId, ItemNo = item.ItemNo, LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo,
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

        var itemIds = lines.Select(l => (l.ItemNo ?? "").Trim()).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && itemIds.Contains(i.ItemNo)).ToListAsync())
            .ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);
        var ids = items.Values.Select(i => i.ItemNo).ToList();
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemNo)).ToListAsync();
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
            if (!items.TryGetValue((l.ItemNo ?? "").Trim(), out var item)) { Fail($"'{l.ItemNo}' is not an item of this company."); continue; }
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
                stock.FirstOrDefault(r => Same(r.ItemNo, item.ItemNo) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot) && Same(r.CustomerLotRef, lotRef));
            var from = Find(fromLocation, fromBin);
            if (from == null) { Fail(lot.Length == 0 ? "choose the lot to move." : NoStock(stock, item.ItemNo, fromLocation, fromBin, lot, lotRef)); continue; }
            if (qty > from.Quantity) { Fail($"only {from.Quantity} {item.UOM} of {item.ItemNo} in {fromLocation} / {fromBin} / {LotName(lot, lotRef)}; cannot move {qty}."); continue; }

            var to = Find(toLocation, toBin);
            if (to == null)
            {
                var target = bins.FirstOrDefault(b => Same(b.LocationId, toLocation) && Same(b.BinCode, toBin));
                if (target == null) { Fail($"{toLocation} / {toBin} is not a bin of that location."); continue; }
                to = new RemainingQuantity
                {
                    CompanyId = companyId, ItemNo = item.ItemNo, LocationId = target.LocationId, BinCode = target.BinCode, LotNo = from.LotNo,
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
                EntryType = type, DocumentNo = documentNo, DocumentLineNo = (n * DocumentLines.Step).ToString(),
                CompanyId = companyId, ItemNo = item.ItemNo, LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo,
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

        var ids = order.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var items = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemNo))
            .Select(i => new { i.ItemNo, i.UOM, i.IsExpiry, i.PrimaryBinCode }).ToListAsync();
        var units = items.ToDictionary(i => i.ItemNo, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var expiring = items.Where(i => i.IsExpiry).Select(i => i.ItemNo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && r.LocationId == order.LocationId && ids.Contains(r.ItemNo)).ToListAsync();
        var primaryBins = items.ToDictionary(i => i.ItemNo, i => i.PrimaryBinCode ?? "", StringComparer.OrdinalIgnoreCase);
        var activeBins = prefer != ReleasePreference.ActiveBin ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : (await db.LocationBins.AsNoTracking().Where(b => b.LocationId == order.LocationId && b.IsActiveBin).Select(b => b.BinCode).ToListAsync())
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Preferred(RemainingQuantity r) => prefer switch
        {
            ReleasePreference.PrimaryBin => primaryBins.GetValueOrDefault(r.ItemNo) is { Length: > 0 } bin && Same(bin, r.BinCode),
            ReleasePreference.ActiveBin => activeBins.Contains(r.BinCode),
            _ => false
        };
        // Preferred stock first (if any was asked for). Then, within it and within the rest:
        // Items that can expire: earliest expiry date first (stock without a date, 1900-01-01, after the dated stock), then lot, then bin.
        // Other items: lot, then bin.
        var oldestFirst = stock
            .OrderByDescending(Preferred)
            .ThenBy(r => !expiring.Contains(r.ItemNo) ? DateTime.MinValue : r.ExpirationDate.Year <= 1900 ? DateTime.MaxValue : r.ExpirationDate.Date)
            .ThenBy(r => r.LotNo, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.BinCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(r => r.CustomerLotRef, StringComparer.OrdinalIgnoreCase).ToList();
        // Release (Cust Lot Ref) only: a line finalized from a draft line with a customer lot ref may take only stock carrying that ref.
        // Release (Draft Expiry) only: the same for the draft line's expiration date (1900-01-01 = none): the line takes only stock with that date.
        // Lines without one release as usual; no other release looks at the ref or the date, and the two do not look at each other's.
        var lotRefs = new Dictionary<int, string>();
        var expiryDates = new Dictionary<int, DateTime>();
        if (prefer is ReleasePreference.DraftLotRef or ReleasePreference.DraftExpiry)
        {
            var byRef = prefer == ReleasePreference.DraftLotRef;
            var draftNos = order.Lines.Select(l => l.DraftDocumentNo).Where(n => n != "").Distinct().ToList();
            var draftLines = await db.SalesLineDrafts.AsNoTracking().Where(d => d.CompanyId == companyId && draftNos.Contains(d.DocumentNo) && (byRef ? d.CustomerLotRef != "" : d.ExpirationDate > new DateTime(1900, 1, 1))).ToListAsync();
            foreach (var l in order.Lines)
                if (draftLines.FirstOrDefault(d => d.DocumentNo == l.DraftDocumentNo && d.DocumentLineNo.ToString() == l.DraftDocumentLineNo && Same(d.ItemNo, l.ItemNo)) is { } d)
                {
                    if (byRef) lotRefs[l.DocumentLineNo] = d.CustomerLotRef;
                    else expiryDates[l.DocumentLineNo] = d.ExpirationDate.Date;
                }
        }
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();
        var storeId = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == order.WebStoreId).Select(w => w.StoreId).FirstOrDefaultAsync() ?? "";

        // Lines restricted to a lot ref or expiry date pick first, so an unrestricted line of the same item cannot use up their stock.
        foreach (var line in order.Lines.OrderByDescending(l => lotRefs.ContainsKey(l.DocumentLineNo) || expiryDates.ContainsKey(l.DocumentLineNo)).ThenBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"line {line.DocumentLineNo} ({line.ItemNo}): {m}");
            var unit = units.GetValueOrDefault(line.ItemNo) ?? "";
            // BaseQuantity was worked out in the item's base unit at the time the order was saved.
            if (!string.IsNullOrEmpty(line.BaseUOM) && !Same(line.BaseUOM, unit)) { Fail($"the item's base unit is now {unit}, not {line.BaseUOM}. Edit and save the order again."); continue; }
            var needed = line.BaseQuantity;
            if (needed < 1) { Fail("the quantity is not valid. Edit and save the order again."); continue; }

            var lotRef = lotRefs.GetValueOrDefault(line.DocumentLineNo);
            DateTime? expiry = expiryDates.TryGetValue(line.DocumentLineNo, out var ed) ? ed : null;
            var taken = 0;
            foreach (var row in oldestFirst.Where(r => r.Quantity > 0 && Same(r.ItemNo, line.ItemNo) && (lotRef == null || Same(r.CustomerLotRef ?? "", lotRef))
                         && (expiry == null || r.ExpirationDate.Date == expiry.Value)))
            {
                var take = Math.Min(row.Quantity, needed - taken);
                row.Quantity -= take;
                row.UpdatedBy = userId; row.UpdatedOn = now;
                taken += take;
                db.ReservedQuantities.Add(new ReservedQuantity
                {
                    CompanyId = companyId, DocumentNo = order.DocumentNo, DocumentLineNo = line.DocumentLineNo, ItemNo = row.ItemNo,
                    LocationId = row.LocationId, BinCode = row.BinCode, LotNo = row.LotNo, Quantity = take,
                    ExpirationDate = row.ExpirationDate, CustomerLotRef = row.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
                });
                if (taken == needed) break;   // no ledger rows at release: the ledger is written when the order is completed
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
        var ids = reserved.Select(r => r.ItemNo).Distinct().ToList();
        var units = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemNo))
            .ToDictionaryAsync(i => i.ItemNo, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var stock = await db.RemainingQuantities.Where(r => r.CompanyId == companyId && ids.Contains(r.ItemNo)).ToListAsync();
        var now = DateTime.UtcNow;
        var ledger = new List<ItemLedger>();
        var storeId = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == order.WebStoreId).Select(w => w.StoreId).FirstOrDefaultAsync() ?? "";

        foreach (var r in reserved)
        {
            var row = stock.FirstOrDefault(s => Same(s.ItemNo, r.ItemNo) && Same(s.LocationId, r.LocationId) && Same(s.BinCode, r.BinCode) && Same(s.LotNo, r.LotNo) && Same(s.CustomerLotRef, r.CustomerLotRef));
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
            { errors.Add($"line {r.DocumentLineNo} ({r.ItemNo}): {LotName(r.LotNo, r.CustomerLotRef)} in {r.LocationId} / {r.BinCode} now has a different expiry date, so the stock cannot be put back."); continue; }
            if ((long)row.Quantity + r.Quantity > int.MaxValue) { errors.Add($"line {r.DocumentLineNo} ({r.ItemNo}): quantity is too large."); continue; }

            row.Quantity += r.Quantity;
            row.UpdatedBy = userId; row.UpdatedOn = now;
            db.ReservedQuantities.Remove(r);
        }
        if (errors.Count > 0) { db.ChangeTracker.Clear(); return errors; }   // nothing saved; disposing the transaction rolls back

        // Release writes no ledger rows, so nothing is reversed here; rows an older release wrote (RESERVED) are cancelled by RE-OPEN rows.
        ledger.AddRange(await SalesLedgerAsync(order, userId, now, EntryTypes.ReOpen, [], units, storeId));
        order.Status = "OPEN";
        order.ActionTaken = "Re-Open SO";
        order.UpdatedOn = now; order.UpdatedBy = userId;
        await SaveStockAsync(stock, ledger);
        await tx.CommitAsync();
        return errors;
    }

    /// <summary>Posts the scan of one RELEASED sales order: <paramref name="scanned"/> (item id → base units scanned) must equal, item by item,
    /// both the order lines' BaseQuantity and its tblQuantityReserved rows. The reserved rows then move unchanged to tblQuantityIssued and
    /// the order becomes COMPLETED. tblQuantityRemaining is not touched (the stock left it at release); the ledger rows (SALES ISSUE, negative) are written here, not at release.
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
        var ordered = order.Lines.GroupBy(l => l.ItemNo, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Sum(l => l.BaseQuantity), StringComparer.OrdinalIgnoreCase);
        var held = reserved.GroupBy(r => r.ItemNo, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Sum(r => r.Quantity), StringComparer.OrdinalIgnoreCase);
        var counted = scanned.Where(s => s.Value != 0).GroupBy(s => s.Key.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Value), StringComparer.OrdinalIgnoreCase);
        if (reserved.Count == 0) { errors.Add("No reserved stock was found for this order. Re-open and release it again."); return errors; }

        foreach (var (itemNo, qty) in ordered.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var reservedQty = held.GetValueOrDefault(itemNo);
            if (reservedQty != qty) { errors.Add($"{itemNo}: {reservedQty} reserved but {qty} ordered. Re-open and release the order again."); continue; }
            var scannedQty = counted.GetValueOrDefault(itemNo);
            if (scannedQty != qty) errors.Add($"{itemNo}: {scannedQty} scanned, {qty} required.");
        }
        foreach (var itemNo in held.Keys.Concat(counted.Keys).Where(k => !ordered.ContainsKey(k)).Distinct(StringComparer.OrdinalIgnoreCase))
            errors.Add($"{itemNo}: not on this order.");
        if (errors.Count > 0) return errors;

        var now = DateTime.UtcNow;
        var issueUnits = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && held.Keys.Contains(i.ItemNo)).ToDictionaryAsync(i => i.ItemNo, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var issueStore = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == order.WebStoreId).Select(w => w.StoreId).FirstOrDefaultAsync() ?? "";
        db.ItemLedgers.AddRange(await SalesLedgerAsync(order, userId, now, EntryTypes.SalesIssue, reserved.Select(r => (r.DocumentLineNo, r.ItemNo, r.LocationId, r.BinCode, r.LotNo, r.CustomerLotRef, r.ExpirationDate, -r.Quantity)), issueUnits, issueStore));
        foreach (var r in reserved)
        {
            db.IssuedQuantities.Add(new IssuedQuantity
            {
                ReservedId = r.ReservedId, CompanyId = r.CompanyId, DocumentNo = r.DocumentNo, DocumentLineNo = r.DocumentLineNo, ItemNo = r.ItemNo,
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
    /// is not touched (the stock stays set aside for the order); the order's SALES ISSUE ledger rows are cancelled by UNDO SALES ISSUE rows. All or nothing. Returns the reasons nothing was done.</summary>
    public async Task<List<string>> UndoIssueAsync(string companyId, string userId, string documentNo)
    {
        var errors = new List<string>();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var order = await db.SalesHeaders.FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) { errors.Add("Order not found."); return errors; }
        if (order.Status != "COMPLETED") { errors.Add($"{documentNo} is {order.Status}; only COMPLETED orders can be undone."); return errors; }
        var rma = await db.RmaHeaders.Where(h => h.CompanyId == companyId && h.SalesDocumentNo == documentNo).Select(h => h.DocumentNo).FirstOrDefaultAsync();
        if (rma != null) { errors.Add($"{documentNo} has a customer return ({rma}), so it cannot be undone."); return errors; }
        var issued = await db.IssuedQuantities.Where(r => r.CompanyId == companyId && r.DocumentNo == documentNo).OrderBy(r => r.ReservedId).ToListAsync();
        if (issued.Count == 0) { errors.Add($"No issued stock was found for {documentNo}, so it cannot be undone."); return errors; }

        var now = DateTime.UtcNow;
        var undoUnits = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && issued.Select(x => x.ItemNo).Contains(i.ItemNo)).ToDictionaryAsync(i => i.ItemNo, i => i.UOM, StringComparer.OrdinalIgnoreCase);
        var undoStore = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == order.WebStoreId).Select(w => w.StoreId).FirstOrDefaultAsync() ?? "";
        db.ItemLedgers.AddRange(await SalesLedgerAsync(order, userId, now, EntryTypes.UndoSalesIssue, [], undoUnits, undoStore));
        foreach (var r in issued)
        {
            db.ReservedQuantities.Add(new ReservedQuantity
            {
                CompanyId = r.CompanyId, DocumentNo = r.DocumentNo, DocumentLineNo = r.DocumentLineNo, ItemNo = r.ItemNo,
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

    /// <summary>Ledger rows that bring a sales order's net ledger quantity to <paramref name="targets"/> (negative = stock out), per line, item, location, bin, lot and customer lot ref.
    /// What the order's ledger rows already add up to (RESERVED / RE-OPEN written by older releases, SALES ISSUE, UNDO SALES ISSUE) is taken into account, so only the difference is written
    /// and nothing is counted twice. A key without a target is brought to 0.</summary>
    private async Task<List<ItemLedger>> SalesLedgerAsync(SalesHeader order, string userId, DateTime now, string entryType,
        IEnumerable<(int Line, string ItemNo, string Location, string Bin, string Lot, string LotRef, DateTime Expiry, int Quantity)> targets,
        IReadOnlyDictionary<string, string> units, string storeId)
    {
        static string Key(string line, string item, string loc, string bin, string lot, string lotRef) => $"{line}|{item}|{loc}|{bin}|{lot}|{lotRef}".ToUpperInvariant();
        var types = new[] { EntryTypes.Reserved, EntryTypes.ReOpen, EntryTypes.SalesIssue, EntryTypes.UndoSalesIssue };
        var existing = await db.ItemLedgers.AsNoTracking()
            .Where(l => l.CompanyId == order.CompanyId && l.DocumentNo == order.DocumentNo && types.Contains(l.EntryType)).ToListAsync();
        var wanted = new Dictionary<string, (ItemLedger Template, int Quantity)>();
        foreach (var l in existing)
            wanted.TryAdd(Key(l.DocumentLineNo, l.ItemNo, l.LocationId, l.BinCode, l.LotNo, l.CustomerLotRef), (l, 0));
        foreach (var t in targets)
        {
            var k = Key(t.Line.ToString(), t.ItemNo, t.Location, t.Bin, t.Lot, t.LotRef);
            var template = wanted.TryGetValue(k, out var w) ? w.Template : new ItemLedger
            {
                DocumentLineNo = t.Line.ToString(), ItemNo = t.ItemNo, LocationId = t.Location, BinCode = t.Bin, LotNo = t.Lot,
                CustomerLotRef = t.LotRef, ExpirationDate = t.Expiry
            };
            wanted[k] = (template, (wanted.TryGetValue(k, out var w2) ? w2.Quantity : 0) + t.Quantity);
        }
        var rows = new List<ItemLedger>();
        foreach (var (k, (t, target)) in wanted.OrderBy(x => x.Key))
        {
            var delta = target - existing.Where(l => Key(l.DocumentLineNo, l.ItemNo, l.LocationId, l.BinCode, l.LotNo, l.CustomerLotRef) == k).Sum(l => l.Quantity);
            if (delta == 0) continue;
            rows.Add(new ItemLedger
            {
                EntryType = entryType, DocumentNo = order.DocumentNo, DocumentLineNo = t.DocumentLineNo,
                CompanyId = order.CompanyId, StoreId = storeId, WebStoreId = order.WebStoreId, ItemNo = t.ItemNo,
                LocationId = t.LocationId, BinCode = t.BinCode, LotNo = t.LotNo, Quantity = delta, UOM = units.GetValueOrDefault(t.ItemNo) ?? t.UOM,
                ExpirationDate = t.ExpirationDate, CustomerLotRef = t.CustomerLotRef, UpdatedBy = userId, UpdatedOn = now
            });
        }
        return rows;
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
    private static string NoStock(IEnumerable<RemainingQuantity> stock, string itemNo, string location, string bin, string lot, string lotRef)
    {
        var refs = stock.Where(r => r.Quantity > 0 && Same(r.ItemNo, itemNo) && Same(r.LocationId, location) && Same(r.BinCode, bin) && Same(r.LotNo, lot))
            .Select(r => r.CustomerLotRef.Length == 0 ? "(blank)" : r.CustomerLotRef).OrderBy(x => x).ToList();
        var message = $"there is no stock of {itemNo} in {location} / {bin} / {LotName(lot, lotRef)}" + (lotRef.Length == 0 && refs.Count > 0 ? " without a customer lot ref" : "") + ".";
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

        var ids = order.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemNo)).ToListAsync())
            .ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var lotPrefix = DateTime.Today.ToString("yyyyMMdd");
        var lotSequence = await LastLotSequenceAsync(companyId, lotPrefix);
        var added = new List<RemainingQuantity>();
        var ledger = new List<ItemLedger>();

        foreach (var line in order.Lines.OrderBy(l => l.DocumentLineNo))
        {
            void Fail(string m) => errors.Add($"Line {line.DocumentLineNo} ({line.ItemNo}): {m}");
            if (!items.TryGetValue(line.ItemNo, out var item)) { Fail("it is not an item of this company."); continue; }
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
                CompanyId = companyId, ItemNo = item.ItemNo, LocationId = bin.LocationId, BinCode = bin.BinCode, LotNo = lot,
                Quantity = line.BaseQuantity, ExpirationDate = expiry, CustomerLotRef = supplierLot, UpdatedBy = userId, UpdatedOn = now
            });
            ledger.Add(new ItemLedger
            {
                EntryType = EntryTypes.PurchaseReceipt, DocumentNo = order.DocumentNo, DocumentLineNo = line.DocumentLineNo.ToString(),
                CompanyId = companyId, ItemNo = item.ItemNo, LocationId = bin.LocationId, BinCode = bin.BinCode, LotNo = lot,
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


    /// <summary>
    /// Changes the expiration date of one lot of an item (Item Reclass screen): every record carrying the lot takes the new date (stock, reserved and
    /// issued stock, item ledger rows, the purchase line that received it), and one zero-quantity ITEM RECLASS ledger row per stock position records
    /// the old and new date. Draft sales lines asking for the old date follow it when no other stock of the item still has that date.
    /// </summary>
    public async Task<(string? DocumentNo, string? Error)> ReclassExpiryAsync(string companyId, string userId, string itemNo, string lotNo, DateTime newDate)
    {
        newDate = newDate.Date;
        if (newDate.Year < 2000 || newDate.Year > 2199) return (null, "Enter a valid expiration date.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();

        var item = await db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.CompanyId == companyId && i.ItemNo == itemNo);
        if (item == null) return (null, "Item not found.");
        if (!item.IsExpiry) return (null, $"{item.ItemNo} is not an item that can expire.");

        var stock = await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo).ToListAsync();
        var reserved = await db.ReservedQuantities.AsNoTracking().Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo).ToListAsync();
        var positions = stock.Select(r => (r.LocationId, r.BinCode, r.CustomerLotRef, r.ExpirationDate))
            .Concat(reserved.Select(r => (r.LocationId, r.BinCode, r.CustomerLotRef, r.ExpirationDate))).ToList();
        if (positions.Count == 0) return (null, $"Lot {lotNo} of {item.ItemNo} has no stock.");
        if (positions.All(p => p.ExpirationDate.Date == newDate)) return (null, $"Lot {lotNo} already expires on {newDate:yyyy-MM-dd}.");
        var oldDates = positions.Select(p => p.ExpirationDate.Date).Distinct().ToList();

        var documentNo = await NextDocumentNoAsync(companyId, "RCL");
        await db.RemainingQuantities.Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpirationDate, newDate));
        await db.ReservedQuantities.Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpirationDate, newDate));
        await db.IssuedQuantities.Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpirationDate, newDate));
        await db.ItemLedgers.Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpirationDate, newDate));
        await db.PurchaseLines.Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpirationDate, newDate));
        await db.RmaLines.Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpirationDate, newDate));
        await db.RtvLines.Where(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.LotNo == lotNo)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpirationDate, newDate));
        // A draft sales line asks for a date, not a lot: move it only when the old date no longer exists among the item's stock.
        foreach (var old in oldDates.Where(d => d.Year > 1900))
        {
            if (await db.RemainingQuantities.AnyAsync(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.ExpirationDate == old)
                || await db.ReservedQuantities.AnyAsync(r => r.CompanyId == companyId && r.ItemNo == item.ItemNo && r.ExpirationDate == old)) continue;
            await db.SalesLineDrafts.Where(l => l.CompanyId == companyId && l.ItemNo == item.ItemNo && l.ExpirationDate == old)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.ExpirationDate, newDate));
        }

        static string Show(DateTime d) => d.Year > 1900 ? d.ToString("yyyy-MM-dd") : "none";
        var now = DateTime.UtcNow;
        var line = 0;
        foreach (var p in positions.GroupBy(p => (p.LocationId, p.BinCode, p.CustomerLotRef)))
            db.ItemLedgers.Add(new ItemLedger
            {
                EntryType = EntryTypes.ItemReclass, DocumentNo = documentNo, DocumentLineNo = (line += DocumentLines.Step).ToString(), CompanyId = companyId,
                ItemNo = item.ItemNo, LocationId = p.Key.LocationId, BinCode = p.Key.BinCode, LotNo = lotNo, CustomerLotRef = p.Key.CustomerLotRef,
                Quantity = 0, UOM = item.UOM, ExpirationDate = newDate, Remarks = $"Expiry {Show(p.First().ExpirationDate)} -> {Show(newDate)}",
                UpdatedBy = userId, UpdatedOn = now
            });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (documentNo, null);
    }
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
