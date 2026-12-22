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
    public string CompanyId { get; set; } = "";
    /// <summary>The companies a row may belong to (the current company, plus DEFAULT for a Super Admin).</summary>
    public List<string> Companies { get; set; } = [];
    public Dictionary<string, string> Values { get; set; } = [];
    public string? Message { get; set; }
    public bool IsError { get; set; }
}
