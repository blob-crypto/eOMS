using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Locations;

public class IndexModel(AppDbContext db) : PageModel
{
    public record Row(string LocationId, string LocationName, string? Description, int Bins, int ActiveBins, int Companies);
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Q { get; set; }
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        Q = q;
        var query = db.Locations.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(l => l.LocationId.Contains(q) || l.LocationName.Contains(q) || (l.Description != null && l.Description.Contains(q)));
        (Items, Pager) = await query.OrderBy(l => l.LocationName)
            .Select(l => new Row(l.LocationId, l.LocationName, l.Description, l.Bins.Count, l.Bins.Count(b => b.IsActiveBin),
                db.LocationCompanies.Count(c => c.LocationId == l.LocationId)))
            .ToPagedAsync(pageNo, pageSize);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        var l = await db.Locations.FindAsync(id);
        if (l == null) return RedirectToPage();
        if (await db.LocationBins.AnyAsync(b => b.LocationId == id)) { Message = $"'{id}' still has bins. Remove its bins first (Setup > Bins)."; IsError = true; }
        else
        {
            db.LocationCompanies.RemoveRange(db.LocationCompanies.Where(c => c.LocationId == id));
            db.Locations.Remove(l); await db.SaveChangesAsync(); Message = $"Location '{id}' deleted.";
        }
        return RedirectToPage();
    }
}
