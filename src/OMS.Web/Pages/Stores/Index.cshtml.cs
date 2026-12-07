using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Stores;

public class IndexModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public Company Company { get; private set; } = null!;
    public record Row(CompanyStore Store, string Locations);
    public List<Row> Items { get; set; } = new();
    public string? Q { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Q = q;
        var cid = Company.CompanyId;
        var query = db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == cid);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(s => s.StoreId.Contains(q) || s.StoreName!.Contains(q));
        var (stores, pager) = await query.OrderBy(s => s.StoreId).ToPagedAsync(pageNo, pageSize);
        Pager = pager;
        var ids = stores.Select(s => s.StoreId).ToList();
        var links = await db.LocationStores.AsNoTracking().Where(l => ids.Contains(l.StoreId)).OrderBy(l => l.LocationId).ToListAsync();
        Items = stores.Select(s => new Row(s, string.Join(", ", links.Where(l => l.StoreId == s.StoreId).Select(l => l.LocationId)))).ToList();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var s = await db.CompanyStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.StoreId == id);
        if (s == null) { Message = "Store not found."; IsError = true; }
        else if (await db.CompanyWebStores.AnyAsync(w => w.StoreId == id)) { Message = $"Store '{id}' still has web stores. Delete those first."; IsError = true; }
        else { db.CompanyStores.Remove(s); await db.SaveChangesAsync(); Message = $"Store '{id}' deleted."; }
        return RedirectToPage();
    }
}
