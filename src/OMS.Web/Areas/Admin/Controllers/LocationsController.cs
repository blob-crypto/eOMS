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

[Area("Admin"), Route("Admin/Locations"), Authorize(Policy = "Locations")]
public class LocationsController(AppDbContext db) : OmsController
{
    static readonly Regex CodeRx = new("^[A-Z0-9._-]{1,50}$");

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var vm = new LocationIndexViewModel { Q = q };
        var sorts = new SortMap<Location>("name", false)
            .Add("locationid", l => l.LocationId).Add("name", l => l.LocationName).Add("description", l => l.Description)
            .Add("bins", l => l.Bins.Count).Add("stores", l => db.LocationStores.Count(c => c.LocationId == l.LocationId))
            .TieBreak(l => l.LocationId);
        vm.Sort = sorts.Resolve(sort, dir);
        (vm.Message, vm.IsError) = TakeFlash();
        var query = db.Locations.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(l => l.LocationId.Contains(q) || l.LocationName.Contains(q) || (l.Description != null && l.Description.Contains(q)));
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(l => new LocationIndexViewModel.Row(l.LocationId, l.LocationName, l.Description, l.Bins.Count, l.Bins.Count(b => b.IsActiveBin),
                db.LocationStores.Count(c => c.LocationId == l.LocationId)))
            .ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        var l = await db.Locations.FindAsync(id);
        if (l == null) return RedirectToAction(nameof(Index));
        if (await db.LocationBins.AnyAsync(b => b.LocationId == id)) Flash($"'{id}' still has bins. Remove its bins first (Setup > Bins).", true);
        else
        {
            db.LocationStores.RemoveRange(db.LocationStores.Where(c => c.LocationId == id));
            db.Locations.Remove(l); await db.SaveChangesAsync(); Flash($"Location '{id}' deleted.");
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task CheckDeleteAsync(LocationEditViewModel vm, string id) =>
        vm.DeleteBlocked = await db.LocationBins.AnyAsync(b => b.LocationId == id) ? "This location cannot be deleted because it still has bins. Remove its bins first (Admin > Bins)." : null;

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new LocationEditViewModel();
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var l = await db.Locations.AsNoTracking().FirstOrDefaultAsync(x => x.LocationId == id);
        if (l == null) return NotFound();
        vm.Input = new LocationEditViewModel.InputModel { LocationId = l.LocationId, LocationName = l.LocationName, Description = l.Description };
        await CheckDeleteAsync(vm, l.LocationId);
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(LocationEditViewModel vm)
    {
        var id = vm.Input.LocationId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.LocationId");
        if (id.Length == 0) ModelState.AddModelError("Input.LocationId", "Location ID is required.");
        else if (vm.Creating && !CodeRx.IsMatch(id)) ModelState.AddModelError("Input.LocationId", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (vm.Creating && await db.Locations.AnyAsync(x => x.LocationId == id)) ModelState.AddModelError("Input.LocationId", "This Location ID already exists.");

        Location? loc = null;
        if (!vm.Creating) { loc = await db.Locations.FirstOrDefaultAsync(x => x.LocationId == id); if (loc == null) return NotFound(); }
        if (!ModelState.IsValid) { vm.Input.LocationId = id; if (!vm.Creating) await CheckDeleteAsync(vm, id); return View(vm); }

        if (vm.Creating) { loc = new Location { LocationId = id }; db.Locations.Add(loc); }
        loc!.LocationName = vm.Input.LocationName.Trim();
        loc.Description = vm.Input.Description?.Trim();
        await db.SaveChangesAsync();
        return RedirectBack();
    }
}
