using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Roles;

public class IndexModel(AppDbContext db) : PageModel
{
    public record Row(string Id, string Name, string? Description, List<string> Modules, int UserCount);
    public List<Row> Items { get; set; } = new();
    [TempData] public string? Message { get; set; }
    [TempData] public bool IsError { get; set; }

    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);
    public string? Q { get; set; }

    public async Task OnGetAsync(string? q, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        Q = q;
        var query = db.Roles.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(r => r.Id.Contains(q) || (r.Description != null && r.Description.Contains(q)));
        var (roles, pager) = await query.Include(r => r.Modules).ThenInclude(m => m.Module).OrderBy(r => r.Id).ToPagedAsync(pageNo, pageSize);
        Pager = pager;
        var counts = await db.Users.AsNoTracking().Where(u => u.RoleId != null).GroupBy(u => u.RoleId!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        Items = roles.Select(r => new Row(r.Id, r.Name!, r.Description,
            r.Modules.Select(m => m.Module.Name).OrderBy(n => n).ToList(), counts.GetValueOrDefault(r.Id))).ToList();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id)
    {
        var role = await db.Roles.FindAsync(id);
        if (role?.Id == AppRole.SuperAdminRole) { Message = "The SUPERADMIN role is built in and cannot be deleted."; IsError = true; return RedirectToPage(); }
        if (role == null) return RedirectToPage();
        if (await db.Users.AnyAsync(u => u.RoleId == id)) { Message = "This role is assigned to users and cannot be deleted. Deactivate it instead."; IsError = true; }
        else { db.Roles.Remove(role); await db.SaveChangesAsync(); Message = $"Role '{role.Name}' deleted."; }
        return RedirectToPage();
    }
}
