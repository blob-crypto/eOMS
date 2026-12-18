using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

public class RtvIndexViewModel
{
    public record Row(string DocumentNo, DateTime OrderDate, string? SupplierName, string? ExternalDocumentNo, string? PurchaseDocumentNo, string Status, int Lines, int Qty);

    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class RtvDetailsViewModel
{
    public Company Company { get; set; } = null!;
    public RtvHeader Order { get; set; } = null!;
}

public class RtvEditViewModel
{
    public record ItemOption(string Id, string Name, string Uom);
    public record StockOption(string ItemNo, string LocationId, string BinCode, string LotNo, string CustomerLotRef, string Expiry, int Quantity);

    public class LineInput
    {
        public string? ItemNo { get; set; }
        /// <summary>The stock row, as the JSON array [location, bin, lot, customer lot ref].</summary>
        public string? From { get; set; }
        public int? Quantity { get; set; }
        public string? Reason { get; set; }
    }

    public class InputModel
    {
        [DataType(DataType.Date), Display(Name = "Return date")] public DateTime? OrderDate { get; set; }
        [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
        [MaxLength(50), Display(Name = "Purchase order")] public string? PurchaseDocumentNo { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        [MaxLength(50), Display(Name = "Carrier name")] public string? CarrierName { get; set; }
        [MaxLength(50), Display(Name = "Package tracking no")] public string? PackageTrackingNo { get; set; }
        [Display(Name = "Ad hoc")] public bool IsAdHoc { get; set; }
        [Display(Name = "Supplier")] public string? SupplierId { get; set; }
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
    }

    public InputModel Input { get; set; } = new();
    public List<LineInput> Lines { get; set; } = new();
    public bool Creating { get; set; }

    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public string DocumentNo { get; set; } = "";
    [BindNever, ValidateNever] public string ListUrl { get; set; } = "/Rtv";
    [BindNever, ValidateNever] public List<Supplier> SupplierOptions { get; set; } = new();
    [BindNever, ValidateNever] public List<string> Countries { get; set; } = new();
    [BindNever, ValidateNever] public List<string> PurchaseOrders { get; set; } = new();
    [BindNever, ValidateNever] public List<ItemOption> ItemOptions { get; set; } = new();
    [BindNever, ValidateNever] public List<StockOption> Stock { get; set; } = new();
}
