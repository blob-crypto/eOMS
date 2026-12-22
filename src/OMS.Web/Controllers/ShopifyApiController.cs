using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.Services.Shopify;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>API → Shopify (module SFY001): the test bench (<see cref="PortalApiControllerBase"/>) for the Shopify Admin GraphQL API. Tests: orders filtered by
/// status, fulfilment and payment status, one order (by number or GraphQL id), products and one product (by id, or by SKU through its variants). Read queries only.</summary>
[Route("Api/Shopify"), Authorize(Policy = "ShopifyApi")]
public class ShopifyApiController(AppDbContext db, CurrentUserContext cu, ShopifyClient shopify) : PortalApiControllerBase(db, cu)
{
    protected override string PortalName => "Shopify";
    protected override string Portal => WebStorePortals.Shopify;
    protected override string RunUrl => "/Api/Shopify/Run";

    private const string OrderFields = """
        id name createdAt cancelledAt displayFinancialStatus displayFulfillmentStatus email phone note
        totalPriceSet { shopMoney { amount currencyCode } }
        shippingAddress { name address1 address2 city province zip country phone }
        lineItems(first: 50) { nodes { id sku title quantity currentQuantity discountedUnitPriceSet { shopMoney { amount } } } }
        """;
    private const string ProductFields = """
        id title handle status vendor productType totalInventory createdAt
        variants(first: 50) { nodes { id sku title barcode price inventoryQuantity } }
        """;

    protected override void Configure(PortalApiViewModel vm)
    {
        vm.OrderStatuses = ["open", "closed", "cancelled", "any"];
        vm.OrderStatusLabel = "Order status";
        vm.Status2Label = "Fulfilment status"; vm.Status2Options = ["unfulfilled", "any", "partial", "fulfilled", "scheduled", "on_hold"];
        vm.Status3Label = "Payment status"; vm.Status3Options = ["paid", "any", "pending", "authorized", "partially_paid", "partially_refunded", "refunded", "voided", "unpaid"];
        vm.ItemStatuses = ["any", "active", "draft", "archived"];
        vm.ItemStatusLabel = "Product status";
        vm.CursorPaging = true;
        vm.OrderIdLabel = "Order number or ID";
        vm.ItemIdLabel = "Product ID";
        vm.MaxOrdersLimit = 100; vm.MaxItemsLimit = 100;
        vm.OrderNote = "Order number is the number in the shop, e.g. 1001 or #1001; a long number is taken as the order ID. A search word filters products by title, SKU or vendor.";
    }

    protected override Task OpenAsync(string webStoreId, string userId) => shopify.OpenAsync(webStoreId, userId);

    private Func<string, Task<ApiAnswer>> Query(string query, Func<string, Dictionary<string, object?>> variables) => async cursor =>
    {
        var v = variables(cursor);
        var (body, code, message) = await shopify.CallAsync(query, v);
        var shown = new Dictionary<string, string> { ["variables"] = JsonSerializer.Serialize(v), ["query"] = query.Trim() };
        return new ApiAnswer(shown, body, code, message);
    };

    private static string? NextCursor(string body, params string[] path)
    {
        var page = At(body, [.. path, "pageInfo"]);
        return page.ValueKind == JsonValueKind.Object && page.TryGetProperty("hasNextPage", out var h) && h.ValueKind == JsonValueKind.True && Text(page.TryGetProperty("endCursor", out var c) ? c : default) is { Length: > 0 } s ? s : null;
    }

    private static string Gid(string kind, string id) => id.StartsWith("gid://", StringComparison.Ordinal) ? id : $"gid://shopify/{kind}/{id}";

    protected override List<ApiStep> Plan(PortalApiViewModel vm)
    {
        var steps = new List<ApiStep>();
        switch (vm.Test)
        {
            case "orders":
                if (!vm.OrderStatuses.Contains(vm.Status ?? "")) { vm.Errors.Add("Choose a status."); break; }
                if (!DateOk(vm, vm.CreatedAfter, "Created after") | !DateOk(vm, vm.CreatedBefore, "Created before")) break;
                var terms = new List<string> { $"status:{vm.Status}" };
                if (vm.Status2 is { Length: > 0 } && vm.Status2 != "any") terms.Add($"fulfillment_status:{vm.Status2}");
                if (vm.Status3 is { Length: > 0 } && vm.Status3 != "any") terms.Add($"financial_status:{vm.Status3}");
                if (LocalDate(vm.CreatedAfter) is { } a) terms.Add($"created_at:>={a:yyyy-MM-dd}");
                if (LocalDate(vm.CreatedBefore) is { } b) terms.Add($"created_at:<={b:yyyy-MM-dd}");
                var q = string.Join(" ", terms);
                var oq = $"query($q: String!, $first: Int!, $after: String) {{ orders(first: $first, after: $after, query: $q, sortKey: CREATED_AT, reverse: true) {{ pageInfo {{ hasNextPage endCursor }} nodes {{ {OrderFields} }} }} }}";
                steps.Add(new ApiStep($"Orders ({q})", "POST", "/graphql.json", Query(oq, c => new() { ["q"] = q, ["first"] = vm.Limit, ["after"] = c == "" ? null : c }), (body, _) => NextCursor(body, "data", "orders")));
                break;
            case "order":
                var id = (vm.OrderId ?? "").Trim().TrimStart('#');
                if (id == "" || (!id.StartsWith("gid://") && !id.All(char.IsDigit))) { vm.Errors.Add("Enter the order number or ID (digits only)."); break; }
                if (id.StartsWith("gid://") || id.Length >= 10)
                {
                    var gid = Gid("Order", id);
                    steps.Add(new ApiStep($"Order {id}", "POST", "/graphql.json", Query($"query($id: ID!) {{ order(id: $id) {{ {OrderFields} }} }}", _ => new() { ["id"] = gid })));
                }
                else
                {
                    var nq = $"query($q: String!) {{ orders(first: 5, query: $q) {{ nodes {{ {OrderFields} }} }} }}";
                    steps.Add(new ApiStep($"Order #{id}", "POST", "/graphql.json", Query(nq, _ => new() { ["q"] = $"name:#{id}" })));
                }
                break;
            case "items":
                if (!vm.ItemStatuses.Contains(vm.ItemFilter ?? "")) { vm.Errors.Add("Choose a product status."); break; }
                var pterms = new List<string>();
                if (vm.ItemFilter != "any") pterms.Add($"status:{vm.ItemFilter}");
                if (!string.IsNullOrWhiteSpace(vm.Search)) pterms.Add(vm.Search.Trim());
                var pq = string.Join(" ", pterms);
                var pgq = $"query($q: String, $first: Int!, $after: String) {{ products(first: $first, after: $after, query: $q) {{ pageInfo {{ hasNextPage endCursor }} nodes {{ {ProductFields} }} }} }}";
                steps.Add(new ApiStep($"Products ({(pq == "" ? "all" : pq)})", "POST", "/graphql.json", Query(pgq, c => new() { ["q"] = pq == "" ? null : pq, ["first"] = Math.Min(vm.Limit, 100), ["after"] = c == "" ? null : c }), (body, _) => NextCursor(body, "data", "products")));
                break;
            case "item":
                var pid = (vm.ItemId ?? "").Trim();
                var sku = (vm.SellerSku ?? "").Trim();
                if ((pid == "") == (sku == "")) { vm.Errors.Add("Enter either the product ID or the SKU."); break; }
                if (pid != "")
                {
                    if (!pid.StartsWith("gid://") && !pid.All(char.IsDigit)) { vm.Errors.Add("The product ID is digits only."); break; }
                    var gid = Gid("Product", pid);
                    steps.Add(new ApiStep($"Product {pid}", "POST", "/graphql.json", Query($"query($id: ID!) {{ product(id: $id) {{ {ProductFields} }} }}", _ => new() { ["id"] = gid })));
                }
                else
                {
                    var vq = "query($q: String!) { productVariants(first: 10, query: $q) { nodes { id sku title barcode price inventoryQuantity product { id title status vendor } } } }";
                    steps.Add(new ApiStep($"Variants with SKU {sku}", "POST", "/graphql.json", Query(vq, _ => new() { ["q"] = $"sku:{sku}" })));
                }
                break;
            default: vm.Errors.Add("Choose a test."); break;
        }
        return steps;
    }
}
