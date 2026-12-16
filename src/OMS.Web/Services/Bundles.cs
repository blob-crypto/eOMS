using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using ItemInfo = OMS.Web.Services.Import.OrderImportSupport.ItemInfo;

namespace OMS.Web.Services;

/// <summary>
/// The company's item bundles (tblItemBundle), per web store. An order line whose number is a bundle of the order's web store (looked up
/// before the items) is replaced by one line per child item; BundleItemNo and BundleQuantity keep what was ordered.
/// </summary>
public sealed class Bundles
{
    public sealed record Part(string ItemNo, int Quantity, bool IsPrimary);
    /// <summary>The primary item first: it carries the bundle's price.</summary>
    public sealed record Bundle(string WebStoreId, string BundleItemNo, List<Part> Parts);

    private readonly Dictionary<string, Dictionary<string, Bundle>> byStore = new(StringComparer.OrdinalIgnoreCase);

    public static async Task<Bundles> LoadAsync(AppDbContext db, string companyId)
    {
        var rows = await db.ItemBundles.AsNoTracking()
            .Where(x => db.CompanyWebStores.Any(w => w.WebStoreId == x.WebStoreId && w.CompanyId == companyId)).ToListAsync();
        var bundles = new Bundles();
        foreach (var g in rows.GroupBy(r => (Store: r.WebStoreId.ToUpperInvariant(), No: r.BundleItemNo.ToUpperInvariant())))
        {
            var parts = g.OrderByDescending(r => r.IsPrimary).ThenBy(r => r.ItemNo, StringComparer.OrdinalIgnoreCase)
                .Select(r => new Part(r.ItemNo, Math.Max(r.Quantity, 1), r.IsPrimary)).ToList();
            var first = g.First();
            if (!bundles.byStore.TryGetValue(first.WebStoreId, out var of)) bundles.byStore[first.WebStoreId] = of = new(StringComparer.OrdinalIgnoreCase);
            of[first.BundleItemNo] = new Bundle(first.WebStoreId, first.BundleItemNo, parts);
        }
        return bundles;
    }

    public Bundle? Find(string? webStoreId, string? itemNo) =>
        byStore.GetValueOrDefault(webStoreId ?? "")?.GetValueOrDefault((itemNo ?? "").Trim());

    public IEnumerable<Bundle> All => byStore.Values.SelectMany(b => b.Values);

    /// <summary>A bundle as it is entered on an order: one unit, priced at the RSP of the item with the same number if there is one, else at the
    /// sum of its child items. Null when a child is not among the items.</summary>
    public static ItemInfo? AsItem(Bundle bundle, Dictionary<string, ItemInfo> items)
    {
        if (bundle.Parts.Any(p => !items.ContainsKey(p.ItemNo))) return null;
        var own = items.GetValueOrDefault(bundle.BundleItemNo);
        var name = own?.Name ?? ItemText.Snapshot("Bundle: " + string.Join(" + ", bundle.Parts.Select(p => $"{p.ItemNo} x{p.Quantity}")));
        var uom = own?.BaseUom ?? "SET";
        return new ItemInfo(bundle.BundleItemNo, name, uom, own?.Rsp ?? bundle.Parts.Sum(p => items[p.ItemNo].Rsp * p.Quantity), 0, 0,
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [uom] = 1 });
    }

    /// <summary>The items an order of this web store can name: the company's items, with its bundle numbers put over them.</summary>
    public Dictionary<string, ItemInfo> Overlay(Dictionary<string, ItemInfo> items, string webStoreId)
    {
        if (!byStore.TryGetValue(webStoreId, out var of)) return items;
        var all = new Dictionary<string, ItemInfo>(items, StringComparer.OrdinalIgnoreCase);
        foreach (var bundle in of.Values)
            if (AsItem(bundle, items) is { } info) all[info.Id] = info;
            else all.Remove(bundle.BundleItemNo);
        return all;
    }

    /// <summary>
    /// The lines with every bundle line replaced by its child items, numbered again in steps. The primary item's line carries the bundle's
    /// whole price, the others none. The child lines of one bundle line share a (temporary, negative) PortalLineNo, which the save turns into
    /// the line's position. <paramref name="items"/> are the company's real items.
    /// </summary>
    public List<SalesLine> Expand(IEnumerable<SalesLine> lines, string webStoreId, Dictionary<string, ItemInfo> items, Func<SalesLine, bool>? expand = null)
    {
        var result = new List<SalesLine>();
        var group = 0;
        foreach (var line in lines)
        {
            var bundle = expand == null || expand(line) ? Find(webStoreId, line.ItemNo) : null;
            if (bundle == null) { result.Add(line); continue; }
            group--;
            var priced = bundle.Parts.FindIndex(p => p.IsPrimary) is var i && i >= 0 ? i : 0;
            for (var n = 0; n < bundle.Parts.Count; n++)
            {
                var part = bundle.Parts[n];
                var item = items[part.ItemNo];
                var quantity = checked(line.Quantity * part.Quantity);
                var total = n == priced ? line.TotalPrice : 0;
                result.Add(new SalesLine
                {
                    CompanyId = line.CompanyId, DocumentNo = line.DocumentNo, ItemNo = item.Id, ItemName = item.Name, UOM = item.BaseUom, Quantity = quantity,
                    BaseUOM = item.BaseUom, BaseQuantity = quantity, UnitPrice = Math.Round(total / quantity, 2), TotalPrice = total,
                    BundleItemNo = bundle.BundleItemNo, BundleQuantity = line.Quantity, PortalLineNo = group,
                    DraftDocumentNo = line.DraftDocumentNo, DraftDocumentLineNo = line.DraftDocumentLineNo,
                    PortalOrderId = line.PortalOrderId, PortalOrderLineId = line.PortalOrderLineId, PortalLineItemId = line.PortalLineItemId,
                    PortalLineItemVariantId = line.PortalLineItemVariantId, PortalPackNo = line.PortalPackNo, PortalOrderType = line.PortalOrderType,
                    PortalSLA = line.PortalSLA, ShippingProviderType = line.ShippingProviderType
                });
            }
        }
        var no = 0;
        foreach (var line in result) line.DocumentLineNo = no += DocumentLines.Step;
        return result;
    }

    /// <summary><see cref="Expand"/> for an order not saved yet: replaces its lines and weighs it again.</summary>
    public void ExpandOrder(SalesHeader order, Dictionary<string, ItemInfo> items)
    {
        var lines = Expand(order.Lines.ToList(), order.WebStoreId, items);
        order.Lines.Clear();
        foreach (var line in lines) order.Lines.Add(line);
        order.TotalItemWeightKg = lines.Sum(l => items[l.ItemNo].WeightKg * l.BaseQuantity);
        order.TotalShipWeight = lines.Sum(l => items[l.ItemNo].ShipWeightKg * l.BaseQuantity);
    }
}
