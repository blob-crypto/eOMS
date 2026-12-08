using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Controllers;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Areas.Admin.Controllers;

/// <summary>Maintains tblCountry (global reference list: country name, ISO 2-letter code, currency). Name and code are the key and
/// cannot change after creation; a country whose code is in use cannot be deleted.</summary>
[Area("Admin"), Route("Admin/Countries"), Authorize(Policy = "SuperAdmin")]
public class CountriesController(AppDbContext db, CompanyMasterStore master) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var vm = new CountryIndexViewModel { Q = q };
        (vm.Message, vm.IsError) = TakeFlash();
        var sorts = new SortMap<CountryInfo>("country", false)
            .Add("country", c => c.Country).Add("code", c => c.CountryCode).Add("currency", c => c.CurrencyCode)
            .TieBreak(c => c.CountryCode);
        vm.Sort = sorts.Resolve(sort, dir);
        var query = db.Countries.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(c => c.Country.Contains(q) || c.CountryCode.Contains(q) || c.CurrencyCode!.Contains(q));
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(c => new CountryIndexViewModel.Row(c.Country, c.CountryCode, c.CurrencyCode)).ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    /// <summary>Where a country code is still used (stored as a code, so name-only uses on orders do not block it).</summary>
    private async Task<string?> UsedByAsync(string code)
    {
        if (await db.Items.AnyAsync(i => i.CountryOfOrigin == code)) return "items (country of origin)";
        if (await db.Companies.AnyAsync(c => c.CountryCode == code)) return "companies";
        if (await db.ShipTos.AnyAsync(s => s.CountryCode == code)) return "Ship-To addresses";
        if (await db.Suppliers.AnyAsync(s => s.CountryCode == code)) return "suppliers";
        if (string.Equals((await master.GetAsync())?.CountryCode, code, StringComparison.OrdinalIgnoreCase)) return "the company master";
        return null;
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        var c = await db.Countries.FirstOrDefaultAsync(x => x.CountryCode == id);
        if (c == null) return RedirectToAction(nameof(Index));
        if (await UsedByAsync(c.CountryCode) is { } usedBy) Flash($"{c.Country} ({c.CountryCode}) is used by {usedBy} and cannot be deleted.", true);
        else { db.Countries.Remove(c); await db.SaveChangesAsync(); Flash($"Country {c.Country} ({c.CountryCode}) deleted."); }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new CountryEditViewModel();
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var c = await db.Countries.AsNoTracking().FirstOrDefaultAsync(x => x.CountryCode == id);
        if (c == null) return NotFound();
        vm.Input = new CountryEditViewModel.InputModel { Country = c.Country, CountryCode = c.CountryCode, CurrencyCode = c.CurrencyCode };
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id, CountryEditViewModel vm)
    {
        var currency = (vm.Input.CurrencyCode ?? "").Trim().ToUpperInvariant();
        if (currency.Length > 0 && !Regex.IsMatch(currency, "^[A-Z]{3}$")) ModelState.AddModelError("Input.CurrencyCode", "Use 3 letters (e.g. SGD), or leave it blank.");

        CountryInfo? c;
        if (vm.Creating)
        {
            var name = vm.Input.Country.Trim();
            var code = vm.Input.CountryCode.Trim().ToUpperInvariant();
            if (name.Length == 0) ModelState.AddModelError("Input.Country", "Country is required.");
            else if (await db.Countries.AnyAsync(x => x.Country == name)) ModelState.AddModelError("Input.Country", "This country already exists.");
            if (!Regex.IsMatch(code, "^[A-Z]{2}$")) ModelState.AddModelError("Input.CountryCode", "Use 2 letters (e.g. SG).");
            else if (await db.Countries.AnyAsync(x => x.CountryCode == code)) ModelState.AddModelError("Input.CountryCode", "This country code already exists.");
            vm.Input.Country = name; vm.Input.CountryCode = code; vm.Input.CurrencyCode = currency;
            if (!ModelState.IsValid) return View(vm);
            c = new CountryInfo { Country = name, CountryCode = code };
            db.Countries.Add(c);
        }
        else
        {
            // Name and code are the key: only the currency is taken from the form.
            c = await db.Countries.FirstOrDefaultAsync(x => x.CountryCode == id);
            if (c == null) return NotFound();
            vm.Input.Country = c.Country; vm.Input.CountryCode = c.CountryCode; vm.Input.CurrencyCode = currency;
            if (!ModelState.IsValid) return View(vm);
        }
        c.CurrencyCode = currency;
        await db.SaveChangesAsync();
        Flash($"Country {c.Country} ({c.CountryCode}) saved.");
        return RedirectToAction(nameof(Index));
    }
}
