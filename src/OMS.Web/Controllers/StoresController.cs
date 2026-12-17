using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Company stores (tblCompanyStore) and the locations each store may use.</summary>
[Route("Stores"), Authorize(Policy = "Stores")]
public class StoresController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new StoreIndexViewModel { Company = cu.CurrentCompany!, Q = q };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var query = db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == cid);
        var sorts = new SortMap<CompanyStore>("storeid", false)
            .Add("storeid", s => s.StoreId).Add("name", s => s.StoreName).Add("updated", s => s.UpdatedOn)
            .TieBreak(s => s.StoreId);
        vm.Sort = sorts.Resolve(sort, dir);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(s => s.StoreId.Contains(q) || s.StoreName!.Contains(q));
        var (stores, pager) = await sorts.Apply(query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.Pager = pager;
        var ids = stores.Select(s => s.StoreId).ToList();
        var links = await db.LocationStores.AsNoTracking().Where(l => ids.Contains(l.StoreId)).OrderBy(l => l.LocationId).ToListAsync();
        vm.Items = stores.Select(s => new StoreIndexViewModel.Row(s, string.Join(", ", links.Where(l => l.StoreId == s.StoreId).Select(l => l.LocationId)))).ToList();
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var s = await db.CompanyStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.StoreId == id);
        if (s == null) Flash("Store not found.", true);
        else if (await db.CompanyWebStores.AnyAsync(w => w.StoreId == id)) Flash($"Store '{id}' still has web stores. Delete those first.", true);
        else { db.CompanyStores.Remove(s); await db.SaveChangesAsync(); Flash($"Store '{id}' deleted."); }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadContextAsync(StoreEditViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        vm.AllLocations = await db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new StoreEditViewModel();
        await LoadContextAsync(vm);
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var s = await db.CompanyStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == vm.Company.CompanyId && x.StoreId == id);
        if (s == null) return NotFound();
        vm.Input = new StoreEditViewModel.InputModel { StoreId = s.StoreId, StoreName = s.StoreName, DescriptionOfGoods = s.DescriptionOfGoods };
        vm.UpdatedOn = s.UpdatedOn; vm.UpdatedBy = s.UpdatedBy;
        vm.SelectedLocations = await db.LocationStores.AsNoTracking().Where(x => x.StoreId == s.StoreId).Select(x => x.LocationId).ToListAsync();
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(StoreEditViewModel vm)
    {
        await LoadContextAsync(vm);
        var cid = vm.Company.CompanyId;
        var id = vm.Input.StoreId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.StoreId");
        if (id.Length == 0) ModelState.AddModelError("Input.StoreId", "Store ID is required.");
        else if (vm.Creating && !IdRx.IsMatch(id)) ModelState.AddModelError("Input.StoreId", "Use letters, numbers, dot, dash or underscore (max 50).");
        // StoreId is the table's only key, so it must be unique across every company.
        if (vm.Creating && id.Length > 0 && await db.CompanyStores.AnyAsync(x => x.StoreId == id))
            ModelState.AddModelError("Input.StoreId", "This Store ID is already used.");

        CompanyStore? s = null;
        if (!vm.Creating)
        {
            s = await db.CompanyStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.StoreId == id);
            if (s == null) return NotFound();
        }
        var validLocations = vm.AllLocations.Select(l => l.LocationId).ToHashSet();
        var wanted = vm.SelectedLocations.Where(validLocations.Contains).Distinct().ToList();
        if (!ModelState.IsValid) { vm.Input.StoreId = id; vm.SelectedLocations = wanted; return View(vm); }

        if (vm.Creating) { s = new CompanyStore { StoreId = id, CompanyId = cid }; db.CompanyStores.Add(s); }
        s!.StoreName = vm.Input.StoreName?.Trim();
        s.DescriptionOfGoods = vm.Input.DescriptionOfGoods?.Trim();
        s.UpdatedOn = DateTime.UtcNow; s.UpdatedBy = cu.User?.Id ?? "";
        // Locations this store may use: add the newly ticked ones, remove the unticked ones.
        var current = vm.Creating ? new List<LocationStore>() : await db.LocationStores.Where(x => x.StoreId == id).ToListAsync();
        db.LocationStores.RemoveRange(current.Where(x => !wanted.Contains(x.LocationId)));
        foreach (var lid in wanted.Where(w => current.All(x => x.LocationId != w)))
            db.LocationStores.Add(new LocationStore { LocationId = lid, StoreId = id });
        await db.SaveChangesAsync();
        return RedirectBack();
    }
}
