using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Suppliers;

public class IndexModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public record Row(string SupplierId, string Name, string? ContactPerson, string? Phone, string? Email,
        string? Address1, string? Address2, string? City, string? State, string? PostalCode, string? Country);

    public Company Company { get; private set; } = null!;
    public List<Row> Items { get; set; } = new();
    public List<string> Countries { get; set; } = new();
    public string? Q { get; set; }
    public string? Country { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public async Task OnGetAsync(string? q, string? country, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Q = q; Country = country;
        var cid = Company.CompanyId;
        var query = db.Suppliers.AsNoTracking().Where(s => s.CompanyId == cid);
        Countries = await query.Where(s => s.Country != "").Select(s => s.Country!).Distinct().OrderBy(c => c).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(s => s.SupplierId.Contains(q) || s.Name.Contains(q) || s.ContactPerson!.Contains(q)
                || s.Address1!.Contains(q) || s.Address2!.Contains(q) || s.City!.Contains(q) || s.State!.Contains(q) || s.PostalCode!.Contains(q));
        if (!string.IsNullOrEmpty(country)) query = query.Where(s => s.Country == country);
        (Items, Pager) = await query.OrderBy(s => s.SupplierId)
            .Select(s => new Row(s.SupplierId, s.Name, s.ContactPerson, s.Phone, s.Email, s.Address1, s.Address2, s.City, s.State, s.PostalCode, s.Country))
            .ToPagedAsync(pageNo, pageSize);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var s = await db.Suppliers.FirstOrDefaultAsync(x => x.CompanyId == cid && x.SupplierId == id);
        if (s == null) { Message = "Supplier not found."; IsError = true; }
        else { db.Suppliers.Remove(s); await db.SaveChangesAsync(); Message = $"Supplier '{id}' deleted."; }
        return RedirectToPage();
    }
}
