using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Items;

public class IndexModel(AppDbContext db, CurrentUserContext cu, ImageStore images) : PageModel
{
    // Row projection: never loads the image bytes.
    public record Row(string ItemId, string Name, string? Brand, string? Category, string? Description1, string? Description2,
        bool IsExpiry, bool IsActive, bool HasImage, DateTime UpdatedOn, int Available = 0);

    public Company Company { get; private set; } = null!;
    public List<Row> Items { get; set; } = new();
    public List<string> Categories { get; set; } = new();
    public string? Q { get; set; }
    public string? Category { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, string? category, string? status, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Q = q; Category = category; Status = status;
        var cid = Company.CompanyId;
        var query = db.Items.AsNoTracking().Where(i => i.CompanyId == cid);
        Categories = await query.Where(i => i.Category != "").Select(i => i.Category!).Distinct().OrderBy(c => c).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(i => i.ItemId.Contains(q) || i.Name.Contains(q) || i.Barcode!.Contains(q) || i.Brand!.Contains(q));
        if (!string.IsNullOrEmpty(category)) query = query.Where(i => i.Category == category);
        if (status == "active") query = query.Where(i => i.IsActive);
        if (status == "inactive") query = query.Where(i => !i.IsActive);

        (Items, Pager) = await query.OrderBy(i => i.ItemId)
            .Select(i => new Row(i.ItemId, i.Name, i.Brand, i.Category, i.Description1, i.Description2, i.IsExpiry,
                i.IsActive, i.ImagePath != null && i.ImagePath != "", i.UpdatedOn)).ToPagedAsync(pageNo, pageSize);

        // Available quantity per item: stock of this company (all locations, bins and lots).
        var ids = Items.Select(i => i.ItemId).ToList();
        var qty = await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && ids.Contains(r.ItemId))
            .GroupBy(r => r.ItemId).Select(g => new { g.Key, Total = g.Sum(r => r.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Total);
        Items = Items.Select(i => i with { Available = qty.GetValueOrDefault(i.ItemId) }).ToList();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var item = await db.Items.FirstOrDefaultAsync(i => i.CompanyId == cid && i.ItemId == id);
        if (item == null) { Message = "Item not found."; IsError = true; }
        else if (await db.RemainingQuantities.AnyAsync(r => r.CompanyId == cid && r.ItemId == id) || await db.ItemLedgers.AnyAsync(l => l.CompanyId == cid && l.ItemId == id)) { Message = $"Item '{id}' has stock or stock history and cannot be deleted. Mark it inactive instead."; IsError = true; }
        else if (await db.SalesLines.AnyAsync(l => l.CompanyId == cid && l.ItemId == id)) { Message = $"Item '{id}' is used on sales orders and cannot be deleted. Mark it inactive instead."; IsError = true; }
        else if (await db.SalesLineDrafts.AnyAsync(l => l.CompanyId == cid && l.ItemId == id)) { Message = $"Item '{id}' is used on draft sales orders and cannot be deleted. Mark it inactive instead."; IsError = true; }
        else if (await db.PurchaseLines.AnyAsync(l => l.CompanyId == cid && l.ItemId == id) || await db.PurchaseLineDrafts.AnyAsync(l => l.CompanyId == cid && l.ItemId == id)) { Message = $"Item '{id}' is used on purchase orders and cannot be deleted. Mark it inactive instead."; IsError = true; }
        else { var path = item.ImagePath; db.Items.Remove(item); await db.SaveChangesAsync(); images.Delete(path, cid); Message = $"Item '{id}' deleted."; }
        return RedirectToPage();
    }
}
