using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

// Purchase orders and draft purchase orders.
// Properties marked [BindNever, ValidateNever] are filled by the controller only; the rest are what the forms post.

public class PurchaseOrderIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string DocumentNo, DateTime OrderDate, DateTime ExpectedDate, string? SupplierName1, string? ExternalDocumentNo, string LocationId,
        string Status, int Lines, int Qty);

    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class DraftPurchaseOrderIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string DocumentNo, string PurchaseDocumentNo, DateTime OrderDate, string? SupplierName1, string? ExternalDocumentNo, string LocationId,
        string Status, int Lines, int Qty);

    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class PurchaseOrderDetailsViewModel
{
    public Company Company { get; set; } = null!;
    public PurchaseHeader Order { get; set; } = null!;
}

public class DraftPurchaseOrderDetailsViewModel
{
    public Company Company { get; set; } = null!;
    public PurchaseHeaderDraft Order { get; set; } = null!;
}

/// <summary>Receiving a whole purchase order into stock: one location and bin for all lines, an expiry date per line, in one go.</summary>
public class PurchaseReceiveViewModel
{
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public PurchaseHeader Order { get; set; } = null!;
    /// <summary>Bin codes per location, for every location granted to the company's stores that has bins.</summary>
    [BindNever, ValidateNever] public Dictionary<string, List<string>> BinsByLocation { get; set; } = new();
    /// <summary>Location and bin every line is received into (null on first load).</summary>
    public string? LocationId { get; set; }
    public string? BinCode { get; set; }
    [BindNever, ValidateNever] public HashSet<string> ExpiringItems { get; set; } = new();
    [BindNever, ValidateNever] public List<string> Errors { get; set; } = new();
    public List<ReceiptLine> Lines { get; set; } = new();
}

/// <summary>Create/edit form shared by purchase orders and draft purchase orders (Shared/_PurchaseForm).</summary>
public class PurchaseEditViewModel
{
    /// <summary>"purchase order" / "draft purchase order".</summary>
    [BindNever, ValidateNever] public string Noun { get; set; } = "";
    /// <summary>Where Cancel goes.</summary>
    [BindNever, ValidateNever] public string ListUrl { get; set; } = "";
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public List<Supplier> SupplierOptions { get; set; } = new();
    [BindNever, ValidateNever] public List<string> Countries { get; set; } = new();
    public record UomOption(string Uom, int Factor);
    public record ItemOption(string Id, string Name, string Uom, int Available, List<UomOption> Uoms);
    [BindNever, ValidateNever] public List<ItemOption> ItemOptions { get; set; } = new();
    [BindNever, ValidateNever] public string? DocumentNo { get; set; }
    /// <summary>Locations of the company's stores.</summary>
    [BindNever, ValidateNever] public List<string> LocationOptions { get; set; } = new();

    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    public List<LineInput> Lines { get; set; } = new();

    public class InputModel
    {
        [Display(Name = "Order date")] public DateTime? OrderDate { get; set; }
        [Display(Name = "Expected date")] public DateTime? ExpectedDate { get; set; }
        [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
        [Display(Name = "Ad hoc (enter the supplier manually)")] public bool IsAdHoc { get; set; }
        [Display(Name = "Supplier")] public string? SupplierId { get; set; }
        [MaxLength(100), Display(Name = "Supplier name 1")] public string? SupplierName1 { get; set; }
        [MaxLength(100), Display(Name = "Supplier name 2")] public string? SupplierName2 { get; set; }
        [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [MaxLength(150), EmailAddress] public string? Email { get; set; }
        [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [MaxLength(100)] public string? Country { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        [MaxLength(50), Display(Name = "Order notes")] public string? OrderNotes { get; set; }
        [MaxLength(50), Display(Name = "Receiving location")] public string? LocationId { get; set; }
    }

    public class LineInput
    {
        public string? ItemId { get; set; }
        public string? UOM { get; set; }
        public int? Quantity { get; set; }
        /// <summary>The saved line this row came from; empty for a new row.</summary>
        public int? SourceLineNo { get; set; }
    }
}
