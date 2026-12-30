using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;

namespace OMS.Web.Models;

public class ApplicationUser : IdentityUser
{
    /// <summary>The User ID is the primary key (column UserId). Identity's Id and UserName are one value,
    /// so there is no separate UserName column; it cannot be changed once the user exists.</summary>
    public override string? UserName { get => Id; set { if (value != null) Id = value; } }

    [MaxLength(100)] public string? RoleId { get; set; }
    public AppRole? Role { get; set; }
    [MaxLength(150)] public string FullName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public bool IsSuperAdmin { get; set; }
    /// <summary>When this row was last created or changed, and the UserId that did it (null = unknown/system).</summary>
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
    public List<UserCompany> Companies { get; set; } = new();
}

public class Company
{
    [Key, MaxLength(50), Display(Name = "Company ID")] public string CompanyId { get; set; } = "";
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    [EmailAddress, MaxLength(150)] public string? Email { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
    [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? State { get; set; }
    [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(2), Display(Name = "Country code")] public string? CountryCode { get; set; }
    /// <summary>Computed by the database from the address parts; read-only.</summary>
    public string? FullAddress { get; private set; }
    [Required, MaxLength(3), Display(Name = "Currency code")] public string CurrencyCode { get; set; } = "SGD";
    public bool IsActive { get; set; } = true;
    /// <summary>When the company was last created or changed, and the UserId that did it (empty = unknown).</summary>
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
}

public class UserCompany
{
    public string UserId { get; set; } = "";
    public ApplicationUser User { get; set; } = null!;
    public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    public bool IsCompanyAdmin { get; set; }
}

public class Module
{
    /// <summary>Short code such as ORD001 or SHP001 (3-letter area prefix + running number).</summary>
    [Key, MaxLength(10)] public string ModuleId { get; set; } = "";
    /// <summary>Module group, e.g. "Orders". Display grouping only (matches the sidebar group); code checks access by ModuleId (see <see cref="Modules"/>).</summary>
    [Required, MaxLength(30)] public string ModuleGroup { get; set; } = "";
    [Required, MaxLength(60)] public string Name { get; set; } = "";
    public bool IsAdmin { get; set; }
    public bool IsAvailable { get; set; }
}

public class AppRole : IdentityRole
{
    /// <summary>The role every Super Admin holds (tblUser.RoleId is compulsory). It carries no modules, since Super Admins already have them all,
    /// is assigned automatically, and cannot be edited, deleted or given to anyone else.</summary>
    public const string SuperAdminRole = "SUPERADMIN";

    /// <summary>The role name is the primary key (column RoleId); Identity's Id and Name are one value,
    /// so there is no separate Name column and the name cannot change once the role exists.</summary>
    public override string? Name { get => Id; set { if (value != null) Id = value; } }
    [MaxLength(200)] public string? Description { get; set; }
    public List<RoleModule> Modules { get; set; } = new();
}

/// <summary>Which modules a role grants.</summary>
public class RoleModule
{
    public string RoleId { get; set; } = "";
    public AppRole Role { get; set; } = null!;
    public string ModuleId { get; set; } = "";
    public Module Module { get; set; } = null!;
}

public static class Modules
{
    public const string Dashboard = "DSH001", Orders = "ORD001", OrdersView = "ORD002", DraftOrders = "DSO001",
        ItemLedgerReport = "RPT001", ItemLedgerInventoryReport = "RPT002", SalesReport = "RPT003", InventoryReport = "RPT004", SOAdmin = "SOA001",
        SOOverview = "SOV001", SOOverviewRelease = "SOV002", SOOverviewReopen = "SOV003", SOOverviewScan = "SOV004", SOOverviewMarketplaces = "SOV005", Picklists = "PCK001",
        Shipping = "SHP001", Marketplaces = "MKT001", Items = "ITM001", ShipTo = "SHT001", Stores = "STR001", WebStores = "WST001", WebStoreConfig = "WSC001", Carriers = "CAR001", LazadaApi = "LZA001", ShopeeApi = "SPA001", ShopifyApi = "SFY001", ZaloraApi = "ZLA001", TikTokApi = "TTK001", ItemBundles = "BDL001", Brands = "BRD001", Roles = "ROL001", Uom = "UOM001", Adjustments = "ADJ001", Transfers = "TRF001", ItemReclass = "RCL001", Locations = "LOC001", Bins = "BIN001", Companies = "CMP001", Users = "USR001",
        PurchaseOrders = "PUR001", DraftPurchaseOrders = "DPO001", Suppliers = "SUP001", ReturnToVendor = "RTV001", CustomerReturns = "RMA001";
}

/// <summary>A product/SKU belonging to one company. Key = (CompanyId, ItemNo).</summary>
public class Item
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(100), Display(Name = "Item No / SKU")] public string ItemNo { get; set; } = "";
    [MaxLength(1000), Display(Name = "Description")] public string? Description { get; set; }
    [MaxLength(50)] public string? Barcode { get; set; }
    [MaxLength(50)] public string? Category { get; set; }
    [MaxLength(50)] public string? Brand { get; set; }
    /// <summary>The item's base unit (FK to tblUOM). Other units of this item are defined in tblItemUOM as a number of base units each.</summary>
    [MaxLength(10), Display(Name = "Base UOM")] public string UOM { get; set; } = "PCS";

    [Precision(10, 2), Display(Name = "RSP")] public decimal RSP { get; set; }

    // Physical attributes: weight in kg, dimensions in cm.
    [Precision(10, 2), Display(Name = "Weight (kg)")] public decimal WeightKg { get; set; }
    [Precision(10, 2), Display(Name = "Shipment weight (kg)")] public decimal ShipmentWeightKg { get; set; }
    [Precision(10, 2), Display(Name = "Length (cm)")] public decimal LengthCm { get; set; }
    [Precision(10, 2), Display(Name = "Width (cm)")] public decimal WidthCm { get; set; }
    [Precision(10, 2), Display(Name = "Height (cm)")] public decimal HeightCm { get; set; }

    /// <summary>Customs tariff (Harmonized System) code.</summary>
    [MaxLength(20), Display(Name = "HS code")] public string? HSCode { get; set; }
    /// <summary>2-letter country code from tblCountry (empty = not specified); validated in the app, not a foreign key.</summary>
    [MaxLength(2), Display(Name = "Country of origin")] public string? CountryOfOrigin { get; set; }

    /// <summary>True if this item expires, i.e. stock of it needs an expiration date.</summary>
    [Display(Name = "Item can expire")] public bool IsExpiry { get; set; }

    /// <summary>True if this item is over-sized (too big for the normal handling or shipping).</summary>
    [Display(Name = "Over-sized")] public bool IsOverSized { get; set; }

    /// <summary>Image file (png/jpeg/gif/webp, max 2 MB), stored relative to the content root as Images/{CompanyId}/{file}; empty = no image.</summary>
    [MaxLength(2000), Display(Name = "Image path")] public string? ImagePath { get; set; }

    public List<ItemUom> Conversions { get; set; } = new();

    /// <summary>The bin this item normally sits in (empty = none): a bin code of a non-MRB location of one of the company's stores. Validated in the app, not a foreign key.</summary>
    [MaxLength(50), Display(Name = "Primary bin code")] public string? PrimaryBinCode { get; set; }

    /// <summary>MEQ figure of the item, and the portal it applies to (empty = none; one of the web stores' portals, never OFFLINE).</summary>
    [Display(Name = "MEQ")] public int MEQ { get; set; }
    [MaxLength(50), Display(Name = "MEQ Portal")] public string? MEQPortal { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
}

/// <summary>One component of an item bundle sold on a web store (tblItemBundle, the user's table).
/// Key = (StoreId, WebStoreId, BundleItemNo, ItemNo). There is no CompanyId: the company is that of the web store.</summary>
public class ItemBundle
{
    [MaxLength(50)] public string StoreId { get; set; } = "";
    [MaxLength(50)] public string WebStoreId { get; set; } = "";
    [MaxLength(100)] public string BundleItemNo { get; set; } = "";
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(50)] public string? Portal { get; set; }
    public int Quantity { get; set; }
    public bool IsPrimary { get; set; }
    public int MEQ { get; set; }
    [MaxLength(50)] public string? MEQPortal { get; set; }
    [MaxLength(50)] public string? UpdatedBy { get; set; }
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

/// <summary>Global unit of measure (code and description). How many of one unit make another is defined per item in tblItemUOM.</summary>
public class UnitOfMeasure
{
    [MaxLength(10), Display(Name = "UOM")] public string UOM { get; set; } = "";
    [MaxLength(100)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
}

/// <summary>Reference list of countries with their ISO 2-letter code and currency. Key = (Country, CountryCode).</summary>
public class CountryInfo
{
    [MaxLength(100)] public string Country { get; set; } = "";
    [MaxLength(2), Display(Name = "Country code")] public string CountryCode { get; set; } = "";
    [MaxLength(3), Display(Name = "Currency code")] public string? CurrencyCode { get; set; }
}

/// <summary>An extra unit of one item and how many of the item's base unit (Item.UOM) it contains, e.g. 1 BOX = 12 PCS.
/// Conversions are per item because pack sizes differ between items. The base unit itself is implicit (factor 1) and has no row.</summary>
public class ItemUom
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(10), Display(Name = "UOM")] public string UOM { get; set; } = "";
    [Display(Name = "Base units per 1")] public int Factor { get; set; } = 1;
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
}

/// <summary>A warehouse location. Items are stored in its bins. Which stores may use it is tblLocationStore.</summary>
public class Location
{
    [MaxLength(50), Display(Name = "Location ID")] public string LocationId { get; set; } = "";
    [Required, MaxLength(200), Display(Name = "Location name")] public string LocationName { get; set; } = "";
    [MaxLength(1000)] public string? Description { get; set; }
    public List<LocationBin> Bins { get; set; } = new();
}

/// <summary>A storage bin inside a location. Key = (LocationId, BinCode).</summary>
public class LocationBin
{
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50), Display(Name = "Bin code")] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string Description { get; set; } = "";
    /// <summary>New bins start inactive (the one exception to the "bits default to true" rule); switch on to allow use.</summary>
    [Display(Name = "Active")] public bool IsActiveBin { get; set; } = false;
}

/// <summary>Grants a store (of a company) access to a location. Key = (LocationId, StoreId); a store can have many locations.</summary>
public class LocationStore
{
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string StoreId { get; set; } = "";
}

/// <summary>A delivery destination (Ship-To) of one company: contact details and address. A company can have many. Key = (CompanyId, ShipToId).</summary>
public class ShipTo
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(50), Display(Name = "Ship-To ID")] public string ShipToId { get; set; } = "";
    [Required, MaxLength(100), Display(Name = "Customer name 1")] public string CustomerName1 { get; set; } = "";
    [MaxLength(100), Display(Name = "Customer name 2")] public string? CustomerName2 { get; set; }
    [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
    [EmailAddress, MaxLength(150)] public string? Email { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
    [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? State { get; set; }
    [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(2), Display(Name = "Country code")] public string? CountryCode { get; set; }
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
}

/// <summary>A store of one company (tblCompanyStore). Key = StoreId alone, so a Store ID is unique across all companies; CompanyId says which company owns it (no foreign key, as created in the database).</summary>
public class CompanyStore
{
    [MaxLength(50), Display(Name = "Store ID")] public string StoreId { get; set; } = "";
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(100), Display(Name = "Store name")] public string? StoreName { get; set; }
    /// <summary>Free text typed by users.</summary>
    [MaxLength(100), Display(Name = "Description of goods")] public string? DescriptionOfGoods { get; set; }
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
}

/// <summary>A web store (tblCompanyWebStore): a sales channel of one store on one portal. Key = WebStoreId alone (unique across all companies); CompanyId and StoreId have no foreign keys, as created in the database.</summary>
public class CompanyWebStore
{
    [MaxLength(50), Display(Name = "Web Store ID")] public string WebStoreId { get; set; } = "";
    [MaxLength(50)] public string? CompanyId { get; set; }
    [MaxLength(50), Display(Name = "Store")] public string? StoreId { get; set; }
    [MaxLength(50)] public string? Portal { get; set; }
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
}

/// <summary>A brand of a company (tblBrand, created by hand: no audit columns). Key = CompanyId + Brand; items pick their Brand from these.</summary>
public class BrandInfo
{
    [MaxLength(100)] public string CompanyId { get; set; } = "";
    [MaxLength(100)] public string Brand { get; set; } = "";
}

public static class WebStorePortals
{
    public const string Offline = "OFFLINE";
    public const string Lazada = "LAZADA";
    public const string Shopee = "SHOPEE";
    public const string Shopify = "SHOPIFY";
    public const string WooCommerce = "WOOCOMMERCE";
    public const string Zalora = "ZALORA";
    public const string TikTok = "TIKTOK";
    public static readonly string[] All = { Offline, Lazada, Shopee, Shopify, WooCommerce, Zalora, TikTok };
}

/// <summary>Stock on hand (tblQuantityRemaining, created by hand): quantity of an item per location, bin, lot and customer lot ref. Key = (CompanyId, ItemNo, LocationId, BinCode, LotNo, CustomerLotRef; "" = no ref). Quantity is in the item's base unit.</summary>
public class RemainingQuantity
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new DateTime(1900, 1, 1);
    public int Quantity { get; set; }
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

/// <summary>Stock issued (shipped) for completed sales orders (tblQuantityIssued, created by hand): the tblQuantityReserved rows of an order
/// move here unchanged, ReservedId included (not an identity here), when its scan is posted. Quantity is in the item's base unit.</summary>
public class IssuedQuantity
{
    public long ReservedId { get; set; }
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new DateTime(1900, 1, 1);
    public int Quantity { get; set; }
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

/// <summary>Stock set aside for released sales order lines (tblQuantityReserved, created by hand; CompanyId and ItemNo added later). One row per line and source stock row.
/// Quantity is in the item's base unit. It has left tblQuantityRemaining, so it is no longer available.</summary>
public class ReservedQuantity
{
    public long ReservedId { get; set; }
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new DateTime(1900, 1, 1);
    public int Quantity { get; set; }
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

/// <summary>Columns shared by a sales order (tblSalesHeader) and a draft sales order (tblSalesHeaderDraft), so a draft copies over field for field. Not an entity itself.</summary>
public abstract class SalesHeaderBase
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(50), Display(Name = "Document No")] public string DocumentNo { get; set; } = "";
    [MaxLength(50), Display(Name = "Web Store")] public string WebStoreId { get; set; } = "";
    public DateTime OrderDate { get; set; } = DateTime.Today;
    [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "OPEN";
    [MaxLength(100), Display(Name = "Customer name 1")] public string? CustomerName1 { get; set; }
    [MaxLength(100), Display(Name = "Customer name 2")] public string? CustomerName2 { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(200)] public string? Email { get; set; }
    [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
    [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? State { get; set; }
    [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(1000)] public string? Remarks { get; set; }

    // Shipping details entered on the order.
    [MaxLength(50), Display(Name = "Location")] public string LocationId { get; set; } = "";
    [MaxLength(50), Display(Name = "Order notes")] public string OrderNotes { get; set; } = "";
    [MaxLength(50), Display(Name = "Carrier name")] public string CarrierName { get; set; } = "";
    [MaxLength(50), Display(Name = "Package tracking no")] public string PackageTrackingNo { get; set; } = "";

    // System-filled: not editable by users.
    public DateTime DocumentDate { get; set; } = DateTime.Now;
    /// <summary>1900-01-01 = not posted.</summary>
    public DateTime PostingDate { get; set; } = new(1900, 1, 1);
    /// <summary>The last user action: "Insert SO" or "Edit SO".</summary>
    [MaxLength(50)] public string ActionTaken { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
}

/// <summary>A sales order (tblSalesHeader) of one company, placed on one of its web stores. Key = DocumentNo (one sequence for all companies), generated (SO-yy-000001).</summary>
public class SalesHeader : SalesHeaderBase
{
    // The columns a draft does not have.
    /// <summary>The Ship-To the customer details were copied from (a snapshot: later Ship-To edits or deletes do not change the order). Empty when IsAdHoc.</summary>
    [MaxLength(50), Display(Name = "Ship-To")] public string? ShipToId { get; set; }
    [Display(Name = "Ad hoc")] public bool IsAdHoc { get; set; }
    [MaxLength(50)] public string Portal { get; set; } = "";
    [MaxLength(50)] public string PortalOrderId { get; set; } = "";
    [MaxLength(50)] public string PortalStatus { get; set; } = "";
    [MaxLength(50)] public string ShipmentMethodCode { get; set; } = "";
    [MaxLength(10)] public string LocalExport { get; set; } = "";
    [MaxLength(50)] public string ShipmentDocID { get; set; } = "";
    public bool IsAWBCreated { get; set; }
    /// <summary>How many times this order's picklist page was loaded (SO Overview → Generate Picklist, reloads included).</summary>
    public int PickListGenCount { get; set; }
    /// <summary>Weights in kg, set when the order is saved: sum over lines of the item weight x BaseQuantity.</summary>
    [Precision(10, 2)] public decimal TotalItemWeightKg { get; set; }
    [Precision(10, 2)] public decimal TotalShipWeight { get; set; }
    [MaxLength(150), Display(Name = "Tracking URL")] public string TrackingURL { get; set; } = "";
    [MaxLength(150), Display(Name = "AWB path")] public string AWBPath { get; set; } = "";
    /// <summary>The draft sales order this one was finalized from (empty if it was not).</summary>
    [MaxLength(50), Display(Name = "Draft document no")] public string DraftDocumentNo { get; set; } = "";
    public List<SalesLine> Lines { get; set; } = new();
}

/// <summary>A draft sales order (tblSalesHeaderDraft, DSO-yy-000001). Status OPEN until finalized, then FINALIZED and read-only.</summary>
public class SalesHeaderDraft : SalesHeaderBase
{
    /// <summary>The sales order this draft became when it was finalized (empty until then).</summary>
    [MaxLength(50), Display(Name = "Sales order")] public string SalesDocumentNo { get; set; } = "";
    public List<SalesLineDraft> Lines { get; set; } = new();
}

/// <summary>Document line numbers go 1000, 2000, 3000 ... on every document (user rule, 2026-12-16); documents saved before keep theirs.</summary>
public static class DocumentLines
{
    public const int Step = 1000;
}

/// <summary>Columns shared by sales order lines and draft lines. Quantity is in the chosen UOM; BaseQuantity (in the base unit) may exceed the available stock.</summary>
public abstract class SalesLineBase
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(200)] public string? ItemName { get; set; }
    [MaxLength(10)] public string? UOM { get; set; }
    public int Quantity { get; set; }
    /// <summary>Quantity converted to the item's base unit (Quantity x the unit's factor), as at order time.</summary>
    public int BaseQuantity { get; set; }
    [MaxLength(10)] public string? BaseUOM { get; set; }
    [Precision(10, 2)] public decimal UnitPrice { get; set; }
    /// <summary>Quantity x UnitPrice, set when the order is saved.</summary>
    [Precision(10, 2)] public decimal TotalPrice { get; set; }
}

/// <summary>One item line of a sales order (tblSalesLine). Key = (CompanyId, DocumentNo, DocumentLineNo).</summary>
public class SalesLine : SalesLineBase
{
    public SalesHeader Header { get; set; } = null!;
    /// <summary>The order's web store, copied from the header on every save (AppDbContext.FillSalesLineWebStore).</summary>
    [MaxLength(50)] public string? WebStoreId { get; set; }
    /// <summary>The line's position in its order: 1, 2, 3 ... (AppDbContext.NumberSalesLines).</summary>
    public int PortalLineNo { get; set; }
    /// <summary>The bundle and the number of bundles ordered, when the line is a child item of a bundle (empty and 0 otherwise).</summary>
    [MaxLength(100)] public string BundleItemNo { get; set; } = "";
    public int BundleQuantity { get; set; }
    /// <summary>The draft line this one was finalized from (empty if it was not).</summary>
    [MaxLength(50)] public string DraftDocumentNo { get; set; } = "";
    [MaxLength(50)] public string DraftDocumentLineNo { get; set; } = "";
    /// <summary>Marketplace references of the line, filled by the marketplace imports (empty otherwise); not every marketplace sends all of them.</summary>
    [MaxLength(50)] public string? PortalOrderId { get; set; }
    [MaxLength(50)] public string? PortalOrderLineId { get; set; }
    [MaxLength(50)] public string? PortalLineItemId { get; set; }
    [MaxLength(50)] public string? PortalLineItemVariantId { get; set; }
    [MaxLength(50)] public string? PortalPackNo { get; set; }
    [MaxLength(50)] public string? PortalOrderType { get; set; }
    [MaxLength(200)] public string? PortalSLA { get; set; }
    [MaxLength(50)] public string? ShippingProviderType { get; set; }
}

/// <summary>One item line of a draft sales order (tblSalesLineDraft), same key shape as SalesLine.</summary>
public class SalesLineDraft : SalesLineBase
{
    public SalesHeaderDraft Header { get; set; } = null!;
    /// <summary>Optional customer lot reference; "Release (Cust Lot Ref)" of the finalized order takes only stock carrying it.</summary>
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    /// <summary>Optional expiration date (1900-01-01 = none), one the item has in stock; "Release (Draft Expiry)" of the finalized order takes only stock with this date.</summary>
    public DateTime ExpirationDate { get; set; } = new(1900, 1, 1);
}

/// <summary>A supplier of one company (tblCompanySupplier). Key = (CompanyId, SupplierId).</summary>
public class Supplier
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(50), Display(Name = "Supplier ID")] public string SupplierId { get; set; } = "";
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(300)] public string? Address1 { get; set; }
    [MaxLength(300)] public string? Address2 { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? State { get; set; }
    [MaxLength(20)] public string? PostalCode { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(2)] public string? CountryCode { get; set; }
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
}

/// <summary>The columns a purchase order and a draft purchase order share. Purchase orders are incoming: receiving one adds stock.</summary>
public abstract class PurchaseHeaderBase
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(50), Display(Name = "Document No")] public string DocumentNo { get; set; } = "";
    public DateTime OrderDate { get; set; } = DateTime.Today;
    /// <summary>When the goods are expected; 1900-01-01 = not given.</summary>
    public DateTime ExpectedDate { get; set; } = new(1900, 1, 1);
    [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "OPEN";
    /// <summary>The supplier the details were copied from (a snapshot). Empty when IsAdHoc.</summary>
    [MaxLength(50), Display(Name = "Supplier")] public string? SupplierId { get; set; }
    [Display(Name = "Ad hoc")] public bool IsAdHoc { get; set; }
    [MaxLength(100), Display(Name = "Supplier name")] public string? SupplierName { get; set; }
    [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
    [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? State { get; set; }
    [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(1000)] public string? Remarks { get; set; }
    /// <summary>The location the goods are received into.</summary>
    [MaxLength(50), Display(Name = "Location")] public string LocationId { get; set; } = "";
    [MaxLength(50), Display(Name = "Order notes")] public string OrderNotes { get; set; } = "";

    // System-filled: not editable by users.
    public DateTime DocumentDate { get; set; } = DateTime.Now;
    /// <summary>The day the goods were received; 1900-01-01 = not received.</summary>
    public DateTime PostingDate { get; set; } = new(1900, 1, 1);
    [MaxLength(50)] public string ActionTaken { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
}

/// <summary>A purchase order (tblPurchaseHeader, PO-yy-000001). OPEN until its goods are received, then COMPLETED and read-only.</summary>
public class PurchaseHeader : PurchaseHeaderBase
{
    /// <summary>The draft purchase order this one was finalized from (empty if it was not).</summary>
    [MaxLength(50), Display(Name = "Draft document no")] public string DraftDocumentNo { get; set; } = "";
    public List<PurchaseLine> Lines { get; set; } = new();
}

/// <summary>A draft purchase order (tblPurchaseHeaderDraft, DPO-yy-000001). OPEN until finalized, then FINALIZED and read-only.</summary>
public class PurchaseHeaderDraft : PurchaseHeaderBase
{
    /// <summary>The purchase order this draft became (empty until finalized).</summary>
    [MaxLength(50), Display(Name = "Purchase order")] public string PurchaseDocumentNo { get; set; } = "";
    public List<PurchaseLineDraft> Lines { get; set; } = new();
}

/// <summary>The columns a purchase line and a draft purchase line share.</summary>
public abstract class PurchaseLineBase
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(200)] public string? ItemName { get; set; }
    [MaxLength(10)] public string? UOM { get; set; }
    public int Quantity { get; set; }
    /// <summary>Quantity in the item's base unit: what receiving adds to stock.</summary>
    public int BaseQuantity { get; set; }
    [MaxLength(10)] public string? BaseUOM { get; set; }
}

/// <summary>One item line of a purchase order (tblPurchaseLine). The bin, lot and expiry are filled when it is received.</summary>
public class PurchaseLine : PurchaseLineBase
{
    public PurchaseHeader Header { get; set; } = null!;
    [MaxLength(50)] public string DraftDocumentNo { get; set; } = "";
    [MaxLength(50)] public string DraftDocumentLineNo { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new(1900, 1, 1);
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
}

/// <summary>One item line of a draft purchase order (tblPurchaseLineDraft).</summary>
public class PurchaseLineDraft : PurchaseLineBase
{
    public PurchaseHeaderDraft Header { get; set; } = null!;
}

/// <summary>Inventory movement log (tblItemLedger, created by hand). Every change to tblQuantityRemaining must add an entry here, in the same transaction.
/// Quantity is signed (negative = stock going out), in the item's base unit.</summary>
public class ItemLedger
{
    public long LedgerId { get; set; }
    [MaxLength(50)] public string EntryType { get; set; } = "";
    [MaxLength(20)] public string DocumentNo { get; set; } = "";
    [MaxLength(20)] public string DocumentLineNo { get; set; } = "";
    [MaxLength(20)] public string RefDocumentNo { get; set; } = "";
    [MaxLength(20)] public string RefDocumentLineNo { get; set; } = "";
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string StoreId { get; set; } = "";
    [MaxLength(50)] public string WebStoreId { get; set; } = "";
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    public int Quantity { get; set; }
    [MaxLength(10)] public string UOM { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new DateTime(1900, 1, 1);
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    [MaxLength(50)] public string Remarks { get; set; } = "";
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

/// <summary>A return to vendor (tblRTVHeader, RTV-yy-000001): stock sent back to a supplier. OPEN (editable) -> RELEASED (stock reserved) ->
/// COMPLETED (posted: the stock has gone). Key = DocumentNo (one sequence for all companies).</summary>
public class RtvHeader
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(50), Display(Name = "Document No")] public string DocumentNo { get; set; } = "";
    public DateTime OrderDate { get; set; } = DateTime.Today;
    /// <summary>The supplier's own reference for the return (their RMA number).</summary>
    [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
    /// <summary>The purchase order the goods came on, when known (optional, not checked against the lines).</summary>
    [MaxLength(50), Display(Name = "Purchase order")] public string? PurchaseDocumentNo { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "OPEN";
    /// <summary>The supplier the details were copied from (a snapshot). Empty when IsAdHoc.</summary>
    [MaxLength(50), Display(Name = "Supplier")] public string? SupplierId { get; set; }
    [Display(Name = "Ad hoc")] public bool IsAdHoc { get; set; }
    [MaxLength(100), Display(Name = "Supplier name")] public string? SupplierName { get; set; }
    [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
    [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? State { get; set; }
    [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(1000)] public string? Remarks { get; set; }
    public DateTime DocumentDate { get; set; } = DateTime.Now;
    /// <summary>The day the goods left; 1900-01-01 = not posted.</summary>
    public DateTime PostingDate { get; set; } = new(1900, 1, 1);
    [MaxLength(50)] public string ActionTaken { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
    public List<RtvLine> Lines { get; set; } = new();
}

/// <summary>One line of a return to vendor (tblRTVLine): a quantity, in the item's base unit, of one stock row.</summary>
public class RtvLine
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(200)] public string? ItemName { get; set; }
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new(1900, 1, 1);
    public int Quantity { get; set; }
    [MaxLength(10)] public string? UOM { get; set; }
    [MaxLength(50)] public string? Reason { get; set; }
    public RtvHeader Header { get; set; } = null!;
}

/// <summary>A customer return (tblRMAHeader, RMA-yy-000001), against a completed sales order or without one. OPEN (editable) -> COMPLETED
/// (received: the goods are back in stock under new lots). Key = DocumentNo (one sequence for all companies).</summary>
public class RmaHeader
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(50), Display(Name = "Document No")] public string DocumentNo { get; set; } = "";
    public DateTime OrderDate { get; set; } = DateTime.Today;
    /// <summary>The customer's own reference for the return.</summary>
    [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
    /// <summary>The completed sales order the goods were sold on; empty = a return without an order.</summary>
    [MaxLength(50), Display(Name = "Sales order")] public string? SalesDocumentNo { get; set; }
    [MaxLength(20)] public string Status { get; set; } = "OPEN";
    [MaxLength(100), Display(Name = "Customer name 1")] public string? CustomerName1 { get; set; }
    [MaxLength(100), Display(Name = "Customer name 2")] public string? CustomerName2 { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [MaxLength(200)] public string? Email { get; set; }
    [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
    [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
    [MaxLength(100)] public string? City { get; set; }
    [MaxLength(100)] public string? State { get; set; }
    [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
    [MaxLength(100)] public string? Country { get; set; }
    [MaxLength(1000)] public string? Remarks { get; set; }
    public DateTime DocumentDate { get; set; } = DateTime.Now;
    /// <summary>The day the goods were received; 1900-01-01 = not yet.</summary>
    public DateTime PostingDate { get; set; } = new(1900, 1, 1);
    [MaxLength(50)] public string ActionTaken { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
    public List<RmaLine> Lines { get; set; } = new();
}

/// <summary>One line of a customer return (tblRMALine), in the item's base unit. The stock columns are filled on receipt.</summary>
public class RmaLine
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    /// <summary>The line of the sales order returned against; 0 on returns without an order.</summary>
    public int SalesLineNo { get; set; }
    [MaxLength(100)] public string ItemNo { get; set; } = "";
    [MaxLength(200)] public string? ItemName { get; set; }
    public int Quantity { get; set; }
    [MaxLength(10)] public string? UOM { get; set; }
    [MaxLength(50)] public string? Reason { get; set; }
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new(1900, 1, 1);
    public RmaHeader Header { get; set; } = null!;
}

public static class EntryTypes
{
    public const string PositiveAdjustment = "POSITIVE ADJUSTMENT", NegativeAdjustment = "NEGATIVE ADJUSTMENT";
    public const string PositiveTransfer = "POSITIVE TRANSFER", NegativeTransfer = "NEGATIVE TRANSFER";
    public const string Reserved = "RESERVED", ReOpen = "RE-OPEN";   // Reserved and ReOpen are no longer written by release / re-open; rows from before stay in the ledger
    public const string SalesIssue = "SALES ISSUE", UndoSalesIssue = "UNDO SALES ISSUE";
    public const string PurchaseReceipt = "PURCHASE RECEIPT";
    public const string SalesReturn = "SALES RETURN";   // a received customer return (positive)
    public const string PurchaseReturn = "PURCHASE RETURN";   // a posted return to vendor (negative)
    public const string ItemReclass = "ITEM RECLASS";   // quantity 0: records an expiry date change (old and new date in Remarks)
}
