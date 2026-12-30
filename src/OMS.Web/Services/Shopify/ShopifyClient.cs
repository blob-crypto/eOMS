using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services.Lazada;

namespace OMS.Web.Services.Shopify;

/// <summary>A failed Shopify call. The message is safe to show: it never contains the access token.</summary>
public class ShopifyException(string message) : Exception(message);

/// <summary>Credentials of one Shopify web store, read from tblConfigShopify (the user's own table, not in the EF model). PassCode is the Admin API access token.</summary>
public sealed class ShopifyConfig
{
    public string WebStoreId { get; set; } = "";
    public string HostURL { get; set; } = "";
    public string PassCode { get; set; } = "";
}

/// <summary>Calls the Shopify Admin GraphQL API for one web store: POST {tblConfigShopify.HostURL}/graphql.json (HostURL is the shop's Admin API base,
/// e.g. https://shop.myshopify.com/admin/api/2024-04; compulsory, https only) with the access token (PassCode) in the X-Shopify-Access-Token header.
/// A throttled query is repeated after a short wait. Every call is logged in tblAPILog (the query and variables as payload, the answer as response; the token is never logged).</summary>
public class ShopifyClient(AppDbContext db, ILogger<ShopifyClient> log, OMS.Web.Services.Marketplace.ImportProgress progress)
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };
    private ShopifyConfig config = null!;
    private string endpoint = "";

    /// <summary>The acting user, written as UpdatedBy on the tblAPILog rows.</summary>
    public string UserId { get; set; } = "";

    public async Task OpenAsync(string webStoreId, string userId = "")
    {
        if (userId != "") UserId = userId;
        config = (await db.Database.SqlQuery<ShopifyConfig>($"""
            SELECT WebStoreId, HostURL, PassCode FROM dbo.tblConfigShopify WHERE WebStoreId = {webStoreId}
            """).ToListAsync()).FirstOrDefault()
            ?? throw new ShopifyException($"Web store {webStoreId} has no Shopify configuration (tblConfigShopify).");
        var h = (config.HostURL ?? "").Trim().TrimEnd('/');
        if (h == "") throw new ShopifyException($"The Shopify configuration of web store {webStoreId} is incomplete: it has no Host URL (tblConfigShopify.HostURL).");
        if (config.PassCode.Trim() == "") throw new ShopifyException($"The Shopify configuration of web store {webStoreId} is incomplete: it has no access token (tblConfigShopify.PassCode).");
        if (!Uri.TryCreate(h, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps || u.Query != "")
            throw new ShopifyException($"The HostURL of {webStoreId} in tblConfigShopify is not a valid https address.");
        endpoint = h + "/graphql.json";
    }

    /// <summary>Runs a GraphQL query and returns its "data" element.</summary>
    public async Task<JsonElement> QueryAsync(string query, object variables)
    {
        var body = JsonSerializer.Serialize(new { query, variables }, PlainJson);
        for (var attempt = 0; ; attempt++)
        {
            string text; int status;
            progress.Calling("Shopify GraphQL POST /graphql.json");
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                req.Headers.Add("X-Shopify-Access-Token", config.PassCode.Trim());
                using var res = await Http.SendAsync(req);
                status = (int)res.StatusCode;
                text = await res.Content.ReadAsStringAsync();
            }
            catch (Exception ex)
            {
                progress.Call("No response");
                await WriteLogAsync(body, $"(no response) {ex.GetType().Name}: {ex.Message}");
                log.LogWarning(ex, "Shopify call failed");
                throw new ShopifyException("Shopify could not be reached. Try again.");
            }
            progress.Call("Response received; reading the response JSON");
            await WriteLogAsync(body, text);
            if (status is 401 or 403) throw new ShopifyException($"Shopify rejected the access token of {config.WebStoreId} (HTTP {status}). Check tblConfigShopify.PassCode and the app's permissions (read_orders, read_products).");
            if (status == 404) throw new ShopifyException($"Shopify did not find the shop or API version in the HostURL of {config.WebStoreId} (HTTP 404).");
            JsonElement root;
            try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text); root = doc.RootElement.Clone(); }
            catch (JsonException) { throw new ShopifyException($"Shopify answered with something that is not JSON (HTTP {status})."); }
            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind != JsonValueKind.Null)
            {
                var msg = errors.ValueKind == JsonValueKind.Array
                    ? string.Join("; ", errors.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Object ? LazadaClient.Str(e, "message") : e.ToString()))
                    : errors.ToString();
                var throttled = msg.Contains("throttled", StringComparison.OrdinalIgnoreCase);
                if (throttled && attempt < 3) { progress.Call($"Shopify asked to slow down; waiting {2 * (attempt + 1)} seconds before repeating"); await Task.Delay(2000 * (attempt + 1)); continue; }
                throw new ShopifyException($"Shopify refused the query: {Cut(msg, 300)}");
            }
            if (status >= 400) throw new ShopifyException($"Shopify answered HTTP {status}.");
            return root.TryGetProperty("data", out var data) ? data.Clone() : default;
        }
    }

    /// <summary>A GraphQL query for the API test page: the whole answer (pretty-printed) with "0" as the code when it carried no errors, else "errors" (or the HTTP status
    /// when that was 400 or more) and the first message, instead of an exception. Queries that start a mutation or subscription are refused. Logged in tblAPILog as usual.</summary>
    public async Task<(string Body, string Code, string Message)> CallAsync(string query, object variables)
    {
        if (System.Text.RegularExpressions.Regex.IsMatch(query, @"\b(mutation|subscription)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            throw new ShopifyException("Only read queries are allowed here.");
        var body = JsonSerializer.Serialize(new { query, variables }, PlainJson);
        for (var attempt = 0; ; attempt++)
        {
            string text; int status;
            progress.Calling("Shopify GraphQL POST /graphql.json");
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
                req.Headers.Add("X-Shopify-Access-Token", config.PassCode.Trim());
                using var res = await Http.SendAsync(req);
                status = (int)res.StatusCode;
                text = await res.Content.ReadAsStringAsync();
            }
            catch (Exception ex)
            {
                progress.Call("No response");
                await WriteLogAsync(body, $"(no response) {ex.GetType().Name}: {ex.Message}");
                log.LogWarning(ex, "Shopify call failed");
                throw new ShopifyException("Shopify could not be reached. Try again.");
            }
            progress.Call("Response received; reading the response JSON");
            await WriteLogAsync(body, text);
            JsonElement root;
            try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text); root = doc.RootElement.Clone(); }
            catch (JsonException) { return (text, status.ToString(), $"Shopify answered with something that is not JSON (HTTP {status})."); }
            var hasErrors = root.TryGetProperty("errors", out var errors) && errors.ValueKind != JsonValueKind.Null;
            var message = "";
            if (hasErrors) message = errors.ValueKind == JsonValueKind.Array ? string.Join("; ", errors.EnumerateArray().Select(e => e.ValueKind == JsonValueKind.Object ? LazadaClient.Str(e, "message") : e.ToString())) : errors.ToString();
            if (hasErrors && attempt < 3 && message.Contains("throttled", StringComparison.OrdinalIgnoreCase)) { await Task.Delay(2000 * (attempt + 1)); continue; }
            var pretty = JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            return (pretty, status >= 400 ? status.ToString() : hasErrors ? "errors" : "0", Cut(message, 300));
        }
    }

    private static readonly JsonSerializerOptions PlainJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };   // stored, never put in HTML

    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];

    /// <summary>One row in tblAPILog (the user's own table) per call: URL, the query with its variables as payload, and the answer. A failed log write does not stop the call.</summary>
    private async Task WriteLogAsync(string payload, string response)
    {
        try
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.tblAPILog (DocumentNo, PortalOrderId, URL, Payload, Response, UpdatedBy, UpdatedOn)
                VALUES ('', '', {Cut(endpoint, 4000)}, {payload}, {LazadaClient.Mask(response)}, {Cut(UserId, 100)}, {DateTime.Now})
                """);
        }
        catch (Exception ex) { log.LogWarning(ex, "Could not write tblAPILog for {Url}", endpoint); }
    }
}
