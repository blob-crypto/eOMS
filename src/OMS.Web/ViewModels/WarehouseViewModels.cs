using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

// Adjustments and transfers: the lines travel as JSON (payload), so these are display-only.

public class AdjustmentViewModel
{
    public Company Company { get; set; } = null!;
    public List<AdjustmentLine> Lines { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public string DataJson { get; set; } = "{}";
    public bool HasDraft { get; set; }
    public string? Message { get; set; }
}

public class TransferViewModel
{
    public Company Company { get; set; } = null!;
    public List<TransferLine> Lines { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public string DataJson { get; set; } = "{}";
    public bool HasDraft { get; set; }
    public string? Message { get; set; }
}
