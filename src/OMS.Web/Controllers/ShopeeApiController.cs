using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.Services.Shopee;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>API → Shopee (module SPA001): the test bench (<see cref="PortalApiControllerBase"/>) for the Shopee Open Platform v2. Tests: orders with a status
/// (order/get_order_list, at most 15 days apart), one order (order/get_order_detail), all products (product/get_item_list) and one product
/// (product/get_item_base_info and product/get_model_list).</summary>
[Route("Api/Shopee"), Authorize(Policy = "ShopeeApi")]
public class ShopeeApiController(AppDbContext db, CurrentUserContext cu, ShopeeClient shopee) : PortalApiControllerBase(db, cu)
{
    protected override string PortalName => "Shopee";
    protected override string Portal => WebStorePortals.Shopee;
    protected override string RunUrl => "/Api/Shopee/Run";

    protected override void Configure(PortalApiViewModel vm)
    {
        vm.OrderStatuses = ["READY_TO_SHIP", "UNPAID", "PROCESSED", "SHIPPED", "COMPLETED", "IN_CANCEL", "CANCELLED", "INVOICE_PENDING"];
        vm.ItemStatuses = ["NORMAL", "BANNED", "UNLIST", "REVIEWING", "SELLER_DELETE", "SHOPEE_DELETE"];
        vm.ItemStatusLabel = "Item status";
        vm.CursorPaging = true;
        vm.HasItemSearch = false;
        vm.SkuAllowed = false;
        vm.OrderIdLabel = "Shopee order number (order_sn)";
        vm.MaxOrdersLimit = 100; vm.MaxItemsLimit = 100;
        vm.OrderNote = "Shopee lists orders for at most 15 days at a time (created after to created before; default: the last 14 days).";
    }

    protected override Task OpenAsync(string webStoreId, string userId) => shopee.OpenAsync(webStoreId, userId);

    private Func<string, Task<ApiAnswer>> Get(string path, Dictionary<string, string> p, string orderId = "", Action<Dictionary<string, string>, string>? withCursor = null) => async cursor =>
    {
        var q = new Dictionary<string, string>(p);
        withCursor?.Invoke(q, cursor);
        var (body, code, message) = await shopee.CallAsync(path, q, orderId);
        return new ApiAnswer(q, body, code, message);
    };

    protected override List<ApiStep> Plan(PortalApiViewModel vm)
    {
        var steps = new List<ApiStep>();
        switch (vm.Test)
        {
            case "orders":
                if (!vm.OrderStatuses.Contains(vm.Status ?? "")) { vm.Errors.Add("Choose a status."); break; }
                if (!DateOk(vm, vm.CreatedAfter, "Created after") | !DateOk(vm, vm.CreatedBefore, "Created before")) break;
                var from = LocalDate(vm.CreatedAfter) ?? DateTimeOffset.Now.AddDays(-14);
                var to = LocalDate(vm.CreatedBefore)?.AddDays(1) ?? DateTimeOffset.Now;   // a "before" day is included whole
                if (to <= from) { vm.Errors.Add("Created before must be after created after."); break; }
                if ((to - from).TotalDays > 15) { vm.Errors.Add("Shopee lists at most 15 days at a time."); break; }
                var p = new Dictionary<string, string>
                {
                    ["time_range_field"] = "create_time", ["time_from"] = from.ToUnixTimeSeconds().ToString(Inv), ["time_to"] = to.ToUnixTimeSeconds().ToString(Inv),
                    ["page_size"] = vm.Limit.ToString(Inv), ["order_status"] = vm.Status!
                };
                steps.Add(new ApiStep($"Orders with status {vm.Status}", "GET", "/api/v2/order/get_order_list", Get("/api/v2/order/get_order_list", p, withCursor: (q, c) => { if (c != "") q["cursor"] = c; }),
                    (b, _) => At(b, "response", "more").ValueKind == System.Text.Json.JsonValueKind.True && Text(At(b, "response", "next_cursor")) is { Length: > 0 } nc ? nc : null));
                break;
            case "order":
                var sn = (vm.OrderId ?? "").Trim();
                if (sn == "") { vm.Errors.Add("Enter the Shopee order number."); break; }
                steps.Add(new ApiStep($"Order {sn}", "GET", "/api/v2/order/get_order_detail", Get("/api/v2/order/get_order_detail", new()
                {
                    ["order_sn_list"] = sn,
                    ["response_optional_fields"] = "buyer_user_id,buyer_username,recipient_address,item_list,note,shipping_carrier,checkout_shipping_carrier,create_time,order_status,package_list,ship_by_date,fulfillment_flag,total_amount,payment_method"
                }, sn)));
                break;
            case "items":
                if (!vm.ItemStatuses.Contains(vm.ItemFilter ?? "")) { vm.Errors.Add("Choose an item status."); break; }
                var ip = new Dictionary<string, string> { ["page_size"] = vm.Limit.ToString(Inv), ["item_status"] = vm.ItemFilter! };
                steps.Add(new ApiStep($"Items ({vm.ItemFilter})", "GET", "/api/v2/product/get_item_list", Get("/api/v2/product/get_item_list", ip, withCursor: (q, c) => q["offset"] = c == "" ? "0" : c),
                    (b, _) => At(b, "response", "has_next_page").ValueKind == System.Text.Json.JsonValueKind.True && Text(At(b, "response", "next_offset")) is { Length: > 0 } no ? no : null));
                break;
            case "item":
                var id = (vm.ItemId ?? "").Trim();
                if (id == "" || !id.All(char.IsDigit)) { vm.Errors.Add("Enter the Shopee item ID (digits only)."); break; }
                steps.Add(new ApiStep($"Item {id}", "GET", "/api/v2/product/get_item_base_info", Get("/api/v2/product/get_item_base_info", new() { ["item_id_list"] = id })));
                steps.Add(new ApiStep($"Variations of item {id}", "GET", "/api/v2/product/get_model_list", Get("/api/v2/product/get_model_list", new() { ["item_id"] = id })));
                break;
            default: vm.Errors.Add("Choose a test."); break;
        }
        return steps;
    }
}
