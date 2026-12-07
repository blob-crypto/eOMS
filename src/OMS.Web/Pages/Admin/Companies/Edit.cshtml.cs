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
    public List<CountryInfo> Countries { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var c = await db.Companies.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == id);
        if (c == null) return NotFound();
        Company = c;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Company.CompanyId = (Company.CompanyId ?? "").Trim().ToUpperInvariant();
        ModelState.Remove("Company.CompanyId"); ModelState.Remove("Company.CurrencyCode");
        if (Company.CompanyId.Length == 0) ModelState.AddModelError("Company.CompanyId", "Company ID is required.");
        else if (Creating && !Regex.IsMatch(Company.CompanyId, "^[A-Z0-9._-]{1,50}$"))
            ModelState.AddModelError("Company.CompanyId", "Use letters, numbers, dot, dash or underscore (max 50).");
        // Country is picked from tblCountry; the (disabled, unposted) country and currency codes are derived from it here.
        Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
        Company.Country = string.IsNullOrWhiteSpace(Company.Country) ? null : Company.Country.Trim();
        ModelState.Remove("Company.Country"); ModelState.Remove("Company.CountryCode");
        Company.CountryCode = null;
        if (Company.Country != null)
        {
            var hit = Countries.FirstOrDefault(c => c.Country == Company.Country);
            if (hit != null) Company.CountryCode = hit.CountryCode;
            else ModelState.AddModelError("Company.Country", "Choose a country from the list.");
        }
        // A country without a currency (or none chosen) keeps the stored one; a new company starts as SGD.
        var currency = Countries.FirstOrDefault(c => c.Country == Company.Country)?.CurrencyCode;
        if (currency is not { Length: 3 })
            currency = (Creating ? null : await db.Companies.Where(c => c.CompanyId == Company.CompanyId).Select(c => c.CurrencyCode).FirstOrDefaultAsync()) ?? "SGD";
        Company.CurrencyCode = currency;
        if (Creating && await db.Companies.AnyAsync(c => c.CompanyId == Company.CompanyId))
            ModelState.AddModelError("Company.CompanyId", "This Company ID is already used.");
        if (!ModelState.IsValid) return Page();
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
            existing.Address1 = Company.Address1; existing.Address2 = Company.Address2; existing.City = Company.City; existing.State = Company.State; existing.PostalCode = Company.PostalCode;
            existing.Country = Company.Country; existing.CountryCode = Company.CountryCode;
            existing.CurrencyCode = Company.CurrencyCode; existing.IsActive = Company.IsActive;
            existing.UpdatedOn = DateTime.UtcNow; existing.UpdatedBy = cu.User?.Id;
        }
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
