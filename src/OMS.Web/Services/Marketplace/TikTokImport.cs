using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services.Marketplace;

/// <summary>SO Overview → Marketplaces → TIKTOK → Import: the web store's TikTok Shop orders with order_status AWAITING_SHIPMENT created in the
/// last 14 days (POST /order/202309/orders/search, which carries the address and the line items). TikTok has one line item per unit, so each
/// becomes its own sales line of 1 base unit at its sale_price; cancelled lines are left out. The seller SKU must be the Item No.
/// tblConfigTikTok (the user's table): HostURL, AppKey, AppSecret, ShopCipher, the tokens and their expiries. A call is signed with HMAC-SHA256
/// over secret + path + sorted query (without sign) + body + secret; refreshing the access token is turned off for now (<see cref="TokenRefresh"/>).</summary>
public partial class TikTokImport(AppDbContext db, ILogger<TikTokImport> log, ImportProgress progress) : MarketplaceImport(db, log, progress)
{
    private const string SearchPath = "/order/202309/orders/search";
    private const string RefreshUrl = "https://auth.tiktok-shops.com/api/v2/token/refresh";
    private const int PageSize = 50;

    public override string Portal => WebStorePortals.TikTok;
    public override string Name => "TikTok";
    public override string Which => "AWAITING_SHIPMENT";

    public sealed class Config
    {
        public string WebStoreId { get; set; } = "";
        public string HostURL { get; set; } = "";
        public string AppKey { get; set; } = "";
        public string AppSecret { get; set; } = "";
        public string ShopCipher { get; set; } = "";
        public string AccessToken { get; set; } = "";
        public DateTime? AccessTokenExpiry { get; set; }
        public string RefreshToken { get; set; } = "";
        public DateTime? RefreshTokenExpiry { get; set; }
    }

    private Config config = null!;
    private string host = "", user = "";

    protected override async Task OpenAsync(string webStoreId, string userId)
    {
        user = userId;
        config = (await Db.Database.SqlQuery<Config>($"""
            SELECT WebStoreId, ISNULL(HostURL, '') AS HostURL, ISNULL(AppKey, '') AS AppKey, ISNULL(AppSecret, '') AS AppSecret,
                   ISNULL(ShopCipher, '') AS ShopCipher, ISNULL(AccessToken, '') AS AccessToken, AccessTokenExpiry,
                   ISNULL(RefreshToken, '') AS RefreshToken, RefreshTokenExpiry
            FROM dbo.tblConfigTikTok WHERE WebStoreId = {webStoreId}
            """).ToListAsync()).FirstOrDefault()
            ?? throw new MarketplaceException($"Web store {webStoreId} has no TikTok configuration (tblConfigTikTok).");
        host = HostOf(config.HostURL, webStoreId, "tblConfigTikTok");
        if (config.AppKey.Trim() == "" || config.AppSecret.Trim() == "" || config.ShopCipher.Trim() == "")
            throw new MarketplaceException($"The TikTok configuration of web store {webStoreId} is incomplete: it needs AppKey, AppSecret and ShopCipher (tblConfigTikTok).");
    }

    protected override async Task<List<MpOrder>> FetchAsync()
    {
        var body = JsonSerializer.Serialize(new { order_status = "AWAITING_SHIPMENT", create_time_ge = DateTimeOffset.UtcNow.AddDays(-LookBackDays).ToUnixTimeSeconds() });
        var list = new List<MpOrder>();
        var seen = new HashSet<string>();
        var token = "";
        while (list.Count < MaxOrders)
        {
            var query = new Dictionary<string, string> { ["page_size"] = PageSize.ToString(CultureInfo.InvariantCulture), ["sort_field"] = "create_time", ["sort_order"] = "ASC" };
            if (token != "") query["page_token"] = token;
            var data = await PostAsync(SearchPath, query, body);
            var page = Arr(data, "orders").ToList();
            foreach (var o in page)
            {
                var order = Map(o);
                if (order.Id != "" && seen.Add(order.Id)) list.Add(order);
            }
            Progress.Work($"{list.Count} order(s) read so far");
            var next = Str(data, "next_page_token");
            if (page.Count == 0 || next == "" || next == token) break;
            token = next;
        }
        return list;
    }

    /// <summary>One signed call; returns "data". An expired or rejected access token (codes 105xxx) is refreshed once, when refreshing is on.</summary>
    private async Task<JsonElement> PostAsync(string path, Dictionary<string, string> query, string body)
    {
        if (config.AccessToken.Trim() == "" || config.AccessTokenExpiry < (TokenRefresh.Enabled ? DateTime.Now.AddHours(1) : DateTime.Now)) await RefreshAsync();
        for (var attempt = 0; ; attempt++)
        {
            var signed = new Dictionary<string, string>(query)
            {
                ["app_key"] = config.AppKey.Trim(), ["shop_cipher"] = config.ShopCipher.Trim(),
                ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)
            };
            signed["sign"] = Sign(config.AppSecret.Trim(), path, signed, body);
            using var req = new HttpRequestMessage(HttpMethod.Post, host + path + "?" + Query(signed)) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            req.Headers.Add("x-tts-access-token", config.AccessToken.Trim());
            var (status, text) = await SendAsync(req, host + path + "?" + Query(query), body, user);   // logged without key, cipher and signature
            var root = Parse(text, status);
            var code = Str(root, "code");
            if (code == "0") return Obj(root, "data");
            if (attempt == 0 && (status == 401 || code.StartsWith("105", StringComparison.Ordinal))) {
                if (!TokenRefresh.Enabled) throw new MarketplaceException(TokenRefresh.Expired(Name, config.WebStoreId, "tblConfigTikTok", $"{code} {Str(root, "message")}"));
                await RefreshAsync();
                continue;
            }
            throw new MarketplaceException($"TikTok refused the request of {config.WebStoreId}: {Cut($"{code} {Str(root, "message")}", 300)} (HTTP {status}).");
        }
    }

    /// <summary>A signed GET or POST for the API test page: the whole answer, masked and pretty-printed, with TikTok's code ("0" = success) and message. The query is
    /// the call's own parameters (the key, shop cipher, timestamp and signature are added here and not logged). Expired tokens are handled as in <see cref="PostAsync"/>.</summary>
    public async Task<(string Body, string Code, string Message)> CallAsync(HttpMethod method, string path, Dictionary<string, string> query, string body)
    {
        if (config.AccessToken.Trim() == "" || config.AccessTokenExpiry < (TokenRefresh.Enabled ? DateTime.Now.AddHours(1) : DateTime.Now)) await RefreshAsync();
        for (var attempt = 0; ; attempt++)
        {
            var signed = new Dictionary<string, string>(query)
            {
                ["app_key"] = config.AppKey.Trim(), ["shop_cipher"] = config.ShopCipher.Trim(),
                ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)
            };
            signed["sign"] = Sign(config.AppSecret.Trim(), path, signed, body);
            using var req = new HttpRequestMessage(method, host + path + "?" + Query(signed));
            if (method == HttpMethod.Post) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
            req.Headers.Add("x-tts-access-token", config.AccessToken.Trim());
            var (status, text) = await SendAsync(req, host + path + (query.Count > 0 ? "?" + Query(query) : ""), body, user);
            var root = Parse(text, status);
            var code = Str(root, "code");
            if (attempt == 0 && (status == 401 || code.StartsWith("105", StringComparison.Ordinal)) && TokenRefresh.Enabled) { await RefreshAsync(); continue; }
            return (Pretty(text), code != "" ? code : status < 400 ? "0" : status.ToString(CultureInfo.InvariantCulture), Cut(Str(root, "message"), 300));
        }
    }

    private static string Query(Dictionary<string, string> p) => string.Join("&", p.Select(x => $"{x.Key}={Uri.EscapeDataString(x.Value)}"));

    private static string Sign(string secret, string path, Dictionary<string, string> query, string body)
    {
        var text = secret + path + string.Concat(query.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value)) + body + secret;
        return Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>New tokens from the refresh token, stored in tblConfigTikTok.</summary>
    private async Task RefreshAsync()
    {
        if (!TokenRefresh.Enabled) throw new MarketplaceException(TokenRefresh.Expired(Name, config.WebStoreId, "tblConfigTikTok"));
        if (config.RefreshToken.Trim() == "" || config.RefreshTokenExpiry < DateTime.Now)
            throw new MarketplaceException($"The TikTok tokens of {config.WebStoreId} have expired. Authorize the shop again.");
        var url = RefreshUrl + "?" + Query(new() { ["app_key"] = config.AppKey.Trim(), ["app_secret"] = config.AppSecret.Trim(), ["refresh_token"] = config.RefreshToken.Trim(), ["grant_type"] = "refresh_token" });
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        var (status, text) = await SendAsync(req, RefreshUrl, "grant_type=refresh_token", user);
        var root = Parse(text, status);
        var data = Obj(root, "data");
        var access = Str(data, "access_token");
        if (Str(root, "code") != "0" || access == "")
            throw new MarketplaceException($"The TikTok access token of {config.WebStoreId} could not be refreshed ({Cut($"{Str(root, "code")} {Str(root, "message")}", 200)}). Authorize the shop again.");
        config.AccessToken = access;
        if (Str(data, "refresh_token") is { Length: > 0 } refresh) config.RefreshToken = refresh;
        config.AccessTokenExpiry = ExpiryOf(Num(data, "access_token_expire_in")) ?? DateTime.Now.AddDays(1);
        config.RefreshTokenExpiry = ExpiryOf(Num(data, "refresh_token_expire_in")) ?? config.RefreshTokenExpiry;
        await Db.Database.ExecuteSqlAsync($"""
            UPDATE dbo.tblConfigTikTok SET AccessToken = {config.AccessToken}, AccessTokenExpiry = {config.AccessTokenExpiry},
                RefreshToken = {config.RefreshToken}, RefreshTokenExpiry = {config.RefreshTokenExpiry}, LastTokenRefresh = {DateTime.Now}
            WHERE WebStoreId = {config.WebStoreId}
            """);
        Log.LogInformation("TikTok tokens of {WebStore} refreshed", config.WebStoreId);
    }

    /// <summary>TikTok sends an expiry as a Unix time; a small number is taken as seconds from now.</summary>
    private static DateTime? ExpiryOf(decimal value) => value <= 0 ? null
        : value > 1_000_000_000 ? DateTimeOffset.FromUnixTimeSeconds((long)value).LocalDateTime : DateTime.Now.AddSeconds((double)value);

    private static DateTimeOffset? Time(JsonElement e, string name) => Num(e, name) > 0 ? DateTimeOffset.FromUnixTimeSeconds((long)Num(e, name)).ToLocalTime() : null;

    /// <summary>One element of the search answer's "orders".</summary>
    public static MpOrder Map(JsonElement o)
    {
        var a = Obj(o, "recipient_address");
        var name = Str(a, "name") is { Length: > 0 } n ? n : Join(" ", Str(a, "first_name"), Str(a, "last_name"));
        var address1 = Str(a, "address_line1");
        var address2 = Join(", ", Str(a, "address_line2"), Str(a, "address_line3"), Str(a, "address_line4"));
        if (address1 == "") (address1, address2) = (Str(a, "address_detail") is { Length: > 0 } detail ? detail : Str(a, "full_address"), "");
        // district_info runs from the country (L0) downwards.
        var districts = Arr(a, "district_info").Where(d => Str(d, "address_level") != "L0").OrderBy(d => Str(d, "address_level"), StringComparer.Ordinal)
            .Select(d => Str(d, "address_name")).Where(x => x != "").ToList();

        var live = Arr(o, "line_items").Where(i => !Str(i, "display_status").Contains("CANCEL", StringComparison.OrdinalIgnoreCase)).ToList();
        var first = live.Count > 0 ? live[0] : default;
        var sla = Time(o, "rts_sla_time") ?? Time(o, "tts_sla_time");
        var id = Str(o, "id");
        return new MpOrder
        {
            Id = id, Number = id,
            OrderDate = Time(o, "create_time")?.Date ?? DateTime.Today,
            Status = Str(o, "status"),
            Name = name, Phone = Str(a, "phone_number"), Email = Str(o, "buyer_email"),
            Address1 = address1, Address2 = address2,
            State = districts.Count > 1 ? districts[0] : "", City = districts.LastOrDefault() ?? "",
            PostalCode = Str(a, "postal_code"), Country = Str(a, "region_code"),
            Remarks = Str(o, "buyer_message"),
            Carrier = Str(o, "shipping_provider") is { Length: > 0 } c ? c : Str(first, "shipping_provider_name"),
            Tracking = Str(o, "tracking_number") is { Length: > 0 } t ? t : Str(first, "tracking_number"),
            Lines = live.Select(i => new MpLine(Str(i, "seller_sku"), 1, Num(i, "sale_price"),
                LineId: Str(i, "id"), ItemRef: Str(i, "product_id"), VariantRef: Str(i, "sku_id"), PackNo: Str(i, "package_id"),
                OrderType: Str(o, "order_type"), Sla: sla is { } s ? Minute(s) : "", ProviderType: Str(o, "fulfillment_type"))).ToList()
        };
    }
}
