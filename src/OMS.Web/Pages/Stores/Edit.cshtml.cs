using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Stores;

public class EditModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");

    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty] public List<string> SelectedLocations { get; set; } = new();
    public List<Location> AllLocations { get; private set; } = new();
    public Company Company { get; private set; } = null!;
    public DateTime? UpdatedOn { get; private set; }
    public string? UpdatedBy { get; private set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Store ID")] public string StoreId { get; set; } = "";
        [Required, MaxLength(100), Display(Name = "Store name")] public string? StoreName { get; set; }
    }

    private async Task LoadContextAsync()
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        AllLocations = await db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        await LoadContextAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var s = await db.CompanyStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == Company.CompanyId && x.StoreId == id);
        if (s == null) return NotFound();
        Input = new InputModel { StoreId = s.StoreId, StoreName = s.StoreName };
        UpdatedOn = s.UpdatedOn; UpdatedBy = s.UpdatedBy;
        SelectedLocations = await db.LocationStores.AsNoTracking().Where(x => x.StoreId == s.StoreId).Select(x => x.LocationId).ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadContextAsync();
        var cid = Company.CompanyId;
        var id = Input.StoreId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.StoreId");
        if (id.Length == 0) ModelState.AddModelError("Input.StoreId", "Store ID is required.");
        else if (Creating && !IdRx.IsMatch(id)) ModelState.AddModelError("Input.StoreId", "Use letters, numbers, dot, dash or underscore (max 50).");
        // StoreId is the table's only key, so it must be unique across every company.
        if (Creating && id.Length > 0 && await db.CompanyStores.AnyAsync(x => x.StoreId == id))
            ModelState.AddModelError("Input.StoreId", "This Store ID is already used.");

        CompanyStore? s = null;
        if (!Creating)
        {
            s = await db.CompanyStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.StoreId == id);
            if (s == null) return NotFound();
        }
        var validLocations = AllLocations.Select(l => l.LocationId).ToHashSet();
        var wanted = SelectedLocations.Where(validLocations.Contains).Distinct().ToList();
        if (!ModelState.IsValid) { Input.StoreId = id; SelectedLocations = wanted; return Page(); }

        if (Creating) { s = new CompanyStore { StoreId = id, CompanyId = cid }; db.CompanyStores.Add(s); }
        s!.StoreName = Input.StoreName?.Trim();
        s.UpdatedOn = DateTime.UtcNow; s.UpdatedBy = cu.User?.Id ?? "";
        // Locations this store may use: add the newly ticked ones, remove the unticked ones.
        var current = Creating ? new List<LocationStore>() : await db.LocationStores.Where(x => x.StoreId == id).ToListAsync();
        db.LocationStores.RemoveRange(current.Where(x => !wanted.Contains(x.LocationId)));
        foreach (var lid in wanted.Where(w => current.All(x => x.LocationId != w)))
            db.LocationStores.Add(new LocationStore { LocationId = lid, StoreId = id });
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
