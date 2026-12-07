using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Bins;

public class IndexModel(AppDbContext db) : PageModel
{
    public record Row(string LocationId, string LocationName, string BinCode, string Description, bool IsActiveBin);
    public List<Row> Items { get; set; } = new();
    public List<Models.Location> LocationOptions { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Q { get; set; }
    public string? Location { get; set; }
    public string? Status { get; set; }
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, string? location, string? status, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        Q = q; Location = location; Status = status;
        LocationOptions = await db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();
        var query = db.LocationBins.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(b => b.BinCode.Contains(q) || b.Description.Contains(q));
        if (!string.IsNullOrEmpty(location)) query = query.Where(b => b.LocationId == location);
        if (status == "active") query = query.Where(b => b.IsActiveBin);
        if (status == "inactive") query = query.Where(b => !b.IsActiveBin);
        (Items, Pager) = await query.OrderBy(b => b.LocationId).ThenBy(b => b.BinCode)
            .Select(b => new Row(b.LocationId, db.Locations.Where(l => l.LocationId == b.LocationId).Select(l => l.LocationName).FirstOrDefault() ?? "",
                b.BinCode, b.Description, b.IsActiveBin))
            .ToPagedAsync(pageNo, pageSize);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string locationId, string binCode, string? location)
    {
        var bin = await db.LocationBins.FindAsync(locationId, binCode);
        if (bin == null) return RedirectToPage(new { location });
        if (await db.RemainingQuantities.AnyAsync(r => r.LocationId == locationId && r.BinCode == binCode)
            || await db.ReservedQuantities.AnyAsync(r => r.LocationId == locationId && r.BinCode == binCode))
        {
            Message = $"Bin '{binCode}' of {locationId} holds stock and cannot be deleted."; IsError = true;
            return RedirectToPage(new { location });
        }
        db.LocationBins.Remove(bin); await db.SaveChangesAsync();
        Message = $"Bin '{binCode}' of {locationId} deleted.";
        return RedirectToPage(new { location });
    }
}
