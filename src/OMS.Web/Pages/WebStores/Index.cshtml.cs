using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.WebStores;

public class IndexModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public Company Company { get; private set; } = null!;
    public List<CompanyWebStore> Items { get; set; } = new();
    public List<CompanyStore> StoreOptions { get; set; } = new();
    public string? Q { get; set; }
    public string? Store { get; set; }
    public string? Portal { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, string? store, string? portal, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Q = q; Store = store; Portal = portal;
        var cid = Company.CompanyId;
        StoreOptions = await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.StoreId).ToListAsync();
        var query = db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(w => w.WebStoreId.Contains(q));
        if (!string.IsNullOrEmpty(store)) query = query.Where(w => w.StoreId == store);
        if (!string.IsNullOrEmpty(portal)) query = query.Where(w => w.Portal == portal);
        var (rows, pager) = await query.OrderBy(w => w.StoreId).ThenBy(w => w.WebStoreId).ToPagedAsync(pageNo, pageSize);
        Items = rows; Pager = pager;
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var w = await db.CompanyWebStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.WebStoreId == id);
        if (w == null) { Message = "Web store not found."; IsError = true; }
        else if (await db.SalesHeaders.AnyAsync(h => h.WebStoreId == id)) { Message = $"Web store '{id}' has sales orders and cannot be deleted."; IsError = true; }
        else if (await db.SalesHeaderDrafts.AnyAsync(h => h.WebStoreId == id)) { Message = $"Web store '{id}' has draft sales orders and cannot be deleted."; IsError = true; }
        else { db.CompanyWebStores.Remove(w); await db.SaveChangesAsync(); Message = $"Web store '{id}' deleted."; }
        return RedirectToPage();
    }
}
