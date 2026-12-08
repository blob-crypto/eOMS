using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.DraftOrders;

public class IndexModel(AppDbContext db, CurrentUserContext cu, DraftOrderService draftOrders) : PageModel
{
    public record Row(string DocumentNo, DateTime OrderDate, string WebStoreId, string? ExternalOrderNo, string? CustomerName, string Status,
        string SalesDocumentNo, int Lines, int Qty, decimal Amount);

    public Company Company { get; private set; } = null!;
    public List<Row> Items { get; private set; } = new();
    public List<CompanyWebStore> WebStoreOptions { get; private set; } = new();
    public string? Q { get; set; }
    public string? WebStore { get; set; }
    public Pager Pager { get; private set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, string? webStore, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        var cid = Company.CompanyId;
        Q = q; WebStore = webStore;
        WebStoreOptions = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid && w.Portal == WebStorePortals.Offline).OrderBy(w => w.WebStoreId).ToListAsync();
        var query = db.SalesHeaderDrafts.AsNoTracking().Where(h => h.CompanyId == cid);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalOrderNo!.Contains(q) || h.CustomerName!.Contains(q));
        if (!string.IsNullOrEmpty(webStore)) query = query.Where(h => h.WebStoreId == webStore);
        (Items, Pager) = await query.OrderByDescending(h => h.OrderDate).ThenByDescending(h => h.DocumentNo)
            .Select(h => new Row(h.DocumentNo, h.OrderDate, h.WebStoreId, h.ExternalOrderNo, h.CustomerName, h.Status, h.SalesDocumentNo,
                h.Lines.Count, h.Lines.Sum(l => (int?)l.Quantity) ?? 0, h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m))
            .ToPagedAsync(pageNo, pageSize);
    }

    public async Task<IActionResult> OnPostFinalizeAsync(string id, string? companyId)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        // The list was shown for one company; never act on another (company switched in a second tab).
        if (companyId != cid) { Message = "The selected company changed. Reload the page and try again."; IsError = true; return RedirectToPage(); }
        var (documentNo, errors) = await draftOrders.FinalizeAsync(cid, cu.User!.Id, id);
        IsError = documentNo == null;
        Message = documentNo != null ? $"{id} finalized: sales order {documentNo} created." : $"{id} was not finalized. {string.Join(" ", errors)}";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var h = await db.SalesHeaderDrafts.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) { Message = "Draft sales order not found."; IsError = true; }
        else if (h.Status != "OPEN") { Message = $"Draft '{id}' is {h.Status} and can no longer be deleted."; IsError = true; }
        else
        {
            db.SalesHeaderDrafts.Remove(h);
            try { await db.SaveChangesAsync(); Message = $"Draft sales order '{id}' deleted."; }
            catch (DbUpdateConcurrencyException) { Message = $"Draft '{id}' was changed by someone else and was not deleted."; IsError = true; }
        }
        return RedirectToPage();
    }
}
