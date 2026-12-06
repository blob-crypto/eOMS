using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Companies;

public class EditModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    [BindProperty] public Company Company { get; set; } = new();
    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public List<string> SelectedLocations { get; set; } = new();
    public List<Location> AllLocations { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        AllLocations = await db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var c = await db.Companies.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == id);
        if (c == null) return NotFound();
        Company = c;
        SelectedLocations = await db.LocationCompanies.AsNoTracking().Where(x => x.CompanyId == id).Select(x => x.LocationId).ToListAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Company.CompanyId = (Company.CompanyId ?? "").Trim().ToUpperInvariant();
        Company.CurrencyCode = (Company.CurrencyCode ?? "").Trim().ToUpperInvariant();
        ModelState.Remove("Company.CompanyId"); ModelState.Remove("Company.CurrencyCode");
        if (Company.CompanyId.Length == 0) ModelState.AddModelError("Company.CompanyId", "Company ID is required.");
        else if (Creating && !Regex.IsMatch(Company.CompanyId, "^[A-Z0-9._-]{1,50}$"))
            ModelState.AddModelError("Company.CompanyId", "Use letters, numbers, dot, dash or underscore (max 50).");
        Company.CountryCode = string.IsNullOrWhiteSpace(Company.CountryCode) ? null : Company.CountryCode.Trim().ToUpperInvariant();
        ModelState.Remove("Company.CountryCode");
        if (Company.CountryCode != null && !Regex.IsMatch(Company.CountryCode, "^[A-Z]{2}$"))
            ModelState.AddModelError("Company.CountryCode", "Use a 2-letter country code, e.g. SG.");
        if (Company.CurrencyCode.Length != 3) ModelState.AddModelError("Company.CurrencyCode", "Use a 3-letter currency code.");
        if (Creating && await db.Companies.AnyAsync(c => c.CompanyId == Company.CompanyId))
            ModelState.AddModelError("Company.CompanyId", "This Company ID is already used.");
        AllLocations = await db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();
        var validLocations = AllLocations.Select(l => l.LocationId).ToHashSet();
        var wanted = SelectedLocations.Where(validLocations.Contains).Distinct().ToList();
        if (!ModelState.IsValid) { SelectedLocations = wanted; return Page(); }
        await cu.LoadAsync();

        if (Creating)
        {
            Company.UpdatedOn = DateTime.UtcNow;
            Company.UpdatedBy = cu.User?.Id;
            db.Companies.Add(Company);
        }
        else
        {
            var existing = await db.Companies.FindAsync(Company.CompanyId);
            if (existing == null) return NotFound();
            existing.Name = Company.Name; existing.Email = Company.Email;
            existing.Phone = Company.Phone;
            existing.Address1 = Company.Address1; existing.Address2 = Company.Address2; existing.PostalCode = Company.PostalCode;
            existing.Country = Company.Country; existing.CountryCode = Company.CountryCode;
            existing.CurrencyCode = Company.CurrencyCode; existing.IsActive = Company.IsActive;
            existing.UpdatedOn = DateTime.UtcNow; existing.UpdatedBy = cu.User?.Id;
        }
        // Locations this customer may use: add the newly ticked ones, remove the unticked ones.
        var current = await db.LocationCompanies.Where(x => x.CompanyId == Company.CompanyId).ToListAsync();
        db.LocationCompanies.RemoveRange(current.Where(x => !wanted.Contains(x.LocationId)));
        foreach (var lid in wanted.Where(w => current.All(x => x.LocationId != w)))
            db.LocationCompanies.Add(new LocationCompany { LocationId = lid, CompanyId = Company.CompanyId });
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
