using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services.Lazada;

namespace OMS.Web.Services.Shopee;

/// <summary>A failed Shopee call. The message is safe to show: it never contains a key, secret or token.</summary>
public class ShopeeException(string message) : Exception(message);

/// <summary>Credentials of one Shopee web store, read from tblConfigShopee (the user's own table, not in the EF model).</summary>
public sealed class ShopeeConfig
{
    public string WebStoreId { get; set; } = "";
    public string HostURL { get; set; } = "";
    public string PartnerId { get; set; } = "";
    public string PartnerSecret { get; set; } = "";
    public string ShopId { get; set; } = "";
    public string AccessToken { get; set; } = "";
    public DateTime AccessTokenExpiry { get; set; }
    public string RefreshToken { get; set; } = "";
    public DateTime RefreshTokenExpiry { get; set; }
    public string Status { get; set; } = "";
}

/// <summary>Calls the Shopee Open Platform (API v2) for one web store. Every request carries partner_id, timestamp, access_token, shop_id and a
/// sign (HMAC-SHA256, hex, of partner_id + path + timestamp + access_token + shop_id with the partner secret). The host is the scheme and host of
/// tblConfigShopee.HostURL (compulsory); API paths are always /api/v2/... An access token that is about to expire, or that Shopee rejects (error_auth),
/// is refreshed (once) with the refresh token and the new tokens are written back to tblConfigShopee. Every call is logged in tblAPILog.</summary>
public class ShopeeClient(AppDbContext db, ILogger<ShopeeClient> log, OMS.Web.Services.Marketplace.ImportProgress progress)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private static readonly DateTime None = new(1900, 1, 1);
    private const string RefreshPath = "/api/v2/auth/access_token/get";

    private ShopeeConfig config = null!;
    private string host = "";

    /// <summary>When false, an expired or rejected token is reported instead of refreshed (see <see cref="OMS.Web.Services.Marketplace.TokenRefresh"/>).</summary>
    public bool AllowRefresh { get; set; } = OMS.Web.Services.Marketplace.TokenRefresh.Enabled;

    /// <summary>The acting user, written as UpdatedBy on the tblAPILog rows.</summary>
    public string UserId { get; set; } = "";

    public async Task OpenAsync(string webStoreId, string userId = "")
    {
        if (userId != "") UserId = userId;
        config = (await db.Database.SqlQuery<ShopeeConfig>($"""
            SELECT WebStoreId, HostURL, PartnerId, PartnerSecret, ShopId, AccessToken, AccessTokenExpiry, RefreshToken, RefreshTokenExpiry, Status
            FROM dbo.tblConfigShopee WHERE WebStoreId = {webStoreId}
            """).ToListAsync()).FirstOrDefault()
            ?? throw new ShopeeException($"Web store {webStoreId} has no Shopee configuration (tblConfigShopee).");
        if (config.PartnerId.Trim() == "" || config.PartnerSecret.Trim() == "" || config.ShopId.Trim() == "")
            throw new ShopeeException($"The Shopee configuration of web store {webStoreId} is incomplete: it needs a partner ID, partner secret and shop ID (tblConfigShopee).");
        host = HostOf(config.HostURL, webStoreId);
        if (config.AccessToken.Trim() == "" && (config.RefreshToken.Trim() == "" || !AllowRefresh))
            throw new ShopeeException($"The Shopee configuration of web store {webStoreId} has no access token. Authorize the shop again.");
        if (config.AccessToken.Trim() == "" || (AllowRefresh ? Expiring(config.AccessTokenExpiry) : config.AccessTokenExpiry > None && config.AccessTokenExpiry < DateTime.Now)) await RefreshAsync();
    }

    /// <summary>Scheme and host of tblConfigShopee.HostURL (e.g. https://partner.shopeemobile.com). A path on it (/api/v1) is ignored: API v2 paths are used.</summary>
    private static string HostOf(string hostUrl, string webStoreId)
    {
        var h = (hostUrl ?? "").Trim();
        if (h == "") throw new ShopeeException($"The Shopee configuration of web store {webStoreId} is incomplete: it has no Host URL (tblConfigShopee.HostURL).");
        if (!Uri.TryCreate(h, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps)
            throw new ShopeeException($"The HostURL of {webStoreId} in tblConfigShopee is not a valid https address.");
        return u.GetLeftPart(UriPartial.Authority);
    }

    private static bool Expiring(DateTime expiry) => expiry > None && expiry < DateTime.Now.AddMinutes(10);

    private string Sign(string baseString) =>
        Convert.ToHexString(new HMACSHA256(Encoding.UTF8.GetBytes(config.PartnerSecret.Trim())).ComputeHash(Encoding.UTF8.GetBytes(baseString))).ToLowerInvariant();

    /// <summary>A signed GET of a shop API (e.g. /api/v2/order/get_order_list). Returns the "response" element of a successful answer.</summary>
    /// <param name="portalOrderId">The Shopee order the call is about, when it is about exactly one (written to tblAPILog).</param>
    public async Task<JsonElement> GetAsync(string path, IDictionary<string, string> parameters, string portalOrderId = "")
    {
        for (var attempt = 0; ; attempt++)
        {
            var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            var token = config.AccessToken.Trim();
            var query = new Dictionary<string, string>
            {
                ["partner_id"] = config.PartnerId.Trim(), ["timestamp"] = ts, ["access_token"] = token, ["shop_id"] = config.ShopId.Trim(),
                ["sign"] = Sign(config.PartnerId.Trim() + path + ts + token + config.ShopId.Trim())
            };
            foreach (var (k, v) in parameters) query[k] = v;
            var url = host + path + "?" + string.Join("&", query.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
            var (root, error, message) = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url), host + path, parameters, portalOrderId);
            if (error == "") return root.TryGetProperty("response", out var r) ? r.Clone() : default;
            if (attempt == 0 && error == "error_auth")   // rejected access token: refresh once, repeat
            {
                if (!AllowRefresh) throw new ShopeeException(OMS.Web.Services.Marketplace.TokenRefresh.Expired("Shopee", config.WebStoreId, "tblConfigShopee", $"{error} {message}"));
                await RefreshAsync();
                continue;
            }
            throw new ShopeeException($"Shopee refused {path}: {error} {message}".Trim());
        }
    }

    /// <summary>A signed GET for the API test page: the whole answer (masked, pretty-printed) with Shopee's error and message ("0" = success) instead of an exception
    /// when Shopee refuses the call; a rejected token is refreshed once when refreshing is on. Logged in tblAPILog as usual.</summary>
    public async Task<(string Body, string Code, string Message)> CallAsync(string path, IDictionary<string, string> parameters, string portalOrderId = "")
    {
        for (var attempt = 0; ; attempt++)
        {
            var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            var token = config.AccessToken.Trim();
            var query = new Dictionary<string, string>
            {
                ["partner_id"] = config.PartnerId.Trim(), ["timestamp"] = ts, ["access_token"] = token, ["shop_id"] = config.ShopId.Trim(),
                ["sign"] = Sign(config.PartnerId.Trim() + path + ts + token + config.ShopId.Trim())
            };
            foreach (var (k, v) in parameters) query[k] = v;
            var url = host + path + "?" + string.Join("&", query.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
            var (root, error, message) = await SendAsync(new HttpRequestMessage(HttpMethod.Get, url), host + path, parameters, portalOrderId);
            if (attempt == 0 && error == "error_auth" && AllowRefresh) { await RefreshAsync(); continue; }
            var pretty = JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            return (LazadaClient.Mask(pretty), error == "" ? "0" : error, message);
        }
    }

    /// <summary>Sends one request and logs it (answered or not) in tblAPILog. Returns the parsed body and Shopee's error/message ("" error = success).</summary>
    private async Task<(JsonElement Root, string Error, string Message)> SendAsync(HttpRequestMessage request, string logUrl, IDictionary<string, string> payload, string portalOrderId)
    {
        string body;
        progress.Calling($"Shopee {request.Method} {new Uri(logUrl).AbsolutePath}");
        try
        {
            using var response = await Http.SendAsync(request);
            body = await response.Content.ReadAsStringAsync();
        }
        catch (Exception ex)
        {
            progress.Call("No response");
            await WriteLogAsync(logUrl, payload, $"(no response) {ex.GetType().Name}: {ex.Message}", portalOrderId);
            log.LogWarning(ex, "Shopee call {Url} failed", logUrl);
            throw new ShopeeException($"Shopee could not be reached ({new Uri(logUrl).AbsolutePath}). Try again.");
        }
        progress.Call("Response received; reading the response JSON");
        await WriteLogAsync(logUrl, payload, body, portalOrderId);
        JsonElement root;
        try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body); root = doc.RootElement.Clone(); }
        catch (JsonException)
        {
            log.LogWarning("Shopee {Url} answered with a body that is not JSON", logUrl);
            throw new ShopeeException($"Shopee answered {new Uri(logUrl).AbsolutePath} with something that is not JSON.");
        }
        var error = LazadaClient.Str(root, "error");
        var message = LazadaClient.Str(root, "message");
        if (error != "") log.LogWarning("Shopee {Url} answered {Error} {Message}", logUrl, error, message);
        return (root, error, message);
    }

    /// <summary>Gets new tokens with the refresh token (POST /api/v2/auth/access_token/get, a public API signed without token and shop) and stores them in tblConfigShopee.</summary>
    private async Task RefreshAsync()
    {
        if (!AllowRefresh) throw new ShopeeException(OMS.Web.Services.Marketplace.TokenRefresh.Expired("Shopee", config.WebStoreId, "tblConfigShopee"));
        if (config.RefreshToken.Trim() == "" || (config.RefreshTokenExpiry > None && config.RefreshTokenExpiry < DateTime.Now))
            throw new ShopeeException($"The Shopee tokens of {config.WebStoreId} have expired. Authorize the shop again.");
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var url = $"{host}{RefreshPath}?partner_id={Uri.EscapeDataString(config.PartnerId.Trim())}&timestamp={ts}&sign={Sign(config.PartnerId.Trim() + RefreshPath + ts)}";
        var json = JsonSerializer.Serialize(new { refresh_token = config.RefreshToken.Trim(), partner_id = long.TryParse(config.PartnerId.Trim(), out var pid) ? pid : 0, shop_id = long.TryParse(config.ShopId.Trim(), out var sid) ? sid : 0 });
        var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        var logged = new Dictionary<string, string> { ["refresh_token"] = "***", ["shop_id"] = config.ShopId.Trim() };
        var (root, error, message) = await SendAsync(req, host + RefreshPath, logged, "");
        var access = LazadaClient.Str(root, "access_token");
        var refresh = LazadaClient.Str(root, "refresh_token");
        if (error != "" || access == "")
            throw new ShopeeException($"The Shopee access token of {config.WebStoreId} could not be refreshed ({error} {message}). Authorize the shop again.".Replace("  ", " "));
        var now = DateTime.Now;
        config.AccessToken = access;
        config.AccessTokenExpiry = now.AddSeconds((double)LazadaClient.Num(root, "expire_in"));
        if (refresh != "") { config.RefreshToken = refresh; config.RefreshTokenExpiry = now.AddDays(30); }   // a Shopee refresh token lives 30 days and is single use
        config.AccessTokenExpiry = config.AccessTokenExpiry > now ? config.AccessTokenExpiry : now.AddHours(4);
        await db.Database.ExecuteSqlAsync($"""
            UPDATE dbo.tblConfigShopee SET AccessToken = {config.AccessToken}, AccessTokenExpiry = {config.AccessTokenExpiry},
                RefreshToken = {config.RefreshToken}, RefreshTokenExpiry = {config.RefreshTokenExpiry}, LastTokenRefresh = {now}
            WHERE WebStoreId = {config.WebStoreId}
            """);
        log.LogInformation("Shopee tokens of {WebStore} refreshed", config.WebStoreId);
    }

    private static readonly JsonSerializerOptions PlainJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };   // stored, never put in HTML

    private static string Cap(string s, int max) => s.Length <= max ? s : s[..max];

    /// <summary>One row in tblAPILog (the user's own table) per call: URL without query string, the call's own parameters as JSON (partner id,
    /// timestamp, signature and access token are not among them) and the answer with token values masked. A failed log write does not stop the call.</summary>
    private async Task WriteLogAsync(string url, IDictionary<string, string> parameters, string response, string portalOrderId)
    {
        try
        {
            var payload = JsonSerializer.Serialize(parameters, PlainJson);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.tblAPILog (DocumentNo, PortalOrderId, URL, Payload, Response, UpdatedBy, UpdatedOn)
                VALUES ('', {Cap(portalOrderId, 100)}, {Cap(url, 4000)}, {payload}, {LazadaClient.Mask(response)}, {Cap(UserId, 100)}, {DateTime.Now})
                """);
        }
        catch (Exception ex) { log.LogWarning(ex, "Could not write tblAPILog for {Url}", url); }
    }

    /// <summary>Fills DocumentNo on the tblAPILog rows of a Shopee order once a sales order has been made from it.</summary>
    public async Task LinkLogAsync(string portalOrderId, string documentNo)
    {
        try
        {
            await db.Database.ExecuteSqlAsync($"""
                UPDATE dbo.tblAPILog SET DocumentNo = {Cap(documentNo, 100)}
                WHERE PortalOrderId = {Cap(portalOrderId, 100)} AND DocumentNo = '' AND URL LIKE '%shopee%'
                """);
        }
        catch (Exception ex) { log.LogWarning(ex, "Could not link the tblAPILog rows of Shopee order {Order}", portalOrderId); }
    }
}
