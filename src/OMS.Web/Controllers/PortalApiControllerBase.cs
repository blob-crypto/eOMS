using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.Services.Lazada;
using OMS.Web.Services.Marketplace;
using OMS.Web.Services.Shopee;
using OMS.Web.Services.Shopify;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>The shared part of the API test pages (API group): a read-only test bench for one portal's API for one of the current company's web stores of that portal.
/// Each portal's controller says which tests make which calls (<see cref="Plan"/>); this class checks the form, runs the calls, pages them and shows what was sent
/// (no credentials) and the portal's whole answer, token values masked. The pages are never cached (answers hold customer data); only GET-like reads are made and
/// nothing is saved in OMS except the usual tblAPILog row per call.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class PortalApiControllerBase(AppDbContext db, CurrentUserContext cu) : OmsController
{
    private const int MaxPages = 10;

    protected abstract string PortalName { get; }
    protected abstract string Portal { get; }                 // WebStorePortals value
    protected abstract string RunUrl { get; }
    protected abstract void Configure(PortalApiViewModel vm);
    protected abstract Task OpenAsync(string webStoreId, string userId);
    /// <summary>The calls of the chosen test; form mistakes go to <c>vm.Errors</c>.</summary>
    protected abstract List<ApiStep> Plan(PortalApiViewModel vm);

    /// <summary>What a call answered. <c>Params</c> are shown on the page, so they must not hold credentials.</summary>
    protected sealed record ApiAnswer(Dictionary<string, string> Params, string Body, string Code, string Message);
    /// <summary>One call of a test. <c>Run</c> takes the page cursor (an offset as text, or the portal's cursor/token; "" = first page); <c>Next</c> (null = not paged)
    /// takes the answer and the cursor used and returns the next cursor, or null when there are no more pages.</summary>
    protected sealed record ApiStep(string Title, string Method, string Path, Func<string, Task<ApiAnswer>> Run, Func<string, string, string?>? Next = null);

    [HttpGet("")]
    public async Task<IActionResult> Index() => View("~/Views/PortalApi/Index.cshtml", await NewAsync(new PortalApiViewModel()));

    [HttpPost("Run")]
    public async Task<IActionResult> Run(PortalApiViewModel input)
    {
        var vm = await NewAsync(input);
        vm.Ran = true;
        const string page = "~/Views/PortalApi/Index.cshtml";
        if (!vm.WebStores.Contains(vm.WebStoreId ?? "")) { vm.Errors.Add($"Choose one of the company's {PortalName} web stores."); return View(page, vm); }
        vm.Limit = Math.Clamp(vm.Limit, 1, vm.Test == "items" ? vm.MaxItemsLimit : vm.MaxOrdersLimit);
        if (vm.Offset < 0) vm.Offset = 0;

        var plan = Plan(vm);
        if (vm.Errors.Count > 0) return View(page, vm);
        try
        {
            await OpenAsync(vm.WebStoreId!, cu.User?.Id ?? "");
            foreach (var step in plan)
            {
                var cursor = step.Next == null ? "" : vm.CursorPaging ? (vm.Cursor ?? "").Trim() : vm.Offset.ToString(CultureInfo.InvariantCulture);
                for (var n = 1; n <= (step.Next != null && vm.AllPages ? MaxPages : 1); n++)
                {
                    var sw = Stopwatch.StartNew();
                    var a = await step.Run(cursor);
                    sw.Stop();
                    var title = step.Next != null && vm.AllPages ? $"{step.Title} (page {n})" : step.Title;
                    vm.Results.Add(new PortalApiResult(title, step.Method, step.Path, a.Params, a.Code, a.Message, a.Body, sw.ElapsedMilliseconds));
                    if (a.Code != "0" || step.Next == null) break;
                    var next = step.Next(a.Body, cursor);
                    if (next == null) break;
                    cursor = next;
                }
            }
        }
        catch (Exception ex) when (ex is LazadaException or ShopeeException or ShopifyException or MarketplaceException) { vm.Errors.Add(ex.Message); }
        return View(page, vm);
    }

    private async Task<PortalApiViewModel> NewAsync(PortalApiViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        var cid = vm.Company.CompanyId;
        vm.PortalName = PortalName;
        vm.RunUrl = RunUrl;
        Configure(vm);
        vm.WebStores = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid && w.Portal == Portal).OrderBy(w => w.WebStoreId).Select(w => w.WebStoreId).ToListAsync();
        vm.Results = []; vm.Errors = [];
        vm.WebStoreId ??= vm.WebStores.FirstOrDefault();
        if (string.IsNullOrEmpty(vm.Status)) vm.Status = vm.OrderStatuses.FirstOrDefault();
        if (string.IsNullOrEmpty(vm.Status2)) vm.Status2 = vm.Status2Options.FirstOrDefault();
        if (string.IsNullOrEmpty(vm.Status3)) vm.Status3 = vm.Status3Options.FirstOrDefault();
        if (string.IsNullOrEmpty(vm.ItemFilter)) vm.ItemFilter = vm.ItemStatuses.FirstOrDefault();
        return vm;
    }

    // ---- helpers for the portals' plans

    protected static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>A date typed on the form as a local date-time (start of that day), or null when blank or not a date.</summary>
    protected static DateTimeOffset? LocalDate(string? text) =>
        DateTime.TryParse(text, Inv, DateTimeStyles.None, out var d) ? new DateTimeOffset(DateTime.SpecifyKind(d.Date, DateTimeKind.Unspecified), TimeZoneInfo.Local.GetUtcOffset(d.Date)) : null;

    /// <summary>Checks a typed date (blank is fine); adds an error and returns false when it is not a date.</summary>
    protected static bool DateOk(PortalApiViewModel vm, string? text, string label)
    {
        if (string.IsNullOrWhiteSpace(text) || LocalDate(text) != null) return true;
        vm.Errors.Add($"{label} is not a valid date.");
        return false;
    }

    /// <summary>The element at a path of property names in an answer (default if missing or the body is not JSON).</summary>
    protected static JsonElement At(string body, params string[] path)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var e = doc.RootElement;
            foreach (var p in path) { if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(p, out e)) return default; }
            return e.Clone();
        }
        catch (JsonException) { return default; }
    }

    /// <summary>Offset paging: another page exists when the answer's list at <paramref name="path"/> is a full page.</summary>
    protected static string? NextOffset(string body, string cursor, int limit, params string[] path)
    {
        var list = At(body, path);
        return list.ValueKind == JsonValueKind.Array && list.GetArrayLength() >= limit && int.TryParse(cursor, out var o) ? (o + limit).ToString(Inv) : null;
    }

    protected static string Text(JsonElement e) => e.ValueKind switch { JsonValueKind.String => e.GetString() ?? "", JsonValueKind.Undefined => "", JsonValueKind.Null => "", _ => e.GetRawText() };
}
