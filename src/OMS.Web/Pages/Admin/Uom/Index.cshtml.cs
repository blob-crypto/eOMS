using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Uom;

public class IndexModel(AppDbContext db) : PageModel
{
    public record Row(string UOM, string? Description, bool IsActive, int ItemCount);
    public List<Row> Items { get; set; } = new();
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);    [BindProperty(SupportsGet = true)] public string? Q { get; set; }
    [BindProperty(SupportsGet = true)] public string? Status { get; set; }
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var counts = (await db.Items.AsNoTracking().Select(i => i.UOM).Concat(db.ItemUoms.AsNoTracking().Select(c => c.UOM)).ToListAsync()).GroupBy(u => u).ToDictionary(g => g.Key, g => g.Count());
        var all = db.Uoms.AsNoTracking();        var query = all;
        if (!string.IsNullOrWhiteSpace(Q)) query = query.Where(u => u.UOM.Contains(Q) || (u.Description != null && u.Description.Contains(Q)));
        if (Status == "active") query = query.Where(u => u.IsActive);
        if (Status == "inactive") query = query.Where(u => !u.IsActive);
        var (list, pager) = await query.OrderBy(u => u.UOM).ToPagedAsync(pageNo, pageSize);
        Pager = pager;
        Items = list.Select(u => new Row(u.UOM, u.Description, u.IsActive, counts.GetValueOrDefault(u.UOM))).ToList();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        var u = await db.Uoms.FindAsync(id);
        if (u == null) return RedirectToPage();
        if (await db.Items.AnyAsync(i => i.UOM == id) || await db.ItemUoms.AnyAsync(c => c.UOM == id)) { Message = $"'{id}' is used by items and cannot be deleted. Deactivate it instead."; IsError = true; }
        else { db.Uoms.Remove(u); await db.SaveChangesAsync(); Message = $"UOM '{id}' deleted."; }
        return RedirectToPage();
    }
}
