using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Controllers;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Areas.Admin.Controllers;

/// <summary>Maintains the single tblCompanyMaster row (the master company). Its currency code is the one the whole app shows.</summary>
[Area("Admin"), Route("Admin/CompanyMaster"), Authorize(Policy = "SuperAdmin")]
public class CompanyMasterController(AppDbContext db, CurrentUserContext cu, CompanyMasterStore store) : OmsController
{
    private async Task LoadListsAsync(CompanyMasterEditViewModel vm)
    {
        vm.Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
        vm.Currencies = vm.Countries.Select(c => c.CurrencyCode ?? "").Where(c => c.Length > 0).Distinct().OrderBy(c => c).ToList();
    }

    private static void ShowStored(CompanyMasterEditViewModel vm, CompanyMaster? m)
    {
        vm.Exists = m != null;
        if (m == null) return;
        vm.FullAddress = m.FullAddress; vm.CountryCode = m.CountryCode; vm.UpdatedBy = m.UpdatedBy; vm.UpdatedOn = m.UpdatedOn;
    }

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index()
    {
        var vm = new CompanyMasterEditViewModel { Message = TempData["Message"] as string };
        await LoadListsAsync(vm);
        var m = await store.GetAsync();
        ShowStored(vm, m);
        if (m != null)
            vm.Input = new CompanyMasterEditViewModel.InputModel
            {
                Name = m.Name, Email = m.Email, Phone = m.Phone, Address1 = m.Address1, Address2 = m.Address2, City = m.City, State = m.State,
                PostalCode = m.PostalCode, CurrencyCode = m.CurrencyCode,
                // The stored country may be typed differently (e.g. upper case); show the matching list entry.
                Country = vm.Countries.FirstOrDefault(c => string.Equals(c.Country, m.Country, StringComparison.OrdinalIgnoreCase)
                                                        || string.Equals(c.CountryCode, m.CountryCode, StringComparison.OrdinalIgnoreCase))?.Country ?? m.Country
            };
        return View(vm);
    }

    [HttpPost(""), HttpPost("Index", Order = 1)]
    public async Task<IActionResult> Index(CompanyMasterEditViewModel vm)
    {
        await cu.LoadAsync();
        await LoadListsAsync(vm);
        var i = vm.Input;
        var country = vm.Countries.FirstOrDefault(c => c.Country == i.Country?.Trim());
        if (!string.IsNullOrWhiteSpace(i.Country) && country == null) ModelState.AddModelError("Input.Country", "Choose a country from the list.");
        var currency = (i.CurrencyCode ?? "").Trim().ToUpperInvariant();
        if (currency.Length > 0 && !vm.Currencies.Contains(currency)) ModelState.AddModelError("Input.CurrencyCode", "Choose a currency code from the list.");
        if (!ModelState.IsValid) { ShowStored(vm, await store.GetAsync()); return View(vm); }

        static string T(string? s) => s?.Trim() ?? "";
        await store.SaveAsync(new CompanyMaster
        {
            Name = T(i.Name), Email = T(i.Email), Phone = T(i.Phone), Address1 = T(i.Address1), Address2 = T(i.Address2), City = T(i.City),
            State = T(i.State), PostalCode = T(i.PostalCode), Country = country!.Country, CountryCode = country.CountryCode, CurrencyCode = currency
        }, cu.User!.Id);
        TempData["Message"] = "Company master saved.";
        return RedirectToAction(nameof(Index));
    }
}
