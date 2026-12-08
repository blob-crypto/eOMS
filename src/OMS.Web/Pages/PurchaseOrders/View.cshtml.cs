using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.PurchaseOrders;

public class ViewModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    public Company Company { get; private set; } = null!;
    public PurchaseHeader Order { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(string id)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        var o = await db.PurchaseHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == Company.CompanyId && h.DocumentNo == id);
        if (o == null) return NotFound();
        Order = o;
        return Page();
    }
}
