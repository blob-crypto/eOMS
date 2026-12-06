using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Companies;

public class IndexModel(AppDbContext db) : PageModel
{
    public List<Company> Items { get; set; } = new();
    public string? Q { get; set; }
    public Pager Pager { get; set; } = new(1, Paging.DefaultSize, 0);

    public async Task OnGetAsync(string? q, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        Q = q;
        var query = db.Companies.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(c => c.CompanyId.Contains(q) || c.Name.Contains(q));
        (Items, Pager) = await query.OrderBy(c => c.Name).ToPagedAsync(pageNo, pageSize);
    }
}
