using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

public class ItemBundleIndexViewModel
{
    public SortState Sort { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public string? Q { get; set; }
    public string? WebStore { get; set; }
    public List<CompanyWebStore> WebStores { get; set; } = [];
    public List<Row> Rows { get; set; } = [];
    public Pager Pager { get; set; } = null!;
    public string? Message { get; set; }
    public bool IsError { get; set; }

    public record Row(ItemBundle Bundle, string Description);
}

public class ItemBundleEditViewModel
{
    public bool Creating { get; set; }
    public InputModel Input { get; set; } = new();
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public List<CompanyWebStore> WebStores { get; set; } = [];
    [BindNever, ValidateNever] public List<(string ItemNo, string Description)> Items { get; set; } = [];
    [BindNever, ValidateNever] public List<string> MeqPortalOptions { get; set; } = [];
    [BindNever, ValidateNever] public string SavedMeqPortal { get; set; } = "";
    [BindNever, ValidateNever] public DateTime? UpdatedOn { get; set; }
    [BindNever, ValidateNever] public string? UpdatedBy { get; set; }

    /// <summary>A web store a new bundle may use: one with a portal (OFFLINE included, so draft sales orders can use bundles).</summary>
    public static bool HasPortal(CompanyWebStore w) => !string.IsNullOrEmpty(w.Portal);

    public class LineModel
    {
        /// <summary>The line's index on the page, also posted by its primary radio button.</summary>
        public string? Key { get; set; }
        [MaxLength(100)] public string? ItemNo { get; set; }
        public int? Quantity { get; set; }
    }

    // Text properties are nullable so that the controller's own messages are the only "required" ones.
    public class InputModel
    {
        [Display(Name = "Web Store")] public string? WebStoreId { get; set; }
        [MaxLength(100), Display(Name = "Bundle Item No")] public string? BundleItemNo { get; set; }
        public List<LineModel> Lines { get; set; } = [];
        /// <summary>Key of the line marked primary (one radio group, so only one can be).</summary>
        public string? Primary { get; set; }
        [Display(Name = "MEQ")] public int? MEQ { get; set; }
        [MaxLength(50), Display(Name = "MEQ Portal")] public string? MEQPortal { get; set; }
    }
}
