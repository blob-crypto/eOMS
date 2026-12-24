using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

// Sales orders, draft sales orders and SO Overview.
// Properties marked [BindNever, ValidateNever] are filled by the controller only; the rest are what the forms post.

public class SalesOrderIndexViewModel
{
    public Company Company { get; set; } = null!;
    public List<SalesOrderList.Row> Items { get; set; } = new();
    public List<CompanyWebStore> WebStoreOptions { get; set; } = new();
    public string? Q { get; set; }
    public string? WebStore { get; set; }
    public SortState Sort { get; set; } = SalesOrderList.Sort(null, null);
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
    /// <summary>Shown as SO Admin: the same list with Undo on COMPLETED orders.</summary>
    public bool IsAdmin { get; set; }
}

public class SOOverviewViewModel
{
    /// <summary>A part of <c>Message</c> to show in bold (the orders created by a marketplace import).</summary>
    public string? MessageBold { get; set; }
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public const string Release = "Release", ReleasePrimaryBin = "Release (Primary Bin)", ReleaseActiveBin = "Release (Active Bin)", ReleaseCustLotRef = "Release (Cust Lot Ref)", ReleaseDraftExpiry = "Release (Draft Expiry)", ReOpen = "Re-Open", GeneratePicklist = "Generate Picklist", ManualSo = "Manual SO (Select Carrier)", RtsPortal = "RTS (Portal)";
    /// <summary>The release actions: the same release, differing only in which bins are picked first, or (Cust Lot Ref, Draft Expiry) which stock may be taken. All need the Release right.</summary>
    public static bool IsRelease(string? action) => action is Release or ReleasePrimaryBin or ReleaseActiveBin or ReleaseCustLotRef or ReleaseDraftExpiry;
    /// <summary>Bulk actions offered for the ticked orders. Manual SO (Select Carrier) needs a carrier from the second dropdown and does nothing more yet.</summary>
    public static readonly string[] Actions = [Release, ReleasePrimaryBin, ReleaseActiveBin, ReleaseCustLotRef, ReleaseDraftExpiry, ReOpen, GeneratePicklist, ManualSo, RtsPortal];
    /// <summary>The carriers offered next to Manual SO (Select Carrier): the supported ones, as set up on Setup → Carriers.</summary>
    public static IEnumerable<string> Carriers => CarrierConfig.All.Select(c => c.Name);

    public Company Company { get; set; } = null!;
    public List<SalesOrderList.Row> Items { get; set; } = new();
    public List<CompanyWebStore> WebStoreOptions { get; set; } = new();
    public string? Q { get; set; }
    public string? WebStore { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public string[]? Errors { get; set; }
    /// <summary>Marketplace section under the grid: one tab per portal except OFFLINE, each listing the current company's web stores of that portal.</summary>
    public List<(string Portal, List<CompanyWebStore> WebStores)> PortalTabs { get; set; } = new();
    /// <summary>The tab to open (?tab=, set after an Import), else the first.</summary>
    public string? Tab { get; set; }
    /// <summary>The locations of each web store's store (LAZADA Import asks for one).</summary>
    public Dictionary<string, List<string>> WebStoreLocations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>SO Overview → Generate Picklist: the lots to pick for the ticked RELEASED orders.</summary>
public class PicklistViewModel
{
    public Company Company { get; set; } = null!;
    public Picklist List { get; set; } = null!;
}

/// <summary>Scanning a RELEASED sales order (SO Overview → Scan): every item barcode is counted in the item's base unit until each item's
/// ordered base quantity is reached, then Post issues the reserved stock and completes the order.</summary>
public class SOScanViewModel
{
    /// <summary>One row per item on the order (lines of the same item are added up).</summary>
    public record ScanItem(string ItemNo, string Name, string Barcode, string Uom, int Required);

    public Company Company { get; set; } = null!;
    public SalesHeader Order { get; set; } = null!;
    public List<ScanItem> Items { get; set; } = new();
    /// <summary>Counts posted back after a failed Post, so the user does not have to scan again.</summary>
    public Dictionary<string, int> Scanned { get; set; } = new();
    public List<string> Errors { get; set; } = new();
}

public class DraftOrderIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string DocumentNo, DateTime OrderDate, string WebStoreId, string? ExternalDocumentNo, string? CustomerName1, string Status,
        string SalesDocumentNo, DateTime DocumentDate, string CarrierName, string PackageTrackingNo, decimal Amount);

    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public List<CompanyWebStore> WebStoreOptions { get; set; } = new();
    public string? Q { get; set; }
    public string? WebStore { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class SalesOrderDetailsViewModel
{
    public Company Company { get; set; } = null!;
    public SalesHeader Order { get; set; } = null!;
    public string? Portal { get; set; }
    /// <summary>Another OPEN part of the same split order exists.</summary>
    public bool CanJoin { get; set; }
}

public class DraftOrderDetailsViewModel
{
    public Company Company { get; set; } = null!;
    public SalesHeaderDraft Order { get; set; } = null!;
    public string? Portal { get; set; }
}

/// <summary>Create/edit form shared by sales orders and draft sales orders (Shared/_OrderForm).</summary>
public class OrderEditViewModel
{
    /// <summary>"sales order" / "draft sales order".</summary>
    [BindNever, ValidateNever] public string Noun { get; set; } = "";
    /// <summary>False for drafts: they have no Ship-To columns, so the customer is always typed in.</summary>
    [BindNever, ValidateNever] public bool UsesShipTo { get; set; } = true;
    /// <summary>Where Cancel goes.</summary>
    [BindNever, ValidateNever] public string ListUrl { get; set; } = "";
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public List<CompanyWebStore> WebStoreOptions { get; set; } = new();
    [BindNever, ValidateNever] public List<Models.ShipTo> ShipToOptions { get; set; } = new();
    [BindNever, ValidateNever] public List<string> Countries { get; set; } = new();
    public record UomOption(string Uom, int Factor);
    /// <summary>A bundle number a web store's orders can name, shown to the form like an item.</summary>
    public record BundleOption(string Store, ItemOption Item);
    [BindNever, ValidateNever] public List<BundleOption> Bundles { get; set; } = new();
    /// <summary>Active items of the current company with their available quantity (for the picker).</summary>
    public record ItemOption(string Id, string Name, string Uom, decimal Price, int Available, List<UomOption> Uoms, decimal WeightKg, decimal ShipWeightKg, List<string> LotRefs, List<string> Expiries);
    /// <summary>True on draft sales orders: each line has an optional Customer lot ref dropdown.</summary>
    [BindNever, ValidateNever] public bool PickLotRef { get; set; }
    [BindNever, ValidateNever] public List<ItemOption> ItemOptions { get; set; } = new();
    [BindNever, ValidateNever] public string? DocumentNo { get; set; }
    /// <summary>The stored order (or a new one), for the fields users cannot edit.</summary>
    [BindNever, ValidateNever] public SalesHeaderBase Order { get; set; } = null!;
    /// <summary>Locations of the company's stores.</summary>
    [BindNever, ValidateNever] public List<string> LocationOptions { get; set; } = new();

    /// <summary>Sales orders only: "overview" or "admin" when the order was opened from SO Overview or SO Admin, so Save and Cancel go back there.</summary>
    public string? From { get; set; }
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    public List<LineInput> Lines { get; set; } = new();

    public class InputModel
    {
        [Display(Name = "Web Store")] public string? WebStoreId { get; set; }
        [Display(Name = "Order date")] public DateTime? OrderDate { get; set; }
        [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
        [Display(Name = "Ad hoc (enter the address manually)")] public bool IsAdHoc { get; set; }
        [Display(Name = "Ship-To")] public string? ShipToId { get; set; }
        [MaxLength(100), Display(Name = "Customer name 1")] public string? CustomerName1 { get; set; }
        [MaxLength(100), Display(Name = "Customer name 2")] public string? CustomerName2 { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [MaxLength(200), EmailAddress] public string? Email { get; set; }
        [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [MaxLength(100)] public string? Country { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        [MaxLength(50), Display(Name = "Order notes")] public string? OrderNotes { get; set; }
        [MaxLength(50), Display(Name = "Location")] public string? LocationId { get; set; }
        [MaxLength(50), Display(Name = "Carrier name")] public string? CarrierName { get; set; }
        [MaxLength(50), Display(Name = "Package tracking no")] public string? PackageTrackingNo { get; set; }
    }
    public class LineInput { public string? ItemNo { get; set; } public string? UOM { get; set; } public int? Quantity { get; set; } public decimal? UnitPrice { get; set; } /* posted by the draft form only */ public string? CustomerLotRef { get; set; } /* the expiration date (yyyy-MM-dd) chosen for the draft line; empty = none */ public string? ExpirationDate { get; set; } /* the saved line this row came from; empty for a new row */ public int? SourceLineNo { get; set; } }
}

/// <summary>The Split Order screen.</summary>
public class SalesOrderSplitViewModel
{
    public Company Company { get; set; } = null!;
    public SalesHeader Order { get; set; } = null!;
    public string? From { get; set; }
    public string? Error { get; set; }
    /// <summary>The part number the new order would get.</summary>
    public int NextPart { get; set; }
    public Dictionary<int, int> Move { get; set; } = [];
}

/// <summary>The Join Order screen.</summary>
public class SalesOrderJoinViewModel
{
    public Company Company { get; set; } = null!;
    public SalesHeader Order { get; set; } = null!;
    public string? From { get; set; }
    public string? Error { get; set; }
    /// <summary>The number the order gets back if the join leaves no other part.</summary>
    public string? RevertsTo { get; set; }
    /// <summary>The other OPEN parts of the split order.</summary>
    public List<SalesHeader> Others { get; set; } = [];
}
