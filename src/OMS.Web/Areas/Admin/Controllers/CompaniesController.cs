using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Controllers;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("Admin/Companies"), Authorize(Policy = "SuperAdmin")]
public class CompaniesController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var vm = new CompanyIndexViewModel { Q = q };
        (vm.Message, vm.IsError) = TakeFlash();
        var sorts = new SortMap<Models.Company>("name", false)
            .Add("companyid", c => c.CompanyId).Add("name", c => c.Name).Add("email", c => c.Email).Add("currency", c => c.CurrencyCode)
            .Add("status", c => c.IsActive)
            .TieBreak(c => c.CompanyId);
        vm.Sort = sorts.Resolve(sort, dir);
        var query = db.Companies.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(c => c.CompanyId.Contains(q) || c.Name.Contains(q));
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new CompanyEditViewModel { Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync() };
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var c = await db.Companies.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == id);
        if (c == null) return NotFound();
        vm.Company = c;
        vm.DeleteBlocked = await DeleteBlockedAsync(id);
        return View(vm);
    }

    /// <summary>What still belongs to the company (null = nothing, so it may be deleted). Users' access links are not data and go with it.</summary>
    private async Task<string?> DeleteBlockedAsync(string id)
    {
        var used = new List<string>();
        if (await db.CompanyStores.AnyAsync(x => x.CompanyId == id)) used.Add("stores");
        if (await db.CompanyWebStores.AnyAsync(x => x.CompanyId == id)) used.Add("web stores");
        if (await db.ShipTos.AnyAsync(x => x.CompanyId == id)) used.Add("ship-tos");
        if (await db.Suppliers.AnyAsync(x => x.CompanyId == id)) used.Add("suppliers");
        if (await db.Brands.AnyAsync(x => x.CompanyId == id)) used.Add("brands");
        if (await db.Items.AnyAsync(x => x.CompanyId == id)) used.Add("items");
        if (await db.SalesHeaders.AnyAsync(x => x.CompanyId == id)) used.Add("sales orders");
        if (await db.SalesHeaderDrafts.AnyAsync(x => x.CompanyId == id)) used.Add("draft sales orders");
        if (await db.PurchaseHeaders.AnyAsync(x => x.CompanyId == id)) used.Add("purchase orders");
        if (await db.PurchaseHeaderDrafts.AnyAsync(x => x.CompanyId == id)) used.Add("draft purchase orders");
        if (await db.RmaHeaders.AnyAsync(x => x.CompanyId == id)) used.Add("customer returns");
        if (await db.RtvHeaders.AnyAsync(x => x.CompanyId == id)) used.Add("returns to vendor");
        return used.Count == 0 ? null : "This company cannot be deleted because it still has " + string.Join(", ", used) + ".";
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        var company = await db.Companies.FirstOrDefaultAsync(c => c.CompanyId == id);
        if (company == null) return RedirectToAction(nameof(Index));
        var blocked = await DeleteBlockedAsync(id);
        if (blocked != null) { Flash(blocked, true); return RedirectToAction(nameof(Index)); }
        db.UserCompanies.RemoveRange(await db.UserCompanies.Where(u => u.CompanyId == id).ToListAsync());
        db.Companies.Remove(company);
        await db.SaveChangesAsync();
        Flash($"Company '{id}' deleted.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(CompanyEditViewModel vm)
    {
        var company = vm.Company;
        company.CompanyId = (company.CompanyId ?? "").Trim().ToUpperInvariant();
        ModelState.Remove("Company.CompanyId"); ModelState.Remove("Company.CurrencyCode");
        if (company.CompanyId.Length == 0) ModelState.AddModelError("Company.CompanyId", "Company ID is required.");
        else if (vm.Creating && !Regex.IsMatch(company.CompanyId, "^[A-Z0-9._-]{1,50}$"))
            ModelState.AddModelError("Company.CompanyId", "Use letters, numbers, dot, dash or underscore (max 50).");
        // Country is picked from tblCountry; the (disabled, unposted) country and currency codes are derived from it here.
        vm.Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
        company.Country = string.IsNullOrWhiteSpace(company.Country) ? null : company.Country.Trim();
        ModelState.Remove("Company.Country"); ModelState.Remove("Company.CountryCode");
        company.CountryCode = null;
        if (company.Country != null)
        {
            var hit = vm.Countries.FirstOrDefault(c => c.Country == company.Country);
            if (hit != null) company.CountryCode = hit.CountryCode;
            else ModelState.AddModelError("Company.Country", "Choose a country from the list.");
        }
        // A country without a currency (or none chosen) keeps the stored one; a new company starts as SGD.
        var currency = vm.Countries.FirstOrDefault(c => c.Country == company.Country)?.CurrencyCode;
        if (currency is not { Length: 3 })
            currency = (vm.Creating ? null : await db.Companies.Where(c => c.CompanyId == company.CompanyId).Select(c => c.CurrencyCode).FirstOrDefaultAsync()) ?? "SGD";
        company.CurrencyCode = currency;
        if (vm.Creating && await db.Companies.AnyAsync(c => c.CompanyId == company.CompanyId))
            ModelState.AddModelError("Company.CompanyId", "This Company ID is already used.");
        if (!ModelState.IsValid) { if (!vm.Creating) vm.DeleteBlocked = await DeleteBlockedAsync(company.CompanyId); return View(vm); }
        await cu.LoadAsync();

        if (vm.Creating)
        {
            company.UpdatedOn = DateTime.UtcNow;
            company.UpdatedBy = cu.User?.Id;
            db.Companies.Add(company);
        }
        else
        {
            var existing = await db.Companies.FindAsync(company.CompanyId);
            if (existing == null) return NotFound();
            existing.Name = company.Name; existing.Email = company.Email;
            existing.Phone = company.Phone;
            existing.Address1 = company.Address1; existing.Address2 = company.Address2; existing.City = company.City; existing.State = company.State; existing.PostalCode = company.PostalCode;
            existing.Country = company.Country; existing.CountryCode = company.CountryCode;
            existing.CurrencyCode = company.CurrencyCode; existing.IsActive = company.IsActive;
            existing.UpdatedOn = DateTime.UtcNow; existing.UpdatedBy = cu.User?.Id;
        }
        await db.SaveChangesAsync();
        return RedirectBack();
    }
}
