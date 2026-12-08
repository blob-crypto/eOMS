using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.DraftOrders;

public class ViewModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public Company Company { get; private set; } = null!;
    public SalesHeaderDraft Order { get; private set; } = null!;
    public string? Portal { get; private set; }

    public async Task<IActionResult> OnGetAsync(string id)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        var o = await db.SalesHeaderDrafts.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == Company.CompanyId && h.DocumentNo == id);
        if (o == null) return NotFound();
        Order = o;
        Portal = await db.CompanyWebStores.AsNoTracking().Where(w => w.WebStoreId == o.WebStoreId).Select(w => w.Portal).FirstOrDefaultAsync();
        return Page();
    }
}
