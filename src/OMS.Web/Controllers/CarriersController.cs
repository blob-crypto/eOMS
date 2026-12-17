using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Setup → Carriers: maintenance of tblConfigCarrierAramex / Parxl / SingPost / SPX (key CarrierId + StoreId). The rows of the current
/// company's stores are editable; the shared DEFAULT rows are for Super Admins only. The page shows credentials, so it is never cached.</summary>
[Route("Carriers/{carrier}"), Authorize(Policy = "Carriers")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class CarriersController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string carrier)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        var stores = await StoresAsync();
        var vm = new CarrierIndexViewModel { Company = cu.CurrentCompany!, Carrier = c, Rows = await CarrierConfig.ListAsync(db, c, stores) };
        (vm.Message, vm.IsError) = TakeFlash();
        return View(vm);
    }

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string carrier, string? carrierId, string? storeId)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        var stores = await StoresAsync();
        var vm = new CarrierEditViewModel { Company = cu.CurrentCompany!, Carrier = c, Stores = stores };
        if (string.IsNullOrEmpty(carrierId) && string.IsNullOrEmpty(storeId)) { vm.Creating = true; return View(vm); }
        if (!stores.Contains(storeId ?? "")) return NotFound();
        var row = await CarrierConfig.ReadAsync(db, c, carrierId ?? "", storeId!);
        if (row == null) return NotFound();
        (vm.CarrierId, vm.StoreId, vm.Values) = (carrierId!, storeId!, row);
        return View(vm);
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(string carrier, string carrierId, string storeId, bool creating, Dictionary<string, string?> values)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        var stores = await StoresAsync();
        carrierId = (carrierId ?? "").Trim(); storeId = (storeId ?? "").Trim();
        if (!stores.Contains(storeId) && !(creating && storeId == "")) return NotFound();
        var posted = values.ToDictionary(v => v.Key, v => v.Value ?? "");
        var (changes, errors) = CarrierConfig.Parse(c, posted);
        if (creating)
        {
            if (carrierId == "") errors.Add("Carrier ID is required.");
            else if (carrierId.Length > 100) errors.Add("Carrier ID is longer than 100 characters.");
            if (storeId == "") errors.Add("Store is required.");
            else if (carrierId != "" && await CarrierConfig.ExistsAsync(db, c, carrierId, storeId)) errors.Add($"'{carrierId}' already exists for store {storeId}.");
        }
        else if (!await CarrierConfig.ExistsAsync(db, c, carrierId, storeId)) return NotFound();
        if (errors.Count > 0)
        {
            var vm = new CarrierEditViewModel { Company = cu.CurrentCompany!, Carrier = c, Creating = creating, CarrierId = carrierId, StoreId = storeId, Stores = stores, Values = posted };
            (vm.Message, vm.IsError) = (string.Join(" ", errors) + " Nothing was saved.", true);
            return View(vm);
        }
        await CarrierConfig.SaveAsync(db, c, carrierId, storeId, changes, cu.User?.Id ?? "");
        Flash($"{c.Name} '{carrierId}' for store {storeId} saved.");
        return RedirectBack("Index", new { carrier = c.Slug });
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string carrier, string carrierId, string storeId)
    {
        var c = CarrierConfig.For(carrier);
        if (c == null) return NotFound();
        if (!(await StoresAsync()).Contains(storeId ?? "")) return NotFound();
        await CarrierConfig.DeleteAsync(db, c, carrierId ?? "", storeId!);
        Flash($"{c.Name} '{carrierId}' for store {storeId} deleted.");
        return RedirectToAction(nameof(Index), new { carrier = c.Slug });
    }

    /// <summary>The store IDs the user may work with: the current company's stores, and DEFAULT for a Super Admin.</summary>
    private async Task<List<string>> StoresAsync()
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var stores = await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.StoreId).Select(s => s.StoreId).ToListAsync();
        if (cu.IsSuperAdmin) stores.Insert(0, CarrierConfig.DefaultStore);
        return stores;
    }
}
