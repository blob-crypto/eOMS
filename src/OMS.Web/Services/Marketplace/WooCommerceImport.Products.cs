using System.Text.Json;
using OMS.Web.Services.ItemPull;
using static OMS.Web.Services.ItemPull.PullJson;

namespace OMS.Web.Services.Marketplace;

/// <summary>Web Stores → Pull for WooCommerce: GET /products (trashed ones are not listed), and /products/{id}/variations for variable products.</summary>
public partial class WooCommerceImport
{
    public async Task<List<PulledItem>> ProductsAsync()
    {
        var list = new List<PulledItem>();
        foreach (var p in await PagesAsync("/products"))
        {
            var id = S(p, "id");
            var name = S(p, "name");
            var image = S(A(p, "images").FirstOrDefault(), "src");
            if (S(p, "type") != "variable")
            {
                list.Add(new PulledItem(S(p, "sku"), name, id, "", "", N(p, "stock_quantity"), N(p, "price"), S(p, "status"), image, ""));
                continue;
            }
            foreach (var v in await PagesAsync($"/products/{Uri.EscapeDataString(id)}/variations"))
            {
                var variation = string.Join(", ", A(v, "attributes").Select(a => S(a, "option")).Where(x => x != ""));
                list.Add(new PulledItem(S(v, "sku"), Named(name, variation), id, S(v, "id"), "", N(v, "stock_quantity"), N(v, "price"),
                    S(v, "status") is { Length: > 0 } s ? s : S(p, "status"), S(O(v, "image"), "src") is { Length: > 0 } own ? own : image, ""));
            }
            Progress.Work($"{list.Count} item(s) read so far");
        }
        return list;
    }

    /// <summary>Every element of a paged list.</summary>
    private async Task<List<JsonElement>> PagesAsync(string path)
    {
        var all = new List<JsonElement>();
        for (var page = 1; all.Count < MaxOrders * 4; page++)
        {
            var url = $"{host}{path}?per_page={PageSize}&page={page}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = auth;
            req.Headers.UserAgent.ParseAdd("OMS/1.0");
            var (status, text) = await SendAsync(req, url, "", user);
            if (status is 401 or 403) throw new MarketplaceException($"WooCommerce rejected the API key of {webStore} (HTTP {status}). Check tblConfigWooCommerce and that the key can read products.");
            if (status >= 400) throw new MarketplaceException($"WooCommerce answered HTTP {status}.");
            var root = Parse(text, status);
            if (root.ValueKind != JsonValueKind.Array) throw new MarketplaceException("WooCommerce did not answer with a list of products.");
            var found = root.EnumerateArray().ToList();
            all.AddRange(found);
            Progress.Work($"{all.Count} record(s) read from {path}");
            if (found.Count < PageSize) break;
        }
        return all;
    }
}
