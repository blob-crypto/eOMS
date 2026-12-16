using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services.Import;
using OMS.Web.Services.Lazada;

namespace OMS.Web.Services.Shopify;

/// <summary>What one Shopify import did. Messages never contain credentials.</summary>
public sealed class ShopifyImportResult
{
    /// <summary>Shopify orders found (open, unfulfilled, paid, created in the look-back window).</summary>
    public int Found { get; set; }
    public int AlreadyImported { get; set; }
    public List<string> Created { get; } = new();
    public List<string> Skipped { get; } = new();
}

/// <summary>SO Overview → Marketplaces → SHOPIFY → Import (user rules, 2026-12-10): fetches the web store's Shopify orders with status open,
/// fulfillment_status unfulfilled and financial_status paid created in the last <see cref="LookBackDays"/> days through the Admin GraphQL API and creates one OPEN
/// sales order per order not imported yet, in the location chosen at Import. A line's Shopify SKU must be the OMS Item No of an item; an order with another SKU
/// or without the address fields a sales order needs is skipped and reported (the others still go in). The unit price is the discounted price per unit (shop currency).</summary>
public class ShopifyOrderImport(AppDbContext db, ShopifyClient shopify, ILogger<ShopifyOrderImport> log, OMS.Web.Services.Marketplace.ImportProgress progress)
{
    public const int LookBackDays = 14;
    public const string Filter = "status:open fulfillment_status:unfulfilled financial_status:paid";
    private const int PageSize = 10, MaxLines = 50, MaxOrders = 5000;

    private const string Query = """
        query($q: String!, $after: String) {
          orders(first: 10, after: $after, query: $q, sortKey: CREATED_AT) {
            pageInfo { hasNextPage endCursor }
            nodes {
              id name createdAt note phone displayFulfillmentStatus displayFinancialStatus
              shippingAddress { name phone address1 address2 city province zip countryCodeV2 }
              lineItems(first: 50) {
                pageInfo { hasNextPage }
                nodes { id product { id } variant { id } sku currentQuantity originalUnitPriceSet { shopMoney { amount } } discountedUnitPriceSet { shopMoney { amount } } }
              }
            }
          }
        }
        """;

    public sealed record ShOrder(string Id, string Name, DateTime OrderDate, string Status, JsonElement Node);

    public async Task<ShopifyImportResult> ImportAsync(string companyId, string userId, CompanyWebStore webStore, string locationId)
    {
        progress.Work("Reading the web store's API settings");
        await shopify.OpenAsync(webStore.WebStoreId, userId);
        return await SaveAsync(companyId, userId, webStore, locationId, await FetchAsync());
    }

    public async Task<ShopifyImportResult> SaveAsync(string companyId, string userId, CompanyWebStore webStore, string locationId, List<ShOrder> orders)
    {
        var result = new ShopifyImportResult { Found = orders.Count };
        if (orders.Count == 0) return result;
        progress.Work($"Checking which of the {orders.Count} order(s) are already in OMS");

        // Already imported: same Shopify order ID (Portal SHOPIFY) or the order name as External Document No, in any status.
        var ids = orders.Select(o => o.Id).ToList();
        var names = orders.Select(o => o.Name).ToList();
        var done = await db.SalesHeaders.AsNoTracking()
            .Where(h => h.CompanyId == companyId && ((h.Portal == WebStorePortals.Shopify && ids.Contains(h.PortalOrderId!)) || names.Contains(h.ExternalDocumentNo!)))
            .Select(h => new { h.PortalOrderId, h.ExternalDocumentNo }).ToListAsync();
        var doneKeys = new HashSet<string>(done.SelectMany(d => new[] { "id:" + d.PortalOrderId, "no:" + d.ExternalDocumentNo }), StringComparer.OrdinalIgnoreCase);
        var fresh = orders.Where(o => !doneKeys.Contains("id:" + o.Id) && !doneKeys.Contains("no:" + o.Name)).ToList();
        result.AlreadyImported = orders.Count - fresh.Count;
        if (fresh.Count == 0) return result;

        var items = await OrderImportSupport.ItemsAsync(db, companyId);
        var countries = await Lookups.CountriesAsync(db);
        var bundles = await Bundles.LoadAsync(db, companyId);
        var orderable = bundles.Overlay(items, webStore.WebStoreId);   // the web store's bundle numbers count as items; they are expanded below
        var localExport = await LocalExport.LoadAsync(db);

        progress.Work($"Preparing {fresh.Count} new order(s): items, addresses and countries");
        var plans = new List<SalesHeader>();
        foreach (var o in fresh)
        {
            var (order, problems) = Build(o, companyId, userId, webStore.WebStoreId, locationId, orderable, countries);
            if (problems.Count > 0) { result.Skipped.Add($"Shopify order {o.Name} not imported: {string.Join(" ", problems)}"); continue; }
            bundles.ExpandOrder(order!, items);
            order!.LocalExport = localExport.For(order.Country);
            plans.Add(order);
        }
        if (plans.Count == 0) return result;
        progress.Work($"Saving {plans.Count} sales order(s)");

        for (var attempt = 0; ; attempt++)
        {
            var prefix = DocumentNumbers.Prefix("SO");
            var last = await DocumentNumbers.LastSalesOrderAsync(db, prefix);
            foreach (var h in plans)
            {
                last = DocumentNumbers.Next(prefix, last);
                h.DocumentNo = last;
                foreach (var l in h.Lines) l.DocumentNo = last;
                db.SalesHeaders.Add(h);
            }
            try { await db.SaveChangesAsync(); break; }   // one transaction: all of them or none
            catch (DbUpdateException ex) when (attempt < 3)
            {
                log.LogWarning(ex, "Shopify import of {WebStore}: numbering clash, numbering again", webStore.WebStoreId);
                db.ChangeTracker.Clear();
            }
        }
        result.Created.AddRange(plans.Select(h => h.DocumentNo));
        return result;
    }

    /// <summary>Open, unfulfilled, paid orders of the look-back window, oldest first (the search syntax of the orders query).</summary>
    private async Task<List<ShOrder>> FetchAsync()
    {
        var since = DateTime.UtcNow.AddDays(-LookBackDays).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        var q = $"{Filter} created_at:>={since}";
        var list = new List<ShOrder>();
        string? after = null;
        while (list.Count < MaxOrders)
        {
            var data = await shopify.QueryAsync(Query, new { q, after });
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("orders", out var orders)) break;
            if (orders.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
                foreach (var n in nodes.EnumerateArray())
                {
                    var gid = LazadaClient.Str(n, "id");
                    var id = gid[(gid.LastIndexOf('/') + 1)..];   // gid://shopify/Order/123 -> 123
                    var status = $"{LazadaClient.Str(n, "displayFulfillmentStatus")}/{LazadaClient.Str(n, "displayFinancialStatus")}";
                    if (id != "") list.Add(new ShOrder(id, LazadaClient.Str(n, "name"), DateOf(LazadaClient.Str(n, "createdAt")), status, n.Clone()));
                }
            progress.Work($"{list.Count} order(s) read so far");
            var page = orders.TryGetProperty("pageInfo", out var pi) ? pi : default;
            if (page.ValueKind != JsonValueKind.Object || !page.TryGetProperty("hasNextPage", out var more) || more.ValueKind != JsonValueKind.True) break;
            after = LazadaClient.Str(page, "endCursor");
            if (after == "") break;
        }
        return list.OrderBy(o => o.OrderDate).ThenBy(o => LazadaClient.Str(o.Node, "createdAt"), StringComparer.Ordinal).ThenBy(o => o.Id, StringComparer.Ordinal).ToList();
    }

    /// <summary>The order's date (local day of its UTC createdAt).</summary>
    private static DateTime DateOf(string createdAt) =>
        DateTimeOffset.TryParse(createdAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var d) ? d.ToLocalTime().Date : DateTime.Today;

    private static string Cut(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }

    /// <summary>The number of a global ID (gid://shopify/LineItem/123 -> 123), of the node itself or of its <paramref name="child"/> object; "" if missing.</summary>
    private static string GidNo(JsonElement node, string child)
    {
        if (child != "" && !node.TryGetProperty(child, out node)) return "";
        var gid = LazadaClient.Str(node, "id");
        return gid[(gid.LastIndexOf('/') + 1)..];
    }

    private static decimal Money(JsonElement line, string set) =>
        line.TryGetProperty(set, out var s) && s.TryGetProperty("shopMoney", out var m) ? LazadaClient.Num(m, "amount") : 0;

    /// <summary>The sales order for one Shopify order (DocumentNo still empty), or the reasons it cannot be imported.</summary>
    private static (SalesHeader? Order, List<string> Problems) Build(ShOrder o, string companyId, string userId, string webStoreId, string locationId,
        Dictionary<string, OrderImportSupport.ItemInfo> items, List<CountryInfo> countries)
    {
        var problems = new List<string>();
        var a = o.Node.TryGetProperty("shippingAddress", out var addr) && addr.ValueKind == JsonValueKind.Object ? addr : default;
        string A(string name) => a.ValueKind == JsonValueKind.Object ? LazadaClient.Str(a, name).Trim() : "";
        if (a.ValueKind != JsonValueKind.Object) problems.Add("it has no shipping address.");

        var name = A("name");
        var address1 = A("address1");
        var postal = A("zip");
        var countryText = A("countryCodeV2");
        var country = countryText == "" ? ""
            : countries.FirstOrDefault(c => c.CountryCode.Equals(countryText, StringComparison.OrdinalIgnoreCase))?.Country ?? "";
        if (a.ValueKind == JsonValueKind.Object)
        {
            if (name == "") problems.Add("it has no customer name.");
            if (address1 == "") problems.Add("it has no address line 1.");
            if (postal == "") problems.Add("it has no postal code.");
            if (country == "") problems.Add(countryText == "" ? "it has no country." : $"country '{countryText}' is not in the country list.");
        }

        var lines = new List<(string Sku, int Qty, decimal Price, JsonElement Raw)>();
        var li = o.Node.TryGetProperty("lineItems", out var l1) ? l1 : default;
        if (li.ValueKind == JsonValueKind.Object)
        {
            if (li.TryGetProperty("pageInfo", out var lp) && lp.TryGetProperty("hasNextPage", out var lm) && lm.ValueKind == JsonValueKind.True)
                problems.Add($"it has more than {MaxLines} line items.");
            if (li.TryGetProperty("nodes", out var ln) && ln.ValueKind == JsonValueKind.Array)
                foreach (var i in ln.EnumerateArray())
                {
                    var qty = (int)LazadaClient.Num(i, "currentQuantity");   // after removed or refunded units
                    var price = Money(i, "discountedUnitPriceSet");
                    if (price <= 0) price = Money(i, "originalUnitPriceSet");
                    if (qty > 0) lines.Add((LazadaClient.Str(i, "sku").Trim(), qty, price, i));
                }
        }
        if (lines.Count == 0) problems.Add("it has no order items.");
        var unknown = lines.Select(l => l.Sku).Where(s => s == "" || !items.ContainsKey(s)).Distinct().ToList();
        if (unknown.Count > 0) problems.Add("SKU " + string.Join(", ", unknown.Select(s => s == "" ? "(blank)" : $"'{s}'")) + " is not the Item No of an item.");
        if (problems.Count > 0) return (null, problems);

        var phone = A("phone") != "" ? A("phone") : LazadaClient.Str(o.Node, "phone");
        var h = new SalesHeader
        {
            CompanyId = companyId, Status = "OPEN", ActionTaken = "Import Shopify SO", DocumentDate = DateTime.Now, OrderDate = o.OrderDate,
            WebStoreId = webStoreId, LocationId = locationId, ExternalDocumentNo = Cut(o.Name, 100),
            Portal = WebStorePortals.Shopify, PortalOrderId = Cut(o.Id, 50), PortalStatus = Cut(o.Status, 50),
            IsAdHoc = true, ShipToId = "",
            CustomerName1 = Cut(name, 100), Phone = Cut(phone, 50), Address1 = Cut(address1, 300), Address2 = Cut(A("address2"), 300),
            City = Cut(A("city"), 100), State = Cut(A("province"), 100), PostalCode = Cut(postal, 20), Country = country,
            Remarks = Cut(LazadaClient.Str(o.Node, "note"), 1000), CarrierName = "", PackageTrackingNo = "",
            UpdatedOn = DateTime.UtcNow, UpdatedBy = userId
        };
        var no = 0;
        foreach (var l in lines)   // one sales line per Shopify line item, so every line keeps its own references
        {
            var item = items[l.Sku];
            var price = Math.Round(l.Price, 2);
            h.Lines.Add(new SalesLine
            {
                CompanyId = companyId, DocumentLineNo = no += DocumentLines.Step, ItemNo = item.Id, ItemName = item.Name, UOM = item.BaseUom, Quantity = l.Qty,
                BaseUOM = item.BaseUom, BaseQuantity = l.Qty, UnitPrice = price, TotalPrice = price * l.Qty,
                PortalOrderId = Cut(o.Id, 50), PortalOrderLineId = Cut(GidNo(l.Raw, ""), 50),
                PortalLineItemId = Cut(GidNo(l.Raw, "product"), 50), PortalLineItemVariantId = Cut(GidNo(l.Raw, "variant"), 50)
            });
        }
        h.TotalItemWeightKg = h.Lines.Sum(l => items[l.ItemNo].WeightKg * l.BaseQuantity);
        h.TotalShipWeight = h.Lines.Sum(l => items[l.ItemNo].ShipWeightKg * l.BaseQuantity);
        return (h, problems);
    }
}
