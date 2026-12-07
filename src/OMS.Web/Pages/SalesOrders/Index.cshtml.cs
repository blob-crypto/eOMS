using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.SalesOrders;

public class IndexModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public record Row(string DocumentNo, DateTime OrderDate, string WebStoreId, string? Portal, string? ExternalOrderNo, string? CustomerName,
        string Status, int Lines, int Qty, decimal Amount);

    public Company Company { get; private set; } = null!;
    public List<Row> Items { get; set; } = new();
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
        var cid = Company.CompanyId;
        WebStoreOptions = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid).OrderBy(w => w.WebStoreId).ToListAsync();
        var query = db.SalesHeaders.AsNoTracking().Where(h => h.CompanyId == cid);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalOrderNo!.Contains(q) || h.CustomerName!.Contains(q));
        if (!string.IsNullOrEmpty(webStore)) query = query.Where(h => h.WebStoreId == webStore);
        var (rows, pager) = await query.OrderByDescending(h => h.OrderDate).ThenByDescending(h => h.DocumentNo)
            .Select(h => new
            {
                h.DocumentNo, h.OrderDate, h.WebStoreId, h.ExternalOrderNo, h.CustomerName, h.Status,
                Lines = h.Lines.Count, Qty = h.Lines.Sum(l => (int?)l.Quantity) ?? 0, Amount = h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m
            }).ToPagedAsync(pageNo, pageSize);
        Pager = pager;
        var portals = WebStoreOptions.ToDictionary(w => w.WebStoreId, w => w.Portal);
        Items = rows.Select(r => new Row(r.DocumentNo, r.OrderDate, r.WebStoreId, portals.GetValueOrDefault(r.WebStoreId), r.ExternalOrderNo, r.CustomerName,
            r.Status, r.Lines, r.Qty, r.Amount)).ToList();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var h = await db.SalesHeaders.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) { Message = "Sales order not found."; IsError = true; }
        else if (h.Status != "OPEN") { Message = $"Order '{id}' is {h.Status} and can no longer be deleted."; IsError = true; }
        else { db.SalesHeaders.Remove(h); await db.SaveChangesAsync(); Message = $"Sales order '{id}' deleted."; }
        return RedirectToPage();
    }
}
