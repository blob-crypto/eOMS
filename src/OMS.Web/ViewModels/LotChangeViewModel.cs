using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.ViewModels;

/// <summary>Change the bin / lot of a RELEASED sales order.</summary>
public class LotChangeViewModel
{
    /// <summary>One stock row a line may take from. Free includes what the line holds now; Picked is what goes in the quantity box.</summary>
    public record Choice(string BinCode, string LotNo, string CustomerLotRef, DateTime ExpirationDate, int Free, int Now, int? Picked, bool Matches);

    public record Line(int DocumentLineNo, string ItemNo, string? ItemName, int Needed, string? Uom, string RequestedRef, DateTime? RequestedExpiry, List<Choice> Choices);

    public List<LotPick> Picks { get; set; } = new();

    [BindNever, ValidateNever] public Company Company { get; set; } = null!;
    [BindNever, ValidateNever] public SalesHeader Order { get; set; } = null!;
    [BindNever, ValidateNever] public List<Line> Lines { get; set; } = new();
    [BindNever, ValidateNever] public List<string> Errors { get; set; } = new();
}
