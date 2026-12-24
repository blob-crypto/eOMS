using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services.Carriers;

/// <summary>A carrier booking that could not be made; the text is safe to show (no keys, secrets or tickets).</summary>
public sealed class CarrierException(string message) : Exception(message);

/// <summary>What a booking left behind: the tracking number (stored on the order) and the saved AWB file.</summary>
public sealed record BookingResult(string TrackingNo, string AwbPath, string? Warning);

/// <summary>
/// "Manual SO (Select Carrier)" (SO Overview): books a sales order with a carrier (SPX, SingPost, Parxl or Aramex) through its API, stores the tracking number in
/// <c>tblSalesHeader.PackageTrackingNo</c> and the AWB as a PDF in <c>C:\Temp\AWB\{carrier}\{yyyy MM dd}\</c>.
/// Credentials come from the carrier's <c>tblCarrierConfig*</c> row (the order's store first, else DEFAULT) and are never logged. Every call is written to tblAPILog
/// (secrets replaced by ***). Sender = the Company Master; parcel size = the store's (else DEFAULT) <c>tblCarrierDimensions</c> row whose quantity range holds the order's quantity.
/// </summary>
public class CarrierBookingService(AppDbContext db, CompanyMasterStore master, ILogger<CarrierBookingService> log, OMS.Web.Services.Marketplace.ImportProgress progress)
{
    public const string AwbRoot = @"C:\Temp\AWB";
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private static readonly JsonSerializerOptions JsonOut = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    // Everything one booking needs, gathered once.
    private sealed class Ctx
    {
        public SalesHeader Order = null!;
        public List<SalesLine> Lines = [];
        public Dictionary<string, Item> Items = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Cfg = new();
        public string CarrierId = "", ConfigCompany = "", UserId = "", Currency = "SGD", Goods = "";
        public Company Sender = null!;
        public string ToCountry = "", SenderCountry = "";
        public decimal WeightKg, LengthCm, WidthCm, HeightCm;
        public int TotalQty;
        public string Name1 => (Order.CustomerName1 ?? "").Trim();
        public string Name2 => (Order.CustomerName2 ?? "").Trim();
        public string FullName => $"{Name1} {Name2}".Trim();
        public string Phone => new string((Order.Phone ?? "").Where(c => char.IsDigit(c) || c is '+' or '-').ToArray());
        public string Cfgv(string k) => Cfg.TryGetValue(k, out var v) ? v.Trim() : "";
    }

    private sealed record DimRow(string StoreId, string DimensionName, decimal LengthCm, decimal WidthCm, decimal HeightCm, decimal WeightKg, int QuantityFrom, int QuantityTo);

    public async Task<BookingResult> BookAsync(string companyId, string userId, string documentNo, string carrierName)
    {
        var carrier = CarrierConfig.All.FirstOrDefault(c => c.Name == carrierName) ?? throw new CarrierException("Choose a carrier.");
        progress.Work($"Checking {documentNo} and reading the {carrier.Name} configuration");
        var c = await GatherAsync(companyId, userId, documentNo, carrier);

        (string tracking, byte[] pdf, string? warning) r;
        try
        {
            r = carrier.Slug switch
            {
                "spx" => await SpxAsync(c),
                "singpost" => await SingPostAsync(c),
                "parxl" => await ParxlAsync(c),
                "aramex" => await AramexAsync(c),
                _ => throw new CarrierException($"{carrier.Name} is not supported.")
            };
        }
        catch (CarrierException) { throw; }
        catch (Exception ex)   // never show the exception text: it could repeat an address or a token
        {
            log.LogError(ex, "{Carrier} booking of {DocumentNo} failed", carrier.Name, documentNo);
            throw new CarrierException($"{carrier.Name} booking failed: something went wrong. Check the order and the carrier configuration, then try again.");
        }

        // The tracking number is kept even when the AWB could not be saved, so the order is never booked twice by mistake.
        string path = "";
        progress.Work($"Saving the AWB and updating {documentNo}");
        string? warning = r.warning;
        if (r.pdf.Length > 0)
        {
            try { path = SavePdf(carrier.Name, documentNo, r.tracking, r.pdf); }
            catch (Exception ex)
            {
                log.LogError(ex, "Could not save the AWB of {DocumentNo}", documentNo);
                warning = $"The AWB could not be saved to {AwbRoot}.";
            }
        }
        // ExecuteUpdate: UpdatedOn stays, so a scan in progress on the order is not thrown out.
        await db.SalesHeaders.Where(h => h.DocumentNo == documentNo && h.CompanyId == companyId).ExecuteUpdateAsync(s => s
            .SetProperty(h => h.PackageTrackingNo, Cut(r.tracking, 50))
            .SetProperty(h => h.CarrierName, carrier.Name)
            .SetProperty(h => h.AWBPath, path)
            .SetProperty(h => h.IsAWBCreated, path != "")
            .SetProperty(h => h.ActionTaken, "Manual SO (Select Carrier)"));
        return new BookingResult(r.tracking, path, warning);
    }

    // ---------- gathering

    private async Task<Ctx> GatherAsync(string companyId, string userId, string documentNo, CarrierConfig.Carrier carrier)
    {
        var order = await db.SalesHeaders.AsNoTracking().FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo)
            ?? throw new CarrierException($"{documentNo} was not found.");
        if (order.Status is not ("OPEN" or "RELEASED")) throw new CarrierException($"{documentNo} is {order.Status}: only open or released orders can be booked.");
        var portal = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == companyId && w.WebStoreId == order.WebStoreId).Select(w => w.Portal).FirstOrDefaultAsync();
        if (!string.Equals(portal, "OFFLINE", StringComparison.OrdinalIgnoreCase))
            throw new CarrierException($"{documentNo} is not booked: Manual SO (Select Carrier) is only for web stores with portal OFFLINE.");
        if (!string.IsNullOrWhiteSpace(order.PackageTrackingNo))
            throw new CarrierException($"{documentNo} already has a package tracking no ({order.PackageTrackingNo}); it was not booked again.");
        var lines = await db.SalesLines.AsNoTracking().Where(l => l.CompanyId == companyId && l.DocumentNo == documentNo).OrderBy(l => l.DocumentLineNo).ToListAsync();
        if (lines.Count == 0) throw new CarrierException($"{documentNo} has no lines.");
        foreach (var (v, label) in new[] { (order.CustomerName1, "customer name"), (order.Address1, "address line 1"), (order.PostalCode, "postal code"), (order.Country, "country"), (order.Phone, "phone") })
            if (string.IsNullOrWhiteSpace(v)) throw new CarrierException($"{documentNo} has no {label}: the carrier needs it.");

        var ws = await db.CompanyWebStores.AsNoTracking().FirstOrDefaultAsync(w => w.CompanyId == companyId && w.WebStoreId == order.WebStoreId);
        var storeId = ws?.StoreId ?? "";
        var store = await db.CompanyStores.AsNoTracking().FirstOrDefaultAsync(s => s.CompanyId == companyId && s.StoreId == storeId);

        // The carrier configuration: the order's company first, else the shared DEFAULT row (key CarrierId + CompanyId).
        var rows = await CarrierConfig.ListAsync(db, carrier, [companyId, CarrierConfig.DefaultCompany]);
        var row = rows.FirstOrDefault(x => x.CompanyId == companyId) ?? rows.FirstOrDefault(x => x.CompanyId == CarrierConfig.DefaultCompany)
            ?? throw new CarrierException($"There is no {carrier.Name} configuration for company {companyId} (or DEFAULT). Add one under Setup → Carriers.");
        var cfg = await CarrierConfig.ReadAsync(db, carrier, row.CarrierId, row.CompanyId) ?? [];

        // Sender / return address = the master company (tblCompanyMaster, user rule 2026-12-21), whichever company the order belongs to.
        var m = await master.GetAsync() ?? throw new CarrierException("The Company Master has no details: the carrier needs the sender's address (Admin → Company Master).");
        var sender = new Company
        {
            CompanyId = companyId, Name = m.Name, Email = m.Email, Phone = m.Phone, Address1 = m.Address1, Address2 = m.Address2,
            City = m.City, State = m.State, PostalCode = m.PostalCode, CountryCode = m.CountryCode
        };
        foreach (var (v, label) in new[] { (sender.Name, "name"), (sender.Address1, "address line 1"), (sender.PostalCode, "postal code"), (sender.Phone, "phone"), (sender.CountryCode, "country") })
            if (string.IsNullOrWhiteSpace(v)) throw new CarrierException($"The Company Master has no {label}: the carrier needs the sender's details (Admin → Company Master).");

        var itemNos = lines.Select(l => l.ItemNo).Distinct().ToList();
        var items = await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId && itemNos.Contains(i.ItemNo)).ToListAsync();
        var codes = await CountryCodeAsync(order.Country!);
        if (codes == "") throw new CarrierException($"Country \"{order.Country}\" of {documentNo} is not in the country list.");

        var c = new Ctx
        {
            Order = order, Lines = lines, Items = items.ToDictionary(i => i.ItemNo, StringComparer.OrdinalIgnoreCase), Cfg = cfg, CarrierId = row.CarrierId, ConfigCompany = row.CompanyId,
            UserId = userId, Currency = await master.CurrencyAsync(), Sender = sender, ToCountry = codes, SenderCountry = sender.CountryCode!.ToUpperInvariant(),
            TotalQty = lines.Sum(l => l.BaseQuantity),
            Goods = (store?.DescriptionOfGoods ?? "").Trim()
        };
        if (c.Goods == "") c.Goods = Cut(items.Select(i => i.Description).FirstOrDefault(d => !string.IsNullOrWhiteSpace(d)) ?? lines[0].ItemName ?? "Goods", 100);

        // Parcel size from the store's (else DEFAULT) dimension row for the order's quantity.
        var dims = await db.Database.SqlQuery<DimRow>($"""
            SELECT StoreId, DimensionName, LengthCm, WidthCm, HeightCm, WeightKg, QuantityFrom, QuantityTo FROM dbo.tblCarrierDimensions
            WHERE StoreId IN ({storeId}, {CarrierConfig.DefaultStore})
            """).ToListAsync();
        var dim = dims.Where(d => d.StoreId == storeId).Concat(dims.Where(d => d.StoreId == CarrierConfig.DefaultStore))
            .FirstOrDefault(d => d.QuantityTo > 0 && c.TotalQty >= d.QuantityFrom && c.TotalQty <= d.QuantityTo);
        if (dim != null) (c.LengthCm, c.WidthCm, c.HeightCm) = (dim.LengthCm, dim.WidthCm, dim.HeightCm);
        // Weight: the order's shipment weight, else its item weight, else the dimension row's weight.
        c.WeightKg = order.TotalShipWeight > 0 ? order.TotalShipWeight : order.TotalItemWeightKg > 0 ? order.TotalItemWeightKg : dim?.WeightKg ?? 0;
        if (c.WeightKg <= 0) throw new CarrierException($"{documentNo} has no weight (item shipment weights are 0 and no carrier dimension row fits {c.TotalQty} unit(s)).");
        return c;
    }

    private async Task<string> CountryCodeAsync(string country)
    {
        var t = country.Trim();
        var hit = await db.Countries.AsNoTracking().FirstOrDefaultAsync(x => x.Country == t || x.CountryCode == t);
        return hit?.CountryCode.ToUpperInvariant() ?? "";
    }

    // ---------- SPX

    private async Task<(string, byte[], string?)> SpxAsync(Ctx c)
    {
        var host = Host(c, "SPX"); var appId = Need(c, "AppId", "SPX"); var appSecret = Need(c, "SecretKey", "SPX");
        var userId = Need(c, "UserId", "SPX"); var userSecret = Need(c, "UserSecret", "SPX");
        if (!long.TryParse(userId, out var uid)) throw new CarrierException("The SPX User ID in the carrier configuration is not a number.");
        var collect = c.Cfg.TryGetValue("CollectType", out var ct) && int.TryParse(ct, out var n) && n is 1 or 2 ? n : 2;
        var o = c.Order;

        // Only for pickup (CollectType 1; user rule, 2026-12-21): the soonest slot SPX offers = the earliest date and its first time slot.
        var pickups = collect != 1 ? null : await SpxCallAsync(c, host, appId, appSecret, "/open/api/v1/order/get_pickup_time",
            new JsonObject { ["user_id"] = uid, ["user_secret"] = userSecret, ["service_type"] = 1 });
        long pickupTime = 0; long rangeId = 0;
        if (pickups?["data"] is JsonArray days)
            foreach (var d in days)
            {
                var t = d?["pickup_time"]?.GetValue<long>() ?? 0;
                if (t <= 0 || (pickupTime != 0 && t >= pickupTime) || d?["slots"] is not JsonArray slots) continue;
                var slot = slots.Where(s => s != null).OrderBy(s => s!["pickup_time_range_id"]?.GetValue<long>() ?? long.MaxValue).FirstOrDefault();
                if (slot == null) continue;
                pickupTime = t; rangeId = slot["pickup_time_range_id"]?.GetValue<long>() ?? 0;
            }
        if (collect == 1 && pickupTime == 0) throw new CarrierException("SPX offered no pickup time.");

        var body = new JsonObject
        {
            ["user_id"] = uid,
            ["user_secret"] = userSecret,
            ["orders"] = new JsonArray(new JsonObject
            {
                ["order_id"] = Cut(o.DocumentNo, 50),
                ["base_info"] = new JsonObject { ["service_type"] = 1 },
                ["sender_info"] = new JsonObject
                {
                    ["sender_name"] = Cut(c.Sender.Name, 100), ["sender_phone"] = Digits(c.Sender.Phone), ["sender_post_code"] = c.Sender.PostalCode!.Trim(),
                    ["sender_detail_address"] = Cut($"{c.Sender.Address1} {c.Sender.Address2}".Trim(), 200),
                    ["sender_state"] = Cut(c.Sender.State ?? "", 100), ["sender_city"] = Cut(c.Sender.City ?? "", 100)
                },
                ["fulfillment_info"] = Fulfilment(collect, pickupTime, rangeId),
                ["deliver_info"] = new JsonObject
                {
                    ["deliver_name"] = Cut(c.FullName, 100), ["deliver_phone"] = Digits(o.Phone), ["deliver_post_code"] = o.PostalCode!.Trim(),
                    ["deliver_detail_address"] = Cut($"{o.Address1} {o.Address2}".Trim(), 200), ["deliver_instruction"] = Cut(o.OrderNotes ?? "", 200),
                    ["deliver_state"] = Cut(o.State ?? "", 100), ["deliver_city"] = Cut(o.City ?? "", 100)
                },
                // Returns go back to the sender (the Company Master).
                ["return_info"] = new JsonObject
                {
                    ["return_name"] = Cut(c.Sender.Name, 100), ["return_phone"] = Digits(c.Sender.Phone), ["return_post_code"] = c.Sender.PostalCode!.Trim(),
                    ["return_detail_address"] = Cut($"{c.Sender.Address1} {c.Sender.Address2}".Trim(), 200),
                    ["return_state"] = Cut(c.Sender.State ?? "", 100), ["return_city"] = Cut(c.Sender.City ?? "", 100)
                },
                ["parcel_info"] = ParcelSpx(c)
            })
        };
        var created = await SpxCallAsync(c, host, appId, appSecret, "/open/api/v1/order/batch_create_order", body);
        var data = created["data"];
        var tracking = data?["orders"]?.First()?["tracking_no"]?.GetValue<string>();
        if (string.IsNullOrEmpty(tracking))
        {
            var f = data?["fail_list"]?.First();
            throw new CarrierException($"SPX did not create the order: {Cut(f?["message"]?.ToString() ?? created["message"]?.ToString() ?? "no reason given", 200)}");
        }

        try
        {
            var label = await SpxCallAsync(c, host, appId, appSecret, "/open/api/v1/order/batch_get_shipping_label",
                new JsonObject { ["user_id"] = uid, ["user_secret"] = userSecret, ["tracking_no_list"] = new JsonArray(tracking) });
            var link = label["data"]?["awb_link"]?.GetValue<string>();
            if (string.IsNullOrEmpty(link)) return (tracking, [], $"SPX created {tracking} but returned no AWB: {Cut(label["data"]?["fail_list"]?.First()?["message"]?.ToString() ?? label["message"]?.ToString() ?? "", 200)}");
            return (tracking, await DownloadPdfAsync(c, "SPX", link), null);
        }
        catch (CarrierException ex) { return (tracking, [], $"SPX created {tracking}, but the AWB failed: {ex.Message}"); }
    }

    private static JsonObject Fulfilment(int collect, long pickupTime, long rangeId)
    {
        var f = new JsonObject { ["payment_role"] = 1, ["collect_type"] = collect };
        if (collect == 1) { f["pickup_time"] = pickupTime; f["pickup_time_range_id"] = rangeId; }
        return f;
    }

    private static JsonObject ParcelSpx(Ctx c)
    {
        var p = new JsonObject { ["parcel_weight"] = c.WeightKg, ["parcel_item_name"] = "Misc merchandise" };
        return p;
    }

    /// <summary>One signed SPX call: check-sign = HMAC-SHA256(app secret, "{app-id}_{timestamp}_{random}_{body}") as lower-case hex, the body signed exactly as sent.</summary>
    private async Task<JsonNode> SpxCallAsync(Ctx c, string host, string appId, string appSecret, string path, JsonObject body, params string[] secrets)
    {
        var payload = body.ToJsonString(JsonOut);
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var rnd = Random.Shared.NextInt64(1, long.MaxValue);
        var sign = Hex(HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), Encoding.UTF8.GetBytes($"{appId}_{ts}_{rnd}_{payload}")));
        using var req = new HttpRequestMessage(HttpMethod.Post, host + path) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        req.Headers.Add("app-id", appId); req.Headers.Add("check-sign", sign); req.Headers.Add("timestamp", ts.ToString()); req.Headers.Add("random-num", rnd.ToString());
        var (status, text) = await SendAsync(c, "SPX", req, host + path, payload, [appId, appSecret, .. secrets]);
        JsonNode? json;
        try { json = JsonNode.Parse(text); } catch (JsonException) { throw new CarrierException($"SPX answered with something that is not JSON (HTTP {status})."); }
        if (json is not JsonObject obj) throw new CarrierException($"SPX answered with something unexpected (HTTP {status}).");
        var code = obj["ret_code"]?.GetValue<long>() ?? -1;
        if (code != 0) throw new CarrierException($"SPX refused the request: {Cut(obj["message"]?.ToString() ?? "no reason given", 200)} (code {code}).");
        return obj;
    }

    // ---------- Parxl

    private async Task<(string, byte[], string?)> ParxlAsync(Ctx c)
    {
        var host = Host(c, "Parxl"); var merchant = Need(c, "MerchantName", "Parxl"); var secret = Need(c, "SecretKey", "Parxl");
        var o = c.Order;
        var items = new JsonArray();
        var seq = 1;
        foreach (var l in c.Lines)
        {
            c.Items.TryGetValue(l.ItemNo, out var it);
            var w = (it?.ShipmentWeightKg ?? 0) > 0 ? it!.ShipmentWeightKg * l.BaseQuantity : 0m;
            items.Add(new JsonObject
            {
                ["seq_no"] = seq++, ["description"] = Cut(l.ItemName ?? it?.Description ?? l.ItemNo, 100), ["quantity"] = l.BaseQuantity.ToString(CultureInfo.InvariantCulture),
                ["subtotal_declared_value"] = l.TotalPrice, ["SKU"] = Cut(l.ItemNo, 50), ["hs_code"] = Cut(it?.HSCode ?? "", 12),
                ["subtotal_weight"] = w, ["origin_country"] = Cut(it?.CountryOfOrigin ?? "", 2)
            });
        }
        var body = new JsonObject
        {
            ["merchant_batch_no"] = "", ["merchant_order_no"] = Cut(o.DocumentNo, 50), ["merchant_name"] = merchant,
            ["recipient_first_name"] = Cut(c.Name1, 50), ["recipient_last_name"] = Cut(c.Name2 == "" ? "-" : c.Name2, 50),
            ["recipient_addressline1"] = Cut(o.Address1 ?? "", 100), ["recipient_addressline2"] = Cut(o.Address2 ?? "", 100), ["recipient_addressline3"] = "",
            ["city_suburb"] = Cut(o.City ?? "", 50), ["state"] = Cut(o.State ?? "", 50), ["postcode"] = o.PostalCode!.Trim(), ["country"] = o.Country!.Trim(),
            ["phone"] = Digits(o.Phone), ["email"] = o.Email ?? "", ["phone_country_code"] = "", ["weight"] = c.WeightKg.ToString("0.###", CultureInfo.InvariantCulture), ["weight_unit"] = "kg",
            ["merchant_declared_currency"] = c.Currency, ["incoterm"] = "DDP", ["contains_battery"] = "N", ["battery_pack"] = "", ["contains_dg"] = "N",
            ["service_option"] = "standard", ["merchant_drop_off"] = "N", ["shipment_notification"] = "email", ["pickup_required"] = "Y", ["insure"] = "N",
            ["collection_point_name"] = "", ["shipment_type"] = string.Equals(c.ToCountry, c.SenderCountry, StringComparison.OrdinalIgnoreCase) ? "domestic" : "international", ["consolidated"] = "N", ["shipping_and_insurance_cost"] = 0, ["own_label"] = "N",
            ["item"] = items
        };
        if (c.LengthCm > 0 && c.WidthCm > 0 && c.HeightCm > 0)
        {
            body["length"] = c.LengthCm.ToString("0.##", CultureInfo.InvariantCulture); body["width"] = c.WidthCm.ToString("0.##", CultureInfo.InvariantCulture);
            body["height"] = c.HeightCm.ToString("0.##", CultureInfo.InvariantCulture); body["dimensions_unit"] = "cm";
        }
        var created = await ParxlCallAsync(c, host + "/merchant/order", body, secret, expectPdf: false);
        var data = created["data"];
        var reference = data?["PLS_shipment_booking_reference"]?.GetValue<string>() ?? data?["id"]?.GetValue<string>();
        if (string.IsNullOrEmpty(reference)) throw new CarrierException($"Parxl did not create the booking: {Cut(created.ToJsonString(), 300)}");
        var tracking = (data?["tracking_id"]?.GetValue<string>() ?? reference).Trim();

        try
        {
            var pdf = await ParxlLabelAsync(c, host, merchant, secret, reference);
            return (tracking, pdf, null);
        }
        catch (CarrierException ex) { return (tracking, [], $"Parxl booked {tracking}, but the AWB failed: {ex.Message} (Parxl only gives the label once the parcel is lodged with the last-mile provider)."); }
    }

    private async Task<JsonNode> ParxlCallAsync(Ctx c, string url, JsonObject body, string secret, bool expectPdf)
    {
        var payload = body.ToJsonString(JsonOut);
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        req.Headers.Add("X-SIA-PARCEL-HMAC-SHA256", Hex(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))));
        var (status, text) = await SendAsync(c, "Parxl", req, url, payload, [secret]);
        JsonNode? json;
        try { json = JsonNode.Parse(text); } catch (JsonException) { throw new CarrierException($"Parxl answered with something that is not JSON (HTTP {status})."); }
        if (status is < 200 or >= 300 || json is not JsonObject)
            throw new CarrierException($"Parxl refused the request (HTTP {status}): {ParxlReason(json, text)}");
        return json;
    }

    private static string ParxlReason(JsonNode? json, string text)
    {
        var msgs = (json?["error"] as JsonArray)?.Select(e => e?["msg"]?.ToString()).Where(m => !string.IsNullOrEmpty(m)).ToList();
        return msgs is { Count: > 0 } ? Cut(string.Join("; ", msgs), 400) : Cut(json?["message"]?.ToString() ?? text, 300);
    }

    private async Task<byte[]> ParxlLabelAsync(Ctx c, string host, string merchant, string secret, string reference)
    {
        var payload = new JsonObject { ["merchant_name"] = merchant, ["trackingIDs"] = new JsonArray(reference) }.ToJsonString(JsonOut);
        var url = host + "/merchant/parcel/download-labels-via-api";
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        req.Headers.Add("X-SIA-PARCEL-HMAC-SHA256", Hex(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload))));
        var (status, bytes) = await SendBytesAsync(c, "Parxl", req, url, payload, [secret]);
        if (!IsPdf(bytes)) throw new CarrierException($"Parxl returned no PDF (HTTP {status}): {Cut(Encoding.UTF8.GetString(bytes), 200)}");
        return bytes;
    }

    // ---------- SingPost (SOAP, ezy2ship)

    private const string SpNs = "https://singpostuat2-staging.oss.neopost-id.com/modules/oss/api/ship/sz_Client";

    private async Task<(string, byte[], string?)> SingPostAsync(Ctx c)
    {
        var url = Host(c, "SingPost", keepPath: true); var ticket = Need(c, "TicketNo", "SingPost"); var apiKey = Need(c, "APIKey", "SingPost"); var account = c.Cfgv("AccountNo");
        // CarrierCode and ServiceCode come from SingPost; the configuration table has no column for them unless the user adds CarrierCode / ServiceCode.
        var carrierCode = await OptionalAsync("tblCarrierConfigSingPost", "CarrierCode", c);
        var serviceCode = await OptionalAsync("tblCarrierConfigSingPost", "ServiceCode", c);
        if (carrierCode == "" || serviceCode == "")
            throw new CarrierException("SingPost needs a carrier code and a service code (from SingPost), but tblCarrierConfigSingPost has no CarrierCode / ServiceCode column filled in for this store.");
        var o = c.Order;
        var international = !string.Equals(c.ToCountry, c.SenderCountry, StringComparison.OrdinalIgnoreCase);
        var total = c.Lines.Sum(l => l.TotalPrice);
        string X(string? s) => System.Security.SecurityElement.Escape(s ?? "") ?? "";
        var content = new StringBuilder();
        foreach (var l in c.Lines)
        {
            c.Items.TryGetValue(l.ItemNo, out var it);
            var w = (it?.ShipmentWeightKg ?? 0) * l.BaseQuantity;
            content.Append($"<ContentDetailItems><ItemDescription>{X(Cut(l.ItemName ?? it?.Description ?? l.ItemNo, 50))}</ItemDescription><ItemWeight>{(w > 0 ? w : 0.001m).ToString("0.###", CultureInfo.InvariantCulture)}</ItemWeight>" +
                $"<ItemQuantity>{l.BaseQuantity}</ItemQuantity><ItemCurrency>{X(c.Currency)}</ItemCurrency><TotalAmount>{l.TotalPrice.ToString("0.00", CultureInfo.InvariantCulture)}</TotalAmount>" +
                $"<CountryOfOrigin>{X(it?.CountryOfOrigin)}</CountryOfOrigin><ItemHSTariffNumber>{X(Cut(it?.HSCode ?? "", 12))}</ItemHSTariffNumber></ContentDetailItems>");
        }
        var dims = c.LengthCm > 0 && c.WidthCm > 0 && c.HeightCm > 0
            ? $"<PackageLength>{c.LengthCm.ToString("0.##", CultureInfo.InvariantCulture)}</PackageLength><PackageWidth>{c.WidthCm.ToString("0.##", CultureInfo.InvariantCulture)}</PackageWidth><PackageHeight>{c.HeightCm.ToString("0.##", CultureInfo.InvariantCulture)}</PackageHeight>" : "";
        var xml = $"""
            <SOAP-ENV:Envelope xmlns:SOAP-ENV="http://schemas.xmlsoap.org/soap/envelope/" xmlns:ns1="{SpNs}"><SOAP-ENV:Header/><SOAP-ENV:Body><ns1:createShipment><Ticket>{X(ticket)}</Ticket><ShipmentData><Shipments>
            <ShipmentNumber/><ShipmentType>REGULAR_SHIPMENT</ShipmentType><CarrierCode>{X(carrierCode)}</CarrierCode><ServiceCode>{X(serviceCode)}</ServiceCode><ShipByAddressCode>OP</ShipByAddressCode><ShowSendByAddressOnLabel/>
            <TotalValueCurrency>{X(c.Currency)}</TotalValueCurrency><TotalValue>{total.ToString("0.00", CultureInfo.InvariantCulture)}</TotalValue><InsuredValue>0</InsuredValue><CODAmount/><AccountNumber>{X(account)}</AccountNumber><ContractNumber/>
            <SenderReference>{X(Cut(o.DocumentNo, 50))}</SenderReference><DeliveryInstruction>{X(Cut(o.OrderNotes ?? "", 50))}</DeliveryInstruction><NonDeliveryInstruction>S</NonDeliveryInstruction>
            <CategoryOfShipment>M</CategoryOfShipment><ItemType>P</ItemType><Size/><NatureOfGoods>{X(Cut(c.Goods, 40))}</NatureOfGoods>
            <ShipFromAddress><Name1>{X(Cut(c.Sender.Name, 35))}</Name1><Name2/><AddressLine1>{X(Cut(c.Sender.Address1, 35))}</AddressLine1><AddressLine2>{X(Cut(c.Sender.Address2 ?? "", 35))}</AddressLine2><AddressLine3/>
            <State>{X(Cut(c.Sender.State ?? c.Sender.City ?? "", 30))}</State><City>{X(Cut(c.Sender.City ?? "", 30))}</City><Postcode>{X(c.Sender.PostalCode)}</Postcode><Country>{X(c.SenderCountry)}</Country><VATGSTNumber/><IssuingCountryOfIOSS/>
            <Contact><EmailAddress>{X(c.Sender.Email)}</EmailAddress><PhoneNumber>{X(Cut(Digits(c.Sender.Phone), 20))}</PhoneNumber></Contact></ShipFromAddress>
            <ShipToAddress><Name1>{X(Cut(c.Name1, 35))}</Name1><Name2>{X(Cut(c.Name2, 35))}</Name2><AddressLine1>{X(Cut(o.Address1 ?? "", 35))}</AddressLine1><AddressLine2>{X(Cut(o.Address2 ?? "", 35))}</AddressLine2><AddressLine3/>
            <State>{X(Cut(o.State ?? "", 30))}</State><Town>{X(Cut(o.City ?? "", 30))}</Town><Postcode>{X(o.PostalCode!.Trim())}</Postcode><Country>{X(c.ToCountry)}</Country><VATGSTNumber/><RecipientEORIID/><IssuingCountryOfEORIID/>
            <Contact><EmailAddress>{X(o.Email)}</EmailAddress><PhoneNumber>{X(Cut(c.Phone, 20))}</PhoneNumber></Contact></ShipToAddress>
            <HandlingUnits><Weight>{c.WeightKg.ToString("0.###", CultureInfo.InvariantCulture)}</Weight>{dims}{content}</HandlingUnits></Shipments></ShipmentData></ns1:createShipment></SOAP-ENV:Body></SOAP-ENV:Envelope>
            """;
        _ = international;   // the same request shape serves domestic and international; SingPost validates by country
        var created = await SoapAsync(c, url, apiKey, "#CreateShipment", xml, [ticket, apiKey]);
        var code = Local(created, "code");
        var tracking = Local(created, "ShipmentNumber");
        if (code != "STATUS_SUCCESS" || tracking == "") throw new CarrierException($"SingPost did not create the shipment: {Cut(Local(created, "message"), 200)} ({code}).");

        try
        {
            var labelXml = $"""
                <soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/" xmlns:sz="{SpNs}"><soapenv:Header/><soapenv:Body><sz:getShipmentLabels><Ticket>{X(ticket)}</Ticket><ShipmentNumber>{X(tracking)}</ShipmentNumber><Link>1</Link></sz:getShipmentLabels></soapenv:Body></soapenv:Envelope>
                """;
            var label = await SoapAsync(c, url, apiKey, "#GetShipmentLabels", labelXml, [ticket, apiKey]);
            var lcode = Local(label, "code"); var data = Local(label, "data");
            if (lcode != "STATUS_GET_SHIPMENT_LABEL_OK" || data == "") return (tracking, [], $"SingPost created {tracking}, but the AWB failed: {Cut(Local(label, "message"), 200)} ({lcode}).");
            var pdf = data.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? await DownloadPdfAsync(c, "SingPost", data) : Convert.FromBase64String(data);
            if (!IsPdf(pdf)) return (tracking, [], $"SingPost created {tracking}, but the AWB was not a PDF.");
            return (tracking, pdf, null);
        }
        catch (CarrierException ex) { return (tracking, [], $"SingPost created {tracking}, but the AWB failed: {ex.Message}"); }
        catch (FormatException) { return (tracking, [], $"SingPost created {tracking}, but the AWB was unreadable."); }
    }

    private async Task<XDocument> SoapAsync(Ctx c, string url, string apiKey, string action, string xml, string[] secrets)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(xml, Encoding.UTF8, "text/xml") };
        req.Content.Headers.ContentType = new MediaTypeHeaderValue("text/xml") { CharSet = "utf-8" };
        req.Headers.TryAddWithoutValidation("SOAPAction", SpNs + action);
        req.Headers.Add("x-api-key", apiKey);
        var (status, text) = await SendAsync(c, "SingPost", req, url, xml, secrets);
        try { return XDocument.Parse(text); }
        catch (Exception) { throw new CarrierException($"SingPost answered with something that is not XML (HTTP {status})."); }
    }

    private static string Local(XDocument d, string name) => d.Descendants().FirstOrDefault(e => e.Name.LocalName == name && !e.HasElements)?.Value.Trim() ?? "";

    // ---------- Aramex (no documentation was supplied: this follows Aramex's public Shipping Services API and has not been tried against it)

    private async Task<(string, byte[], string?)> AramexAsync(Ctx c)
    {
        var host = Host(c, "Aramex"); var user = Need(c, "UserName", "Aramex"); var pass = Need(c, "Password", "Aramex");
        var account = Need(c, "AccountNumber", "Aramex"); var pin = Need(c, "AccountPin", "Aramex");
        var entity = await OptionalAsync("tblCarrierConfigAramex", "AccountEntity", c); if (entity == "") entity = "SIN";
        var accCountry = await OptionalAsync("tblCarrierConfigAramex", "AccountCountryCode", c); if (accCountry == "") accCountry = c.SenderCountry;
        var o = c.Order;
        var domestic = string.Equals(c.ToCountry, c.SenderCountry, StringComparison.OrdinalIgnoreCase);
        JsonObject Party(string line1, string line2, string city, string state, string post, string country, string person, string company, string phone, string? email) => new()
        {
            ["Reference1"] = o.DocumentNo, ["AccountNumber"] = account,
            ["PartyAddress"] = new JsonObject { ["Line1"] = Cut(line1, 100), ["Line2"] = Cut(line2, 100), ["Line3"] = "", ["City"] = Cut(city, 50), ["StateOrProvinceCode"] = Cut(state, 50), ["PostCode"] = post, ["CountryCode"] = country },
            ["Contact"] = new JsonObject { ["Department"] = "", ["PersonName"] = Cut(person, 100), ["Title"] = "", ["CompanyName"] = Cut(company, 100), ["PhoneNumber1"] = Cut(phone, 20), ["PhoneNumber1Ext"] = "", ["CellPhone"] = Cut(phone, 20), ["EmailAddress"] = email ?? "", ["Type"] = "" }
        };
        var shipper = Party(c.Sender.Address1!, c.Sender.Address2 ?? "", c.Sender.City ?? "", c.Sender.State ?? "", c.Sender.PostalCode!.Trim(), c.SenderCountry, c.Sender.Name, c.Sender.Name, Digits(c.Sender.Phone), c.Sender.Email);
        var consignee = Party(o.Address1 ?? "", o.Address2 ?? "", o.City ?? "", o.State ?? "", o.PostalCode!.Trim(), c.ToCountry, c.FullName, c.Name2 != "" ? c.Name2 : c.Name1, c.Phone, o.Email);
        var due = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeMilliseconds();
        var details = new JsonObject
        {
            ["ActualWeight"] = new JsonObject { ["Unit"] = "KG", ["Value"] = c.WeightKg }, ["ChargeableWeight"] = new JsonObject { ["Unit"] = "KG", ["Value"] = c.WeightKg },
            ["DescriptionOfGoods"] = Cut(c.Goods, 100), ["GoodsOriginCountry"] = c.SenderCountry, ["NumberOfPieces"] = 1,
            ["ProductGroup"] = domestic ? "DOM" : "EXP", ["ProductType"] = domestic ? "ONP" : "PPX", ["PaymentType"] = "P", ["PaymentOptions"] = "",
            ["CustomsValueAmount"] = new JsonObject { ["CurrencyCode"] = c.Currency, ["Value"] = c.Lines.Sum(l => l.TotalPrice) }, ["Items"] = new JsonArray()
        };
        if (c.LengthCm > 0 && c.WidthCm > 0 && c.HeightCm > 0)
            details["Dimensions"] = new JsonObject { ["Length"] = c.LengthCm, ["Width"] = c.WidthCm, ["Height"] = c.HeightCm, ["Unit"] = "CM" };
        var body = new JsonObject
        {
            ["ClientInfo"] = new JsonObject { ["UserName"] = user, ["Password"] = pass, ["Version"] = "v1.0", ["AccountNumber"] = account, ["AccountPin"] = pin, ["AccountEntity"] = entity, ["AccountCountryCode"] = accCountry, ["Source"] = 24 },
            ["LabelInfo"] = new JsonObject { ["ReportID"] = 9201, ["ReportType"] = "URL" },
            ["Shipments"] = new JsonArray(new JsonObject
            {
                ["Reference1"] = o.DocumentNo, ["Shipper"] = shipper, ["Consignee"] = consignee,
                ["ShippingDateTime"] = $"/Date({DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()})/", ["DueDate"] = $"/Date({due})/", ["Comments"] = Cut(o.OrderNotes ?? "", 100), ["Details"] = details
            }),
            ["Transaction"] = new JsonObject { ["Reference1"] = o.DocumentNo }
        };
        var payload = body.ToJsonString(JsonOut);
        var url = host + "/ShippingAPI.V2/Shipping/Service_1_0.svc/json/CreateShipments";
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(payload, Encoding.UTF8, "application/json") };
        var (status, text) = await SendAsync(c, "Aramex", req, url, payload, [user, pass, account, pin]);
        JsonNode? json;
        try { json = JsonNode.Parse(text); } catch (JsonException) { throw new CarrierException($"Aramex answered with something that is not JSON (HTTP {status})."); }
        var shipment = json?["Shipments"]?.First();
        var tracking = shipment?["ID"]?.ToString() ?? "";
        if (json == null || tracking == "")
        {
            var notes = (shipment?["Notifications"] as JsonArray ?? json?["Notifications"] as JsonArray)?.Select(n => n?["Message"]?.ToString()).Where(m => !string.IsNullOrEmpty(m)).Take(3);
            throw new CarrierException($"Aramex did not create the shipment: {Cut(string.Join("; ", notes ?? []), 300)}");
        }
        var link = shipment?["ShipmentLabel"]?["LabelURL"]?.ToString();
        if (string.IsNullOrEmpty(link)) return (tracking, [], $"Aramex created {tracking} but returned no AWB link.");
        try { return (tracking, await DownloadPdfAsync(c, "Aramex", link), null); }
        catch (CarrierException ex) { return (tracking, [], $"Aramex created {tracking}, but the AWB failed: {ex.Message}"); }
    }

    // ---------- shared plumbing

    private async Task<string> OptionalAsync(string table, string column, Ctx c)
    {
        // The user's own tables may or may not have an optional column; read it only when it exists.
        var exists = (await db.Database.SqlQuery<int>($"SELECT CASE WHEN COL_LENGTH({"dbo." + table}, {column}) IS NULL THEN 0 ELSE 1 END AS [Value]").ToListAsync()).FirstOrDefault() == 1;
        if (!exists) return "";
        var sql = $"SELECT CAST([{column}] AS nvarchar(200)) AS [Value] FROM dbo.{table} WHERE CarrierId = @c AND CompanyId = @s";
        var v = await db.Database.SqlQueryRaw<string>(sql, new Microsoft.Data.SqlClient.SqlParameter("@c", c.CarrierId), new Microsoft.Data.SqlClient.SqlParameter("@s", c.ConfigCompany)).ToListAsync();
        return (v.FirstOrDefault() ?? "").Trim();
    }

    private static string Host(Ctx c, string name, bool keepPath = false)
    {
        var h = c.Cfgv("HostURL");
        if (h == "") throw new CarrierException($"The {name} configuration has no Host URL (Setup → Carriers → {name}).");
        if (!Uri.TryCreate(h, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps || u.Query != "")
            throw new CarrierException($"The {name} Host URL is not a valid https address.");
        return keepPath ? h.TrimEnd('/') : u.GetLeftPart(UriPartial.Authority);
    }

    private static string Need(Ctx c, string column, string name)
    {
        var v = c.Cfgv(column);
        if (v == "") throw new CarrierException($"The {name} configuration is incomplete: {column} is blank (Setup → Carriers → {name}).");
        return v;
    }

    private async Task<(int, string)> SendAsync(Ctx c, string name, HttpRequestMessage req, string logUrl, string payload, string[] secrets)
    {
        int status; string text;
        try
        {
            progress.Calling($"{name} {req.Method} {req.RequestUri?.AbsolutePath}");
            using var response = await Http.SendAsync(req);
            status = (int)response.StatusCode; text = await response.Content.ReadAsStringAsync(); progress.Call($"Response received (HTTP {status})");
        }
        catch (Exception ex)
        {
            await WriteLogAsync(c, logUrl, Redact(payload, secrets), $"(no response) {ex.GetType().Name}");
            progress.Call("No response from the carrier");
            log.LogWarning("{Carrier} call failed: {Error}", name, ex.GetType().Name);
            throw new CarrierException($"{name} could not be reached. Try again.");
        }
        await WriteLogAsync(c, logUrl, Redact(payload, secrets), Redact(text == "" ? $"(empty) HTTP {status}" : text, secrets));
        return (status, text);
    }

    private async Task<(int, byte[])> SendBytesAsync(Ctx c, string name, HttpRequestMessage req, string logUrl, string payload, string[] secrets)
    {
        int status; byte[] bytes;
        try
        {
            progress.Calling($"{name} {req.Method} {req.RequestUri?.AbsolutePath}");
            using var response = await Http.SendAsync(req);
            status = (int)response.StatusCode; bytes = await response.Content.ReadAsByteArrayAsync(); progress.Call($"Response received (HTTP {status})");
        }
        catch (Exception ex)
        {
            await WriteLogAsync(c, logUrl, Redact(payload, secrets), $"(no response) {ex.GetType().Name}");
            progress.Call("No response from the carrier");
            log.LogWarning("{Carrier} call failed: {Error}", name, ex.GetType().Name);
            throw new CarrierException($"{name} could not be reached. Try again.");
        }
        await WriteLogAsync(c, logUrl, Redact(payload, secrets), IsPdf(bytes) ? $"(PDF, {bytes.Length} bytes) HTTP {status}" : Redact(Encoding.UTF8.GetString(bytes), secrets));
        return (status, bytes);
    }

    /// <summary>Downloads an AWB from the link a carrier returned (the link itself carries an access token, so only its host and path are logged).</summary>
    private async Task<byte[]> DownloadPdfAsync(Ctx c, string name, string link)
    {
        if (!Uri.TryCreate(link, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps) throw new CarrierException($"{name} returned an AWB link that is not https.");
        using var req = new HttpRequestMessage(HttpMethod.Get, u);
        var (status, bytes) = await SendBytesAsync(c, name, req, u.GetLeftPart(UriPartial.Path), "", []);
        if (!IsPdf(bytes)) throw new CarrierException($"{name} returned no PDF for the AWB (HTTP {status}).");
        return bytes;
    }

    private async Task WriteLogAsync(Ctx c, string url, string payload, string response)
    {
        try
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.tblAPILog (DocumentNo, PortalOrderId, URL, Payload, Response, UpdatedBy, UpdatedOn)
                VALUES ({Cut(c.Order.DocumentNo, 100)}, '', {Cut(url, 4000)}, {payload}, {response}, {Cut(c.UserId, 100)}, {DateTime.Now})
                """);
        }
        catch (Exception ex) { log.LogWarning(ex, "Could not write tblAPILog for {Url}", url); }
    }

    private static string Redact(string text, string[] secrets)
    {
        foreach (var s in secrets.Where(s => s.Length >= 3).Distinct().OrderByDescending(s => s.Length)) text = text.Replace(s, "***", StringComparison.Ordinal);
        return text;
    }

    /// <summary>C:\Temp\AWB\{carrier}\{yyyy MM dd}\{document}_{tracking}.pdf; the carrier and date folders are created first.</summary>
    private static string SavePdf(string carrier, string documentNo, string tracking, byte[] pdf)
    {
        static string Safe(string s) => string.Concat(s.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) || ch == ' ' ? '_' : ch));
        var dir = Path.Combine(AwbRoot, Safe(carrier), DateTime.Now.ToString("yyyy MM dd", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{Safe(documentNo)}_{Safe(tracking)}.pdf");
        File.WriteAllBytes(file, pdf);
        return file;
    }

    private static bool IsPdf(byte[] b) => b.Length > 4 && b[0] == '%' && b[1] == 'P' && b[2] == 'D' && b[3] == 'F';
    private static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();
    private static string Digits(string? s) => new string((s ?? "").Where(ch => char.IsDigit(ch) || ch is '+' or '-').ToArray());
    private static string Cut(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }
}

internal static class JsonNodeExtensions
{
    /// <summary>The first element of a JSON array, or null when the node is not an array or is empty (JsonArray's indexer throws on an empty one).</summary>
    public static JsonNode? First(this JsonNode? node) => node is JsonArray a && a.Count > 0 ? a[0] : null;
}
