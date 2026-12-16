using OMS.Web.Models;

namespace OMS.Web.ViewModels;

public class ItemReclassViewModel
{
    public Company Company { get; set; } = null!;
    public string? Message { get; set; }
    public bool IsError { get; set; }
    public string? Item { get; set; }
    public List<ItemOption> ItemOptions { get; set; } = [];
    public List<Lot> Lots { get; set; } = [];

    public record ItemOption(string ItemNo, string Description);
    /// <summary>One lot of the chosen item over all its locations and bins. Expiries has more than one date only if its rows disagree.</summary>
    public record Lot(string LotNo, List<string> Positions, List<string> Refs, int Available, int Reserved, List<DateTime> Expiries);
}
