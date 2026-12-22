using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services.Import;
using OMS.Web.Services.Lazada;

namespace OMS.Web.Services.Marketplace;

/// <summary>A failed marketplace call. The message is safe to show: it never contains a key, secret or token.</summary>
public class MarketplaceException(string message) : Exception(message);

/// <summary>What one import did. Messages never contain credentials.</summary>
public sealed class MarketplaceImportResult
{
    public int Found { get; set; }
    public int AlreadyImported { get; set; }
    public List<string> Created { get; } = new();
    public List<string> Skipped { get; } = new();
}

/// <summary>One marketplace order line. Quantity is in the item's base unit.</summary>
public sealed record MpLine(string Sku, int Quantity, decimal UnitPrice, string LineId = "", string ItemRef = "", string VariantRef = "",
    string PackNo = "", string OrderType = "", string Sla = "", string ProviderType = "");

/// <summary>One marketplace order as read from the portal. Country is a name or a 2-letter code; <see cref="Number"/> becomes the External Document No.</summary>
public sealed class MpOrder
{
    public string Id { get; init; } = "";
    public string Number { get; init; } = "";
    public DateTime OrderDate { get; init; } = DateTime.Today;
    public string Status { get; init; } = "";
    public string Name { get; init; } = "";
    public string Phone { get; init; } = "";
    public string Email { get; init; } = "";
    public string Address1 { get; init; } = "";
    public string Address2 { get; init; } = "";
    public string City { get; init; } = "";
    public string State { get; init; } = "";
    public string PostalCode { get; init; } = "";
    public string Country { get; init; } = "";
    public string Remarks { get; init; } = "";
    public string Carrier { get; init; } = "";
    public string Tracking { get; init; } = "";
    public List<MpLine> Lines { get; init; } = new();
}

/// <summary>Shared part of the Zalora, WooCommerce and TikTok imports (SO Overview → Marketplaces): creates one OPEN sales order per marketplace
/// order not imported yet, in the location chosen at Import. A line's SKU must be the OMS Item No of an item; an order with another SKU or
/// without the address fields a sales order needs is skipped and reported (the others still go in, all in one save).
/// Every call is logged in tblAPILog.</summary>
public abstract class MarketplaceImport(AppDbContext db, ILogger log, ImportProgress progress)
{
    public const int LookBackDays = 14;
    protected const int MaxOrders = 5000;
    protected AppDbContext Db => db;
    protected ILogger Log => log;
    protected ImportProgress Progress => progress;

    /// <summary>The web store portal (<see cref="WebStorePortals"/>) and its display name.</summary>
    public abstract string Portal { get; }
    public abstract string Name { get; }
    /// <summary>Which orders are fetched, for the messages ("pending", "processing", ...).</summary>
    public abstract string Which { get; }
    /// <summary>True when the portal's order IDs are unique across shops, so an order imported through another web store counts as imported.</summary>
    protected virtual bool GlobalIds => true;

    /// <summary>Opens the web store's configuration for the API test pages (the same checks as an import).</summary>
    public Task OpenForTestAsync(string webStoreId, string userId) => OpenAsync(webStoreId, userId);

    /// <summary>An answer pretty-printed for the API test pages, token values masked; text that is not JSON is returned as it is.</summary>
    protected static string Pretty(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text);
            return LazadaClient.Mask(JsonSerializer.Serialize(doc.RootElement, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
        catch (JsonException) { return LazadaClient.Mask(text); }
    }

    protected abstract Task OpenAsync(string webStoreId, string userId);
    protected abstract Task<List<MpOrder>> FetchAsync();

    public async Task<MarketplaceImportResult> ImportAsync(string companyId, string userId, CompanyWebStore webStore, string locationId)
    {
        progress.Work("Reading the web store's API settings");
        await OpenAsync(webStore.WebStoreId, userId);
        return await SaveAsync(companyId, userId, webStore, locationId, await FetchAsync());
    }

    public async Task<MarketplaceImportResult> SaveAsync(string companyId, string userId, CompanyWebStore webStore, string locationId, List<MpOrder> orders)
    {
        var result = new MarketplaceImportResult { Found = orders.Count };
        if (orders.Count == 0) return result;
        progress.Work($"Checking which of the {orders.Count} order(s) are already in OMS");

        // Already imported, in any status: same order ID or External Document No on this web store (or the same ID anywhere on the portal).
        var ids = orders.Select(o => o.Id).ToList();
        var numbers = orders.Select(o => o.Number).ToList();
        var portal = Portal;
        var ws = webStore.WebStoreId;
        var global = GlobalIds;
        var done = await db.SalesHeaders.AsNoTracking()
            .Where(h => h.CompanyId == companyId && ((h.WebStoreId == ws && (ids.Contains(h.PortalOrderId!) || numbers.Contains(h.ExternalDocumentNo!)))
                || (global && h.Portal == portal && ids.Contains(h.PortalOrderId!))))
            .Select(h => new { h.PortalOrderId, h.ExternalDocumentNo }).ToListAsync();
        var doneKeys = new HashSet<string>(done.SelectMany(d => new[] { "id:" + d.PortalOrderId, "no:" + d.ExternalDocumentNo }), StringComparer.OrdinalIgnoreCase);
        var fresh = orders.Where(o => !doneKeys.Contains("id:" + o.Id) && !doneKeys.Contains("no:" + o.Number)).ToList();
        result.AlreadyImported = orders.Count - fresh.Count;
        if (fresh.Count == 0) return result;

        var items = await OrderImportSupport.ItemsAsync(db, companyId);
        var countries = await Lookups.CountriesAsync(db);
        var bundles = await Bundles.LoadAsync(db, companyId);
        var orderable = bundles.Overlay(items, ws);   // the web store's bundle numbers count as items; they are expanded below
        var localExport = await LocalExport.LoadAsync(db);

        progress.Work($"Preparing {fresh.Count} new order(s): items, addresses and countries");
        var plans = new List<SalesHeader>();
        foreach (var o in fresh)
        {
            var (order, problems) = Build(o, companyId, userId, ws, locationId, orderable, countries);
            if (problems.Count > 0) { result.Skipped.Add($"{Name} order {o.Number} not imported: {string.Join(" ", problems)}"); continue; }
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
                log.LogWarning(ex, "{Portal} import of {WebStore}: numbering clash, numbering again", portal, ws);
                db.ChangeTracker.Clear();
            }
        }
        result.Created.AddRange(plans.Select(h => h.DocumentNo));
        return result;
    }

    /// <summary>The sales order for one marketplace order (DocumentNo still empty), or the reasons it cannot be imported.</summary>
    private (SalesHeader? Order, List<string> Problems) Build(MpOrder o, string companyId, string userId, string webStoreId, string locationId,
        Dictionary<string, OrderImportSupport.ItemInfo> items, List<CountryInfo> countries)
    {
        var problems = new List<string>();
        var countryText = o.Country.Trim();
        var country = countryText == "" ? "" : countries.FirstOrDefault(c => c.Country.Equals(countryText, StringComparison.OrdinalIgnoreCase)
            || c.CountryCode.Equals(countryText, StringComparison.OrdinalIgnoreCase))?.Country ?? "";
        if (o.Name.Trim() == "") problems.Add("it has no customer name.");
        if (o.Address1.Trim() == "") problems.Add("it has no address line 1.");
        if (o.PostalCode.Trim() == "") problems.Add("it has no postal code.");
        if (country == "") problems.Add(countryText == "" ? "it has no country." : $"country '{countryText}' is not in the country list.");
        if (o.Lines.Count == 0) problems.Add("it has no open order items.");
        var unknown = o.Lines.Select(l => l.Sku.Trim()).Where(s => s == "" || !items.ContainsKey(s)).Distinct().ToList();
        if (unknown.Count > 0) problems.Add("SKU " + string.Join(", ", unknown.Select(s => s == "" ? "(blank)" : $"'{s}'")) + " is not the Item No of an item.");
        if (problems.Count > 0) return (null, problems);

        var h = new SalesHeader
        {
            CompanyId = companyId, Status = "OPEN", ActionTaken = $"Import {Name} SO", DocumentDate = DateTime.Now, OrderDate = o.OrderDate,
            WebStoreId = webStoreId, LocationId = locationId, ExternalDocumentNo = Cut(o.Number, 100),
            Portal = Portal, PortalOrderId = Cut(o.Id, 50), PortalStatus = Cut(o.Status, 50),
            IsAdHoc = true, ShipToId = "",
            CustomerName1 = Cut(o.Name, 100), Phone = Cut(o.Phone, 50), Email = Cut(o.Email, 200), Address1 = Cut(o.Address1, 300), Address2 = Cut(o.Address2, 300),
            City = Cut(o.City, 100), State = Cut(o.State, 100), PostalCode = Cut(o.PostalCode, 20), Country = country,
            Remarks = Cut(o.Remarks, 1000), CarrierName = Cut(o.Carrier, 50), PackageTrackingNo = Cut(o.Tracking, 50),
            UpdatedOn = DateTime.UtcNow, UpdatedBy = userId
        };
        var no = 0;
        foreach (var l in o.Lines)   // one sales line per marketplace line, so every line keeps its own references
        {
            var item = items[l.Sku.Trim()];
            var price = Math.Round(l.UnitPrice, 2);
            h.Lines.Add(new SalesLine
            {
                CompanyId = companyId, DocumentLineNo = no += DocumentLines.Step, ItemNo = item.Id, ItemName = item.Name, UOM = item.BaseUom, Quantity = l.Quantity,
                BaseUOM = item.BaseUom, BaseQuantity = l.Quantity, UnitPrice = price, TotalPrice = price * l.Quantity,
                PortalOrderId = Cut(o.Id, 50), PortalOrderLineId = Cut(l.LineId, 50), PortalLineItemId = Cut(l.ItemRef, 50),
                PortalLineItemVariantId = Cut(l.VariantRef, 50), PortalPackNo = Cut(l.PackNo, 50),
                PortalOrderType = Cut(l.OrderType, 50), PortalSLA = Cut(l.Sla, 50),
                ShippingProviderType = Cut(l.ProviderType, 50)
            });
        }
        h.TotalItemWeightKg = h.Lines.Sum(l => items[l.ItemNo].WeightKg * l.BaseQuantity);
        h.TotalShipWeight = h.Lines.Sum(l => items[l.ItemNo].ShipWeightKg * l.BaseQuantity);
        return (h, problems);
    }

    // ---- Helpers for the importers.

    protected static string Cut(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }
    protected static string Str(JsonElement e, string name) => LazadaClient.Str(e, name).Trim();
    protected static decimal Num(JsonElement e, string name) => LazadaClient.Num(e, name);
    protected static JsonElement Obj(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;
    protected static IEnumerable<JsonElement> Arr(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : Enumerable.Empty<JsonElement>();
    protected static string Join(string separator, params string[] parts) => string.Join(separator, parts.Select(p => p.Trim()).Where(p => p != ""));
    protected static string Minute(DateTimeOffset d) => d.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>The configured API host: compulsory, an absolute https URL; the trailing slash is dropped.</summary>
    protected string HostOf(string? hostUrl, string webStoreId, string table)
    {
        var h = (hostUrl ?? "").Trim().TrimEnd('/');
        if (h == "") throw new MarketplaceException($"The {Name} configuration of web store {webStoreId} is incomplete: it has no Host URL ({table}.HostURL).");
        if (!Uri.TryCreate(h, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps || u.Query != "")
            throw new MarketplaceException($"The HostURL of {webStoreId} in {table} is not a valid https address.");
        return h;
    }

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <summary>Sends one call and writes one tblAPILog row for it (the user's own table), answered or not: <paramref name="logUrl"/> must not
    /// carry keys or signatures, and token values in the answer are masked. A failed log write does not stop the call.</summary>
    protected async Task<(int Status, string Text)> SendAsync(HttpRequestMessage request, string logUrl, string payload, string userId)
    {
        int status; string text;
        progress.Calling($"{Name} {request.Method} {new Uri(logUrl).AbsolutePath}");
        try
        {
            using var response = await Http.SendAsync(request);
            status = (int)response.StatusCode;
            text = await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex)
        {
            progress.Call("No response");
            await WriteLogAsync(logUrl, payload, $"(no response) {ex.GetType().Name}", userId);
            log.LogWarning("{Portal} call failed: {Error}", Name, ex.GetType().Name);   // the message could repeat the address with its query
            throw new MarketplaceException($"{Name} could not be reached. Try again.");
        }
        progress.Call($"Response received (HTTP {status}); reading the response JSON");
        await WriteLogAsync(logUrl, payload, text == "" ? $"(empty) HTTP {status}" : text, userId);
        return (status, text);
    }

    protected JsonElement Parse(string text, int status)
    {
        try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text); return doc.RootElement.Clone(); }
        catch (JsonException) { throw new MarketplaceException($"{Name} answered with something that is not JSON (HTTP {status})."); }
    }

    private async Task WriteLogAsync(string url, string payload, string response, string userId)
    {
        try
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.tblAPILog (DocumentNo, PortalOrderId, URL, Payload, Response, UpdatedBy, UpdatedOn)
                VALUES ('', '', {Cut(url, 4000)}, {LazadaClient.Mask(payload)}, {LazadaClient.Mask(response)}, {Cut(userId, 100)}, {DateTime.Now})
                """);
        }
        catch (Exception ex) { log.LogWarning(ex, "Could not write tblAPILog for {Url}", url); }
    }
}
