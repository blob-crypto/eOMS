using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

// Admin area: companies, roles, units of measure, locations, bins and users.
// Properties marked [BindNever, ValidateNever] are filled by the controller only; the rest are what the forms post.

public class CompanyIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public List<Company> Items { get; set; } = new();
    public string? Q { get; set; }
    public string? Message { get; set; }
    public bool IsError { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
}

public class CompanyEditViewModel
{
    public Company Company { get; set; } = new();
    public bool Creating { get; set; }
    [BindNever, ValidateNever] public string? DeleteBlocked { get; set; }
    [BindNever, ValidateNever] public List<CountryInfo> Countries { get; set; } = new();
}

public class RoleIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string Id, string Name, string? Description, List<string> Modules, int UserCount);
    public List<Row> Items { get; set; } = new();
    public string? Message { get; set; }
    public bool IsError { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Q { get; set; }
}

public class RoleEditViewModel
{
    /// <summary>Why the Delete button is greyed out (null = it can be pressed). The delete itself checks again.</summary>
    [BindNever, ValidateNever] public string? DeleteBlocked { get; set; }
    public string? RoleId { get; set; }
    public InputModel Input { get; set; } = new();
    public List<ModuleRow> Modules { get; set; } = new();
    public bool IsNew => string.IsNullOrEmpty(RoleId);

    public class InputModel
    {
        [Required, MaxLength(100), RegularExpression(@"^[A-Za-z0-9 ._-]+$", ErrorMessage = "Use letters, numbers, space, dot, dash or underscore only."), Display(Name = "Role name")] public string Name { get; set; } = "";
        [MaxLength(200)] public string? Description { get; set; }
    }
    public class ModuleRow { public string ModuleId { get; set; } = ""; public bool Selected { get; set; } public string Name { get; set; } = ""; public string Group { get; set; } = ""; public bool IsAvailable { get; set; } }
}

public class UomIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string UOM, string? Description, bool IsActive, int ItemCount);
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Q { get; set; }
    public string? Status { get; set; }
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class UomEditViewModel
{
    /// <summary>Why the Delete button is greyed out (null = it can be pressed). The delete itself checks again.</summary>
    [BindNever, ValidateNever] public string? DeleteBlocked { get; set; }
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [MaxLength(10), Display(Name = "UOM")] public string UOM { get; set; } = "";
        [MaxLength(100)] public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
    }
}

public class LocationIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string LocationId, string LocationName, string? Description, int Bins, int ActiveBins, int Stores);
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Q { get; set; }
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class LocationEditViewModel
{
    /// <summary>Why the Delete button is greyed out (null = it can be pressed). The delete itself checks again.</summary>
    [BindNever, ValidateNever] public string? DeleteBlocked { get; set; }
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Location ID")] public string LocationId { get; set; } = "";
        [Required, MaxLength(200), Display(Name = "Location name")] public string LocationName { get; set; } = "";
        [MaxLength(1000)] public string? Description { get; set; }
    }
}

public class BinIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public record Row(string LocationId, string LocationName, string BinCode, string Description, bool IsActiveBin);
    public List<Row> Items { get; set; } = new();
    public List<Location> LocationOptions { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Q { get; set; }
    public string? Location { get; set; }
    public string? Status { get; set; }
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class BinEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    [BindNever, ValidateNever] public List<Location> LocationOptions { get; set; } = new();

    public class InputModel
    {
        [Required, MaxLength(50), Display(Name = "Location")] public string LocationId { get; set; } = "";
        [MaxLength(50), Display(Name = "Bin code")] public string BinCode { get; set; } = "";
        [MaxLength(50)] public string? Description { get; set; }
        [Display(Name = "Active Bin")] public bool IsActiveBin { get; set; }   // new bins start off
    }
}

public class BinImportViewModel
{
    public record Raw(int Row, string LocationId, string BinCode, string Description, string Active);
    public record Line(int Row, string LocationId, string BinCode, string Description, bool Active, List<string> Errors);

    public List<Line>? Lines { get; set; }
    public string? Payload { get; set; }
    public string? FileError { get; set; }
    public string FileName { get; set; } = "";
    public bool HasErrors => Lines != null && Lines.Any(l => l.Errors.Count > 0);
}

public class UserIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public List<ApplicationUser> Items { get; set; } = new();
    public List<Company> CompanyOptions { get; set; } = new();
    public string? Q { get; set; }
    public string? CompanyId { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
    /// <summary>The acting admin, for the per-row Edit and Delete checks.</summary>
    public string CurrentUserId { get; set; } = "";
    public bool IsSuperAdmin { get; set; }
    public IReadOnlyCollection<string> AdminCompanyIds { get; set; } = Array.Empty<string>();

    public bool CanEdit(ApplicationUser u) => CanEdit(u, IsSuperAdmin, AdminCompanyIds);
    public bool CanDelete(ApplicationUser u) => CanDelete(u, CurrentUserId, IsSuperAdmin, AdminCompanyIds);

    public static bool CanEdit(ApplicationUser u, bool isSuperAdmin, IReadOnlyCollection<string> adminCompanyIds) =>
        isSuperAdmin || (!u.IsSuperAdmin && u.Companies.Any(c => adminCompanyIds.Contains(c.CompanyId)));

    // Company Admins may delete only users who belong exclusively to companies they administer.
    public static bool CanDelete(ApplicationUser u, string currentUserId, bool isSuperAdmin, IReadOnlyCollection<string> adminCompanyIds) =>
        u.Id != currentUserId && (isSuperAdmin ||
            (!u.IsSuperAdmin && u.Companies.Count > 0 && u.Companies.All(c => adminCompanyIds.Contains(c.CompanyId))));
}

public class UserEditViewModel
{
    [BindNever, ValidateNever] public bool CanDelete { get; set; }
    public string? UserId { get; set; }
    public InputModel Input { get; set; } = new();
    public List<CompanyRow> Companies { get; set; } = new();
    public string? RoleId { get; set; }
    [BindNever, ValidateNever] public List<AppRole> RoleOptions { get; set; } = new();
    [BindNever, ValidateNever] public bool RoleLocked { get; set; }   // user's current role is outside what this admin may grant
    public bool IsNew => string.IsNullOrEmpty(UserId);
    [BindNever, ValidateNever] public bool CanSetSuperAdmin { get; set; }
    [BindNever, ValidateNever] public DateTime? UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? UpdatedBy { get; set; }

    public class InputModel
    {
        [Required, MaxLength(150), Display(Name = "Full name")] public string FullName { get; set; } = "";
        [Required, MaxLength(50), RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Use letters, numbers, dot, dash or underscore only."), Display(Name = "User ID")] public string UserName { get; set; } = "";
        [EmailAddress] public string? Email { get; set; }
        [DataType(DataType.Password)] public string? Password { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsSuperAdmin { get; set; }
    }
    public class CompanyRow { public string CompanyId { get; set; } = ""; public bool Selected { get; set; } public bool IsAdmin { get; set; } public string Name { get; set; } = ""; }
}

/// <summary>Admin → Company Master: the single tblCompanyMaster row (the master company; its currency is used app-wide).</summary>
public class CompanyMasterEditViewModel
{
    [BindNever, ValidateNever] public List<CountryInfo> Countries { get; set; } = new();

    /// <summary>False while the table is still empty (Save then creates the row).</summary>
    [BindNever, ValidateNever] public bool Exists { get; set; }
    [BindNever, ValidateNever] public string FullAddress { get; set; } = "";
    /// <summary>Country and currency codes are not posted: they are taken from the chosen country in tblCountry on save.</summary>
    [BindNever, ValidateNever] public string CountryCode { get; set; } = "";
    [BindNever, ValidateNever] public string CurrencyCode { get; set; } = "";
    [BindNever, ValidateNever] public string UpdatedBy { get; set; } = "";
    [BindNever, ValidateNever] public DateTime UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? Message { get; set; }
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required(ErrorMessage = "Name is required."), MaxLength(150)] public string Name { get; set; } = "";
        [MaxLength(150), EmailAddress] public string? Email { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [Required(ErrorMessage = "Country is required."), MaxLength(100)] public string? Country { get; set; }
    }
}

public class CountryIndexViewModel
{
    public record Row(string Country, string CountryCode, string? CurrencyCode);

    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

/// <summary>A tblCountry row. Country name and code are the key, so they are set only when creating; the currency can change.</summary>
public class CountryEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [MaxLength(100)] public string Country { get; set; } = "";
        [MaxLength(2), Display(Name = "Country code")] public string CountryCode { get; set; } = "";
        [MaxLength(3), Display(Name = "Currency code")] public string? CurrencyCode { get; set; }
    }
}
