using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

// Properties marked [BindNever, ValidateNever] are filled by the controller only; the rest are what the forms post.

public class ItemIndexViewModel
{
    /// <summary>Current grid sort (?sort=&dir=).</summary>
    public SortState Sort { get; set; } = null!;
    // Row projection: never loads the image bytes.
    public record Row(string ItemNo, string? Brand, string? Category, string? Description,
        bool IsExpiry, bool IsActive, bool HasImage, DateTime UpdatedOn, int Available = 0, bool IsOverSized = false);

    public Company Company { get; set; } = null!;
    public List<Row> Items { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public string? Q { get; set; }
    public string? Category { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class ItemEditViewModel
{
    public const int ExtraRows = 3;

    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    public IFormFile? Image { get; set; }
    public bool RemoveImage { get; set; }
    public List<ConvRow> Conversions { get; set; } = new();
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    /// <summary>Category choices on the edit page: the Store IDs of the current company (tblCompanyStore); SavedCategory is the one on the item, kept selectable even if it is no longer a store.</summary>
    [BindNever, ValidateNever] public List<string> Categories { get; set; } = new();
    [BindNever, ValidateNever] public string SavedCategory { get; set; } = "";
    [BindNever, ValidateNever] public List<string> Uoms { get; set; } = new();
    [BindNever, ValidateNever] public List<CountryInfo> Countries { get; set; } = new();
    /// <summary>Bin codes that can be chosen as primary bin, and the one saved on the item (kept selectable even if it no longer is one of them).</summary>
    [BindNever, ValidateNever] public List<string> Bins { get; set; } = new();
    [BindNever, ValidateNever] public string SavedBin { get; set; } = "";
    /// <summary>The company's brands (tblBrand) offered under Brand, and the brand saved on the item (kept selectable even if it is no longer one of them).</summary>
    [BindNever, ValidateNever] public List<string> Brands { get; set; } = new();
    [BindNever, ValidateNever] public string SavedBrand { get; set; } = "";
    /// <summary>MEQ Portal choices and the one saved on the item (kept selectable even if no web store uses it any more).</summary>
    [BindNever, ValidateNever] public List<string> MeqPortalOptions { get; set; } = new();
    [BindNever, ValidateNever] public string SavedMeqPortal { get; set; } = "";
    [BindNever, ValidateNever] public bool HasImage { get; set; }
    [BindNever, ValidateNever] public DateTime? UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? UpdatedBy { get; set; }

    public class ConvRow { public string? UOM { get; set; } public decimal? Factor { get; set; } }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Item No / SKU")] public string ItemNo { get; set; } = "";
        [Required, MaxLength(1000), Display(Name = "Description")] public string? Description { get; set; }
        [MaxLength(20), Display(Name = "HS code")] public string? HSCode { get; set; }
        [MaxLength(2), Display(Name = "Country of origin")] public string? CountryOfOrigin { get; set; }
        [MaxLength(50)] public string? Barcode { get; set; }
        [MaxLength(50), Display(Name = "Primary bin code")] public string? PrimaryBinCode { get; set; }
        [MaxLength(50)] public string? Category { get; set; }
        [MaxLength(50)] public string? Brand { get; set; }
        [MaxLength(10), Display(Name = "Base UOM")] public string UOM { get; set; } = "PCS";
        [Range(0, 9999999999999999.99), Display(Name = "RSP")] public decimal RSP { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Weight (kg)")] public decimal WeightKg { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Shipment weight (kg)")] public decimal ShipmentWeightKg { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Length (cm)")] public decimal LengthCm { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Width (cm)")] public decimal WidthCm { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Height (cm)")] public decimal HeightCm { get; set; }
        [Display(Name = "Item can expire")] public bool IsExpiry { get; set; }
        [Display(Name = "Over-sized")] public bool IsOverSized { get; set; }
        [Range(0, int.MaxValue), Display(Name = "MEQ")] public int? MEQ { get; set; }
        [MaxLength(50), Display(Name = "MEQ Portal")] public string? MEQPortal { get; set; }
        public bool IsActive { get; set; } = true;
    }
}

public class ItemImportViewModel
{
    public record Raw(int Row, Dictionary<string, string> F);
    public record Line(int Row, Dictionary<string, string> Show, Item? Item, List<string> Errors);

    public List<Line>? Lines { get; set; }
    public string? Payload { get; set; }
    public string? FileError { get; set; }
    public Company Company { get; set; } = null!;
    public bool HasErrors => Lines != null && Lines.Any(l => l.Errors.Count > 0);
}
