using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.WebStores;

public class EditModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,100}$");

    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public List<CompanyStore> StoreOptions { get; private set; } = new();
    public Company Company { get; private set; } = null!;
    public DateTime? UpdatedOn { get; private set; }
    public string? UpdatedBy { get; private set; }

    public class InputModel
    {
        [MaxLength(100), Display(Name = "Web Store ID")] public string WebStoreId { get; set; } = "";
        [Display(Name = "Store")] public string? StoreId { get; set; }
        public string? Portal { get; set; }
    }

    private async Task LoadContextAsync()
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        StoreOptions = await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == Company.CompanyId).OrderBy(s => s.StoreId).ToListAsync();
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        await LoadContextAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var w = await db.CompanyWebStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == Company.CompanyId && x.WebStoreId == id);
        if (w == null) return NotFound();
        Input = new InputModel { WebStoreId = w.WebStoreId, StoreId = w.StoreId, Portal = w.Portal };
        UpdatedOn = w.UpdatedOn; UpdatedBy = w.UpdatedBy;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadContextAsync();
        var cid = Company.CompanyId;
        var id = Input.WebStoreId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.WebStoreId");
        if (id.Length == 0) ModelState.AddModelError("Input.WebStoreId", "Web Store ID is required.");
        else if (Creating && !IdRx.IsMatch(id)) ModelState.AddModelError("Input.WebStoreId", "Use letters, numbers, dot, dash or underscore (max 100).");
        // WebStoreId is the table's only key, so it must be unique across every company.
        if (Creating && id.Length > 0 && await db.CompanyWebStores.AnyAsync(x => x.WebStoreId == id))
            ModelState.AddModelError("Input.WebStoreId", "This Web Store ID is already used.");
        if (string.IsNullOrEmpty(Input.StoreId) || StoreOptions.All(s => s.StoreId != Input.StoreId))
            ModelState.AddModelError("Input.StoreId", "Choose one of this company's stores.");
        if (string.IsNullOrEmpty(Input.Portal) || !WebStorePortals.All.Contains(Input.Portal))
            ModelState.AddModelError("Input.Portal", "Choose a portal.");

        CompanyWebStore? w = null;
        if (!Creating)
        {
            w = await db.CompanyWebStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.WebStoreId == id);
            if (w == null) return NotFound();
        }
        if (!ModelState.IsValid) { Input.WebStoreId = id; return Page(); }

        if (Creating) { w = new CompanyWebStore { WebStoreId = id, CompanyId = cid }; db.CompanyWebStores.Add(w); }
        w!.StoreId = Input.StoreId; w.Portal = Input.Portal;
        w.UpdatedOn = DateTime.UtcNow; w.UpdatedBy = cu.User?.Id ?? "";
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
