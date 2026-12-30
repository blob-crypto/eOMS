using System.Globalization;
using System.Text.Json;
using OMS.Web.Services.Lazada;
using OMS.Web.Services.Marketplace;
using OMS.Web.Services.Shopify;
using static OMS.Web.Services.ItemPull.PullJson;

namespace OMS.Web.Services.ItemPull;

/// <summary>The product reads of Lazada, Shopee and Shopify (the other portals' are with their import classes).</summary>
public partial class ItemPullService
{
    private const int MaxProducts = 20000;

    // ---- Lazada: /products/get, one row per SKU of each product.
    private async Task<List<PulledItem>> LazadaAsync()
    {
        // Lazada times out on pages holding certain products (seen on a large catalogue: a page of 5 failed where one product at a time worked),
        // so a page that times out is asked for again in smaller pieces, and the page grows again step by step afterwards.
        int[] sizes = [50, 20, 10, 5, 1, 1, 1];
        var list = new List<PulledItem>();
        var offset = 0;
        var attempt = 0;
        while (offset < MaxProducts)
        {
            var size = sizes[attempt];
            JsonElement data;
            try
            {
                data = await lazada.GetAsync("/products/get", new Dictionary<string, string>
                {
                    ["filter"] = "all", ["offset"] = offset.ToString(CultureInfo.InvariantCulture), ["limit"] = size.ToString(CultureInfo.InvariantCulture)
                });
            }
            catch (LazadaException ex) when (ex.Message.Contains("ServiceTimeout", StringComparison.OrdinalIgnoreCase) && attempt < sizes.Length - 1)
            {
                attempt++;
                progress.Work($"Lazada timed out; asking again for {sizes[attempt]} product(s) at a time");
                await Task.Delay(1000 * attempt);
                continue;
            }
            attempt = Math.Max(0, Math.Min(attempt, 4) - 1);
            var products = A(data, "products").ToList();
            foreach (var p in products) list.AddRange(LazadaProduct(p));
            progress.Work($"{list.Count} item(s) read so far");
            offset += products.Count;
            if (products.Count < size || offset >= N(data, "total_products")) break;
        }
        return list;
    }

    public static IEnumerable<PulledItem> LazadaProduct(JsonElement p)
    {
        var productName = S(O(p, "attributes"), "name");
        var productImage = First(A(p, "images"));
        foreach (var k in A(p, "skus"))
        {
            var status = S(k, "Status") is { Length: > 0 } s ? s : S(p, "status");
            if (status.Equals("deleted", StringComparison.OrdinalIgnoreCase)) continue;
            var sale = O(k, "saleProp");
            var variation = sale.ValueKind == JsonValueKind.Object
                ? string.Join(", ", sale.EnumerateObject().Select(x => x.Value.ToString().Trim()).Where(x => x != "")) : "";
            var warehouses = A(k, "multiWarehouseInventories").ToList();
            var quantity = S(k, "quantity") != "" ? N(k, "quantity") : warehouses.Sum(w => N(w, "quantity"));
            var special = N(k, "special_price");
            var onSale = special > 0
                && (!DateTime.TryParse(S(k, "special_from_time"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var from) || from <= DateTime.Now)
                && (!DateTime.TryParse(S(k, "special_to_time"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var to) || to >= DateTime.Now);
            yield return new PulledItem(S(k, "SellerSku"), Named(productName, variation), S(p, "item_id"), S(k, "SkuId"), "", quantity,
                onSale ? special : N(k, "price"), status, First(A(k, "Images")) is { Length: > 0 } image ? image : productImage,
                Only(warehouses.Select(w => S(w, "warehouseCode"))));
        }
    }

    // ---- Shopee: get_item_list per status, then get_item_base_info (50 at a time) and get_model_list for items with variations.
    private async Task<List<PulledItem>> ShopeeAsync()
    {
        var ids = new List<string>();
        foreach (var status in new[] { "NORMAL", "UNLIST", "BANNED", "REVIEWING" })
        {
            var offset = "0";
            while (ids.Count < MaxProducts)
            {
                var data = await shopee.GetAsync("/api/v2/product/get_item_list", new Dictionary<string, string>
                { ["offset"] = offset, ["page_size"] = "100", ["item_status"] = status });
                ids.AddRange(A(data, "item").Select(i => S(i, "item_id")).Where(i => i != ""));
                var next = S(data, "next_offset");
                if (S(data, "has_next_page") != "true" || next == "" || next == offset) break;
                offset = next;
            }
        }
        var list = new List<PulledItem>();
        foreach (var batch in ids.Distinct().Chunk(50))
        {
            var info = await shopee.GetAsync("/api/v2/product/get_item_base_info", new Dictionary<string, string> { ["item_id_list"] = string.Join(",", batch) });
            foreach (var item in A(info, "item_list"))
            {
                JsonElement models = default;
                if (S(item, "has_model") == "true")
                    models = await shopee.GetAsync("/api/v2/product/get_model_list", new Dictionary<string, string> { ["item_id"] = S(item, "item_id") });
                list.AddRange(ShopeeItem(item, models));
            }
            progress.Work($"{list.Count} item(s) read so far");
        }
        return list;
    }

    public static IEnumerable<PulledItem> ShopeeItem(JsonElement item, JsonElement models)
    {
        var name = S(item, "item_name");
        var id = S(item, "item_id");
        var status = S(item, "item_status");
        var image = First(A(O(item, "image"), "image_url_list"));
        if (models.ValueKind != JsonValueKind.Object)
        {
            yield return Row(item, S(item, "item_sku"), name, "", image);
            yield break;
        }
        var tier = A(models, "tier_variation").FirstOrDefault();
        var options = A(tier, "option_list").ToList();
        foreach (var m in A(models, "model"))
        {
            var index = A(m, "tier_index").Select(x => x.TryGetInt32(out var n) ? n : -1).FirstOrDefault(-1);
            var own = index >= 0 && index < options.Count ? S(O(options[index], "image"), "image_url") : "";
            var sku = S(m, "model_sku") is { Length: > 0 } s ? s : S(item, "item_sku");   // as the order import matches lines
            yield return Row(m, sku, Named(name, S(m, "model_name")), S(m, "model_id"), own != "" ? own : image);
        }

        PulledItem Row(JsonElement of, string sku, string title, string variant, string picture)
        {
            var stock = O(of, "stock_info_v2");
            return new PulledItem(sku, title, id, variant, "", N(O(stock, "summary_info"), "total_available_stock"),
                N(A(of, "price_info").FirstOrDefault(), "current_price"), status, picture,
                Only(A(stock, "seller_stock").Select(x => S(x, "location_id"))));
        }
    }

    // ---- Shopify: every product variant (GraphQL), 100 a page.
    private async Task<List<PulledItem>> ShopifyAsync()
    {
        const string query = """
            query($after: String) { productVariants(first: 100, after: $after) { pageInfo { hasNextPage endCursor }
              nodes { id sku title price inventoryQuantity image { url } inventoryItem { id }
                product { id title status featuredImage { url } } } } }
            """;
        // The location is stored only when the shop has exactly one; an app without the right to read locations just leaves it blank.
        var location = "";
        try
        {
            var shop = await shopify.QueryAsync("query { locations(first: 2) { nodes { id } } }", new { });
            location = Only(A(O(shop, "locations"), "nodes").Select(l => Number(S(l, "id"))));
        }
        catch (ShopifyException) { progress.Work("The shop's locations could not be read; the location is left blank"); }

        var list = new List<PulledItem>();
        string? after = null;
        while (list.Count < MaxProducts)
        {
            var data = await shopify.QueryAsync(query, new { after });
            var variants = O(data, "productVariants");
            foreach (var v in A(variants, "nodes"))
            {
                var p = O(v, "product");
                var title = S(v, "title");
                var image = S(O(v, "image"), "url") is { Length: > 0 } own ? own : S(O(p, "featuredImage"), "url");
                list.Add(new PulledItem(S(v, "sku"), Named(S(p, "title"), title == "Default Title" ? "" : title), Number(S(p, "id")), Number(S(v, "id")),
                    Number(S(O(v, "inventoryItem"), "id")), N(v, "inventoryQuantity"), N(v, "price"), S(p, "status"), image, location));
            }
            progress.Work($"{list.Count} item(s) read so far");
            var page = O(variants, "pageInfo");
            var next = S(page, "endCursor");
            if (S(page, "hasNextPage") != "true" || next == "" || next == after) break;
            after = next;
        }
        return list;
    }

    /// <summary>The number at the end of a GraphQL id (gid://shopify/Product/123).</summary>
    private static string Number(string gid) => gid[(gid.LastIndexOf('/') + 1)..];
}
