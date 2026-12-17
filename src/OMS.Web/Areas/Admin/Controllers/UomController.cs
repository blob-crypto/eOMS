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

[Area("Admin"), Route("Admin/Uom"), Authorize(Policy = "Uom")]
public class UomController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var vm = new UomIndexViewModel { Q = q, Status = status };
        // "Items" counts the items using the unit as base unit plus the item conversions using it, as the grid shows.
        var sorts = new SortMap<UnitOfMeasure>("uom", false)
            .Add("uom", u => u.UOM).Add("description", u => u.Description)
            .Add("items", u => db.Items.Count(i => i.UOM == u.UOM) + db.ItemUoms.Count(c => c.UOM == u.UOM)).Add("status", u => u.IsActive)
            .TieBreak(u => u.UOM);
        vm.Sort = sorts.Resolve(sort, dir);
        (vm.Message, vm.IsError) = TakeFlash();
        var counts = (await db.Items.AsNoTracking().Select(i => i.UOM).Concat(db.ItemUoms.AsNoTracking().Select(c => c.UOM)).ToListAsync()).GroupBy(u => u).ToDictionary(g => g.Key, g => g.Count());
        var query = db.Uoms.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.UOM.Contains(q) || (u.Description != null && u.Description.Contains(q)));
        if (status == "active") query = query.Where(u => u.IsActive);
        if (status == "inactive") query = query.Where(u => !u.IsActive);
        var (list, pager) = await sorts.Apply(query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.Pager = pager;
        vm.Items = list.Select(u => new UomIndexViewModel.Row(u.UOM, u.Description, u.IsActive, counts.GetValueOrDefault(u.UOM))).ToList();
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        var u = await db.Uoms.FindAsync(id);
        if (u == null) return RedirectToAction(nameof(Index));
        if (await db.Items.AnyAsync(i => i.UOM == id) || await db.ItemUoms.AnyAsync(c => c.UOM == id)) Flash($"'{id}' is used by items and cannot be deleted. Deactivate it instead.", true);
        else { db.Uoms.Remove(u); await db.SaveChangesAsync(); Flash($"UOM '{id}' deleted."); }
        return RedirectToAction(nameof(Index));
    }

    private async Task CheckDeleteAsync(UomEditViewModel vm, string code) =>
        vm.DeleteBlocked = await db.Items.AnyAsync(i => i.UOM == code) || await db.ItemUoms.AnyAsync(c => c.UOM == code) ? "This unit cannot be deleted because items use it (as base unit or in a conversion). Deactivate it instead." : null;

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new UomEditViewModel();
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var u = await db.Uoms.AsNoTracking().FirstOrDefaultAsync(x => x.UOM == id);
        if (u == null) return NotFound();
        vm.Input = new UomEditViewModel.InputModel { UOM = u.UOM, Description = u.Description, IsActive = u.IsActive };
        await CheckDeleteAsync(vm, u.UOM);
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(UomEditViewModel vm)
    {
        await cu.LoadAsync();
        var code = vm.Input.UOM.Trim().ToUpperInvariant();
        ModelState.Remove("Input.UOM");
        if (code.Length == 0) ModelState.AddModelError("Input.UOM", "UOM is required.");
        else if (vm.Creating && !Regex.IsMatch(code, "^[A-Z0-9]{1,10}$")) ModelState.AddModelError("Input.UOM", "Use letters and numbers only (max 10).");
        if (vm.Creating && await db.Uoms.AnyAsync(u => u.UOM == code)) ModelState.AddModelError("Input.UOM", "This UOM already exists.");
        UnitOfMeasure? u = null;
        if (!vm.Creating) { u = await db.Uoms.FirstOrDefaultAsync(x => x.UOM == code); if (u == null) return NotFound(); }
        if (!ModelState.IsValid) { vm.Input.UOM = code; if (!vm.Creating) await CheckDeleteAsync(vm, code); return View(vm); }

        if (vm.Creating) { u = new UnitOfMeasure { UOM = code }; db.Uoms.Add(u); }
        u!.Description = vm.Input.Description?.Trim();
        u.IsActive = vm.Input.IsActive;
        u.UpdatedOn = DateTime.UtcNow; u.UpdatedBy = cu.User?.Id;
        await db.SaveChangesAsync();
        return RedirectBack();
    }
}
