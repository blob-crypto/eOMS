using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

public class CarrierIndexViewModel
{
    public Company Company { get; set; } = null!;
    public CarrierConfig.Carrier Carrier { get; set; } = null!;
    public List<CarrierConfig.Row> Rows { get; set; } = [];
    public string? Message { get; set; }
    public bool IsError { get; set; }
}

public class CarrierEditViewModel
{
    public Company Company { get; set; } = null!;
    public CarrierConfig.Carrier Carrier { get; set; } = null!;
    public bool Creating { get; set; }
    public string CarrierId { get; set; } = "";
    public string StoreId { get; set; } = "";
    /// <summary>The stores a row may belong to (the company's own, plus DEFAULT for a Super Admin).</summary>
    public List<string> Stores { get; set; } = [];
    public Dictionary<string, string> Values { get; set; } = [];
    public string? Message { get; set; }
    public bool IsError { get; set; }
}
