using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services.Marketplace;

/// <summary>SO Overview → Marketplaces → ZALORA → Import: the web store's Zalora Seller Center orders in section status_pending created in the
/// last 14 days (GET /v2/orders, which carries the address and the items). Zalora has one order item per unit, so each becomes its own sales line
/// of 1 base unit at its unitPrice; cancelled, failed and returned items are left out. The seller SKU must be the Item No.
/// Credentials come from tblConfigZalora (the user's table): the stored access token is used, and when Zalora rejects it (they last an hour)
/// a new one is requested with ApplicationId/ApplicationSecret and stored.</summary>
public partial class ZaloraImport(AppDbContext db, ILogger<ZaloraImport> log, ImportProgress progress) : MarketplaceImport(db, log, progress)
{
    private const int PageSize = 50;

    public override string Portal => WebStorePortals.Zalora;
    public override string Name => "Zalora";
    public override string Which => "pending";

    public sealed class Config
    {
        public string WebStoreId { get; set; } = "";
        public string HostURL { get; set; } = "";
        public string ApplicationId { get; set; } = "";
        public string ApplicationSecret { get; set; } = "";
        public string AccessToken { get; set; } = "";
    }

    private Config config = null!;
    private string host = "", user = "";

    protected override async Task OpenAsync(string webStoreId, string userId)
    {
        user = userId;
        config = (await Db.Database.SqlQuery<Config>($"""
            SELECT WebStoreId, ISNULL(HostURL, '') AS HostURL, ISNULL(ApplicationId, '') AS ApplicationId,
                   ISNULL(ApplicationSecret, '') AS ApplicationSecret, ISNULL(AccessToken, '') AS AccessToken
            FROM dbo.tblConfigZalora WHERE WebStoreId = {webStoreId}
            """).ToListAsync()).FirstOrDefault()
            ?? throw new MarketplaceException($"Web store {webStoreId} has no Zalora configuration (tblConfigZalora).");
        host = HostOf(config.HostURL, webStoreId, "tblConfigZalora");
        if (config.ApplicationId.Trim() == "" || config.ApplicationSecret.Trim() == "")
            throw new MarketplaceException($"The Zalora configuration of web store {webStoreId} is incomplete: it has no Application ID or secret (tblConfigZalora).");
    }

    protected override async Task<List<MpOrder>> FetchAsync()
    {
        var since = DateTime.Today.AddDays(-LookBackDays).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var list = new List<MpOrder>();
        var seen = new HashSet<string>();
        for (var offset = 0; offset < MaxOrders; offset += PageSize)
        {
            var root = await GetAsync($"/v2/orders?section=status_pending&dateStart={since}&limit={PageSize}&offset={offset}&sort=createdAt&sortDir=asc");
            var page = Arr(root, "items").ToList();
            foreach (var o in page)
            {
                var order = Map(o);
                if (order.Id != "" && seen.Add(order.Id)) list.Add(order);
            }
            Progress.Work($"{list.Count} order(s) read so far");
            if (page.Count == 0 || Str(Obj(root, "pagination"), "hasNext") != "true") break;
        }
        return list;
    }

    /// <summary>A GET for the API test page (e.g. "/v2/orders?section=status_pending"): the whole answer, masked and pretty-printed, with "0" as the code
    /// when Zalora answered below HTTP 400, else the HTTP status. An expired token is renewed once. Logged in tblAPILog as usual.</summary>
    public async Task<(string Body, string Code, string Message)> CallAsync(string pathAndQuery)
    {
        if (config.AccessToken.Trim() == "") await NewTokenAsync();
        for (var attempt = 0; ; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, host + pathAndQuery);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.AccessToken.Trim());
            var (status, text) = await SendAsync(req, host + pathAndQuery, "", user);
            if (status == 401 && attempt == 0) { await NewTokenAsync(); continue; }
            string message = "";
            try { using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(text) ? "{}" : text); message = Str(doc.RootElement, "message"); } catch (JsonException) { }
            return (Pretty(text), status < 400 ? "0" : status.ToString(CultureInfo.InvariantCulture), Cut(message, 300));
        }
    }

    private async Task<JsonElement> GetAsync(string pathAndQuery)
    {
        if (config.AccessToken.Trim() == "") await NewTokenAsync();
        for (var attempt = 0; ; attempt++)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, host + pathAndQuery);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", config.AccessToken.Trim());
            var (status, text) = await SendAsync(req, host + pathAndQuery, "", user);
            if (status == 401 && attempt == 0) { await NewTokenAsync(); continue; }
            if (status is 401 or 403) throw new MarketplaceException($"Zalora refused access for {config.WebStoreId} (HTTP {status}). Check the application's permissions in Seller Center.");
            if (status >= 400) throw new MarketplaceException($"Zalora answered HTTP {status}.");
            return Parse(text, status);
        }
    }

    /// <summary>OAuth client credentials: Basic ApplicationId:ApplicationSecret, answered with a one-hour access token.</summary>
    private async Task NewTokenAsync()
    {
        var url = host + "/oauth/client-credentials";
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new FormUrlEncodedContent([new("grant_type", "client_credentials")]) };
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes($"{config.ApplicationId.Trim()}:{config.ApplicationSecret.Trim()}")));
        var (status, text) = await SendAsync(req, url, "grant_type=client_credentials", user);
        var token = status < 400 ? Str(Parse(text, status), "access_token") : "";
        if (token == "") throw new MarketplaceException($"Zalora did not give an access token for {config.WebStoreId} (HTTP {status}). Check tblConfigZalora.ApplicationId and ApplicationSecret.");
        config.AccessToken = token;
        await Db.Database.ExecuteSqlAsync($"UPDATE dbo.tblConfigZalora SET AccessToken = {token} WHERE WebStoreId = {config.WebStoreId}");
    }

    private static readonly string[] DeadStatuses = ["cancel", "fail", "return", "reject"];

    /// <summary>One element of GET /v2/orders "items".</summary>
    public static MpOrder Map(JsonElement o)
    {
        var a = Obj(Obj(o, "address"), "shipping");
        var customer = Obj(o, "customer");
        var name = Join(" ", Str(a, "firstName"), Str(a, "lastName"));
        if (name == "") name = Join(" ", Str(customer, "firstName"), Str(customer, "lastName"));
        var addressLines = Arr(a, "address").Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()!.Trim() : "").Where(x => x != "").ToList();
        var phone = Arr(a, "phone").Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()! : "").FirstOrDefault(x => x.Trim() != "") ?? "";

        var live = Arr(o, "items").Where(i => !DeadStatuses.Any(d => Str(i, "status").Contains(d, StringComparison.OrdinalIgnoreCase))).ToList();
        var shipment = live.Count > 0 ? Obj(live[0], "shipment") : default;
        var id = Str(o, "id");
        return new MpOrder
        {
            Id = id, Number = Str(o, "number") is { Length: > 0 } n ? n : id,
            OrderDate = DateTimeOffset.TryParse(Str(o, "createdAt"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.DateTime.Date : DateTime.Today,
            Status = string.Join("/", live.Select(i => Str(i, "status")).Where(s => s != "").Distinct()),
            Name = name, Phone = phone, Email = Str(a, "email"),
            Address1 = addressLines.FirstOrDefault() ?? "", Address2 = string.Join(", ", addressLines.Skip(1)),
            City = Str(a, "city"), State = Str(a, "region"), PostalCode = Str(a, "postCode"), Country = Str(a, "country"),
            Remarks = Str(o, "remarks"),
            Carrier = Str(Obj(shipment, "provider"), "name"), Tracking = Str(shipment, "trackingCode"),
            Lines = live.Select(i => new MpLine(Str(Obj(i, "product"), "sellerSku"), 1, Num(i, "unitPrice"),
                LineId: Str(i, "id"), ItemRef: Str(Obj(i, "product"), "sku"), PackNo: Str(i, "pendingPackageId"),
                OrderType: Str(Obj(i, "shipment"), "type"),
                Sla: DateTimeOffset.TryParse(Str(i, "targetToShipAt"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var sla) ? Minute(sla) : Str(i, "targetToShipAt"))).ToList()
        };
    }
}
