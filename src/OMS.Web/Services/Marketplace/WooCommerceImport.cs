using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services.Marketplace;

/// <summary>SO Overview → Marketplaces → WOOCOMMERCE → Import: the web store's orders with status processing created in the last 14 days
/// (WooCommerce REST API v3, GET {HostURL}/orders). One sales line per WooCommerce line item; the unit price is what the customer pays per unit
/// (after discounts, tax included). The product SKU must be the Item No. The shipping address is used, or the billing address when the order has
/// no shipping one. The carrier is left blank. tblConfigWooCommerce (the user's table): HostURL = the .../wp-json/wc/v3 base,
/// APIUserID/APIPassword = consumer key and secret, sent as Basic authentication.</summary>
public partial class WooCommerceImport(AppDbContext db, ILogger<WooCommerceImport> log, ImportProgress progress) : MarketplaceImport(db, log, progress)
{
    private const int PageSize = 100;

    public override string Portal => WebStorePortals.WooCommerce;
    public override string Name => "WooCommerce";
    public override string Which => "processing";
    protected override bool GlobalIds => false;   // order IDs are per site

    public sealed class Config
    {
        public string HostURL { get; set; } = "";
        public string APIUserID { get; set; } = "";
        public string APIPassword { get; set; } = "";
    }

    private string host = "", user = "", webStore = "";
    private AuthenticationHeaderValue auth = null!;

    protected override async Task OpenAsync(string webStoreId, string userId)
    {
        user = userId;
        webStore = webStoreId;
        var c = (await Db.Database.SqlQuery<Config>($"""
            SELECT ISNULL(HostURL, '') AS HostURL, ISNULL(APIUserID, '') AS APIUserID, ISNULL(APIPassword, '') AS APIPassword
            FROM dbo.tblConfigWooCommerce WHERE WebStoreId = {webStoreId}
            """).ToListAsync()).FirstOrDefault()
            ?? throw new MarketplaceException($"Web store {webStoreId} has no WooCommerce configuration (tblConfigWooCommerce).");
        host = HostOf(c.HostURL, webStoreId, "tblConfigWooCommerce");
        if (c.APIUserID.Trim() == "" || c.APIPassword.Trim() == "")
            throw new MarketplaceException($"The WooCommerce configuration of web store {webStoreId} is incomplete: it has no API key or secret (tblConfigWooCommerce).");
        auth = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"{c.APIUserID.Trim()}:{c.APIPassword.Trim()}")));
    }

    protected override async Task<List<MpOrder>> FetchAsync()
    {
        var since = Uri.EscapeDataString(DateTime.UtcNow.AddDays(-LookBackDays).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture));
        var list = new List<MpOrder>();
        var seen = new HashSet<string>();
        for (var page = 1; list.Count < MaxOrders; page++)
        {
            var url = $"{host}/orders?status=processing&after={since}&dates_are_gmt=true&orderby=date&order=asc&per_page={PageSize}&page={page}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = auth;
            req.Headers.UserAgent.ParseAdd("OMS/1.0");   // some hosts refuse calls without one
            var (status, text) = await SendAsync(req, url, "", user);
            if (status is 401 or 403) throw new MarketplaceException($"WooCommerce rejected the API key of {webStore} (HTTP {status}). Check tblConfigWooCommerce and that the key can read orders.");
            if (status == 404) throw new MarketplaceException($"WooCommerce did not find the API in the HostURL of {webStore} (HTTP 404).");
            if (status >= 400) throw new MarketplaceException($"WooCommerce answered HTTP {status}.");
            var root = Parse(text, status);
            if (root.ValueKind != JsonValueKind.Array) throw new MarketplaceException("WooCommerce did not answer with a list of orders.");
            var orders = root.EnumerateArray().ToList();
            foreach (var o in orders)
            {
                var order = Map(o);
                if (order.Id != "" && seen.Add(order.Id)) list.Add(order);
            }
            Progress.Work($"{list.Count} order(s) read so far");
            if (orders.Count < PageSize) break;
        }
        return list;
    }

    /// <summary>One element of GET /orders.</summary>
    public static MpOrder Map(JsonElement o)
    {
        var billing = Obj(o, "billing");
        var a = Obj(o, "shipping");
        if (Str(a, "address_1") == "") a = billing;
        var name = Join(" ", Str(a, "first_name"), Str(a, "last_name"));
        if (name == "") name = Join(" ", Str(billing, "first_name"), Str(billing, "last_name"));
        if (name == "") name = Str(a, "company");
        var id = Str(o, "id");
        return new MpOrder
        {
            Id = id, Number = Str(o, "number") is { Length: > 0 } n ? n : id,
            OrderDate = DateTime.TryParse(Str(o, "date_created"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.Date : DateTime.Today,   // the site's local time
            Status = Str(o, "status"),
            Name = name, Phone = Str(a, "phone") is { Length: > 0 } p ? p : Str(billing, "phone"), Email = Str(billing, "email"),
            Address1 = Str(a, "address_1"), Address2 = Str(a, "address_2"), City = Str(a, "city"), State = Str(a, "state"),
            PostalCode = Str(a, "postcode"), Country = Str(a, "country"),
            Remarks = Str(o, "customer_note"),
            Lines = Arr(o, "line_items").Where(i => Num(i, "quantity") >= 1).Select(i =>
            {
                var qty = (int)Num(i, "quantity");
                var variation = Str(i, "variation_id");
                return new MpLine(Str(i, "sku"), qty, (Num(i, "total") + Num(i, "total_tax")) / qty,
                    LineId: Str(i, "id"), ItemRef: Str(i, "product_id"), VariantRef: variation == "0" ? "" : variation);
            }).ToList()
        };
    }
}
