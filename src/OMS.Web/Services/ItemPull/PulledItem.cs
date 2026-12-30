using System.Globalization;
using System.Text.Json;
using OMS.Web.Services.Lazada;

namespace OMS.Web.Services.ItemPull;

/// <summary>One sellable variation as a portal describes it: one row of tblItemPortal. Sku is the seller SKU (ItemNoPortal); Quantity is the
/// stock shown on the portal (PortalQuantity).</summary>
public sealed record PulledItem(string Sku, string Name, string ItemId, string VariantId, string InventoryItemId, decimal Quantity,
    decimal Price, string Status, string ImageUrl, string LocationId);

/// <summary>Reading helpers for the portals' JSON answers.</summary>
internal static class PullJson
{
    public static string S(JsonElement e, string name) => LazadaClient.Str(e, name).Trim();
    public static decimal N(JsonElement e, string name) => LazadaClient.Num(e, name);
    public static JsonElement O(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : default;
    public static IEnumerable<JsonElement> A(JsonElement e, string name) => Items(O(e, name));
    public static IEnumerable<JsonElement> Items(JsonElement e) =>
        e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : Enumerable.Empty<JsonElement>();
    /// <summary>The first text of an array of strings ("" if none).</summary>
    public static string First(IEnumerable<JsonElement> strings) =>
        strings.Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).FirstOrDefault(x => x != "") ?? "";
    /// <summary>The value when the list holds exactly one distinct non-blank one, else "".</summary>
    public static string Only(IEnumerable<string> values)
    {
        var all = values.Where(v => v != "").Distinct().Take(2).ToList();
        return all.Count == 1 ? all[0] : "";
    }
    public static string Named(string product, string variation) => variation == "" ? product : $"{product} - {variation}";
    public static string Id(decimal n) => n <= 0 ? "" : n.ToString(CultureInfo.InvariantCulture);
}
