using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.SalesOrders;

public class IndexModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public Company Company { get; private set; } = null!;
    public List<SalesOrderList.Row> Items { get; set; } = new();
    public List<CompanyWebStore> WebStoreOptions { get; set; } = new();
    public string? Q { get; set; }
    public string? WebStore { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, string? webStore, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Q = q; WebStore = webStore;
        (Items, Pager, WebStoreOptions) = await SalesOrderList.LoadAsync(db, Company.CompanyId, q, webStore, pageNo, pageSize);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var h = await db.SalesHeaders.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) { Message = "Sales order not found."; IsError = true; }
        else if (h.Status != "OPEN") { Message = $"Order '{id}' is {h.Status} and can no longer be deleted."; IsError = true; }
        else
        {
            db.SalesHeaders.Remove(h);
            try { await db.SaveChangesAsync(); Message = $"Sales order '{id}' deleted."; }
            catch (DbUpdateConcurrencyException) { Message = $"Order '{id}' was changed by someone else and was not deleted."; IsError = true; }
        }
        return RedirectToPage();
    }
}
