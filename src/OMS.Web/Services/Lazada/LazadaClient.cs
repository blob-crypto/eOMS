using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Lazop.Api;
using Lazop.Api.Util;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;

namespace OMS.Web.Services.Lazada;

/// <summary>A failed Lazada call. The message is safe to show: it never contains a key, secret or token.</summary>
public class LazadaException(string message) : Exception(message);

/// <summary>Credentials of one Lazada web store, read from tblConfigLazada (the user's own table, not in the EF model).</summary>
public sealed class LazadaConfig
{
    public string WebStoreId { get; set; } = "";
    public string HostURL { get; set; } = "";
    public string APIInfo { get; set; } = "";
    public string AppKey { get; set; } = "";
    public string AppSecret { get; set; } = "";
    public string AccessToken { get; set; } = "";
    public DateTime AccessTokenExpiry { get; set; }
    public string RefreshToken { get; set; } = "";
    public DateTime RefreshTokenExpiry { get; set; }
    public string Status { get; set; } = "";
}

/// <summary>Calls the Lazada Open Platform for one web store through Lazada's official .NET SDK (LazopSdk, which signs every request). tblConfigLazada.HostURL is the API host
/// (compulsory; the seller's country in APIInfo is only used as the customers' default country). An access token that has expired (or is about to) is refreshed first, and one Lazada rejects is refreshed once and
/// the call retried; refreshed tokens and their expiry dates are written back to tblConfigLazada.</summary>
public class LazadaClient(AppDbContext db, ILogger<LazadaClient> log, OMS.Web.Services.Marketplace.ImportProgress progress)
{
    private const int TimeoutMs = 60_000;
    private const string AuthUrl = UrlConstants.API_AUTHORIZATION_URL;
    private static readonly DateTime None = new(1900, 1, 1);

    private LazadaConfig config = null!;
    private string baseUrl = "";

    /// <summary>The seller's 2-letter country (sg, my, ...), known after <see cref="OpenAsync"/>.</summary>
    public string Country { get; private set; } = "";

    /// <summary>When false, an expired token is reported instead of refreshed (used by tests that must not rotate the stored tokens).</summary>
    public bool AllowRefresh { get; set; } = OMS.Web.Services.Marketplace.TokenRefresh.Enabled;

    /// <summary>The acting user, written as UpdatedBy on the tblAPILog rows.</summary>
    public string UserId { get; set; } = "";

    public virtual async Task OpenAsync(string webStoreId, string userId = "")
    {
        if (userId != "") UserId = userId;
        config = (await db.Database.SqlQuery<LazadaConfig>($"""
            SELECT WebStoreId, HostURL, APIInfo, AppKey, AppSecret, AccessToken, AccessTokenExpiry, RefreshToken, RefreshTokenExpiry, Status
            FROM dbo.tblConfigLazada WHERE WebStoreId = {webStoreId}
            """).ToListAsync()).FirstOrDefault()
            ?? throw new LazadaException($"Web store {webStoreId} has no Lazada configuration (tblConfigLazada).");
        if (config.AppKey.Trim() == "" || config.AppSecret.Trim() == "") throw new LazadaException($"The Lazada configuration of {webStoreId} has no app key or app secret.");
        if (config.AccessToken.Trim() == "") throw new LazadaException($"The Lazada configuration of {webStoreId} has no access token. Authorize the shop again.");
        baseUrl = HostOf(config.HostURL, webStoreId);
        Country = CountryOf(config.APIInfo);
        if (AllowRefresh ? Expiring(config.AccessTokenExpiry) : config.AccessTokenExpiry > None && config.AccessTokenExpiry < DateTime.Now) await RefreshAsync();
    }

    /// <summary>The API host from tblConfigLazada.HostURL (e.g. https://api.lazada.sg/rest, trailing slash dropped). It is compulsory: a blank
    /// one means the store's configuration is incomplete, and anything that is not an absolute https URL is refused.</summary>
    private static string HostOf(string hostUrl, string webStoreId)
    {
        var h = (hostUrl ?? "").Trim().TrimEnd('/');
        if (h == "") throw new LazadaException($"The Lazada configuration of web store {webStoreId} is incomplete: it has no Host URL (tblConfigLazada.HostURL).");
        if (!Uri.TryCreate(h, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps || u.Query != "")
            throw new LazadaException($"The HostURL of {webStoreId} in tblConfigLazada is not a valid https address.");
        return h;
    }

    /// <summary>The country of the token response ("country", else the first country_user_info entry).</summary>
    private static string CountryOf(string apiInfo)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(apiInfo) ? "{}" : apiInfo);
            var root = doc.RootElement;
            if (root.TryGetProperty("country", out var c) && c.ValueKind == JsonValueKind.String && c.GetString()!.Length == 2) return c.GetString()!.ToLowerInvariant();
            if (root.TryGetProperty("country_user_info", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var e in list.EnumerateArray())
                    if (e.TryGetProperty("country", out var cc) && cc.ValueKind == JsonValueKind.String) return cc.GetString()!.ToLowerInvariant();
        }
        catch (JsonException) { }
        return "";
    }

    /// <summary>Known to expire within the next 10 minutes (1900-01-01 = not known: the token is just tried).</summary>
    private static bool Expiring(DateTime expiry) => expiry > None && expiry < DateTime.Now.AddMinutes(10);

    /// <summary>A signed GET of a business API. Returns the "data" element of a successful answer.</summary>
    /// <param name="portalOrderId">The Lazada order the call is about, when it is about exactly one (written to tblAPILog).</param>
    public virtual async Task<JsonElement> GetAsync(string path, IDictionary<string, string> parameters, string portalOrderId = "")
    {
        for (var attempt = 0; ; attempt++)
        {
            var (root, code, message) = await SendAsync(baseUrl, path, parameters, config.AccessToken, portalOrderId);
            if (code == "0") return root.TryGetProperty("data", out var data) ? data.Clone() : default;
            // A rejected access token (IllegalAccessToken, AccessTokenExpired, ...) is refreshed once and the call repeated.
            if (attempt == 0 && code.Contains("AccessToken", StringComparison.OrdinalIgnoreCase)) {
                if (!AllowRefresh) throw new LazadaException(OMS.Web.Services.Marketplace.TokenRefresh.Expired("Lazada", config.WebStoreId, "tblConfigLazada", $"{code} {message}"));
                await RefreshAsync();
                continue;
            }
            throw new LazadaException($"Lazada refused {path}: {code} {message}".Trim());
        }
    }

    /// <summary>A signed POST that changes something on Lazada (packing). Returns the whole answer of an accepted call. It is never repeated on
    /// its own, except after a rejected access token when refresh is on.</summary>
    public virtual async Task<JsonElement> PostAsync(string path, IDictionary<string, string> parameters, string portalOrderId = "")
    {
        for (var attempt = 0; ; attempt++)
        {
            var (root, code, message) = await SendAsync(baseUrl, path, parameters, config.AccessToken, portalOrderId, "POST");
            if (code == "0") return root;
            if (attempt == 0 && code.Contains("AccessToken", StringComparison.OrdinalIgnoreCase))
            {
                if (!AllowRefresh) throw new LazadaException(OMS.Web.Services.Marketplace.TokenRefresh.Expired("Lazada", config.WebStoreId, "tblConfigLazada", $"{code} {message}"));
                await RefreshAsync();
                continue;
            }
            throw new LazadaException($"Lazada refused {path}: {code} {message}".Trim());
        }
    }

    /// <summary>A signed GET for the API test page: returns the whole answer (masked, pretty-printed) with Lazada's code and message instead of throwing
    /// when Lazada refuses the call. A rejected access token is refreshed once when refresh is on (as <see cref="GetAsync"/> does). Logged in tblAPILog as usual.</summary>
    public async Task<(string Body, string Code, string Message)> CallAsync(string path, IDictionary<string, string> parameters, string portalOrderId = "")
    {
        for (var attempt = 0; ; attempt++)
        {
            var (root, code, message) = await SendAsync(baseUrl, path, parameters, config.AccessToken, portalOrderId);
            if (attempt == 0 && code.Contains("AccessToken", StringComparison.OrdinalIgnoreCase) && AllowRefresh) { await RefreshAsync(); continue; }
            var pretty = JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            return (Mask(pretty), code, message);
        }
    }

    /// <summary>One call through Lazada's official .NET SDK (lib/LazopSdk/LazopSdk.dll, which adds app_key, timestamp, sign_method and the
    /// signature). The SDK only makes blocking calls, so it runs on a pool thread. Its trace logging is turned off (it would write request
    /// parameters, tokens included, to log files). Every call is written to tblAPILog (<see cref="WriteLogAsync"/>), answered or not.</summary>
    private async Task<(JsonElement Root, string Code, string Message)> SendAsync(string url, string path, IDictionary<string, string> parameters, string? accessToken, string portalOrderId = "", string method = "GET")
    {
        var request = new LazopRequest(path);
        request.SetHttpMethod(method);
        foreach (var (k, v) in parameters) request.AddApiParameter(k, v);
        LazopResponse response;
        progress.Calling($"Lazada {method} {path}" + (parameters.TryGetValue("status", out var wanted) ? $" (status {wanted})" : ""));
        try
        {
            response = await Task.Run(() =>
            {
                var client = new LazopClient(url, config.AppKey.Trim(), config.AppSecret.Trim());
                client.SetDisableTrace(true);
                client.SetTimeout(TimeoutMs);
                client.SetReadWriteTimeout(TimeoutMs);
                return string.IsNullOrEmpty(accessToken) ? client.Execute(request) : client.Execute(request, accessToken.Trim());
            });
        }
        catch (Exception ex)
        {
            progress.Call("No response");
            await WriteLogAsync(url + path, parameters, $"(no response) {ex.GetType().Name}: {ex.Message}", portalOrderId);
            log.LogWarning(ex, "Lazada call {Path} failed", path);
            throw new LazadaException($"Lazada could not be reached ({path}). Try again.");
        }
        progress.Call("Response received; reading the response JSON");
        await WriteLogAsync(url + path, parameters, response.Body ?? "", portalOrderId);
        JsonElement root;
        try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(response.Body) ? "{}" : response.Body); root = doc.RootElement.Clone(); }
        catch (JsonException)
        {
            log.LogWarning("Lazada {Path} answered with a body that is not JSON", path);
            throw new LazadaException($"Lazada answered {path} with something that is not JSON.");
        }
        var code = Str(root, "code") is { Length: > 0 } c ? c : response.Code ?? "";
        var message = Str(root, "message") is { Length: > 0 } m ? m : response.Message ?? "";
        if (code != "0") log.LogWarning("Lazada {Path} answered {Code} {Message}", path, code, message);
        return (root, code, message);
    }

    /// <summary>Gets new tokens with the refresh token and stores them (and the token response as APIInfo) in tblConfigLazada.</summary>
    private async Task RefreshAsync()
    {
        if (!AllowRefresh) throw new LazadaException(OMS.Web.Services.Marketplace.TokenRefresh.Expired("Lazada", config.WebStoreId, "tblConfigLazada"));
        if (config.RefreshToken.Trim() == "" || (config.RefreshTokenExpiry > None && config.RefreshTokenExpiry < DateTime.Now))
            throw new LazadaException($"The Lazada tokens of {config.WebStoreId} have expired. Authorize the shop again.");
        var (root, code, message) = await SendAsync(AuthUrl, "/auth/token/refresh", new Dictionary<string, string> { ["refresh_token"] = config.RefreshToken.Trim() }, null);
        var access = Str(root, "access_token");
        var refresh = Str(root, "refresh_token");
        if (code != "0" || access == "")
            throw new LazadaException($"The Lazada access token of {config.WebStoreId} could not be refreshed ({code} {message}). Authorize the shop again.".Replace("  ", " "));
        var now = DateTime.Now;
        config.AccessToken = access;
        config.AccessTokenExpiry = now.AddSeconds((double)Num(root, "expires_in"));
        if (refresh != "") config.RefreshToken = refresh;
        if (Num(root, "refresh_expires_in") > 0) config.RefreshTokenExpiry = now.AddSeconds((double)Num(root, "refresh_expires_in"));
        if (CountryOf(root.GetRawText()) != "") config.APIInfo = root.GetRawText();
        await db.Database.ExecuteSqlAsync($"""
            UPDATE dbo.tblConfigLazada SET AccessToken = {config.AccessToken}, AccessTokenExpiry = {config.AccessTokenExpiry},
                RefreshToken = {config.RefreshToken}, RefreshTokenExpiry = {config.RefreshTokenExpiry}, APIInfo = {config.APIInfo}
            WHERE WebStoreId = {config.WebStoreId}
            """);
        log.LogInformation("Lazada tokens of {WebStore} refreshed", config.WebStoreId);
    }

    private static readonly Regex SecretJson = new("\"(access_token|refresh_token|app_secret|sign)\"\\s*:\\s*\"[^\"]*\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex SecretQuery = new("\\b(access_token|refresh_token|app_secret|sign)=[^&\\s\"]*", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly HashSet<string> SecretNames = new(StringComparer.OrdinalIgnoreCase) { "access_token", "refresh_token", "app_secret", "sign" };

    /// <summary>Hides token and secret values in a payload or response ("***"), so tblAPILog never holds them.</summary>
    public static string Mask(string text) =>
        SecretQuery.Replace(SecretJson.Replace(text, m => $"\"{m.Groups[1].Value}\":\"***\""), m => $"{m.Groups[1].Value}=***");

    /// <summary>One row in tblAPILog (the user's own table, not in the EF model) per call: the URL, the call's own parameters as JSON (the
    /// SDK's app_key, timestamp, signature and access token are not among them; a refresh token is masked) and the answer with token values
    /// masked. A failure to write the log is logged and does not stop the call.</summary>
    private async Task WriteLogAsync(string url, IDictionary<string, string> parameters, string response, string portalOrderId)
    {
        try
        {
            var payload = JsonSerializer.Serialize(parameters.ToDictionary(p => p.Key, p => SecretNames.Contains(p.Key) ? "***" : p.Value), PlainJson);
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.tblAPILog (DocumentNo, PortalOrderId, URL, Payload, Response, UpdatedBy, UpdatedOn)
                VALUES ('', {Cap(portalOrderId, 100)}, {Cap(url, 4000)}, {payload}, {Mask(response)}, {Cap(UserId, 100)}, {DateTime.Now})
                """);
        }
        catch (Exception ex) { log.LogWarning(ex, "Could not write tblAPILog for {Url}", url); }
    }

    private static readonly JsonSerializerOptions PlainJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };   // stored, never put in HTML

    private static string Cap(string s, int max) => s.Length <= max ? s : s[..max];

    /// <summary>Fills DocumentNo on the tblAPILog rows of a Lazada order once a sales order has been made from it.</summary>
    public virtual async Task LinkLogAsync(string portalOrderId, string documentNo)
    {
        try
        {
            await db.Database.ExecuteSqlAsync($"""
                UPDATE dbo.tblAPILog SET DocumentNo = {Cap(documentNo, 100)}
                WHERE PortalOrderId = {Cap(portalOrderId, 100)} AND DocumentNo = '' AND URL LIKE '%lazada%'
                """);
        }
        catch (Exception ex) { log.LogWarning(ex, "Could not link the tblAPILog rows of Lazada order {Order}", portalOrderId); }
    }

    /// <summary>A property as text, whether Lazada sent it as a string or a number ("" if missing).</summary>
    public static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v)
            ? v.ValueKind switch { JsonValueKind.String => v.GetString() ?? "", JsonValueKind.Number => v.GetRawText(), JsonValueKind.True => "true", JsonValueKind.False => "false", _ => "" }
            : "";

    /// <summary>A property as a number, whether sent as a number or a string (0 if missing or not a number).</summary>
    public static decimal Num(JsonElement e, string name) =>
        decimal.TryParse(Str(e, name), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : 0;
}
