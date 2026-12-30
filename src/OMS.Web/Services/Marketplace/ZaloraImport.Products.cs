using System.Globalization;
using System.Text.Json;
using OMS.Web.Services.ItemPull;
using static OMS.Web.Services.ItemPull.PullJson;

namespace OMS.Web.Services.Marketplace;

/// <summary>Web Stores → Pull for Zalora: the product sets (/v2/product-sets), and per set its variations, stock and images; prices 100 sets at a time.</summary>
public partial class ZaloraImport
{
    public async Task<List<PulledItem>> ProductsAsync()
    {
        const int page = 100;
        var sets = new List<JsonElement>();
        for (var offset = 0; offset < MaxOrders * 4; offset += page)
        {
            var root = await GetAsync($"/v2/product-sets?status=all&limit={page}&offset={offset}");
            var found = A(root, "items").ToList();
            sets.AddRange(found);
            Progress.Work($"{sets.Count} product(s) listed so far");
            if (found.Count < page) break;
        }

        // The seller's country, from the API host (…zalora.sg, …zalora.com.my), picks among a product's prices per country.
        var country = new Uri(host).Host.Split('.')[^1].ToUpperInvariant();
        var list = new List<PulledItem>();
        foreach (var batch in sets.Chunk(100))
        {
            var prices = new Dictionary<string, decimal>();
            var answer = await GetAsync("/v2/prices?" + string.Join("&", batch.Select(s => "productSetIds%5B%5D=" + Uri.EscapeDataString(S(s, "id")))));
            foreach (var entry in Items(answer).SelectMany(e => A(e, "items").Any() ? A(e, "items") : [e]))
            {
                var all = A(entry, "prices").ToList();
                var p = all.FirstOrDefault(x => S(x, "country").Equals(country, StringComparison.OrdinalIgnoreCase));
                if (p.ValueKind != JsonValueKind.Object) p = all.FirstOrDefault();
                if (p.ValueKind == JsonValueKind.Object) prices[S(entry, "productId")] = CurrentPrice(p);
            }

            foreach (var set in batch)
            {
                var id = Uri.EscapeDataString(S(set, "id"));
                var products = Items(await GetAsync($"/v2/product-set/{id}/products"))
                    .Where(p => !S(p, "status").Equals("deleted", StringComparison.OrdinalIgnoreCase)).ToList();
                if (products.Count == 0) continue;
                var stock = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in Items(await GetAsync($"/v2/stock/product-set/{id}"))) stock[S(s, "sellerSku")] = N(s, "quantity");
                var image = Items(await GetAsync($"/v2/product-set/{id}/images")).OrderBy(i => N(i, "position")).Select(i => S(i, "displayUrl")).FirstOrDefault(u => u != "") ?? "";
                foreach (var p in products)
                    list.Add(new PulledItem(S(p, "sellerSku"), Named(S(set, "name"), S(p, "variation")), S(set, "id"), S(p, "id"), "",
                        stock.GetValueOrDefault(S(p, "sellerSku")), prices.GetValueOrDefault(S(p, "id")), S(p, "status"), image, ""));
                Progress.Work($"{list.Count} item(s) read so far");
            }
        }
        return list;
    }

    /// <summary>The sale price while its dates (when given) include now, else the list price.</summary>
    private static decimal CurrentPrice(JsonElement p)
    {
        var sale = N(p, "salePrice");
        var on = sale > 0
            && (!DateTimeOffset.TryParse(S(p, "saleStartDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var from) || from <= DateTimeOffset.Now)
            && (!DateTimeOffset.TryParse(S(p, "saleEndDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var to) || to >= DateTimeOffset.Now);
        return on ? sale : N(p, "price");
    }
}
