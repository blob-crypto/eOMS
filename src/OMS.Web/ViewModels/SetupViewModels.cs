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
    }
}

public class WebStoreIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public List<CompanyWebStore> Items { get; set; } = new();
    public List<CompanyStore> StoreOptions { get; set; } = new();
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

/// <summary>Setup → Web Store Config: every web store of the current company, with its tblCompanyWebStoreConfig row if it has one.</summary>
public class WebStoreConfigIndexViewModel
{
    /// <summary>A class (not a record) so the grid can sort on it in the database after the projection.</summary>
    public class Row
    {
        public string WebStoreId { get; set; } = "";
        public string? StoreId { get; set; }
        public string? Portal { get; set; }
        public bool Configured { get; set; }
        public string? HostURL { get; set; }
        public string? Warehouse { get; set; }
        public bool HasAccessToken { get; set; }
        public DateTime AccessTokenExpiry { get; set; }
        public bool HasRefreshToken { get; set; }
        public DateTime RefreshTokenExpiry { get; set; }
    }

    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Portal { get; set; }
    /// <summary>"yes", "no" or empty (all).</summary>
    public string? Configured { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class WebStoreConfigEditViewModel
{
    public const int PairCount = 10;

    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public CompanyWebStore WebStore { get; set; } = null!;
    /// <summary>False until the web store has a config row (Save then creates it).</summary>
    [BindNever, ValidateNever] public bool Exists { get; set; }
    /// <summary>Tokens are never sent back to the browser: the form only says whether one is stored.</summary>
    [BindNever, ValidateNever] public bool HasAccessToken { get; set; }
    [BindNever, ValidateNever] public bool HasRefreshToken { get; set; }
    public InputModel Input { get; set; } = new();
    public List<Pair> Pairs { get; set; } = new();

    public class InputModel
    {
        [MaxLength(10), Display(Name = "Host URL")] public string? HostURL { get; set; }
        [MaxLength(50)] public string? Warehouse { get; set; }
        [MaxLength(3000), Display(Name = "API info")] public string? APIInfo { get; set; }
        /// <summary>Blank keeps the stored token; tick ClearAccessToken to remove it.</summary>
        [MaxLength(500), Display(Name = "Access token")] public string? AccessToken { get; set; }
        [Display(Name = "Remove the stored access token")] public bool ClearAccessToken { get; set; }
        [Display(Name = "Access token expiry")] public DateTime? AccessTokenExpiry { get; set; }
        [MaxLength(500), Display(Name = "Refresh token")] public string? RefreshToken { get; set; }
        [Display(Name = "Remove the stored refresh token")] public bool ClearRefreshToken { get; set; }
        [Display(Name = "Refresh token expiry")] public DateTime? RefreshTokenExpiry { get; set; }
    }

    public class Pair
    {
        [MaxLength(50)] public string? Field { get; set; }
        [MaxLength(300)] public string? Value { get; set; }
    }
}
