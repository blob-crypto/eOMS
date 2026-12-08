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
        ItemLedgerReport = "RPT001", ItemLedgerInventoryReport = "RPT002",
        SOOverview = "SOV001", SOOverviewRelease = "SOV002", SOOverviewReopen = "SOV003", SOOverviewScan = "SOV004", Picklists = "PCK001",
        Shipping = "SHP001", Marketplaces = "MKT001", Items = "ITM001", ShipTo = "SHT001", Stores = "STR001", WebStores = "WST001", WebStoreConfig = "WSC001", Roles = "ROL001", Uom = "UOM001", Adjustments = "ADJ001", Transfers = "TRF001", Locations = "LOC001", Bins = "BIN001", Companies = "CMP001", Users = "USR001",
        PurchaseOrders = "PUR001", DraftPurchaseOrders = "DPO001", Suppliers = "SUP001";
}

/// <summary>A product/SKU belonging to one company. Key = (CompanyId, ItemId).</summary>
public class Item
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    public Company Company { get; set; } = null!;
    [MaxLength(50), Display(Name = "Item ID / SKU")] public string ItemId { get; set; } = "";
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(1000), Display(Name = "Description 1")] public string? Description1 { get; set; }
    [MaxLength(1000), Display(Name = "Description 2")] public string? Description2 { get; set; }
    [MaxLength(50)] public string? Barcode { get; set; }
    [MaxLength(100)] public string? Category { get; set; }
    [MaxLength(100)] public string? Brand { get; set; }
    /// <summary>The item's base unit (FK to tblUOM). Other units of this item are defined in tblItemUOM as a number of base units each.</summary>
    [MaxLength(10), Display(Name = "Base UOM")] public string UOM { get; set; } = "PCS";

    [Precision(18, 2), Display(Name = "RSP")] public decimal RSP { get; set; }

    // Physical attributes: weight in kg, dimensions in cm.
    [Precision(18, 2), Display(Name = "Weight (kg)")] public decimal WeightKg { get; set; }
    [Precision(18, 2), Display(Name = "Shipment weight (kg)")] public decimal ShipmentWeightKg { get; set; }
    [Precision(18, 2), Display(Name = "Length (cm)")] public decimal LengthCm { get; set; }
    [Precision(18, 2), Display(Name = "Width (cm)")] public decimal WidthCm { get; set; }
    [Precision(18, 2), Display(Name = "Height (cm)")] public decimal HeightCm { get; set; }

    /// <summary>Customs tariff (Harmonized System) code.</summary>
    [MaxLength(20), Display(Name = "HS code")] public string? HSCode { get; set; }
    /// <summary>2-letter country code from tblCountry (empty = not specified); validated in the app, not a foreign key.</summary>
    [MaxLength(2), Display(Name = "Country of origin")] public string? CountryOfOrigin { get; set; }

    /// <summary>True if this item expires, i.e. stock of it needs an expiration date.</summary>
    [Display(Name = "Item can expire")] public bool IsExpiry { get; set; }

    /// <summary>Image file (png/jpeg/gif/webp, max 2 MB), stored relative to the content root as Images/{CompanyId}/{file}; empty = no image.</summary>
    [MaxLength(2000), Display(Name = "Image path")] public string? ImagePath { get; set; }

    public List<ItemUom> Conversions { get; set; } = new();

    public bool IsActive { get; set; } = true;
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
    [MaxLength(50)] public string? UpdatedBy { get; set; }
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
    [MaxLength(50)] public string ItemId { get; set; } = "";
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

/// <summary>Connection settings of one web store (tblCompanyWebStoreConfig, a table the user created by hand). Key = WebStoreId, at most one row per web store;
/// no foreign key, as created in the database. Company scope comes from the web store. Expiry dates 1900-01-01 = none.</summary>
public class CompanyWebStoreConfig
{
    [MaxLength(50), Display(Name = "Web Store ID")] public string WebStoreId { get; set; } = "";
    [MaxLength(3000), Display(Name = "API info")] public string? APIInfo { get; set; }
    [MaxLength(500), Display(Name = "Access token")] public string? AccessToken { get; set; }
    [Display(Name = "Access token expiry")] public DateTime AccessTokenExpiry { get; set; } = new(1900, 1, 1);
    [MaxLength(500), Display(Name = "Refresh token")] public string? RefreshToken { get; set; }
    [Display(Name = "Refresh token expiry")] public DateTime RefreshTokenExpiry { get; set; } = new(1900, 1, 1);
    [MaxLength(50)] public string? Warehouse { get; set; }
    /// <summary>nchar(10) in the database (fixed length, padded with spaces): trim when reading.</summary>
    [MaxLength(10), Display(Name = "Host URL")] public string? HostURL { get; set; }
    [MaxLength(50)] public string? Field01 { get; set; }
    [MaxLength(300)] public string? Value01 { get; set; }
    [MaxLength(50)] public string? Field02 { get; set; }
    [MaxLength(300)] public string? Value02 { get; set; }
    [MaxLength(50)] public string? Field03 { get; set; }
    [MaxLength(300)] public string? Value03 { get; set; }
    [MaxLength(50)] public string? Field04 { get; set; }
    [MaxLength(300)] public string? Value04 { get; set; }
    [MaxLength(50)] public string? Field05 { get; set; }
    [MaxLength(300)] public string? Value05 { get; set; }
    [MaxLength(50)] public string? Field06 { get; set; }
    [MaxLength(300)] public string? Value06 { get; set; }
    [MaxLength(50)] public string? Field07 { get; set; }
    [MaxLength(300)] public string? Value07 { get; set; }
    [MaxLength(50)] public string? Field08 { get; set; }
    [MaxLength(300)] public string? Value08 { get; set; }
    [MaxLength(50)] public string? Field09 { get; set; }
    [MaxLength(300)] public string? Value09 { get; set; }
    [MaxLength(50)] public string? Field10 { get; set; }
    [MaxLength(300)] public string? Value10 { get; set; }

    /// <summary>The ten custom Field/Value pairs, in order (the screen edits them as a list).</summary>
    public (string? Field, string? Value)[] GetPairs() =>
    [
        (Field01, Value01), (Field02, Value02), (Field03, Value03), (Field04, Value04), (Field05, Value05),
        (Field06, Value06), (Field07, Value07), (Field08, Value08), (Field09, Value09), (Field10, Value10)
    ];

    public void SetPairs(IReadOnlyList<(string Field, string Value)> p)
    {
        (string, string) At(int i) => i < p.Count ? p[i] : ("", "");
        (Field01, Value01) = At(0); (Field02, Value02) = At(1); (Field03, Value03) = At(2); (Field04, Value04) = At(3); (Field05, Value05) = At(4);
        (Field06, Value06) = At(5); (Field07, Value07) = At(6); (Field08, Value08) = At(7); (Field09, Value09) = At(8); (Field10, Value10) = At(9);
    }
}

public static class WebStorePortals
{
    public const string Offline = "OFFLINE";
    public static readonly string[] All = { Offline, "LAZADA", "SHOPEE", "SHOPIFY", "WOOCOMMERCE", "ZALORA", "TIKTOK" };
}

/// <summary>Stock on hand (tblQuantityRemaining, created by hand): quantity of an item per location, bin and lot. Key = (CompanyId, ItemId, LocationId, BinCode, LotNo). Quantity is in the item's base unit.</summary>
public class RemainingQuantity
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string ItemId { get; set; } = "";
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
    [MaxLength(50)] public string ItemId { get; set; } = "";
    [MaxLength(50)] public string LocationId { get; set; } = "";
    [MaxLength(50)] public string BinCode { get; set; } = "";
    [MaxLength(50)] public string LotNo { get; set; } = "";
    public DateTime ExpirationDate { get; set; } = new DateTime(1900, 1, 1);
    public int Quantity { get; set; }
    [MaxLength(50)] public string CustomerLotRef { get; set; } = "";
    [MaxLength(50)] public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedOn { get; set; } = DateTime.UtcNow;
}

/// <summary>Stock set aside for released sales order lines (tblQuantityReserved, created by hand; CompanyId and ItemId added later). One row per line and source stock row.
/// Quantity is in the item's base unit. It has left tblQuantityRemaining, so it is no longer available.</summary>
public class ReservedQuantity
{
    public long ReservedId { get; set; }
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    [MaxLength(50)] public string ItemId { get; set; } = "";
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

/// <summary>A sales order (tblSalesHeader) of one company, placed on one of its web stores. Key = (CompanyId, DocumentNo); DocumentNo is generated (SO-yy-000001).</summary>
public class SalesHeader : SalesHeaderBase
{
    // The columns a draft does not have.
    /// <summary>The Ship-To the customer details were copied from (a snapshot: later Ship-To edits or deletes do not change the order). Empty when IsAdHoc.</summary>
    [MaxLength(50), Display(Name = "Ship-To")] public string? ShipToId { get; set; }
    [Display(Name = "Ad hoc")] public bool IsAdHoc { get; set; }
    [MaxLength(50)] public string MarketPlace { get; set; } = "";
    [MaxLength(50)] public string MarketPlaceOrderId { get; set; } = "";
    [MaxLength(50)] public string MarketPlaceStatus { get; set; } = "";
    [MaxLength(50)] public string ShipmentMethodCode { get; set; } = "";
    [MaxLength(10)] public string LocalExport { get; set; } = "";
    [MaxLength(50)] public string ShipmentDocID { get; set; } = "";
    public bool IsAWBCreated { get; set; }
    public int PickListPrintCount { get; set; }
    /// <summary>Weights in kg, set when the order is saved: sum over lines of the item weight x BaseQuantity.</summary>
    [Precision(18, 2)] public decimal TotalItemWeightKg { get; set; }
    [Precision(18, 2)] public decimal TotalShipWeight { get; set; }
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

/// <summary>Columns shared by sales order lines and draft lines. Quantity is in the chosen UOM; BaseQuantity (in the base unit) may exceed the available stock.</summary>
public abstract class SalesLineBase
{
    [MaxLength(50)] public string CompanyId { get; set; } = "";
    [MaxLength(50)] public string DocumentNo { get; set; } = "";
    public int DocumentLineNo { get; set; }
    [MaxLength(50)] public string ItemId { get; set; } = "";
    [MaxLength(200)] public string? ItemName { get; set; }
    [MaxLength(10)] public string? UOM { get; set; }
    public int Quantity { get; set; }
    /// <summary>Quantity converted to the item's base unit (Quantity x the unit's factor), as at order time.</summary>
    public int BaseQuantity { get; set; }
    [MaxLength(10)] public string? BaseUOM { get; set; }
    [Precision(18, 2)] public decimal UnitPrice { get; set; }
    /// <summary>Quantity x UnitPrice, set when the order is saved.</summary>
    [Precision(18, 2)] public decimal TotalPrice { get; set; }
}

/// <summary>One item line of a sales order (tblSalesLine). Key = (CompanyId, DocumentNo, DocumentLineNo).</summary>
public class SalesLine : SalesLineBase
{
    public SalesHeader Header { get; set; } = null!;
    /// <summary>The draft line this one was finalized from (empty if it was not).</summary>
    [MaxLength(50)] public string DraftDocumentNo { get; set; } = "";
    [MaxLength(50)] public string DraftDocumentLineNo { get; set; } = "";
}

/// <summary>One item line of a draft sales order (tblSalesLineDraft), same key shape as SalesLine.</summary>
public class SalesLineDraft : SalesLineBase
{
    public SalesHeaderDraft Header { get; set; } = null!;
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
    [MaxLength(100), Display(Name = "Supplier name 1")] public string? SupplierName1 { get; set; }
    [MaxLength(100), Display(Name = "Supplier name 2")] public string? SupplierName2 { get; set; }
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
    [MaxLength(50)] public string ItemId { get; set; } = "";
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
    [MaxLength(50)] public string ItemId { get; set; } = "";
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

public static class EntryTypes
{
    public const string PositiveAdjustment = "POSITIVE ADJUSTMENT", NegativeAdjustment = "NEGATIVE ADJUSTMENT";
    public const string PositiveTransfer = "POSITIVE TRANSFER", NegativeTransfer = "NEGATIVE TRANSFER";
    public const string Reserved = "RESERVED", ReOpen = "RE-OPEN";
    public const string PurchaseReceipt = "PURCHASE RECEIPT";
}
