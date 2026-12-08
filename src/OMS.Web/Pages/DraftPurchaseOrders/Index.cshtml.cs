using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.DraftPurchaseOrders;

public class IndexModel(AppDbContext db, CurrentUserContext cu, DraftPurchaseService draftPurchases) : PageModel
{
    public record Row(string DocumentNo, string PurchaseDocumentNo, DateTime OrderDate, string? SupplierName, string? ExternalDocumentNo, string LocationId,
        string Status, int Lines, int Qty, decimal Amount);

    public Company Company { get; private set; } = null!;
    public List<Row> Items { get; private set; } = new();
    public string? Q { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; private set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, string? status, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        var cid = Company.CompanyId;
        Q = q; Status = status;
        var query = db.PurchaseHeaderDrafts.AsNoTracking().Where(h => h.CompanyId == cid);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalDocumentNo!.Contains(q) || h.SupplierName!.Contains(q));
        if (!string.IsNullOrEmpty(status)) query = query.Where(h => h.Status == status);
        (Items, Pager) = await query.OrderByDescending(h => h.OrderDate).ThenByDescending(h => h.DocumentNo)
            .Select(h => new Row(h.DocumentNo, h.PurchaseDocumentNo, h.OrderDate, h.SupplierName, h.ExternalDocumentNo, h.LocationId, h.Status,
                h.Lines.Count, h.Lines.Sum(l => (int?)l.Quantity) ?? 0, h.Lines.Sum(l => (decimal?)l.TotalPrice) ?? 0m))
            .ToPagedAsync(pageNo, pageSize);
    }

    public async Task<IActionResult> OnPostFinalizeAsync(string id, string? companyId)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        // The list was shown for one company; never act on another (company switched in a second tab).
        if (companyId != cid) { Message = "The selected company changed. Reload the page and try again."; IsError = true; return RedirectToPage(); }
        var (documentNo, errors) = await draftPurchases.FinalizeAsync(cid, cu.User!.Id, id);
        IsError = documentNo == null;
        Message = documentNo != null ? $"{id} finalized: purchase order {documentNo} created." : $"{id} was not finalized. {string.Join(" ", errors)}";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var h = await db.PurchaseHeaderDrafts.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) { Message = "Draft purchase order not found."; IsError = true; }
        else if (h.Status != "OPEN") { Message = $"Draft '{id}' is {h.Status} and can no longer be deleted."; IsError = true; }
        else
        {
            db.PurchaseHeaderDrafts.Remove(h);
            try { await db.SaveChangesAsync(); Message = $"Draft purchase order '{id}' deleted."; }
            catch (DbUpdateConcurrencyException) { Message = $"Draft '{id}' was changed by someone else and was not deleted."; IsError = true; }
        }
        return RedirectToPage();
    }
}
