using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services.Import;
using OMS.Web.Services.Lazada;

namespace OMS.Web.Services.Shopee;

/// <summary>What one Shopee import did. Messages never contain credentials.</summary>
public sealed class ShopeeImportResult
{
    /// <summary>Shopee orders found (status READY_TO_SHIP, created in the look-back window).</summary>
    public int Found { get; set; }
    /// <summary>Of those, already imported earlier (same Shopee order number on a sales order of the company).</summary>
    public int AlreadyImported { get; set; }
    public List<string> Created { get; } = new();
    /// <summary>Orders not imported, one message each (unknown SKU, missing address...).</summary>
    public List<string> Skipped { get; } = new();
}

/// <summary>SO Overview → Marketplaces → SHOPEE → Import (user rules, 2026-12-09): fetches the web store's Shopee orders with status
/// <c>READY_TO_SHIP</c> created in the last <see cref="LookBackDays"/> days (get_order_list, then get_order_detail in batches of 50) and creates one OPEN
/// sales order per order not imported yet, in the location chosen at Import. A line's Shopee SKU (the variation's model SKU, else the item SKU) must be the
/// OMS Item No of an active item; an order with another SKU or without the address fields a sales order needs is skipped and reported (the others still go in).
/// Each Shopee order line becomes its own sales line; the unit price is what the buyer paid per unit (model_discounted_price).</summary>
public class ShopeeOrderImport(AppDbContext db, ShopeeClient shopee, ILogger<ShopeeOrderImport> log, OMS.Web.Services.Marketplace.ImportProgress progress)
{
    public const int LookBackDays = 14;
    public const string Status = "READY_TO_SHIP";
    private const int PageSize = 100, DetailBatch = 50, MaxOrders = 5000;

    /// <summary>The fetched data of one Shopee order (get_order_detail entry).</summary>
    public sealed record SpOrder(string OrderSn, DateTime OrderDate, string Status, JsonElement Detail);

    public async Task<ShopeeImportResult> ImportAsync(string companyId, string userId, CompanyWebStore webStore, string locationId)
    {
        progress.Work("Reading the web store's API settings");
        await shopee.OpenAsync(webStore.WebStoreId, userId);
        return await SaveAsync(companyId, userId, webStore, locationId, await FetchAsync());
    }

    public async Task<ShopeeImportResult> SaveAsync(string companyId, string userId, CompanyWebStore webStore, string locationId, List<SpOrder> orders)
    {
        var result = new ShopeeImportResult { Found = orders.Count };
        if (orders.Count == 0) return result;

        // Shopee fulfils these itself: they are not imported, but the user is told which ones.
        foreach (var o in orders.Where(o => IsFulfilledByShopee(o.Detail)))
            result.Skipped.Add($"Shopee order {o.OrderSn} not imported: it is to be fulfilled by Shopee.");
        orders = orders.Where(o => !IsFulfilledByShopee(o.Detail)).ToList();
        if (orders.Count == 0) return result;
        progress.Work($"Checking which of the {orders.Count} order(s) are already in OMS");

        // Already imported: same Shopee order number (Portal SHOPEE) or as External Document No, in any status.
        var numbers = orders.Select(o => o.OrderSn).ToList();
        var done = await db.SalesHeaders.AsNoTracking()
            .Where(h => h.CompanyId == companyId && ((h.Portal == WebStorePortals.Shopee && numbers.Contains(h.PortalOrderId!)) || numbers.Contains(h.ExternalDocumentNo!)))
            .Select(h => new { h.PortalOrderId, h.ExternalDocumentNo }).ToListAsync();
        var doneKeys = new HashSet<string>(done.SelectMany(d => new[] { d.PortalOrderId ?? "", d.ExternalDocumentNo ?? "" }), StringComparer.OrdinalIgnoreCase);
        var fresh = orders.Where(o => !doneKeys.Contains(o.OrderSn)).ToList();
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
            if (problems.Count > 0) { result.Skipped.Add($"Shopee order {o.OrderSn} not imported: {string.Join(" ", problems)}"); continue; }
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
                log.LogWarning(ex, "Shopee import of {WebStore}: numbering clash, numbering again", webStore.WebStoreId);
                db.ChangeTracker.Clear();
            }
        }
        result.Created.AddRange(plans.Select(h => h.DocumentNo));
        foreach (var h in plans) await shopee.LinkLogAsync(h.PortalOrderId ?? "", h.DocumentNo);   // tblAPILog rows of that order get its SO number
        return result;
    }

    /// <summary>READY_TO_SHIP orders created in the look-back window, oldest first, with their details.</summary>
    private async Task<List<SpOrder>> FetchAsync()
    {
        var now = DateTimeOffset.UtcNow;
        var from = now.AddDays(-LookBackDays).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var to = now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var sns = new List<string>();
        var cursor = "";
        while (sns.Count < MaxOrders)
        {
            var data = await shopee.GetAsync("/api/v2/order/get_order_list", new Dictionary<string, string>
            {
                ["time_range_field"] = "create_time", ["time_from"] = from, ["time_to"] = to, ["page_size"] = PageSize.ToString(CultureInfo.InvariantCulture),
                ["order_status"] = Status, ["cursor"] = cursor
            });
            if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("order_list", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var o in list.EnumerateArray()) { var sn = LazadaClient.Str(o, "order_sn"); if (sn != "" && !sns.Contains(sn)) sns.Add(sn); }
            progress.Work($"{sns.Count} order(s) found so far");
            var more = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("more", out var m) && m.ValueKind == JsonValueKind.True;
            cursor = LazadaClient.Str(data, "next_cursor");
            if (!more || cursor == "") break;
        }

        var orders = new List<SpOrder>();
        foreach (var batch in sns.Chunk(DetailBatch))
        {
            var data = await shopee.GetAsync("/api/v2/order/get_order_detail", new Dictionary<string, string>
            {
                ["order_sn_list"] = string.Join(",", batch),
                ["response_optional_fields"] = "buyer_user_id,buyer_username,recipient_address,item_list,note,shipping_carrier,checkout_shipping_carrier,create_time,order_status,package_list,ship_by_date,fulfillment_flag"
            }, batch.Length == 1 ? batch[0] : "");   // the log names the order only when the call is about one
            if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("order_list", out var list) || list.ValueKind != JsonValueKind.Array) continue;
            foreach (var d in list.EnumerateArray())
            {
                var status = LazadaClient.Str(d, "order_status");
                if (status != "" && status != Status) continue;   // moved on since the list was read
                orders.Add(new SpOrder(LazadaClient.Str(d, "order_sn"), DateOf(LazadaClient.Num(d, "create_time")), status == "" ? Status : status, d.Clone()));
            }
        }
        return orders.Where(o => o.OrderSn != "").OrderBy(o => o.OrderDate).ThenBy(o => LazadaClient.Num(o.Detail, "create_time")).ThenBy(o => o.OrderSn, StringComparer.Ordinal).ToList();
    }

    /// <summary>True when Shopee's fulfillment_flag says Shopee ships the order itself (fulfilled_by_shopee).</summary>
    public static bool IsFulfilledByShopee(JsonElement detail) =>
        LazadaClient.Str(detail, "fulfillment_flag").Trim().Equals("fulfilled_by_shopee", StringComparison.OrdinalIgnoreCase);

    /// <summary>The order's date (local day of its Unix create_time).</summary>
    private static DateTime DateOf(decimal createTime) =>
        createTime > 0 ? DateTimeOffset.FromUnixTimeSeconds((long)createTime).ToLocalTime().Date : DateTime.Today;

    /// <summary>The package number holding this order line (matched on item and variation), or the order's only package.</summary>
    private static string PackageOf(JsonElement detail, JsonElement line)
    {
        if (!detail.TryGetProperty("package_list", out var packs) || packs.ValueKind != JsonValueKind.Array) return "";
        foreach (var p in packs.EnumerateArray())
            if (p.TryGetProperty("item_list", out var its) && its.ValueKind == JsonValueKind.Array
                && its.EnumerateArray().Any(i => LazadaClient.Str(i, "item_id") == LazadaClient.Str(line, "item_id") && LazadaClient.Str(i, "model_id") == LazadaClient.Str(line, "model_id")))
                return LazadaClient.Str(p, "package_number");
        return packs.GetArrayLength() == 1 ? LazadaClient.Str(packs[0], "package_number") : "";
    }

    private static string Cut(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }

    /// <summary>The sales order for one Shopee order (DocumentNo still empty), or the reasons it cannot be imported.</summary>
    private static (SalesHeader? Order, List<string> Problems) Build(SpOrder o, string companyId, string userId, string webStoreId, string locationId,
        Dictionary<string, OrderImportSupport.ItemInfo> items, List<CountryInfo> countries)
    {
        var problems = new List<string>();
        var a = o.Detail.TryGetProperty("recipient_address", out var addr) && addr.ValueKind == JsonValueKind.Object ? addr : default;
        string A(string name) => a.ValueKind == JsonValueKind.Object ? LazadaClient.Str(a, name).Trim() : "";

        var name = A("name");
        var address1 = A("full_address");
        if (address1 == "") address1 = string.Join(", ", new[] { A("town"), A("district"), A("city") }.Where(x => x != ""));
        var postal = A("zipcode");
        var countryText = A("region");   // 2-letter country code
        var country = countryText == "" ? ""
            : countries.FirstOrDefault(c => c.CountryCode.Equals(countryText, StringComparison.OrdinalIgnoreCase) || c.Country.Equals(countryText, StringComparison.OrdinalIgnoreCase))?.Country ?? "";
        if (name == "") problems.Add("it has no customer name.");
        if (address1 == "") problems.Add("it has no address line 1.");
        if (postal == "") problems.Add("it has no postal code.");
        if (country == "") problems.Add(countryText == "" ? "it has no country." : $"country '{countryText}' is not in the country list.");

        var lines = new List<(string Sku, int Qty, decimal Price, JsonElement Raw)>();
        if (o.Detail.TryGetProperty("item_list", out var il) && il.ValueKind == JsonValueKind.Array)
            foreach (var i in il.EnumerateArray())
            {
                var sku = LazadaClient.Str(i, "model_sku").Trim();
                if (sku == "") sku = LazadaClient.Str(i, "item_sku").Trim();
                var qty = (int)LazadaClient.Num(i, "model_quantity_purchased");
                var price = LazadaClient.Num(i, "model_discounted_price");
                if (price <= 0) price = LazadaClient.Num(i, "model_original_price");
                if (qty > 0) lines.Add((sku, qty, price, i));
            }
        if (lines.Count == 0) problems.Add("it has no order items.");
        var unknown = lines.Select(l => l.Sku).Where(s => s == "" || !items.ContainsKey(s)).Distinct().ToList();
        if (unknown.Count > 0) problems.Add("SKU " + string.Join(", ", unknown.Select(s => s == "" ? "(blank)" : $"'{s}'")) + " is not the Item No of an item.");
        if (problems.Count > 0) return (null, problems);

        var carrier = LazadaClient.Str(o.Detail, "shipping_carrier");
        if (carrier == "") carrier = LazadaClient.Str(o.Detail, "checkout_shipping_carrier");
        var h = new SalesHeader
        {
            CompanyId = companyId, Status = "OPEN", ActionTaken = "Import Shopee SO", DocumentDate = DateTime.Now, OrderDate = o.OrderDate,
            WebStoreId = webStoreId, LocationId = locationId, ExternalDocumentNo = Cut(o.OrderSn, 100),
            Portal = WebStorePortals.Shopee, PortalOrderId = Cut(o.OrderSn, 50), PortalStatus = Cut(o.Status, 50),
            IsAdHoc = true, ShipToId = "",
            CustomerName1 = Cut(name, 100), Phone = Cut(A("phone"), 50), Address1 = Cut(address1, 300), Address2 = "",
            City = Cut(A("city"), 100), State = Cut(A("state"), 100), PostalCode = Cut(postal, 20), Country = country,
            Remarks = Cut(LazadaClient.Str(o.Detail, "note"), 1000), CarrierName = Cut(carrier, 50), PackageTrackingNo = "",
            UpdatedOn = DateTime.UtcNow, UpdatedBy = userId
        };
        var no = 0;
        var sla = LazadaClient.Num(o.Detail, "ship_by_date") is var by && by > 0
            ? DateTimeOffset.FromUnixTimeSeconds((long)by).ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "";
        foreach (var l in lines)   // one sales line per Shopee order line, so every line keeps its own references
        {
            var item = items[l.Sku];
            var price = Math.Round(l.Price, 2);
            h.Lines.Add(new SalesLine
            {
                CompanyId = companyId, DocumentLineNo = no += DocumentLines.Step, ItemNo = item.Id, ItemName = item.Name, UOM = item.BaseUom, Quantity = l.Qty,
                BaseUOM = item.BaseUom, BaseQuantity = l.Qty, UnitPrice = price, TotalPrice = price * l.Qty,
                PortalOrderId = Cut(o.OrderSn, 50), PortalOrderLineId = Cut(LazadaClient.Str(l.Raw, "order_item_id"), 50),
                PortalLineItemId = Cut(LazadaClient.Str(l.Raw, "item_id"), 50), PortalLineItemVariantId = Cut(LazadaClient.Str(l.Raw, "model_id"), 50),
                PortalPackNo = Cut(PackageOf(o.Detail, l.Raw), 50), PortalSLA = sla   // Shopee has no order type
            });
        }
        h.TotalItemWeightKg = h.Lines.Sum(l => items[l.ItemNo].WeightKg * l.BaseQuantity);
        h.TotalShipWeight = h.Lines.Sum(l => items[l.ItemNo].ShipWeightKg * l.BaseQuantity);
        return (h, problems);
    }
}
