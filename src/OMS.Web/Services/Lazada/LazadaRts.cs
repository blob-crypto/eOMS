using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services.Marketplace;
using OMS.Web.ViewModels;

namespace OMS.Web.Services.Lazada;

/// <summary>What an RTS left behind; <see cref="Warning"/> is set when the order was marked ready to ship but something after that failed.</summary>
public sealed record RtsResult(string TrackingNo, string? Warning);

/// <summary>
/// "RTS (Portal)" (SO Overview; user rules, 2026-12-24): marks the packages (<c>PortalPackNo</c>) of a RELEASED, packed Lazada order ready to
/// ship (/order/package/rts), stores the tracking number, tracking URL (from tblCarrierTrackingURL) and portal status, then saves the AWB
/// (/order/package/document/get) as a PDF. Only Lazada-integrated shipments; seller own fleet is refused. Failures are
/// <see cref="LazadaException"/>s with safe messages.
/// </summary>
public class LazadaRts(AppDbContext db, LazadaClient lazada, ImportProgress progress, ILogger<LazadaRts> log)
{
    public const string Action = "RTS (Portal)";
    private const string Packed = "packed", ReadyToShip = "ready_to_ship";
    /// <summary>Lazada sends "standard" for its integrated shipments; the user calls them "normal".</summary>
    private static readonly string[] Integrated = ["standard", "normal"];
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public async Task<RtsResult> RunAsync(string companyId, string userId, string documentNo)
    {
        progress.Work($"Checking {documentNo}");
        var order = await db.SalesHeaders.AsNoTracking().FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == documentNo)
            ?? throw new LazadaException($"{documentNo} was not found.");
        var portal = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == companyId && w.WebStoreId == order.WebStoreId).Select(w => w.Portal).FirstOrDefaultAsync();
        if (!string.Equals(portal, WebStorePortals.Lazada, StringComparison.OrdinalIgnoreCase)) throw new LazadaException($"{Action} is only for Lazada orders.");
        if (order.Status != "RELEASED") throw new LazadaException($"The order is {order.Status}: only RELEASED orders can be marked ready to ship.");
        // A run that marked the order ready to ship but got no AWB may be run again for the AWB alone.
        var awbOnly = Same(order.PortalStatus, ReadyToShip) && order.AWBPath == "";
        if (!awbOnly && !Same(order.PortalStatus, Packed)) throw new LazadaException($"The portal status is \"{order.PortalStatus}\": only packed orders can be marked ready to ship.");

        var lines = await db.SalesLines.AsNoTracking().Where(l => l.CompanyId == companyId && l.DocumentNo == documentNo).ToListAsync();
        var packages = lines.Select(l => (l.PortalPackNo ?? "").Trim()).Where(p => p != "").Distinct().OrderBy(p => p).ToList();
        if (packages.Count == 0 || order.PortalOrderId == "") throw new LazadaException("The order has no Lazada package number.");
        var other = lines.Select(l => (l.ShippingProviderType ?? "").Trim()).FirstOrDefault(t => !Integrated.Contains(t, StringComparer.OrdinalIgnoreCase));
        if (other != null) throw new LazadaException($"Only integrated shipments can be marked ready to ship; this order's shipping provider type is \"{other}\".");

        await lazada.OpenAsync(order.WebStoreId!, userId);

        // What Lazada holds now: nothing is done to a cancelled package, and one already ready to ship is not sent again.
        var items = await ItemsAsync(order.PortalOrderId!, packages);
        var bad = items.Select(i => LazadaClient.Str(i, "status")).FirstOrDefault(s => !Same(s, Packed) && !Same(s, ReadyToShip) && !(awbOnly && Same(s, "shipped")));
        if (bad != null) throw new LazadaException($"Lazada shows an item of this order as \"{bad}\". Nothing was marked ready to ship.");
        var waiting = packages.Where(p => items.Any(i => LazadaClient.Str(i, "package_id") == p && Same(LazadaClient.Str(i, "status"), Packed))).ToList();

        var warnings = new List<string>();
        var tracking = order.PackageTrackingNo ?? "";
        if (!awbOnly)
        {
            if (waiting.Count > 0)
            {
                await MarkAsync(order.PortalOrderId!, waiting);
                try { items = await ItemsAsync(order.PortalOrderId!, packages); }   // the tracking numbers as they are after RTS
                catch (LazadaException ex) { warnings.Add($"Lazada's order could not be read back ({ex.Message})"); }
            }
            var fresh = string.Join(", ", items.Select(i => LazadaClient.Str(i, "tracking_code")).Where(t => t != "").Distinct());
            if (fresh != "") tracking = fresh;
            var provider = items.Select(i => LazadaClient.Str(i, "shipment_provider")).FirstOrDefault(p => p != "") ?? "";
            var carrier = Cut(string.IsNullOrWhiteSpace(order.CarrierName) ? provider : order.CarrierName!, 50);
            var url = await TrackingUrlAsync(provider != "" ? provider : carrier, tracking.Split(',')[0].Trim());
            if (tracking == "") warnings.Add("Lazada gave no tracking number");
            else if (url == "") warnings.Add($"no Tracking URL: no carrier under Setup → Carriers → Tracking URLs matches \"{(provider != "" ? provider : carrier)}\"");
            tracking = Cut(tracking, 50);
            // Saved before the AWB, so a failure there does not lose that Lazada has the order as ready to ship.
            // ExecuteUpdate: UpdatedOn stays, so a scan in progress on the order is not thrown out.
            await db.SalesHeaders.Where(h => h.CompanyId == companyId && h.DocumentNo == documentNo).ExecuteUpdateAsync(s => s
                .SetProperty(h => h.PortalStatus, ReadyToShip)
                .SetProperty(h => h.PackageTrackingNo, tracking)
                .SetProperty(h => h.CarrierName, carrier)
                .SetProperty(h => h.TrackingURL, url)
                .SetProperty(h => h.ActionTaken, Action));
        }

        try
        {
            var pdf = await AwbAsync(order.PortalOrderId!, packages);
            progress.Work($"Saving the AWB of {documentNo}");
            var path = SavePdf(documentNo, tracking, pdf);
            await db.SalesHeaders.Where(h => h.CompanyId == companyId && h.DocumentNo == documentNo).ExecuteUpdateAsync(s => s
                .SetProperty(h => h.AWBPath, path)
                .SetProperty(h => h.IsAWBCreated, true));
        }
        catch (Exception ex)
        {
            if (ex is not LazadaException) log.LogError(ex, "AWB of {DocumentNo} failed", documentNo);
            warnings.Add($"the AWB failed ({(ex is LazadaException ? ex.Message : "something went wrong")}); run {Action} again to fetch it");
        }
        await lazada.LinkLogAsync(order.PortalOrderId!, documentNo);
        return new RtsResult(tracking, warnings.Count == 0 ? null : $"ready to ship on Lazada, but {string.Join("; ", warnings)}.");
    }

    /// <summary>Lazada's items of the order that are in one of these packages.</summary>
    private async Task<List<JsonElement>> ItemsAsync(string orderId, List<string> packages)
    {
        var data = await lazada.GetAsync("/orders/items/get", new Dictionary<string, string> { ["order_ids"] = $"[{orderId}]" }, orderId);
        var items = Each(data).Where(e => LazadaClient.Str(e, "order_id") == orderId).SelectMany(e => Each(Child(e, "order_items")))
            .Where(i => packages.Contains(LazadaClient.Str(i, "package_id"))).ToList();
        var missing = packages.FirstOrDefault(p => items.All(i => LazadaClient.Str(i, "package_id") != p));
        return missing == null ? items : throw new LazadaException($"Lazada no longer has package {missing} on this order.");
    }

    private async Task MarkAsync(string orderId, List<string> packages)
    {
        var request = JsonSerializer.Serialize(new { packages = packages.Select(p => new { package_id = p }) });
        var root = await lazada.PostAsync("/order/package/rts", new Dictionary<string, string> { ["readyToShipReq"] = request }, orderId);
        var result = Child(root, "result");
        var done = Each(Child(Child(result, "data"), "packages")).GroupBy(p => LazadaClient.Str(p, "package_id")).ToDictionary(g => g.Key, g => g.First());
        var failed = packages.Where(p => !done.TryGetValue(p, out var d) || LazadaClient.Str(d, "item_err_code") is not ("0" or "")).ToList();
        if (failed.Count == 0 && !Same(LazadaClient.Str(result, "success"), "false")) return;
        var reason = failed.Select(p => done.TryGetValue(p, out var d) ? LazadaClient.Str(d, "msg") : "").FirstOrDefault(m => m != "")
            ?? LazadaClient.Str(result, "error_msg");
        throw new LazadaException($"Lazada did not mark it ready to ship: {(reason == "" ? "no reason given" : Cut(reason, 200))}. Check it on Lazada and run it again.");
    }

    /// <summary>The shipping label as a PDF. Lazada answers with a link (pdf_url) or a base64 file, which is the PDF itself or a page that frames it.</summary>
    private async Task<byte[]> AwbAsync(string orderId, List<string> packages)
    {
        var request = JsonSerializer.Serialize(new { doc_type = "PDF", print_item_list = "false", packages = packages.Select(p => new { package_id = p }) });
        var root = await lazada.PostAsync("/order/package/document/get", new Dictionary<string, string> { ["getDocumentReq"] = request }, orderId);
        var result = Child(root, "result");
        var data = Child(result, "data");
        var link = LazadaClient.Str(data, "pdf_url");
        if (link == "" && LazadaClient.Str(data, "file") is { Length: > 0 } file)
        {
            byte[] bytes;
            try { bytes = Convert.FromBase64String(file); }
            catch (FormatException) { throw new LazadaException("Lazada's AWB file could not be read."); }
            if (IsPdf(bytes)) return bytes;
            var src = Regex.Match(Encoding.UTF8.GetString(bytes), "src\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
            if (src.Success) link = System.Net.WebUtility.HtmlDecode(src.Groups[1].Value);
        }
        if (link == "")
        {
            var reason = LazadaClient.Str(result, "error_msg");
            throw new LazadaException($"Lazada returned no AWB{(reason == "" ? "" : ": " + Cut(reason, 200))}.");
        }
        if (link.StartsWith("//")) link = "https:" + link;
        if (link.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) link = "https://" + link[7..];
        if (!Uri.TryCreate(link, UriKind.Absolute, out var u) || u.Scheme != Uri.UriSchemeHttps) throw new LazadaException("Lazada's AWB link is not a web address.");
        progress.Calling($"Lazada AWB download from {u.Host}");   // never the link itself: it carries an access signature
        try
        {
            using var response = await Http.GetAsync(u);
            var pdf = await response.Content.ReadAsByteArrayAsync();
            progress.Call($"Response received (HTTP {(int)response.StatusCode})");
            return IsPdf(pdf) ? pdf : throw new LazadaException($"The AWB link returned no PDF (HTTP {(int)response.StatusCode}).");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            progress.Call("No response");
            throw new LazadaException("The AWB could not be downloaded. Try again.");
        }
    }

    /// <summary>The tracking URL of tblCarrierTrackingURL for Lazada's shipment provider (e.g. "Drop-off: J&amp;T MY, Delivery: J&amp;T MY") followed by
    /// the tracking number: the delivery carrier's own row, else the longest carrier name found in it as a whole word. "" when none fits.</summary>
    private async Task<string> TrackingUrlAsync(string provider, string tracking)
    {
        if (tracking == "" || provider.Trim() == "") return "";
        var rows = await db.Database.SqlQuery<CarrierTrackingLink>($"SELECT CarrierName, ISNULL(TrackingURL, '') AS TrackingURL FROM dbo.tblCarrierTrackingURL").ToListAsync();
        var url = Match(provider, rows.Where(r => r.TrackingURL.Trim() != "").Select(r => (r.CarrierName, r.TrackingURL)).ToList());
        if (url == "") return "";
        var full = url.Trim() + Uri.EscapeDataString(tracking);
        return full.Length <= 150 ? full : "";
    }

    public static string Match(string provider, IReadOnlyCollection<(string Name, string Url)> rows)
    {
        var at = provider.LastIndexOf("Delivery:", StringComparison.OrdinalIgnoreCase);
        var name = (at < 0 ? provider : provider[(at + "Delivery:".Length)..]).Trim();
        var exact = rows.FirstOrDefault(r => Same(r.Name.Trim(), name)).Url;
        if (exact != null) return exact;
        return rows.Where(r => Regex.IsMatch(name, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(r.Name.Trim())}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase))
            .OrderByDescending(r => r.Name.Trim().Length).Select(r => r.Url).FirstOrDefault() ?? "";
    }

    /// <summary>C:\Temp\AWB\Lazada\{yyyy MM dd}\{document}_{tracking}.pdf, beside the Manual SO carriers' folders.</summary>
    private static string SavePdf(string documentNo, string tracking, byte[] pdf)
    {
        static string Safe(string s) => string.Concat(s.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is ' ' or ',' ? '_' : c));
        var dir = Path.Combine(Carriers.CarrierBookingService.AwbRoot, "Lazada", DateTime.Now.ToString("yyyy MM dd", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{Safe(documentNo)}_{Safe(Cut(tracking, 30))}.pdf");
        File.WriteAllBytes(path, pdf);
        return path;
    }

    private static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static bool IsPdf(byte[] b) => b.Length > 4 && b[0] == '%' && b[1] == 'P' && b[2] == 'D' && b[3] == 'F';
    private static string Cut(string s, int max) => s.Length <= max ? s : s[..max];
    private static JsonElement Child(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v : default;
    private static IEnumerable<JsonElement> Each(JsonElement e) => e.ValueKind == JsonValueKind.Array ? e.EnumerateArray() : [];
}
