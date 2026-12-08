using OMS.Web.Models;
using OMS.Web.Services.Import;

namespace OMS.Web.ViewModels;

/// <summary>The shared import page (Views/Shared/Import): upload form, then the review of every row.</summary>
public class ImportViewModel
{
    public IImporter Importer { get; set; } = null!;
    public Company Company { get; set; } = null!;
    public string BackUrl { get; set; } = "/";
    public string BackLabel { get; set; } = "Back";
    public string? FileError { get; set; }
    /// <summary>Null until a file has been read.</summary>
    public ImportCheck? Check { get; set; }
    public string? Payload { get; set; }
}
