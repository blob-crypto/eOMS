using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.Services.Marketplace;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>API → TikTok (module TTK001): the test bench (<see cref="PortalApiControllerBase"/>) for the TikTok Shop Open API. Tests: orders with a status
/// (POST /order/202309/orders/search), one order (GET /order/202309/orders?ids=), products (POST /product/202309/products/search) and one product
/// (GET /product/202309/products/{id}). The product calls have not been tried against a live shop yet.</summary>
[Route("Api/TikTok"), Authorize(Policy = "TikTokApi")]
public class TikTokApiController(AppDbContext db, CurrentUserContext cu, TikTokImport tiktok) : PortalApiControllerBase(db, cu)
{
    protected override string PortalName => "TikTok";
    protected override string Portal => WebStorePortals.TikTok;
    protected override string RunUrl => "/Api/TikTok/Run";

    protected override void Configure(PortalApiViewModel vm)
    {
        vm.OrderStatuses = ["AWAITING_SHIPMENT", "UNPAID", "ON_HOLD", "PARTIALLY_SHIPPING", "AWAITING_COLLECTION", "IN_TRANSIT", "DELIVERED", "COMPLETED", "CANCELLED"];
        vm.ItemStatuses = ["ALL", "ACTIVATE", "DRAFT", "PENDING", "FAILED", "SELLER_DEACTIVATED", "PLATFORM_DEACTIVATED", "FREEZE", "DELETED"];
        vm.ItemStatusLabel = "Product status";
        vm.CursorPaging = true;
        vm.HasItemSearch = false;
        vm.SkuAllowed = false;
        vm.OrderIdLabel = "TikTok order ID";
        vm.ItemIdLabel = "Product ID";
        vm.MaxOrdersLimit = 100; vm.MaxItemsLimit = 100;
    }

    protected override Task OpenAsync(string webStoreId, string userId) => tiktok.OpenForTestAsync(webStoreId, userId);

    private Func<string, Task<ApiAnswer>> Call(HttpMethod method, string path, Dictionary<string, string> query, string body = "", bool paged = false) => async cursor =>
    {
        var q = new Dictionary<string, string>(query);
        if (paged && cursor != "") q["page_token"] = cursor;
        var (text, code, message) = await tiktok.CallAsync(method, path, q, body);
        var shown = new Dictionary<string, string>(q);
        if (body != "") shown["body"] = body;
        return new ApiAnswer(shown, text, code, message);
    };

    private static string? NextToken(string body, string cursor)
    {
        var next = Text(At(body, "data", "next_page_token"));
        return next != "" && next != cursor ? next : null;
    }

    protected override List<ApiStep> Plan(PortalApiViewModel vm)
    {
        var steps = new List<ApiStep>();
        switch (vm.Test)
        {
            case "orders":
                if (!vm.OrderStatuses.Contains(vm.Status ?? "")) { vm.Errors.Add("Choose a status."); break; }
                if (!DateOk(vm, vm.CreatedAfter, "Created after") | !DateOk(vm, vm.CreatedBefore, "Created before")) break;
                var filter = new Dictionary<string, object> { ["order_status"] = vm.Status!, ["create_time_ge"] = (LocalDate(vm.CreatedAfter) ?? DateTimeOffset.Now.AddDays(-14)).ToUnixTimeSeconds() };
                if (LocalDate(vm.CreatedBefore) is { } before) filter["create_time_lt"] = before.AddDays(1).ToUnixTimeSeconds();
                steps.Add(new ApiStep($"Orders with status {vm.Status}", "POST", "/order/202309/orders/search",
                    Call(HttpMethod.Post, "/order/202309/orders/search", new() { ["page_size"] = vm.Limit.ToString(Inv), ["sort_field"] = "create_time", ["sort_order"] = "DESC" }, JsonSerializer.Serialize(filter), true), NextToken));
                break;
            case "order":
                var id = (vm.OrderId ?? "").Trim();
                if (id == "" || !id.All(char.IsDigit)) { vm.Errors.Add("Enter the TikTok order ID (digits only)."); break; }
                steps.Add(new ApiStep($"Order {id}", "GET", "/order/202309/orders", Call(HttpMethod.Get, "/order/202309/orders", new() { ["ids"] = id })));
                break;
            case "items":
                if (!vm.ItemStatuses.Contains(vm.ItemFilter ?? "")) { vm.Errors.Add("Choose a product status."); break; }
                var body = vm.ItemFilter == "ALL" ? "{}" : JsonSerializer.Serialize(new { status = vm.ItemFilter });
                steps.Add(new ApiStep($"Products ({vm.ItemFilter})", "POST", "/product/202309/products/search",
                    Call(HttpMethod.Post, "/product/202309/products/search", new() { ["page_size"] = Math.Min(vm.Limit, 100).ToString(Inv) }, body, true), NextToken));
                break;
            case "item":
                var pid = (vm.ItemId ?? "").Trim();
                if (pid == "" || !pid.All(char.IsDigit)) { vm.Errors.Add("Enter the TikTok product ID (digits only)."); break; }
                steps.Add(new ApiStep($"Product {pid}", "GET", "/product/202309/products/" + pid, Call(HttpMethod.Get, "/product/202309/products/" + pid, new())));
                break;
            default: vm.Errors.Add("Choose a test."); break;
        }
        return steps;
    }
}
