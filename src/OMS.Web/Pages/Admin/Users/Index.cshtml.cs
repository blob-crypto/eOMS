using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Users;

public class IndexModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public List<ApplicationUser> Items { get; set; } = new();
    public List<Company> CompanyOptions { get; set; } = new();
    public string? Q { get; set; }
    public string? CompanyId { get; set; }
    public string? Status { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public bool CanEdit(ApplicationUser u) =>
        cu.IsSuperAdmin || (!u.IsSuperAdmin && u.Companies.Any(c => cu.AdminCompanyIds.Contains(c.CompanyId)));

    // Company Admins may delete only users who belong exclusively to companies they administer.
    public bool CanDelete(ApplicationUser u) =>
        u.Id != cu.User!.Id && (cu.IsSuperAdmin ||
            (!u.IsSuperAdmin && u.Companies.Count > 0 && u.Companies.All(c => cu.AdminCompanyIds.Contains(c.CompanyId))));

    public async Task OnGetAsync(string? q, string? companyId, string? status, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        Q = q; CompanyId = companyId; Status = status;
        var query = db.Users.AsNoTracking().AsQueryable();
        if (cu.IsSuperAdmin)
            CompanyOptions = await db.Companies.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        else
        {
            var ids = cu.AdminCompanyIds;
            CompanyOptions = await db.Companies.AsNoTracking().Where(c => ids.Contains(c.CompanyId)).OrderBy(c => c.Name).ToListAsync();
            query = query.Where(u => !u.IsSuperAdmin && u.Companies.Any(c => ids.Contains(c.CompanyId)));
        }
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.Id.Contains(q) || u.FullName.Contains(q) || (u.Email != null && u.Email.Contains(q)));
        if (!string.IsNullOrEmpty(companyId)) query = query.Where(u => u.Companies.Any(c => c.CompanyId == companyId));
        if (status == "active") query = query.Where(u => u.IsActive);
        if (status == "inactive") query = query.Where(u => !u.IsActive);

        (Items, Pager) = await query.Include(u => u.Companies).ThenInclude(c => c.Company)
            .OrderBy(u => u.FullName).ToPagedAsync(pageNo, pageSize);
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        await cu.LoadAsync();
        var u = await db.Users.Include(x => x.Companies).FirstOrDefaultAsync(x => x.Id == id);
        if (u == null) return RedirectToPage();
        if (!CanDelete(u)) { Message = "You cannot delete this user."; IsError = true; return RedirectToPage(); }
        if (u.IsSuperAdmin && !await db.Users.AnyAsync(x => x.IsSuperAdmin && x.IsActive && x.Id != u.Id))
        { Message = "At least one active Super Admin must remain."; IsError = true; return RedirectToPage(); }

        db.Users.Remove(u);   // company links and role assignments cascade
        await db.SaveChangesAsync();
        Message = $"User '{u.UserName}' deleted.";
        return RedirectToPage();
    }
}
