using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.Services.Marketplace;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>API → Zalora (module ZLA001): the test bench (<see cref="PortalApiControllerBase"/>) for the Zalora Seller Center API. Tests: orders of a section
/// (/v2/orders?section=...), one order (/v2/orders/{id}), products (/v2/products) and one product (/v2/products/{id}). The section is typed or picked from the
/// usual ones, so any section the API knows can be tried. The product endpoints have not been tried against a live shop yet.</summary>
[Route("Api/Zalora"), Authorize(Policy = "ZaloraApi")]
public class ZaloraApiController(AppDbContext db, CurrentUserContext cu, ZaloraImport zalora) : PortalApiControllerBase(db, cu)
{
    protected override string PortalName => "Zalora";
    protected override string Portal => WebStorePortals.Zalora;
    protected override string RunUrl => "/Api/Zalora/Run";

    protected override void Configure(PortalApiViewModel vm)
    {
        vm.OrderStatuses = ["status_pending", "status_ready_to_ship", "status_shipped", "status_delivered", "status_canceled", "status_returned", "status_failed"];
        vm.OrderStatusLabel = "Section";
        vm.StatusFreeText = true;
        vm.HasItemSearch = false;
        vm.SkuAllowed = false;
        vm.CursorPaging = false;
        vm.OrderIdLabel = "Zalora order ID";
        vm.ItemIdLabel = "Product ID";
        vm.MaxOrdersLimit = 100; vm.MaxItemsLimit = 100;
    }

    protected override Task OpenAsync(string webStoreId, string userId) => zalora.OpenForTestAsync(webStoreId, userId);

    private Func<string, Task<ApiAnswer>> Get(string path, Dictionary<string, string> p, bool paged = false, int limit = 0) => async cursor =>
    {
        var q = new Dictionary<string, string>(p);
        if (paged) { q["limit"] = limit.ToString(Inv); q["offset"] = cursor == "" ? "0" : cursor; }
        var pathAndQuery = path + (q.Count > 0 ? "?" + string.Join("&", q.Select(x => $"{Uri.EscapeDataString(x.Key)}={Uri.EscapeDataString(x.Value)}")) : "");
        var (body, code, message) = await zalora.CallAsync(pathAndQuery);
        return new ApiAnswer(q, body, code, message);
    };

    private static string? Next(string body, string cursor, int limit) =>
        Text(At(body, "pagination", "hasNext")) == "true" && int.TryParse(cursor, out var o) ? (o + limit).ToString(Inv) : null;

    protected override List<ApiStep> Plan(PortalApiViewModel vm)
    {
        var steps = new List<ApiStep>();
        switch (vm.Test)
        {
            case "orders":
                var section = (vm.Status ?? "").Trim();
                if (section == "" || section.Any(ch => !(char.IsLetterOrDigit(ch) || ch is '_' or '-'))) { vm.Errors.Add("Enter a section such as status_pending."); break; }
                if (!DateOk(vm, vm.CreatedAfter, "Created after") | !DateOk(vm, vm.CreatedBefore, "Created before")) break;
                var p = new Dictionary<string, string> { ["section"] = section, ["sort"] = "createdAt", ["sortDir"] = "desc",
                    ["dateStart"] = (LocalDate(vm.CreatedAfter) ?? DateTimeOffset.Now.AddDays(-14)).ToString("yyyy-MM-dd", Inv) };
                if (LocalDate(vm.CreatedBefore) is { } before) p["dateEnd"] = before.ToString("yyyy-MM-dd", Inv);
                steps.Add(new ApiStep($"Orders in {section}", "GET", "/v2/orders", Get("/v2/orders", p, true, vm.Limit), (b, c) => Next(b, c, vm.Limit)));
                break;
            case "order":
                var id = (vm.OrderId ?? "").Trim();
                if (id == "" || id.Any(ch => !(char.IsLetterOrDigit(ch) || ch is '_' or '-'))) { vm.Errors.Add("Enter the Zalora order ID."); break; }
                steps.Add(new ApiStep($"Order {id}", "GET", "/v2/orders/" + id, Get("/v2/orders/" + id, new())));
                break;
            case "items":
                steps.Add(new ApiStep("Products", "GET", "/v2/products", Get("/v2/products", new(), true, vm.Limit), (b, c) => Next(b, c, vm.Limit)));
                break;
            case "item":
                var pid = (vm.ItemId ?? "").Trim();
                if (pid == "" || pid.Any(ch => !(char.IsLetterOrDigit(ch) || ch is '_' or '-'))) { vm.Errors.Add("Enter the product ID."); break; }
                steps.Add(new ApiStep($"Product {pid}", "GET", "/v2/products/" + pid, Get("/v2/products/" + pid, new())));
                break;
            default: vm.Errors.Add("Choose a test."); break;
        }
        return steps;
    }
}
