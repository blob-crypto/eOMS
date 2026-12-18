using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Setup → Carriers → Dimensions: tblCarrierDimensions (the user's own table, not in the EF model; key StoreId + DimensionName).
/// Same scoping as the carrier accounts: the current company's stores, and the shared DEFAULT rows for Super Admins only.</summary>
[Route("Carriers/Dimensions"), Authorize(Policy = "Carriers")]
public class CarrierDimensionsController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var stores = await StoresAsync();
        var rows = new List<CarrierDimension>();
        foreach (var s in stores) rows.AddRange(await RowsAsync(s));
        var vm = new CarrierDimensionIndexViewModel { Company = cu.CurrentCompany!, Rows = rows };
        (vm.Message, vm.IsError) = TakeFlash();
        return View(vm);
    }

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string? storeId, string? name)
    {
        var stores = await StoresAsync();
        var vm = new CarrierDimensionEditViewModel { Company = cu.CurrentCompany!, Stores = stores };
        if (string.IsNullOrEmpty(storeId) && string.IsNullOrEmpty(name)) { vm.Creating = true; return View(vm); }
        var row = await FindAsync(stores, storeId, name);
        if (row == null) return NotFound();
        vm.Input = row;
        return View(vm);
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(CarrierDimensionEditViewModel vm)
    {
        var stores = await StoresAsync();
        var i = vm.Input;
        i.StoreId = (i.StoreId ?? "").Trim(); i.DimensionName = (i.DimensionName ?? "").Trim();
        if (i.StoreId != "" && !stores.Contains(i.StoreId)) return NotFound();
        if (i.QuantityTo < i.QuantityFrom) ModelState.AddModelError("Input.QuantityTo", "Quantity to must not be less than Quantity from.");
        var existing = await FindAsync(stores, i.StoreId, i.DimensionName);
        if (vm.Creating && existing != null) ModelState.AddModelError("", $"'{i.DimensionName}' already exists for store {i.StoreId}.");
        if (!vm.Creating && existing == null) return NotFound();
        if (!ModelState.IsValid)
        {
            (vm.Company, vm.Stores) = (cu.CurrentCompany!, stores);
            return View(vm);
        }
        if (vm.Creating)
            await db.Database.ExecuteSqlAsync($"INSERT INTO dbo.tblCarrierDimensions (StoreId, DimensionName, LengthCm, WidthCm, HeightCm, WeightKg, QuantityFrom, QuantityTo) VALUES ({i.StoreId}, {i.DimensionName}, {i.LengthCm}, {i.WidthCm}, {i.HeightCm}, {i.WeightKg}, {i.QuantityFrom}, {i.QuantityTo})");
        else
            await db.Database.ExecuteSqlAsync($"UPDATE dbo.tblCarrierDimensions SET LengthCm = {i.LengthCm}, WidthCm = {i.WidthCm}, HeightCm = {i.HeightCm}, WeightKg = {i.WeightKg}, QuantityFrom = {i.QuantityFrom}, QuantityTo = {i.QuantityTo} WHERE StoreId = {i.StoreId} AND DimensionName = {i.DimensionName}");
        Flash($"Dimension '{i.DimensionName}' for store {i.StoreId} saved.");
        return RedirectBack("Index");
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string storeId, string name)
    {
        if (!(await StoresAsync()).Contains(storeId ?? "")) return NotFound();
        await db.Database.ExecuteSqlAsync($"DELETE FROM dbo.tblCarrierDimensions WHERE StoreId = {storeId} AND DimensionName = {name}");
        Flash($"Dimension '{name}' for store {storeId} deleted.");
        return RedirectToAction(nameof(Index));
    }

    private Task<List<CarrierDimension>> RowsAsync(string storeId) =>
        db.Database.SqlQuery<CarrierDimension>($"SELECT StoreId, DimensionName, LengthCm, WidthCm, HeightCm, WeightKg, QuantityFrom, QuantityTo FROM dbo.tblCarrierDimensions WHERE StoreId = {storeId} ORDER BY DimensionName OFFSET 0 ROWS")
            .ToListAsync();

    private async Task<CarrierDimension?> FindAsync(List<string> stores, string? storeId, string? name) =>
        stores.Contains(storeId ?? "") ? (await RowsAsync(storeId!)).FirstOrDefault(r => r.DimensionName.Equals(name, StringComparison.OrdinalIgnoreCase)) : null;

    private async Task<List<string>> StoresAsync()
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var stores = await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.StoreId).Select(s => s.StoreId).ToListAsync();
        if (cu.IsSuperAdmin) stores.Insert(0, CarrierConfig.DefaultStore);
        return stores;
    }
}
