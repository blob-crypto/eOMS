using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Setup → Carriers: maintenance of tblCarrierConfigAramex / Parxl / SingPost / SPX (key CarrierId + CompanyId). The rows of the current
/// company are editable; the shared DEFAULT rows are for Super Admins only. The page shows credentials, so it is never cached.</summary>
[Route("Carriers/{carrier}"), Authorize(Policy = "Carriers")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CarriersController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string carrier)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        var companies = await CompaniesAsync();
        var vm = new CarrierIndexViewModel { Company = cu.CurrentCompany!, Carrier = c, Rows = await CarrierConfig.ListAsync(db, c, companies) };
        (vm.Message, vm.IsError) = TakeFlash();
        return View(vm);
    }

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string carrier, string? carrierId, string? companyId)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        var companies = await CompaniesAsync();
        var vm = new CarrierEditViewModel { Company = cu.CurrentCompany!, Carrier = c, Companies = companies };
        if (string.IsNullOrEmpty(carrierId) && string.IsNullOrEmpty(companyId)) { vm.Creating = true; return View(vm); }
        if (!companies.Contains(companyId ?? "")) return NotFound();
        var row = await CarrierConfig.ReadAsync(db, c, carrierId ?? "", companyId!);
        if (row == null) return NotFound();
        (vm.CarrierId, vm.CompanyId, vm.Values) = (carrierId!, companyId!, row);
        return View(vm);
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(string carrier, string carrierId, string companyId, bool creating, Dictionary<string, string?> values)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        var companies = await CompaniesAsync();
        carrierId = (carrierId ?? "").Trim(); companyId = (companyId ?? "").Trim();
        if (!companies.Contains(companyId) && !(creating && companyId == "")) return NotFound();
        var posted = values.ToDictionary(v => v.Key, v => v.Value ?? "");
        var (changes, errors) = CarrierConfig.Parse(c, posted);
        if (creating)
        {
            if (carrierId == "") errors.Add("Carrier ID is required.");
            else if (carrierId.Length > 50) errors.Add("Carrier ID is longer than 50 characters.");
            if (companyId == "") errors.Add("Company is required.");
            else if (carrierId != "" && await CarrierConfig.ExistsAsync(db, c, carrierId, companyId)) errors.Add($"'{carrierId}' already exists for company {companyId}.");
        }
        else if (!await CarrierConfig.ExistsAsync(db, c, carrierId, companyId)) return NotFound();
        if (errors.Count > 0)
        {
            var vm = new CarrierEditViewModel { Company = cu.CurrentCompany!, Carrier = c, Creating = creating, CarrierId = carrierId, CompanyId = companyId, Companies = companies, Values = posted };
            (vm.Message, vm.IsError) = (string.Join(" ", errors) + " Nothing was saved.", true);
            return View(vm);
        }
        await CarrierConfig.SaveAsync(db, c, carrierId, companyId, changes, cu.User?.Id ?? "");
        Flash($"{c.Name} '{carrierId}' for company {companyId} saved.");
        return RedirectBack("Index", new { carrier = c.Slug });
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string carrier, string carrierId, string companyId)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        if (!(await CompaniesAsync()).Contains(companyId ?? "")) return NotFound();
        await CarrierConfig.DeleteAsync(db, c, carrierId ?? "", companyId!);
        Flash($"{c.Name} '{carrierId}' for company {companyId} deleted.");
        return RedirectToAction(nameof(Index), new { carrier = c.Slug });
    }

    /// <summary>The company IDs the user may work with: the current company, and DEFAULT for a Super Admin.</summary>
    private async Task<List<string>> CompaniesAsync()
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var companies = new List<string> { cid };
        if (cu.IsSuperAdmin) companies.Insert(0, CarrierConfig.DefaultCompany);
        return companies;
    }
}
