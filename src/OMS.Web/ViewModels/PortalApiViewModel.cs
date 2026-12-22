namespace OMS.Web.ViewModels;

/// <summary>One call made by a portal API test page: what was sent (never credentials) and what the portal answered.</summary>
public sealed record PortalApiResult(string Title, string Method, string Path, IReadOnlyDictionary<string, string> Parameters, string Code, string Message, string Body, long Milliseconds)
{
    public bool Ok => Code == "0";
}

/// <summary>Form and results of an API test page (API → Lazada, Shopee, Shopify, Zalora, TikTok). The portal-specific lists and labels are filled in by its controller.</summary>
public class PortalApiViewModel
{
    // ---- set by the controller, never posted
    public Models.Company Company { get; set; } = null!;
    public string PortalName { get; set; } = "";
    public string RunUrl { get; set; } = "";
    public List<string> WebStores { get; set; } = [];
    public string[] OrderStatuses { get; set; } = [];
    public string OrderStatusLabel { get; set; } = "Status";
    public bool StatusFreeText { get; set; }                  // the status may be typed (the list only suggests)
    public string? Status2Label { get; set; }
    public string[] Status2Options { get; set; } = [];
    public string? Status3Label { get; set; }
    public string[] Status3Options { get; set; } = [];
    public string[] ItemStatuses { get; set; } = [];
    public string ItemStatusLabel { get; set; } = "Filter";
    public bool CursorPaging { get; set; }                    // pages follow a cursor/token, not an offset
    public bool HasItemSearch { get; set; } = true;
    public bool SkuAllowed { get; set; } = true;
    public string OrderIdLabel { get; set; } = "Order ID";
    public string ItemIdLabel { get; set; } = "Item ID";
    public int MaxOrdersLimit { get; set; } = 100;
    public int MaxItemsLimit { get; set; } = 50;
    public string? OrderNote { get; set; }

    // ---- posted
    public string Test { get; set; } = "orders";
    public string? WebStoreId { get; set; }
    public string? Status { get; set; }
    public string? Status2 { get; set; }
    public string? Status3 { get; set; }
    public string? CreatedAfter { get; set; }
    public string? CreatedBefore { get; set; }
    public int Limit { get; set; } = 20;
    public int Offset { get; set; }
    public string? Cursor { get; set; }
    public bool AllPages { get; set; }
    public string? OrderId { get; set; }
    public string? ItemFilter { get; set; }
    public string? Search { get; set; }
    public string? ItemId { get; set; }
    public string? SellerSku { get; set; }

    // ---- results
    public List<PortalApiResult> Results { get; set; } = [];
    public List<string> Errors { get; set; } = [];
    public bool Ran { get; set; }
}
