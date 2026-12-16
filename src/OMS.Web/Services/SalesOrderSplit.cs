using System.Data;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>
/// "Split Order": moves chosen quantities of an OPEN sales order onto a new OPEN order. The two are numbered base-1, base-2 ... up to base-9:
/// an order never split before is renamed to base-1 and the new one is base-2; an already split order keeps its number and the new one takes the next.
/// </summary>
public static class SalesOrderSplit
{
    public const int MaxPart = 9;

    /// <summary>The part number a split of this order would give the new order (it may exceed <see cref="MaxPart"/>).</summary>
    public static async Task<int> NextPartAsync(AppDbContext db, string companyId, string documentNo)
    {
        var (root, part) = DocumentNumbers.Split(documentNo);
        var family = await db.SalesHeaders.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(root + "-")).Select(h => h.DocumentNo).ToListAsync();
        var highest = family.Select(n => DocumentNumbers.Split(n)).Where(p => p.Base == root).Select(p => p.Part).Append(part).Max();
        return Math.Max(highest, 1) + 1;
    }

    /// <summary>All or nothing. <paramref name="move"/>: line number to the quantity (in the line's unit) that goes to the new order.
    /// <paramref name="version"/>: UpdatedOn ticks of the order as the user saw it.</summary>
    public static async Task<(string? Kept, string? Created, string? Error)> SplitAsync(AppDbContext db, string companyId, string userId,
        string documentNo, long version, IReadOnlyDictionary<int, int> move)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();
        static (string?, string?, string?) Fail(string error) => (null, null, error);

        var order = await db.SalesHeaders.Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo);
        if (order == null) return Fail("Sales order not found.");
        if (order.Status != "OPEN") return Fail($"Order {order.DocumentNo} is {order.Status}; only OPEN orders can be split.");
        if (order.UpdatedOn.Ticks != version) return Fail($"Order {order.DocumentNo} was changed by someone else. Check the lines and try again.");

        var lines = order.Lines.OrderBy(l => l.DocumentLineNo).ToList();
        if (move.Any(m => m.Value != 0 && lines.All(l => l.DocumentLineNo != m.Key))) return Fail("The order's lines have changed. Try again.");
        // A bundle moves whole: the number posted on its first line is the number of bundles, and every child line gives its share.
        var shares = move.ToDictionary(m => m.Key, m => m.Value);
        var movedBundles = new Dictionary<int, int>();
        foreach (var bundle in BundleLines(lines))
        {
            var first = bundle[0];
            var count = move.GetValueOrDefault(first.DocumentLineNo);
            if (count < 0 || count > first.BundleQuantity) return Fail($"Bundle {first.BundleItemNo}: enter a quantity from 0 to {first.BundleQuantity}.");
            foreach (var l in bundle)
            {
                if ((long)l.Quantity * count % first.BundleQuantity != 0)
                    return Fail($"The lines of bundle {first.BundleItemNo} were changed, so they cannot be shared out that way. Move all of it or none.");
                shares[l.DocumentLineNo] = (int)((long)l.Quantity * count / first.BundleQuantity);
                movedBundles[l.DocumentLineNo] = count;
            }
        }
        move = shares;
        foreach (var l in lines)
        {
            var q = move.GetValueOrDefault(l.DocumentLineNo);
            if (q < 0 || q > l.Quantity) return Fail($"Line {l.DocumentLineNo}: enter a quantity from 0 to {l.Quantity}.");
        }
        var moved = lines.Sum(l => (long)move.GetValueOrDefault(l.DocumentLineNo));
        if (moved == 0) return Fail("Choose at least one quantity to move to the new order.");
        if (moved == lines.Sum(l => (long)l.Quantity)) return Fail("Leave at least one quantity on this order.");

        var next = await NextPartAsync(db, companyId, order.DocumentNo);
        if (next > MaxPart) return Fail($"Order {order.DocumentNo} cannot be split again: -{MaxPart} is the last split number.");
        var (root, part) = DocumentNumbers.Split(order.DocumentNo);
        var oldNo = order.DocumentNo;
        var keptNo = part == 0 ? $"{root}-1" : oldNo;
        var newNo = $"{root}-{next}";
        var now = DateTime.UtcNow;

        var ids = lines.Select(l => l.ItemNo).Distinct().ToList();
        var weights = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemNo))
            .Select(i => new { i.ItemNo, i.WeightKg, i.ShipmentWeightKg }).ToDictionaryAsync(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);

        SalesLine CopyLine(SalesLine source, string no, int lineNo, bool moving)
        {
            var copy = new SalesLine();
            db.Entry(copy).CurrentValues.SetValues(source);
            copy.DocumentNo = no; copy.DocumentLineNo = lineNo;
            Set(copy, source.DocumentLineNo, moving);
            return copy;
        }
        // Gives a line (still holding the original figures) the moved or the staying share. The unit factor is kept, and the two totals add
        // up to the original one, even for a bundle price that does not divide evenly.
        void Set(SalesLine line, int sourceNo, bool moving)
        {
            var go = move.GetValueOrDefault(sourceNo);
            var factor = line.BaseQuantity / line.Quantity;
            var goTotal = Math.Round(line.TotalPrice * go / line.Quantity, 2);
            var quantity = moving ? go : line.Quantity - go;
            line.TotalPrice = moving ? goTotal : line.TotalPrice - goTotal;
            line.Quantity = quantity; line.BaseQuantity = quantity * factor;
            if (movedBundles.TryGetValue(sourceNo, out var count)) line.BundleQuantity = moving ? count : line.BundleQuantity - count;
        }
        SalesHeader CopyHeader(string no)
        {
            var copy = new SalesHeader();
            db.Entry(copy).CurrentValues.SetValues(order);
            copy.DocumentNo = no;
            return copy;
        }
        void Finish(SalesHeader h, IReadOnlyCollection<SalesLine> its)
        {
            h.TotalItemWeightKg = its.Sum(l => weights[l.ItemNo].WeightKg * l.BaseQuantity);
            h.TotalShipWeight = its.Sum(l => weights[l.ItemNo].ShipmentWeightKg * l.BaseQuantity);
            h.ActionTaken = "Split SO"; h.UpdatedOn = now; h.UpdatedBy = userId;
        }

        // The new order: a copy of the header without what belongs to a parcel or a picklist, and the moved quantities numbered afresh.
        var created = CopyHeader(newNo);
        created.DocumentDate = DateTime.Now;
        created.PickListGenCount = 0;
        created.PackageTrackingNo = ""; created.TrackingURL = ""; created.AWBPath = ""; created.ShipmentDocID = ""; created.IsAWBCreated = false;
        var no = 0;
        var createdLines = lines.Where(l => move.GetValueOrDefault(l.DocumentLineNo) > 0)
            .Select(l => CopyLine(l, newNo, no += DocumentLines.Step, moving: true)).ToList();
        Finish(created, createdLines);
        db.SalesHeaders.Add(created);
        db.SalesLines.AddRange(createdLines);

        // The original keeps its line numbers. A new number is a new row: the key cannot be updated.
        var staying = lines.Where(l => move.GetValueOrDefault(l.DocumentLineNo) < l.Quantity).ToList();
        if (keptNo == oldNo)
        {
            foreach (var l in lines.Except(staying)) db.SalesLines.Remove(l);
            foreach (var l in staying) Set(l, l.DocumentLineNo, moving: false);
            Finish(order, staying);
        }
        else
        {
            var kept = CopyHeader(keptNo);
            var keptLines = staying.Select(l => CopyLine(l, keptNo, l.DocumentLineNo, moving: false)).ToList();
            Finish(kept, keptLines);
            db.SalesHeaders.Add(kept);
            db.SalesLines.AddRange(keptLines);
            db.SalesHeaders.Remove(order);   // its lines go with it
        }

        if (keptNo != oldNo)
        {
            // Records that point to the order by number follow the rename.
            foreach (var draft in await db.SalesHeaderDrafts.Where(d => d.CompanyId == companyId && d.SalesDocumentNo == oldNo).ToListAsync())
                draft.SalesDocumentNo = keptNo;
            await MoveHistoryAsync(db, companyId, order, keptNo);
        }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return Fail($"Order {oldNo} was changed by someone else and was not split."); }
        await tx.CommitAsync();
        return (keptNo, newNo, null);
    }

    /// <summary>The other parts of a split order that are OPEN, i.e. can be joined to it (empty for an order that was never split).</summary>
    public static async Task<List<SalesHeader>> JoinableAsync(AppDbContext db, string companyId, string documentNo)
    {
        var (root, part) = DocumentNumbers.Split(documentNo);
        if (part == 0) return [];
        var family = await db.SalesHeaders.AsNoTracking().Include(h => h.Lines)
            .Where(h => h.CompanyId == companyId && h.Status == "OPEN" && h.DocumentNo.StartsWith(root + "-")).OrderBy(h => h.DocumentNo).ToListAsync();
        return family.Where(h => h.DocumentNo != documentNo && DocumentNumbers.Split(h.DocumentNo) is { Part: > 0 } p && p.Base == root).ToList();
    }

    /// <summary>
    /// "Join Order": all lines of the other part move onto this order, which keeps its number and header, and the other part is deleted. A line that
    /// is the same as one here (item, unit, price and references) adds to its quantity; any other is appended. Both must be OPEN and unchanged.
    /// When no other part is left at all (whatever its status), the order goes back to the number without a suffix; Number is what it is called now.
    /// </summary>
    public static async Task<(string? Number, string? Error)> JoinAsync(AppDbContext db, string companyId, string userId, string documentNo, long version, string otherNo, long otherVersion)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        db.ChangeTracker.Clear();
        var both = await db.SalesHeaders.Include(h => h.Lines).Where(h => h.CompanyId == companyId && (h.DocumentNo == documentNo || h.DocumentNo == otherNo)).ToListAsync();
        var order = both.FirstOrDefault(h => h.DocumentNo == documentNo);
        var other = both.FirstOrDefault(h => h.DocumentNo == otherNo);
        if (order == null || other == null || order == other) return (null, "Choose another part of this order to join.");
        var (root, part) = DocumentNumbers.Split(order.DocumentNo);
        var (otherRoot, otherPart) = DocumentNumbers.Split(other.DocumentNo);
        if (part == 0 || otherPart == 0 || root != otherRoot) return (null, "Only parts of the same split order can be joined.");
        if (order.Status != "OPEN" || other.Status != "OPEN") return (null, "Both orders must be OPEN to be joined.");
        if (order.UpdatedOn.Ticks != version || other.UpdatedOn.Ticks != otherVersion) return (null, "One of the orders was changed by someone else. Check them and try again.");

        static object Same(SalesLine l) => (l.BundleItemNo, l.ItemNo, l.UOM, l.BaseUOM, l.BaseQuantity / l.Quantity, l.UnitPrice, l.DraftDocumentNo, l.DraftDocumentLineNo,
            l.PortalOrderId ?? "", l.PortalOrderLineId ?? "", l.PortalLineItemId ?? "", l.PortalLineItemVariantId ?? "", l.PortalPackNo ?? "");
        var lines = order.Lines.OrderBy(l => l.DocumentLineNo).ToList();
        var last = lines.Count == 0 ? 0 : lines[^1].DocumentLineNo;
        void Add(SalesLine match, SalesLine source)
        {
            var factor = match.BaseQuantity / match.Quantity;
            match.Quantity += source.Quantity; match.BaseQuantity = match.Quantity * factor; match.TotalPrice += source.TotalPrice;
        }
        void Append(SalesLine source, int portalLineNo)
        {
            var copy = new SalesLine();
            db.Entry(copy).CurrentValues.SetValues(source);
            copy.DocumentNo = order.DocumentNo; copy.DocumentLineNo = last += DocumentLines.Step; copy.PortalLineNo = portalLineNo;
            db.SalesLines.Add(copy);
            lines.Add(copy);
        }
        // Bundles join as a whole: the same bundle in the same make-up adds up, any other is appended under its own line number.
        var mine = BundleLines(lines);
        var theirs = BundleLines(other.Lines);
        var group = 0;
        foreach (var bundle in theirs)
        {
            var target = mine.FirstOrDefault(m => m.Count == bundle.Count && bundle.All(s => m.Count(t => Same(t).Equals(Same(s))
                && (long)t.Quantity * s.BundleQuantity == (long)s.Quantity * t.BundleQuantity) == 1));
            if (target == null)
            {
                group--;
                foreach (var source in bundle) Append(source, group);
                continue;
            }
            foreach (var source in bundle)
            {
                var match = target.First(t => Same(t).Equals(Same(source)));
                Add(match, source);
                match.BundleQuantity += source.BundleQuantity;
            }
        }
        var inBundles = theirs.SelectMany(b => b).ToHashSet();
        foreach (var source in other.Lines.Where(l => !inBundles.Contains(l)).OrderBy(l => l.DocumentLineNo))
        {
            var match = lines.FirstOrDefault(l => Same(l).Equals(Same(source)));
            if (match != null) Add(match, source);
            else Append(source, 0);
        }

        var ids = lines.Select(l => l.ItemNo).Distinct().ToList();
        var weights = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && ids.Contains(i.ItemNo))
            .Select(i => new { i.ItemNo, i.WeightKg, i.ShipmentWeightKg }).ToDictionaryAsync(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);
        order.TotalItemWeightKg = lines.Sum(l => weights[l.ItemNo].WeightKg * l.BaseQuantity);
        order.TotalShipWeight = lines.Sum(l => weights[l.ItemNo].ShipmentWeightKg * l.BaseQuantity);
        order.ActionTaken = "Join SO"; order.UpdatedOn = DateTime.UtcNow; order.UpdatedBy = userId;
        db.SalesHeaders.Remove(other);   // its lines go with it

        foreach (var draft in await db.SalesHeaderDrafts.Where(d => d.CompanyId == companyId && d.SalesDocumentNo == otherNo).ToListAsync())
            draft.SalesDocumentNo = order.DocumentNo;
        await MoveHistoryAsync(db, companyId, other, order.DocumentNo);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return (null, "One of the orders was changed by someone else, so they were not joined."); }
        var number = order.DocumentNo;
        if (!await Family(db, companyId, root).AnyAsync(h => h.DocumentNo != number))
        {
            await RenameAsync(db, companyId, number, root);
            number = root;
        }
        await tx.CommitAsync();
        return (number, null);
    }

    /// <summary>The child lines of each bundle line of an order, in line number order.</summary>
    public static List<List<SalesLine>> BundleLines(IEnumerable<SalesLine> lines) => lines.Where(l => !string.IsNullOrEmpty(l.BundleItemNo) && l.BundleQuantity > 0)
        .OrderBy(l => l.DocumentLineNo).GroupBy(l => (l.PortalLineNo, l.BundleItemNo)).Select(g => g.ToList()).ToList();

    /// <summary>The parts (base-1 ... base-9) of a split order, whatever their status.</summary>
    public static IQueryable<SalesHeader> Family(AppDbContext db, string companyId, string root) =>
        db.SalesHeaders.Where(h => h.CompanyId == companyId && h.DocumentNo.StartsWith(root + "-") && h.DocumentNo.Length == root.Length + 2);

    /// <summary>Gives a saved order another number (the key cannot be updated, so it is inserted again) and takes what names it along.
    /// Runs inside the caller's transaction.</summary>
    private static async Task RenameAsync(AppDbContext db, string companyId, string oldNo, string newNo)
    {
        db.ChangeTracker.Clear();
        var order = await db.SalesHeaders.Include(h => h.Lines).FirstAsync(h => h.CompanyId == companyId && h.DocumentNo == oldNo);
        var header = new SalesHeader();
        db.Entry(header).CurrentValues.SetValues(order);
        header.DocumentNo = newNo;
        db.SalesHeaders.Add(header);
        foreach (var source in order.Lines.ToList())
        {
            var line = new SalesLine();
            db.Entry(line).CurrentValues.SetValues(source);
            line.DocumentNo = newNo;
            db.SalesLines.Add(line);
        }
        db.SalesHeaders.Remove(order);   // its lines go with it
        foreach (var draft in await db.SalesHeaderDrafts.Where(d => d.CompanyId == companyId && d.SalesDocumentNo == oldNo).ToListAsync())
            draft.SalesDocumentNo = newNo;
        await MoveHistoryAsync(db, companyId, order, newNo);
        await db.SaveChangesAsync();
    }

    /// <summary>Ledger and API log rows that name an order by number follow it to another number.</summary>
    private static async Task MoveHistoryAsync(AppDbContext db, string companyId, SalesHeader from, string toNo)
    {
        var fromNo = from.DocumentNo;
        await db.ItemLedgers.Where(l => l.CompanyId == companyId && l.DocumentNo == fromNo).ExecuteUpdateAsync(s => s.SetProperty(l => l.DocumentNo, toNo));
        // tblAPILog has no company, so only the rows of this marketplace order are renamed.
        var portalOrderId = from.PortalOrderId ?? "";
        if (portalOrderId != "")
            await db.Database.ExecuteSqlAsync($"UPDATE tblAPILog SET DocumentNo = {toNo} WHERE DocumentNo = {fromNo} AND PortalOrderId = {portalOrderId}");
    }
}
