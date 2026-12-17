using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Controllers;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("Admin/Roles"), Authorize(Policy = "Roles")]
public class RolesController(AppDbContext db) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var vm = new RoleIndexViewModel { Q = q };
        var sorts = new SortMap<AppRole>("role", false)
            .Add("role", r => r.Id).Add("description", r => r.Description).Add("modules", r => r.Modules.Count)
            .Add("users", r => db.Users.Count(u => u.RoleId == r.Id))
            .TieBreak(r => r.Id);
        vm.Sort = sorts.Resolve(sort, dir);
        (vm.Message, vm.IsError) = TakeFlash();
        var query = db.Roles.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(r => r.Id.Contains(q) || (r.Description != null && r.Description.Contains(q)));
        var (roles, pager) = await sorts.Apply(query.Include(r => r.Modules).ThenInclude(m => m.Module), vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.Pager = pager;
        var counts = await db.Users.AsNoTracking().Where(u => u.RoleId != null).GroupBy(u => u.RoleId!).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        vm.Items = roles.Select(r => new RoleIndexViewModel.Row(r.Id, r.Name!, r.Description,
            r.Modules.Select(m => m.Module.Name).OrderBy(n => n).ToList(), counts.GetValueOrDefault(r.Id))).ToList();
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        var role = await db.Roles.FindAsync(id);
        if (role?.Id == AppRole.SuperAdminRole) { Flash("The SUPERADMIN role is built in and cannot be deleted.", true); return RedirectToAction(nameof(Index)); }
        if (role == null) return RedirectToAction(nameof(Index));
        if (await db.Users.AnyAsync(u => u.RoleId == id)) Flash("This role is assigned to users and cannot be deleted. Deactivate it instead.", true);
        else { db.Roles.Remove(role); await db.SaveChangesAsync(); Flash($"Role '{role.Name}' deleted."); }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadModulesAsync(RoleEditViewModel vm, HashSet<string> selected)
    {
        vm.Modules = (await db.Modules.AsNoTracking().Where(m => !m.IsAdmin).OrderBy(m => m.ModuleGroup).ThenBy(m => m.ModuleId).ToListAsync())
            .Select(m => new RoleEditViewModel.ModuleRow { ModuleId = m.ModuleId, Name = m.Name, Group = m.ModuleGroup, IsAvailable = m.IsAvailable, Selected = selected.Contains(m.ModuleId) }).ToList();
    }

    private async Task CheckDeleteAsync(RoleEditViewModel vm) =>
        vm.DeleteBlocked = await db.Users.AnyAsync(u => u.RoleId == vm.RoleId) ? "This role cannot be deleted because users still hold it. Give those users another role first." : null;

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new RoleEditViewModel();
        var selected = new HashSet<string>();
        if (id != null)
        {
            var r = await db.Roles.AsNoTracking().Include(x => x.Modules).FirstOrDefaultAsync(x => x.Id == id);
            if (r == null) return NotFound();
            if (r.Id == AppRole.SuperAdminRole) return RedirectToAction(nameof(Index));
            vm.RoleId = r.Id;
            vm.Input = new RoleEditViewModel.InputModel { Name = r.Name!, Description = r.Description };
            selected = r.Modules.Select(m => m.ModuleId).ToHashSet();
            await CheckDeleteAsync(vm);
        }
        await LoadModulesAsync(vm, selected);
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(RoleEditViewModel vm)
    {
        if (vm.RoleId == AppRole.SuperAdminRole) return RedirectToAction(nameof(Index));   // built in
        // The role name is the key: it can be set only when the role is created.
        var name = vm.IsNew ? vm.Input.Name.Trim() : vm.RoleId!;
        if (await db.Roles.AnyAsync(r => r.Id == name && r.Id != vm.RoleId))
            ModelState.AddModelError("Input.Name", "A role with this name already exists.");

        var valid = await db.Modules.Where(m => !m.IsAdmin).Select(m => m.ModuleId).ToListAsync();
        var selected = vm.Modules.Where(m => m.Selected && valid.Contains(m.ModuleId)).Select(m => m.ModuleId).Distinct().ToHashSet();
        if (!ModelState.IsValid) { await LoadModulesAsync(vm, selected); if (!vm.IsNew) await CheckDeleteAsync(vm); return View(vm); }

        AppRole role;
        if (vm.IsNew) { role = new AppRole(); db.Roles.Add(role); }
        else
        {
            role = await db.Roles.Include(r => r.Modules).FirstOrDefaultAsync(r => r.Id == vm.RoleId) ?? null!;
            if (role == null) return NotFound();
        }
        if (vm.IsNew) role.Name = name;
        role.Description = string.IsNullOrWhiteSpace(vm.Input.Description) ? null : vm.Input.Description.Trim();

        db.RemoveRange(role.Modules.Where(m => !selected.Contains(m.ModuleId)));
        foreach (var mid in selected.Where(mid => role.Modules.All(m => m.ModuleId != mid)))
            role.Modules.Add(new RoleModule { ModuleId = mid });
        await db.SaveChangesAsync();
        return RedirectBack();
    }
}
