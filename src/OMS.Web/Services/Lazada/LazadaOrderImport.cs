using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services.Import;

namespace OMS.Web.Services.Lazada;

/// <summary>What one Lazada import did. Messages never contain credentials.</summary>
public sealed class LazadaImportResult
{
    /// <summary>Lazada orders found (status pending, packed or repacked, created in the look-back window).</summary>
    public int Found { get; set; }
    /// <summary>Of those, already imported earlier (same Lazada order ID or order number on a sales order of the company).</summary>
    public int AlreadyImported { get; set; }
    /// <summary>Lazada orders packed by this import (/order/fulfill/pack).</summary>
    public int Packed { get; set; }
    /// <summary>New sales order numbers.</summary>
    public List<string> Created { get; } = new();
    /// <summary>Orders not imported, one message each (unknown SKU, missing address...).</summary>
    public List<string> Skipped { get; } = new();
}

/// <summary>SO Overview → Marketplaces → LAZADA → Import (user rules, 2026-12-09): fetches the web store's Lazada orders with status
/// <c>pending</c>, <c>packed</c> or <c>repacked</c> (<see cref="Statuses"/>) created in the last <see cref="LookBackDays"/> days and creates one OPEN sales order per order not imported yet,
/// in the location chosen at Import. A line's Lazada seller SKU must be the OMS Item No of an item; an order with any other SKU, or
/// without the address fields a sales order needs, is skipped and reported (the others still go in, and a later Import picks it up).
/// Lazada sends one order item per unit, and each becomes its own sales line of 1 base unit with its Lazada references; the unit price is
/// Lazada's <c>item_price</c>. Cancelled or returned items of an order are left out.
/// Items still <c>pending</c> or <c>repacked</c> are first packed on Lazada (<c>/order/fulfill/pack</c>), and only for an order that is about to be
/// imported. An order whose items are in more than one package becomes one sales order per package, numbered base-1, base-2 ...</summary>
public class LazadaOrderImport(AppDbContext db, LazadaClient lazada, ILogger<LazadaOrderImport> log, OMS.Web.Services.Marketplace.ImportProgress progress)
{
    public const int LookBackDays = 14;
    /// <summary>The Lazada order statuses imported (user rules: pending, then packed and repacked, added 2026-12-09).</summary>
    public static readonly string[] Statuses = ["pending", "packed", "repacked"];
    /// <summary>Item statuses that are packed on Lazada before the order is imported.</summary>
    private static readonly string[] ToPack = ["pending", "repacked"];
    private const int PageSize = 100, ItemBatch = 50, MaxOrders = 5000;
    private static readonly string[] SkippedItemStatuses = ["canceled", "cancelled", "returned", "shipped_back", "failed", "lost_by_3pl", "damaged_by_3pl"];

    /// <summary>The fetched data of one Lazada order: the /orders/get entry and its /orders/items/get items.</summary>
    public sealed record LzOrder(string OrderId, string OrderNumber, DateTime OrderDate, string Status, JsonElement Order, List<JsonElement> Items)
    {
        /// <param name="fetchedAs">The status the order was fetched under, used when Lazada sends no "statuses" list.</param>
        public static LzOrder From(JsonElement order, List<JsonElement> items, string fetchedAs = "pending")
        {
            var id = LazadaClient.Str(order, "order_id");
            var number = LazadaClient.Str(order, "order_number");
            var status = order.TryGetProperty("statuses", out var st) && st.ValueKind == JsonValueKind.Array
                ? string.Join(",", st.EnumerateArray().Select(s => s.ToString())) : fetchedAs;
            return new LzOrder(id, number == "" ? id : number, DateOf(LazadaClient.Str(order, "created_at")), status, order, items);
        }
    }

    public async Task<LazadaImportResult> ImportAsync(string companyId, string userId, CompanyWebStore webStore, string locationId)
    {
        progress.Work("Reading the web store's API settings");
        await lazada.OpenAsync(webStore.WebStoreId, userId);
        return await SaveAsync(companyId, userId, webStore, locationId, await FetchAsync(),
            (request, orderId) => lazada.PostAsync("/order/fulfill/pack", new Dictionary<string, string> { ["packReq"] = request }, orderId));
    }

    /// <summary>Creates the sales orders for fetched Lazada orders (the part of <see cref="ImportAsync"/> after the API calls).</summary>
    /// <param name="pack">Sends one packReq for one order and returns Lazada's answer; null = nothing is packed.</param>
    public async Task<LazadaImportResult> SaveAsync(string companyId, string userId, CompanyWebStore webStore, string locationId, List<LzOrder> orders,
        Func<string, string, Task<JsonElement>>? pack = null)
    {
        var result = new LazadaImportResult { Found = orders.Count };
        if (orders.Count == 0) return result;
        progress.Work($"Checking which of the {orders.Count} order(s) are already in OMS");

        // Already imported: same Lazada order ID (Portal LAZADA) or the order number as External Document No, in any status.
        var ids = orders.Select(o => o.OrderId).ToList();
        var numbers = orders.Select(o => o.OrderNumber).ToList();
        var done = await db.SalesHeaders.AsNoTracking()
            .Where(h => h.CompanyId == companyId && ((h.Portal == WebStorePortals.Lazada && ids.Contains(h.PortalOrderId)) || numbers.Contains(h.ExternalDocumentNo!)))
            .Select(h => new { h.PortalOrderId, h.ExternalDocumentNo }).ToListAsync();
        var doneKeys = new HashSet<string>(done.SelectMany(d => new[] { "id:" + d.PortalOrderId, "no:" + d.ExternalDocumentNo }), StringComparer.OrdinalIgnoreCase);
        var fresh = orders.Where(o => !doneKeys.Contains("id:" + o.OrderId) && !doneKeys.Contains("no:" + o.OrderNumber)).ToList();
        result.AlreadyImported = orders.Count - fresh.Count;
        if (fresh.Count == 0) return result;

        var items = await OrderImportSupport.ItemsAsync(db, companyId);
        var countries = await Lookups.CountriesAsync(db);
        var bundles = await Bundles.LoadAsync(db, companyId);
        var orderable = bundles.Overlay(items, webStore.WebStoreId);   // the web store's bundle numbers count as items; they are expanded below
        var defaultCountry = countries.FirstOrDefault(c => c.CountryCode.Equals(lazada.Country, StringComparison.OrdinalIgnoreCase))?.Country ?? "";
        var localExport = await LocalExport.LoadAsync(db);

        progress.Work($"Preparing {fresh.Count} new order(s): items, addresses and countries");
        var plans = new List<List<SalesHeader>>();   // per Lazada order: one sales order, or one per package
        foreach (var fetched in fresh)
        {
            var o = fetched;
            var (order, problems) = Build(o, companyId, userId, webStore.WebStoreId, locationId, orderable, countries, defaultCountry);
            var waiting = Live(o).Where(i => ToPack.Contains(LazadaClient.Str(i, "status").ToLowerInvariant())).ToList();
            if (problems.Count == 0 && pack != null && waiting.Count > 0)   // only now: an order that will not be imported is left as it is on Lazada
            {
                var (packed, error) = await PackAsync(o, waiting, pack);
                if (packed == null) { result.Skipped.Add($"Lazada order {o.OrderNumber} not imported: it could not be packed ({error}). Check it on Lazada and import again."); continue; }
                o = packed;
                result.Packed++;
                (order, problems) = Build(o, companyId, userId, webStore.WebStoreId, locationId, orderable, countries, defaultCountry);
            }
            if (problems.Count > 0) { result.Skipped.Add($"Lazada order {o.OrderNumber} not imported: {string.Join(" ", problems)}"); continue; }
            bundles.ExpandOrder(order!, items);
            order!.LocalExport = localExport.For(order.Country);
            var parts = SplitByPackage(order, o, items);
            if (parts.Count > SalesOrderSplit.MaxPart)
            {
                result.Skipped.Add($"Lazada order {o.OrderNumber} not imported: it has {parts.Count} packages, and an order can be split into {SalesOrderSplit.MaxPart} at most.");
                continue;
            }
            plans.Add(parts);
        }
        if (plans.Count == 0) return result;
        var headers = plans.SelectMany(p => p).ToList();
        progress.Work($"Saving {headers.Count} sales order(s)");

        for (var attempt = 0; ; attempt++)
        {
            var prefix = DocumentNumbers.Prefix("SO");
            var last = await DocumentNumbers.LastSalesOrderAsync(db, prefix);
            foreach (var parts in plans)
            {
                last = DocumentNumbers.Next(prefix, last);
                for (var n = 0; n < parts.Count; n++)
                {
                    var h = parts[n];
                    h.DocumentNo = parts.Count == 1 ? last : $"{last}-{n + 1}";
                    foreach (var l in h.Lines) l.DocumentNo = h.DocumentNo;
                    db.SalesHeaders.Add(h);
                }
            }
            try { await db.SaveChangesAsync(); break; }   // one transaction: all of them or none
            catch (DbUpdateException ex) when (attempt < 3)
            {
                log.LogWarning(ex, "Lazada import of {WebStore}: numbering clash, numbering again", webStore.WebStoreId);
                db.ChangeTracker.Clear();
            }
        }
        result.Created.AddRange(headers.Select(h => h.DocumentNo));
        foreach (var h in headers) await lazada.LinkLogAsync(h.PortalOrderId ?? "", h.DocumentNo);   // tblAPILog rows of that order get its SO number
        return result;
    }

    /// <summary>The order's items that are not cancelled or returned.</summary>
    private static List<JsonElement> Live(LzOrder o) => o.Items.Where(i => !SkippedItemStatuses.Contains(LazadaClient.Str(i, "status").ToLowerInvariant())).ToList();

    /// <summary>Packs the waiting items of one order. On success the order comes back with those items marked packed and carrying the package,
    /// tracking number and shipment provider Lazada gave them; otherwise Error says why (some items may still have been packed).</summary>
    private async Task<(LzOrder? Order, string Error)> PackAsync(LzOrder o, List<JsonElement> waiting, Func<string, string, Task<JsonElement>> pack)
    {
        var ids = waiting.Select(i => LazadaClient.Str(i, "order_item_id")).ToList();
        var request = JsonSerializer.Serialize(new
        {
            pack_order_list = new[] { new { order_item_list = ids, order_id = o.OrderId } },
            delivery_type = "dropship", shipping_allocate_type = "TFS"
        });
        progress.Work($"Packing Lazada order {o.OrderNumber} ({ids.Count} item(s))");
        JsonElement answer;
        try { answer = await pack(request, o.OrderId); }
        catch (LazadaException ex) { return (null, ex.Message); }

        static JsonElement Child(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : default;
        static IEnumerable<JsonElement> Each(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : Enumerable.Empty<JsonElement>();
        var res = Child(answer, "result");
        var done = Each(Child(Child(res, "data"), "pack_order_list")).SelectMany(x => Each(Child(x, "order_item_list")))
            .GroupBy(i => LazadaClient.Str(i, "order_item_id")).ToDictionary(g => g.Key, g => g.First());
        var failed = ids.Where(id => !done.TryGetValue(id, out var d) || LazadaClient.Str(d, "item_err_code") != "0" || LazadaClient.Str(d, "package_id") == "").ToList();
        if (failed.Count > 0 || LazadaClient.Str(res, "success").Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            var why = failed.Select(id => done.TryGetValue(id, out var d) ? LazadaClient.Str(d, "msg") : "").FirstOrDefault(m => m != "" && m != "success")
                ?? LazadaClient.Str(res, "error_msg");
            return (null, why == "" ? "Lazada did not say why" : why);
        }

        var items = o.Items.Select(i =>
        {
            if (!done.TryGetValue(LazadaClient.Str(i, "order_item_id"), out var d)) return i;
            var node = JsonNode.Parse(i.GetRawText())!.AsObject();
            node["status"] = "packed";
            node["package_id"] = LazadaClient.Str(d, "package_id");
            if (LazadaClient.Str(d, "tracking_number") is { Length: > 0 } tracking) node["tracking_code"] = tracking;
            if (LazadaClient.Str(d, "shipment_provider") is { Length: > 0 } provider) node["shipment_provider"] = provider;
            return JsonSerializer.SerializeToElement(node);
        }).ToList();
        var status = string.Join(",", o.Status.Split(',').Select(s => ToPack.Contains(s.ToLowerInvariant()) ? "packed" : s).Distinct());
        return (o with { Items = items, Status = status }, "");
    }

    /// <summary>One sales order per Lazada package of the order (in the order the packages first appear), each with its own lines, weights,
    /// carrier and tracking number. An order with one package (or none) stays as it is. A line without a package goes with the first.</summary>
    private List<SalesHeader> SplitByPackage(SalesHeader order, LzOrder o, Dictionary<string, OrderImportSupport.ItemInfo> items)
    {
        var lines = order.Lines.OrderBy(l => l.DocumentLineNo).ToList();
        var packages = lines.Select(l => l.PortalPackNo ?? "").Where(p => p != "").Distinct().ToList();
        if (packages.Count < 2) return [order];
        return packages.Select((package, n) =>
        {
            var part = new SalesHeader();
            db.Entry(part).CurrentValues.SetValues(order);
            var no = 0;
            foreach (var l in lines.Where(l => l.PortalPackNo == package || (n == 0 && string.IsNullOrEmpty(l.PortalPackNo))))
            {
                l.DocumentLineNo = no += DocumentLines.Step;
                part.Lines.Add(l);
            }
            var first = o.Items.FirstOrDefault(i => Cut(LazadaClient.Str(i, "package_id"), 50) == package);
            part.CarrierName = Cut(LazadaClient.Str(first, "shipment_provider"), 50);
            part.PackageTrackingNo = Cut(LazadaClient.Str(first, "tracking_code"), 50);
            part.TotalItemWeightKg = part.Lines.Sum(l => items[l.ItemNo].WeightKg * l.BaseQuantity);
            part.TotalShipWeight = part.Lines.Sum(l => items[l.ItemNo].ShipWeightKg * l.BaseQuantity);
            return part;
        }).ToList();
    }

    /// <summary>Orders of the look-back window in any of the <see cref="Statuses"/>, oldest first, each with its order items. /orders/get
    /// takes one status per call, so each status is fetched (and paged) on its own; an order found under two statuses is kept once.</summary>
    private async Task<List<LzOrder>> FetchAsync()
    {
        var after = DateTimeOffset.Now.AddDays(-LookBackDays).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        var list = new List<LzOrder>();
        var seen = new HashSet<string>();
        foreach (var status in Statuses)
        {
            for (var offset = 0; offset < MaxOrders && list.Count < MaxOrders; offset += PageSize)
            {
                var data = await lazada.GetAsync("/orders/get", new Dictionary<string, string>
                {
                    ["created_after"] = after, ["status"] = status, ["sort_by"] = "created_at", ["sort_direction"] = "ASC",
                    ["offset"] = offset.ToString(CultureInfo.InvariantCulture), ["limit"] = PageSize.ToString(CultureInfo.InvariantCulture)
                });
                var page = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("orders", out var os) && os.ValueKind == JsonValueKind.Array
                    ? os.EnumerateArray().ToList() : [];
                foreach (var o in page)
                {
                    var id = LazadaClient.Str(o, "order_id");
                    if (id != "" && seen.Add(id)) list.Add(LzOrder.From(o, new(), status));
                }
                progress.Work($"{list.Count} order(s) found so far");
                if (page.Count < PageSize) break;
            }
        }
        // Oldest first across the statuses, so the sales order numbers follow the order dates.
        list = list.OrderBy(o => o.OrderDate).ThenBy(o => LazadaClient.Str(o.Order, "created_at"), StringComparer.Ordinal).ThenBy(o => o.OrderId, StringComparer.Ordinal).ToList();

        foreach (var batch in list.Chunk(ItemBatch))
        {
            var data = await lazada.GetAsync("/orders/items/get", new Dictionary<string, string> { ["order_ids"] = "[" + string.Join(",", batch.Select(o => o.OrderId)) + "]" },
                batch.Length == 1 ? batch[0].OrderId : "");   // the log names the order only when the call is about one
            if (data.ValueKind != JsonValueKind.Array) continue;
            foreach (var entry in data.EnumerateArray())
            {
                var order = batch.FirstOrDefault(o => o.OrderId == LazadaClient.Str(entry, "order_id"));
                if (order != null && entry.TryGetProperty("order_items", out var its) && its.ValueKind == JsonValueKind.Array) order.Items.AddRange(its.EnumerateArray());
            }
        }
        return list;
    }

    /// <summary>The order's own date as Lazada gives it ("2026-12-01 10:00:00 +0800": the date part, the seller's local day).</summary>
    private static DateTime DateOf(string createdAt) =>
        createdAt.Length >= 10 && DateTime.TryParseExact(createdAt[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.Today;

    private static string Cut(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }

    /// <summary>The sales order for one Lazada order (DocumentNo still empty), or the reasons it cannot be imported.</summary>
    private static (SalesHeader? Order, List<string> Problems) Build(LzOrder o, string companyId, string userId, string webStoreId, string locationId,
        Dictionary<string, OrderImportSupport.ItemInfo> items, List<CountryInfo> countries, string defaultCountry)
    {
        var problems = new List<string>();
        var a = o.Order.TryGetProperty("address_shipping", out var addr) && addr.ValueKind == JsonValueKind.Object ? addr : default;
        string A(string name) => a.ValueKind == JsonValueKind.Object ? LazadaClient.Str(a, name).Trim() : "";

        var name = string.Join(" ", new[] { A("first_name"), A("last_name") }.Where(x => x != ""));
        if (name == "") name = string.Join(" ", new[] { LazadaClient.Str(o.Order, "customer_first_name"), LazadaClient.Str(o.Order, "customer_last_name") }.Where(x => x.Trim() != "")).Trim();
        var address1 = A("address1");
        var address2 = string.Join(", ", new[] { A("address2"), A("address3"), A("address4"), A("address5") }.Where(x => x != ""));
        var postal = A("post_code");
        var countryText = A("country");
        var country = countryText == "" ? defaultCountry
            : countries.FirstOrDefault(c => c.Country.Equals(countryText, StringComparison.OrdinalIgnoreCase) || c.CountryCode.Equals(countryText, StringComparison.OrdinalIgnoreCase))?.Country ?? "";
        if (name == "") problems.Add("it has no customer name.");
        if (address1 == "") problems.Add("it has no address line 1.");
        if (postal == "") problems.Add("it has no postal code.");
        if (country == "") problems.Add(countryText == "" ? "it has no country." : $"country '{countryText}' is not in the country list.");

        var live = Live(o);
        if (live.Count == 0) problems.Add("it has no open order items.");
        var unknown = live.Select(i => LazadaClient.Str(i, "sku").Trim()).Where(s => s == "" || !items.ContainsKey(s)).Distinct().ToList();
        if (unknown.Count > 0) problems.Add("seller SKU " + string.Join(", ", unknown.Select(s => s == "" ? "(blank)" : $"'{s}'")) + " is not the Item No of an item.");
        if (problems.Count > 0) return (null, problems);

        var now = DateTime.UtcNow;
        var first = live[0];
        var h = new SalesHeader
        {
            CompanyId = companyId, Status = "OPEN", ActionTaken = "Import Lazada SO", DocumentDate = DateTime.Now, OrderDate = o.OrderDate,
            WebStoreId = webStoreId, LocationId = locationId, ExternalDocumentNo = Cut(o.OrderNumber, 100),
            Portal = WebStorePortals.Lazada, PortalOrderId = Cut(o.OrderId, 50), PortalStatus = Cut(o.Status, 50),
            IsAdHoc = true, ShipToId = "",
            CustomerName1 = Cut(name, 100), Phone = Cut(A("phone"), 50), Address1 = Cut(address1, 300), Address2 = Cut(address2, 300),
            City = Cut(A("city"), 100), State = Cut(A("addressDsitrict") is { Length: > 0 } dist ? dist : A("region"), 100), PostalCode = Cut(postal, 20), Country = country,
            Remarks = Cut(LazadaClient.Str(o.Order, "remarks"), 1000),
            CarrierName = Cut(LazadaClient.Str(first, "shipment_provider"), 50), PackageTrackingNo = Cut(LazadaClient.Str(first, "tracking_code"), 50),
            UpdatedOn = now, UpdatedBy = userId
        };
        var no = 0;
        foreach (var i in live)   // one sales line per Lazada order item (= one unit), so every Lazada line ID is kept (user decision)
        {
            var item = items[LazadaClient.Str(i, "sku").Trim()];
            var price = Math.Round(LazadaClient.Num(i, "item_price"), 2);
            h.Lines.Add(new SalesLine
            {
                CompanyId = companyId, DocumentLineNo = no += DocumentLines.Step, ItemNo = item.Id, ItemName = item.Name, UOM = item.BaseUom, Quantity = 1,
                BaseUOM = item.BaseUom, BaseQuantity = 1, UnitPrice = price, TotalPrice = price,
                PortalOrderId = Cut(o.OrderId, 50), PortalOrderLineId = Cut(LazadaClient.Str(i, "order_item_id"), 50),
                PortalLineItemId = Cut(LazadaClient.Str(i, "product_id"), 50), PortalLineItemVariantId = Cut(LazadaClient.Str(i, "sku_id"), 50),
                PortalPackNo = Cut(LazadaClient.Str(i, "package_id"), 50), PortalOrderType = Cut(LazadaClient.Str(i, "order_type"), 50),
                PortalSLA = Cut(LazadaClient.Str(i, "fulfillment_sla"), 200),
                ShippingProviderType = Cut(LazadaClient.Str(i, "shipping_provider_type"), 50)
            });
        }
        h.TotalItemWeightKg = h.Lines.Sum(l => items[l.ItemNo].WeightKg * l.BaseQuantity);
        h.TotalShipWeight = h.Lines.Sum(l => items[l.ItemNo].ShipWeightKg * l.BaseQuantity);
        return (h, problems);
    }
}
