using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

public class RmaIndexViewModel
{
    public record Row(string DocumentNo, DateTime OrderDate, string? CustomerName1, string? ExternalDocumentNo, string? SalesDocumentNo, string Status, int Lines, int Qty);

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

public class RmaDetailsViewModel
{
    public Company Company { get; set; } = null!;
    public RmaHeader Order { get; set; } = null!;
}

public class RmaEditViewModel
{
    public record ItemOption(string Id, string Name, string Uom);
    /// <summary>A line of the sales order returned against: what was shipped and what other returns already claim.</summary>
    public record OrderLine(int SalesLineNo, string ItemNo, string? ItemName, string Uom, int Shipped, int Returned);

    public class LineInput
    {
        /// <summary>The row's key in the posted list (Lines.Index).</summary>
        public string Key { get; set; } = "";
        public int SalesLineNo { get; set; }
        public string? ItemNo { get; set; }
        public int? Quantity { get; set; }
        public string? Reason { get; set; }
    }

    public class InputModel
    {
        [DataType(DataType.Date), Display(Name = "Return date")] public DateTime? OrderDate { get; set; }
        [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
        [MaxLength(50), Display(Name = "Sales order")] public string? SalesDocumentNo { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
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
    }

    public InputModel Input { get; set; } = new();
    public List<LineInput> Lines { get; set; } = new();
    public bool Creating { get; set; }

    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public string DocumentNo { get; set; } = "";
    [BindNever, ValidateNever] public string ListUrl { get; set; } = "/Rma";
    [BindNever, ValidateNever] public List<string> Countries { get; set; } = new();
    [BindNever, ValidateNever] public List<string> SalesOrders { get; set; } = new();
    [BindNever, ValidateNever] public List<ItemOption> ItemOptions { get; set; } = new();
    /// <summary>The chosen order's lines; empty on returns without an order.</summary>
    [BindNever, ValidateNever] public List<OrderLine> OrderLines { get; set; } = new();
}

public class RmaReceiveViewModel
{
    public class LineInput
    {
        public int DocumentLineNo { get; set; }
        /// <summary>JSON array [location, bin]; empty = the choice for all lines.</summary>
        public string? Place { get; set; }
        public DateTime? ExpirationDate { get; set; }
        public string? CustomerLotRef { get; set; }
    }

    public string? DefaultPlace { get; set; }
    public List<LineInput> Lines { get; set; } = new();

    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public RmaHeader Order { get; set; } = null!;
    [BindNever, ValidateNever] public List<(string Value, string Text)> Places { get; set; } = new();
    [BindNever, ValidateNever] public HashSet<string> ExpiringItems { get; set; } = new();
    [BindNever, ValidateNever] public List<string> Errors { get; set; } = new();
}
