using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;

namespace OMS.Web.ViewModels;

/// <summary>One row of tblCarrierDimensions.</summary>
public class CarrierDimension
{
    [Required(ErrorMessage = "Store is required."), MaxLength(50)] public string StoreId { get; set; } = "";
    [Required(ErrorMessage = "Dimension name is required."), MaxLength(50), Display(Name = "Dimension name")] public string DimensionName { get; set; } = "";
    [Range(0, 999999, ErrorMessage = "Length must be 0 or more."), Display(Name = "Length (cm)")] public decimal LengthCm { get; set; }
    [Range(0, 999999, ErrorMessage = "Width must be 0 or more."), Display(Name = "Width (cm)")] public decimal WidthCm { get; set; }
    [Range(0, 999999, ErrorMessage = "Height must be 0 or more."), Display(Name = "Height (cm)")] public decimal HeightCm { get; set; }
    [Range(0, 999999, ErrorMessage = "Weight must be 0 or more."), Display(Name = "Weight (kg)")] public decimal WeightKg { get; set; }
    [Range(0, int.MaxValue, ErrorMessage = "Quantity from must be 0 or more."), Display(Name = "Quantity from")] public int QuantityFrom { get; set; }
    [Range(0, int.MaxValue, ErrorMessage = "Quantity to must be 0 or more."), Display(Name = "Quantity to")] public int QuantityTo { get; set; }
}

public class CarrierDimensionIndexViewModel
{
    public Company Company { get; set; } = null!;
    public List<CarrierDimension> Rows { get; set; } = [];
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class CarrierDimensionEditViewModel
{
    public CarrierDimension Input { get; set; } = new();
    public bool Creating { get; set; }
    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    /// <summary>The stores a row may belong to (the company's own, plus DEFAULT for a Super Admin).</summary>
    [BindNever, ValidateNever] public List<string> Stores { get; set; } = [];
}

/// <summary>One row of tblCarrierTrackingURL.</summary>
public class CarrierTrackingLink
{
    [Required(ErrorMessage = "Carrier name is required."), MaxLength(50), Display(Name = "Carrier name")] public string CarrierName { get; set; } = "";
    [MaxLength(200), Display(Name = "Tracking URL")] public string? TrackingURL { get; set; } = "";
}

public class CarrierTrackingIndexViewModel
{
    public List<CarrierTrackingLink> Rows { get; set; } = [];
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class CarrierTrackingEditViewModel
{
    public CarrierTrackingLink Input { get; set; } = new();
    public bool Creating { get; set; }
}
