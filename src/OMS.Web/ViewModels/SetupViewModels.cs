using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

// Setup screens: Ship-To, Stores, Web Stores and Suppliers (all company-scoped).
// Properties marked [BindNever, ValidateNever] are filled by the controller only; the rest are what the forms post.

public class ShipToIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string ShipToId, string CustomerName1, string? CustomerName2, string? ContactPerson, string? Phone, string? Email,
        string? Address1, string? Address2, string? City, string? State, string? PostalCode, string? Country);

    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public List<string> Countries { get; set; } = new();
    public string? Q { get; set; }
    public string? Country { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class ShipToEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public List<CountryInfo> Countries { get; set; } = new();
    [BindNever, ValidateNever] public DateTime? UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? UpdatedBy { get; set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Ship-To ID")] public string ShipToId { get; set; } = "";
        [Required, MaxLength(100), Display(Name = "Customer name 1")] public string CustomerName1 { get; set; } = "";
        [MaxLength(100), Display(Name = "Customer name 2")] public string? CustomerName2 { get; set; }
        [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
        [EmailAddress, MaxLength(150)] public string? Email { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [Required, MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [Required, MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [MaxLength(100)] public string? Country { get; set; }
        public string? CountryCode { get; set; }
    }
}

public class SupplierIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string SupplierId, string Name, string? ContactPerson, string? Phone, string? Email,
        string? Address1, string? Address2, string? City, string? State, string? PostalCode, string? Country);

    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public List<string> Countries { get; set; } = new();
    public string? Q { get; set; }
    public string? Country { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class SupplierEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public List<CountryInfo> Countries { get; set; } = new();
    [BindNever, ValidateNever] public DateTime? UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? UpdatedBy { get; set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Supplier ID")] public string SupplierId { get; set; } = "";
        [Required, MaxLength(200), Display(Name = "Supplier name")] public string Name { get; set; } = "";
        [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
        [EmailAddress, MaxLength(150)] public string? Email { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [Required, MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [Required, MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [MaxLength(100)] public string? Country { get; set; }
        public string? CountryCode { get; set; }
    }
}

public class StoreIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(CompanyStore Store, string Locations);
    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class StoreEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    public List<string> SelectedLocations { get; set; } = new();
    [BindNever, ValidateNever] public List<Location> AllLocations { get; set; } = new();
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public DateTime? UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? UpdatedBy { get; set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Store ID")] public string StoreId { get; set; } = "";
        [Required, MaxLength(100), Display(Name = "Store name")] public string? StoreName { get; set; }
        [MaxLength(100), Display(Name = "Description of goods")] public string? DescriptionOfGoods { get; set; }
    }
}

public class WebStoreIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public List<CompanyWebStore> Items { get; set; } = new();
    public List<CompanyStore> StoreOptions { get; set; } = new();
    /// <summary>Status of each web store's configuration row (tblConfig* of its portal) by WebStoreId, for the current company.</summary>
    public Dictionary<string, string> Statuses { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Status shown in the grid: the configuration's Status, OFFLINE when it has no row; empty for a web store whose portal has no configuration (OFFLINE).</summary>
    public string StatusOf(CompanyWebStore w) =>
        Services.PortalConfig.For(w.Portal) == null ? "" : Statuses.GetValueOrDefault(w.WebStoreId) is { Length: > 0 } s ? s : "OFFLINE";
    public string? Q { get; set; }
    public string? Store { get; set; }
    public string? Portal { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class WebStoreEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    [BindNever, ValidateNever] public List<CompanyStore> StoreOptions { get; set; } = new();
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public DateTime? UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? UpdatedBy { get; set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Web Store ID")] public string WebStoreId { get; set; } = "";
        [Display(Name = "Store")] public string? StoreId { get; set; }
        public string? Portal { get; set; }
    }
}

public class BrandIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string Brand, int Items);
    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class BrandEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    /// <summary>The brand as it was when the page opened (the key; posted back so a rename knows what to change).</summary>
    public string? OriginalBrand { get; set; }
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public int ItemCount { get; set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Brand")] public string Brand { get; set; } = "";
    }
}
