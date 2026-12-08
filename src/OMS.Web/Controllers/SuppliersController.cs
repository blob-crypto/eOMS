using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Company suppliers (tblCompanySupplier); same fields and rules as Ship-To.</summary>
[Route("Suppliers"), Authorize(Policy = "Suppliers")]
public class SuppliersController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? country, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new SupplierIndexViewModel { Company = cu.CurrentCompany!, Q = q, Country = country };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var query = db.Suppliers.AsNoTracking().Where(s => s.CompanyId == cid);
        var sorts = new SortMap<Models.Supplier>("id", false)
            .Add("id", s => s.SupplierId).Add("name", s => s.Name).Add("contact", s => s.ContactPerson).Add("address", s => s.Address1)
            .TieBreak(s => s.SupplierId);
        vm.Sort = sorts.Resolve(sort, dir);
        vm.Countries = await query.Where(s => s.Country != "").Select(s => s.Country!).Distinct().OrderBy(c => c).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(s => s.SupplierId.Contains(q) || s.Name.Contains(q) || s.ContactPerson!.Contains(q)
                || s.Address1!.Contains(q) || s.Address2!.Contains(q) || s.City!.Contains(q) || s.State!.Contains(q) || s.PostalCode!.Contains(q));
        if (!string.IsNullOrEmpty(country)) query = query.Where(s => s.Country == country);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(s => new SupplierIndexViewModel.Row(s.SupplierId, s.Name, s.ContactPerson, s.Phone, s.Email, s.Address1, s.Address2, s.City, s.State, s.PostalCode, s.Country))
            .ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var s = await db.Suppliers.FirstOrDefaultAsync(x => x.CompanyId == cid && x.SupplierId == id);
        if (s == null) Flash("Supplier not found.", true);
        else { db.Suppliers.Remove(s); await db.SaveChangesAsync(); Flash($"Supplier '{id}' deleted."); }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadContextAsync(SupplierEditViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        vm.Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new SupplierEditViewModel();
        await LoadContextAsync(vm);
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var s = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == vm.Company.CompanyId && x.SupplierId == id);
        if (s == null) return NotFound();
        vm.Input = new SupplierEditViewModel.InputModel { SupplierId = s.SupplierId, Name = s.Name, ContactPerson = s.ContactPerson, Email = s.Email, Phone = s.Phone,
            Address1 = s.Address1, Address2 = s.Address2, City = s.City, State = s.State, PostalCode = s.PostalCode, Country = s.Country, CountryCode = s.CountryCode };
        vm.UpdatedOn = s.UpdatedOn; vm.UpdatedBy = s.UpdatedBy;
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(SupplierEditViewModel vm)
    {
        await LoadContextAsync(vm);
        var input = vm.Input;
        var cid = vm.Company.CompanyId;
        var id = input.SupplierId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.SupplierId"); ModelState.Remove("Input.Country"); ModelState.Remove("Input.CountryCode");
        if (id.Length == 0) ModelState.AddModelError("Input.SupplierId", "Supplier ID is required.");
        else if (vm.Creating && !IdRx.IsMatch(id)) ModelState.AddModelError("Input.SupplierId", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (vm.Creating && id.Length > 0 && await db.Suppliers.AnyAsync(x => x.CompanyId == cid && x.SupplierId == id))
            ModelState.AddModelError("Input.SupplierId", "This Supplier ID already exists in this company.");

        // Country is picked from tblCountry; the (disabled, unposted) code is derived from it.
        input.Country = string.IsNullOrWhiteSpace(input.Country) ? null : input.Country.Trim();
        input.CountryCode = null;
        if (input.Country != null)
        {
            var hit = vm.Countries.FirstOrDefault(c => c.Country == input.Country);
            if (hit != null) input.CountryCode = hit.CountryCode;
            else ModelState.AddModelError("Input.Country", "Choose a country from the list.");
        }
        else ModelState.AddModelError("Input.Country", "Country is required.");

        Models.Supplier? s = null;
        if (!vm.Creating)
        {
            s = await db.Suppliers.FirstOrDefaultAsync(x => x.CompanyId == cid && x.SupplierId == id);
            if (s == null) return NotFound();
        }
        if (!ModelState.IsValid) { input.SupplierId = id; return View(vm); }

        if (vm.Creating) { s = new Models.Supplier { CompanyId = cid, SupplierId = id }; db.Suppliers.Add(s); }
        s!.Name = input.Name.Trim();
        s.ContactPerson = input.ContactPerson?.Trim(); s.Email = input.Email?.Trim(); s.Phone = input.Phone?.Trim();
        s.Address1 = input.Address1?.Trim(); s.Address2 = input.Address2?.Trim(); s.City = input.City?.Trim(); s.State = input.State?.Trim(); s.PostalCode = input.PostalCode?.Trim();
        s.Country = input.Country; s.CountryCode = input.CountryCode;
        s.UpdatedOn = DateTime.UtcNow; s.UpdatedBy = cu.User?.Id;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
