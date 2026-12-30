using System.Text.Json;
using OMS.Web.Services.ItemPull;
using static OMS.Web.Services.ItemPull.PullJson;

namespace OMS.Web.Services.Marketplace;

/// <summary>Web Stores → Pull for TikTok: product search, then each product's details (images and variation names).</summary>
public partial class TikTokImport
{
    public async Task<List<PulledItem>> ProductsAsync()
    {
        var found = new List<JsonElement>();
        var token = "";
        while (found.Count < MaxOrders * 4)
        {
            var query = new Dictionary<string, string> { ["page_size"] = "100" };
            if (token != "") query["page_token"] = token;
            var data = await PostAsync("/product/202309/products/search", query, """{"status":"ALL"}""");
            var page = A(data, "products").ToList();
            found.AddRange(page);
            Progress.Work($"{found.Count} product(s) listed so far");
            var next = S(data, "next_page_token");
            if (page.Count == 0 || next == "" || next == token) break;
            token = next;
        }

        var list = new List<PulledItem>();
        foreach (var p in found.Where(p => !S(p, "status").Contains("DELETE", StringComparison.OrdinalIgnoreCase)))
        {
            var id = S(p, "id");
            var (body, code, message) = await CallAsync(HttpMethod.Get, $"/product/202309/products/{Uri.EscapeDataString(id)}", new(), "");
            if (code != "0") throw new MarketplaceException($"TikTok refused the details of product {id}: {code} {message}");
            var detail = O(Parse(body, 200), "data");
            var details = A(detail, "skus").ToDictionary(k => S(k, "id"));
            var image = First(A(A(detail, "main_images").FirstOrDefault(), "urls"));
            foreach (var k in A(p, "skus"))
            {
                details.TryGetValue(S(k, "id"), out var d);
                var attributes = A(d, "sales_attributes").ToList();
                var own = attributes.Select(a => First(A(O(a, "sku_img"), "urls"))).FirstOrDefault(u => u != "") ?? "";
                var variation = string.Join(", ", attributes.Select(a => S(a, "value_name")).Where(x => x != ""));
                var price = O(k, "price");
                var stock = A(k, "inventory").ToList();
                list.Add(new PulledItem(S(k, "seller_sku"), Named(S(p, "title"), variation), id, S(k, "id"), "", stock.Sum(s => N(s, "quantity")),
                    N(price, "sale_price") is var sale && sale > 0 ? sale : N(price, "tax_exclusive_price"), S(p, "status"),
                    own != "" ? own : image, Only(stock.Select(s => S(s, "warehouse_id")))));
            }
            Progress.Work($"{list.Count} item(s) read so far");
        }
        return list;
    }
}
