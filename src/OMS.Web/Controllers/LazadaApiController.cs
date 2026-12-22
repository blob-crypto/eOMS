using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.Services.Lazada;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>API → Lazada (module LZA001): the test bench (<see cref="PortalApiControllerBase"/>) for the Lazada Open Platform. Tests: orders with a status
/// (/orders/get), one order and its items (/order/get, /order/items/get), all products (/products/get) and one product (/product/item/get).</summary>
[Route("Api/Lazada"), Authorize(Policy = "LazadaApi")]
public class LazadaApiController(AppDbContext db, CurrentUserContext cu, LazadaClient lazada) : PortalApiControllerBase(db, cu)
{
    protected override string PortalName => "Lazada";
    protected override string Portal => WebStorePortals.Lazada;
    protected override string RunUrl => "/Api/Lazada/Run";

    protected override void Configure(PortalApiViewModel vm)
    {
        vm.OrderStatuses = ["unpaid", "pending", "packed", "repacked", "ready_to_ship", "ready_to_ship_pending", "shipped", "delivered", "failed", "canceled", "returned", "shipped_back", "shipped_back_success", "shipped_back_failed", "topack", "toship", "shipping", "lost_by_3pl", "damaged_by_3pl"];
        vm.Status ??= "pending";
        vm.ItemStatuses = ["all", "live", "inactive", "deleted", "image-missing", "pending", "rejected", "sold-out"];
        vm.OrderIdLabel = "Lazada order ID";
        vm.MaxItemsLimit = 50;
    }

    protected override Task OpenAsync(string webStoreId, string userId) => lazada.OpenAsync(webStoreId, userId);

    private Func<string, Task<ApiAnswer>> Get(string path, Dictionary<string, string> fixedParams, string orderId = "", bool offset = false, int limit = 0) => async cursor =>
    {
        var p = new Dictionary<string, string>(fixedParams);
        if (offset) { p["offset"] = cursor == "" ? "0" : cursor; p["limit"] = limit.ToString(Inv); }
        var (body, code, message) = await lazada.CallAsync(path, p, orderId);
        return new ApiAnswer(p, body, code, message);
    };

    protected override List<ApiStep> Plan(PortalApiViewModel vm)
    {
        var steps = new List<ApiStep>();
        switch (vm.Test)
        {
            case "orders":
                if (!vm.OrderStatuses.Contains(vm.Status ?? "")) { vm.Errors.Add("Choose a status."); break; }
                if (!DateOk(vm, vm.CreatedAfter, "Created after") | !DateOk(vm, vm.CreatedBefore, "Created before")) break;
                var fmt = "yyyy-MM-dd'T'HH:mm:sszzz";
                var p = new Dictionary<string, string>
                {
                    ["status"] = vm.Status!, ["sort_by"] = "created_at", ["sort_direction"] = "DESC",
                    ["created_after"] = (LocalDate(vm.CreatedAfter) ?? DateTimeOffset.Now.AddDays(-14)).ToString(fmt, Inv)
                };
                if (LocalDate(vm.CreatedBefore) is { } before) p["created_before"] = before.ToString(fmt, Inv);
                steps.Add(new ApiStep($"Orders with status {vm.Status}", "GET", "/orders/get", Get("/orders/get", p, offset: true, limit: vm.Limit), (b, c) => NextOffset(b, c, vm.Limit, "data", "orders")));
                break;
            case "order":
                var id = (vm.OrderId ?? "").Trim();
                if (id == "" || !id.All(char.IsDigit)) { vm.Errors.Add("Enter the Lazada order ID (digits only)."); break; }
                steps.Add(new ApiStep($"Order {id}", "GET", "/order/get", Get("/order/get", new() { ["order_id"] = id }, id)));
                steps.Add(new ApiStep($"Items of order {id}", "GET", "/order/items/get", Get("/order/items/get", new() { ["order_id"] = id }, id)));
                break;
            case "items":
                if (!vm.ItemStatuses.Contains(vm.ItemFilter ?? "")) { vm.Errors.Add("Choose a product filter."); break; }
                var ip = new Dictionary<string, string> { ["filter"] = vm.ItemFilter! };
                if (!string.IsNullOrWhiteSpace(vm.Search)) ip["search"] = vm.Search.Trim();
                steps.Add(new ApiStep($"Items ({vm.ItemFilter})", "GET", "/products/get", Get("/products/get", ip, offset: true, limit: vm.Limit), (b, c) => NextOffset(b, c, vm.Limit, "data", "products")));
                break;
            case "item":
                var itemId = (vm.ItemId ?? "").Trim();
                var sku = (vm.SellerSku ?? "").Trim();
                if ((itemId == "") == (sku == "")) { vm.Errors.Add("Enter either the item ID or the seller SKU."); break; }
                steps.Add(new ApiStep($"Item {(itemId != "" ? itemId : sku)}", "GET", "/product/item/get", Get("/product/item/get", itemId != "" ? new() { ["item_id"] = itemId } : new() { ["seller_sku"] = sku })));
                break;
            default: vm.Errors.Add("Choose a test."); break;
        }
        return steps;
    }
}
