using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;

namespace OMS.Web.Pages.Items;

/// <summary>Serves an item's image from the path in tblItems.ImagePath. Only for the selected company, and only files inside Images/{CompanyId}/.</summary>
public class ImageModel(AppDbContext db, CurrentUserContext cu, ImageStore images) : PageModel
{
    public async Task<IActionResult> OnGetAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var path = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.ItemId == id).Select(i => i.ImagePath).FirstOrDefaultAsync();
        var physical = images.Resolve(path, cid);
        if (physical == null || ImageStore.ContentTypeFor(physical) is not { } type) return NotFound();
        Response.Headers.CacheControl = "private, max-age=3600";   // URL carries a version (?v=) that changes with each update
        return PhysicalFile(physical, type);
    }
}
