using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

public class WebStoreConfigViewModel
{
    public Company Company { get; set; } = null!;
    public string WebStoreId { get; set; } = "";
    public PortalConfig.Portal Portal { get; set; } = null!;
    public bool Exists { get; set; }
    /// <summary>The stored values as text, by column.</summary>
    public Dictionary<string, string> Values { get; set; } = [];
    public string? Message { get; set; }
    public bool IsError { get; set; }
}
