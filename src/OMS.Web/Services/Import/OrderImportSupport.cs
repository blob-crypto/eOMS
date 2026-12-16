using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;

namespace OMS.Web.Services.Import;

/// <summary>What the sales and purchase order imports share. A file has one row per order line; rows with the same External Document No
/// form one order. Order (header) columns are taken from the first row of the order that fills them; another row of the same order may
/// leave them blank, but a different value is an error.</summary>
public static class OrderImportSupport
{
    public const string ExtKey = "ExternalDocumentNo";

    /// <summary>An item of the company with the units it can be ordered in (base unit = factor 1, plus its tblItemUOM conversions).</summary>
    public record ItemInfo(string Id, string Name, string BaseUom, decimal Rsp, decimal WeightKg, decimal ShipWeightKg, Dictionary<string, int> Units);

    /// <summary>One checked order line: item, the unit as typed (or the base unit), quantity in that unit, its factor and the price (sales only).</summary>
    public record LinePlan(ItemInfo Item, string Uom, int Quantity, int Factor, decimal? UnitPrice)
    {
        public int BaseQuantity => Quantity * Factor;
    }

    /// <summary>The company's items. Sales take inactive items too (user rule, 2026-12-16); purchases pass <paramref name="activeOnly"/>.</summary>
    public static async Task<Dictionary<string, ItemInfo>> ItemsAsync(AppDbContext db, string companyId, bool activeOnly = false)
    {
        var conversions = (await db.ItemUoms.AsNoTracking().Where(u => u.CompanyId == companyId).ToListAsync()).ToLookup(u => u.ItemNo, StringComparer.OrdinalIgnoreCase);
        return (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && (!activeOnly || i.IsActive))
                .Select(i => new { i.ItemNo, i.Description, i.UOM, i.RSP, i.WeightKg, i.ShipmentWeightKg }).ToListAsync())
            .ToDictionary(i => i.ItemNo, i =>
            {
                var units = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { [i.UOM] = 1 };
                foreach (var u in conversions[i.ItemNo]) units.TryAdd(u.UOM, u.Factor);
                return new ItemInfo(i.ItemNo, ItemText.Snapshot(i.Description), i.UOM, i.RSP, i.WeightKg, i.ShipmentWeightKg, units);
            }, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Rows grouped into orders by External Document No (any case), in the order they first appear. A row without one is its own group.</summary>
    public static List<List<ImportRaw>> Group(List<ImportRaw> rows)
    {
        var groups = new List<List<ImportRaw>>();
        var byKey = new Dictionary<string, List<ImportRaw>>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rows)
        {
            var key = r[ExtKey];
            if (key.Length == 0) { groups.Add([r]); continue; }
            if (!byKey.TryGetValue(key, out var g)) { g = []; byKey[key] = g; groups.Add(g); }
            g.Add(r);
        }
        return groups;
    }

    /// <summary>The order-level value of a column: the first non-blank one in the group; a row with a different non-blank value gets an error.</summary>
    public static string Header(List<ImportRaw> group, string key, string label, Dictionary<int, List<string>> errors)
    {
        var first = group.FirstOrDefault(r => r[key].Length > 0);
        if (first == null) return "";
        var value = first[key];
        foreach (var r in group)
            if (r[key].Length > 0 && !string.Equals(r[key], value, StringComparison.OrdinalIgnoreCase))
                errors[r.Row].Add($"{label} '{r[key]}' differs from '{value}' on row {first.Row} of the same order.");
        return value;
    }

    /// <summary>Checks one line row: an item, a unit of that item (blank = base unit), a whole quantity of at least 1 and,
    /// for sales, an optional price of 0 or more (blank = RSP x unit factor).</summary>
    public static LinePlan? Line(ImportRaw r, List<string> errs, Dictionary<string, ItemInfo> items, bool withPrice)
    {
        var before = errs.Count;   // the list may already hold the row's order-level errors
        var id = r["ItemNo"];
        ItemInfo? item = null;
        if (id.Length == 0) errs.Add("Item No is missing.");
        else if (!items.TryGetValue(id, out item)) errs.Add(withPrice ? $"'{id}' is not an item of this company." : $"'{id}' is not an active item of this company.");
        var uom = r["UOM"].ToUpperInvariant();
        var factor = 0;
        if (item != null)
        {
            if (uom.Length == 0) uom = item.BaseUom;
            if (!item.Units.TryGetValue(uom, out factor)) errs.Add($"Unit '{uom}' is not defined for item {item.Id} (units: {string.Join(", ", item.Units.Keys)}).");
        }
        var qty = 0;
        if (r["Quantity"].Length == 0) errs.Add("Quantity is missing.");
        else if (!ExcelImport.TryInt(r["Quantity"], out qty) || qty < 1) errs.Add("Quantity must be a whole number of at least 1.");
        else if (factor > 0 && (long)qty * factor > int.MaxValue) errs.Add("Quantity is too large.");
        decimal? price = null;
        if (withPrice && r["UnitPrice"].Length > 0)
        {
            if (!ExcelImport.TryDecimal(r["UnitPrice"], out var p) || p < 0) errs.Add("Unit price must be a number of 0 or more.");
            else price = Math.Round(p, 2);
        }
        if (withPrice && item != null && factor > 0 && qty > 0 && (price ?? item.Rsp * factor) > 9_999_999_999_999_999m / qty) errs.Add("The line total is too large.");
        return errs.Count == before && item != null ? new LinePlan(item, item.Units.Keys.First(k => k.Equals(uom, StringComparison.OrdinalIgnoreCase)), qty, factor, price) : null;
    }

    /// <summary>A date column: blank = <paramref name="blank"/>; otherwise a valid date or an error.</summary>
    public static DateTime? Date(string value, string label, DateTime? blank, List<string> errs)
    {
        if (value.Length == 0) return blank;
        if (ExcelImport.TryDate(value, out var d)) return d.Date;
        errs.Add($"{label} '{value}' is not a valid date (use for example 2026-12-31 or 31/12/2026).");
        return null;
    }

    public static void MaxLen(List<string> errs, string value, string label, int max)
    {
        if (value.Length > max) errs.Add($"{label} is longer than {max} characters.");
    }
}
