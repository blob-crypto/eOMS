using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;

namespace OMS.Web.Services;

/// <summary>Converts quantities between units of one item. Pack sizes differ per item, so conversions are defined per item
/// (tblItemUOM): the item's base unit (Item.UOM) has factor 1, every other unit holds its number of base units.</summary>
public class UomService(AppDbContext db)
{
    public record Result(bool Ok, decimal Value, string? Error);

    /// <summary>result = qty * factor(from) / factor(to). Units not defined for the item are reported in the result.</summary>
    public async Task<Result> TryConvertForItemAsync(string companyId, string itemId, decimal qty, string from, string to)
    {
        from = (from ?? "").Trim().ToUpperInvariant(); to = (to ?? "").Trim().ToUpperInvariant();
        var item = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && i.ItemId == itemId)
            .Select(i => new { i.UOM, Rows = i.Conversions.Select(c => new { c.UOM, c.Factor }).ToList() }).FirstOrDefaultAsync();
        if (item == null) return new(false, 0, "Item not found.");
        decimal? Factor(string u) => u == item.UOM ? 1m : item.Rows.FirstOrDefault(r => r.UOM == u)?.Factor;
        if (Factor(from) is not { } f) return new(false, 0, $"{from} is not defined for item {itemId}.");
        if (Factor(to) is not { } t) return new(false, 0, $"{to} is not defined for item {itemId}.");
        if (f <= 0 || t <= 0) return new(false, 0, "A unit has an invalid factor.");
        return new(true, qty * f / t, null);
    }

    /// <summary>Converts or throws InvalidOperationException.</summary>
    public async Task<decimal> ConvertForItemAsync(string companyId, string itemId, decimal qty, string from, string to)
    {
        var r = await TryConvertForItemAsync(companyId, itemId, qty, from, to);
        return r.Ok ? r.Value : throw new InvalidOperationException(r.Error);
    }
}
