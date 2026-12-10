using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Controllers;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using CompanyRow = OMS.Web.ViewModels.UserEditViewModel.CompanyRow;

namespace OMS.Web.Areas.Admin.Controllers;

/// <summary>Users: Super Admins see everyone; Company Admins only non-Super-Admin users of the companies they administer.</summary>
[Area("Admin"), Route("Admin/Users"), Authorize(Policy = "UserAdmin")]
public class UsersController(AppDbContext db, UserManager<ApplicationUser> um, CurrentUserContext cu) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? companyId, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new UserIndexViewModel { Q = q, CompanyId = companyId, Status = status, CurrentUserId = cu.User!.Id, IsSuperAdmin = cu.IsSuperAdmin, AdminCompanyIds = cu.AdminCompanyIds };
        (vm.Message, vm.IsError) = TakeFlash();
        var query = db.Users.AsNoTracking().AsQueryable();
        // Type: Super Admin, then Company Admin, then User (ascending).
        var sorts = new SortMap<ApplicationUser>("name", false)
            .Add("userid", u => u.Id).Add("name", u => u.FullName)
            .Add("type", u => u.IsSuperAdmin ? 0 : u.Companies.Any(c => c.IsCompanyAdmin) ? 1 : 2)
            .Add("role", u => u.RoleId).Add("status", u => u.IsActive)
            .TieBreak(u => u.Id);
        vm.Sort = sorts.Resolve(sort, dir);
        if (cu.IsSuperAdmin)
            vm.CompanyOptions = await db.Companies.AsNoTracking().OrderBy(c => c.Name).ToListAsync();
        else
        {
            var ids = cu.AdminCompanyIds;
            vm.CompanyOptions = await db.Companies.AsNoTracking().Where(c => ids.Contains(c.CompanyId)).OrderBy(c => c.Name).ToListAsync();
            query = query.Where(u => !u.IsSuperAdmin && u.Companies.Any(c => ids.Contains(c.CompanyId)));
        }
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(u => u.Id.Contains(q) || u.FullName.Contains(q) || (u.Email != null && u.Email.Contains(q)));
        if (!string.IsNullOrEmpty(companyId)) query = query.Where(u => u.Companies.Any(c => c.CompanyId == companyId));
        if (status == "active") query = query.Where(u => u.IsActive);
        if (status == "inactive") query = query.Where(u => !u.IsActive);

        (vm.Items, vm.Pager) = await sorts.Apply(query.Include(u => u.Companies).ThenInclude(c => c.Company), vm.Sort).ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var u = await db.Users.Include(x => x.Companies).FirstOrDefaultAsync(x => x.Id == id);
        if (u == null) return RedirectToAction(nameof(Index));
        if (!UserIndexViewModel.CanDelete(u, cu.User!.Id, cu.IsSuperAdmin, cu.AdminCompanyIds)) { Flash("You cannot delete this user.", true); return RedirectToAction(nameof(Index)); }
        if (u.IsSuperAdmin && !await db.Users.AnyAsync(x => x.IsSuperAdmin && x.IsActive && x.Id != u.Id))
        { Flash("At least one active Super Admin must remain.", true); return RedirectToAction(nameof(Index)); }

        db.Users.Remove(u);   // company links and role assignments cascade
        await db.SaveChangesAsync();
        Flash($"User '{u.UserName}' deleted.");
        return RedirectToAction(nameof(Index));
    }

    // Companies this admin may grant.
    private async Task<List<Company>> GrantableCompaniesAsync() =>
        cu.IsSuperAdmin
            ? await db.Companies.AsNoTracking().OrderBy(c => c.Name).ToListAsync()
            : await db.Companies.AsNoTracking().Where(c => cu.AdminCompanyIds.Contains(c.CompanyId)).OrderBy(c => c.Name).ToListAsync();

    // Roles this admin may grant: Super Admin any; Company Admin only roles whose modules they hold themselves. SUPERADMIN is never offered.
    private async Task<List<AppRole>> GrantableRolesAsync()
    {
        var roles = await db.Roles.AsNoTracking().Where(r => r.Id != AppRole.SuperAdminRole).Include(r => r.Modules).ThenInclude(m => m.Module)
            .OrderBy(r => r.Id).ToListAsync();
        return cu.IsSuperAdmin ? roles : roles.Where(r => r.Modules.All(m => cu.ModuleKeys.Contains(m.ModuleId))).ToList();
    }

    private async Task<ApplicationUser?> LoadTargetAsync(string id)
    {
        var u = await db.Users.Include(x => x.Companies).FirstOrDefaultAsync(x => x.Id == id);
        if (u == null) return null;
        if (cu.IsSuperAdmin) return u;
        if (u.IsSuperAdmin || !u.Companies.Any(c => cu.AdminCompanyIds.Contains(c.CompanyId))) return null;
        return u;
    }

    private async Task FillNamesAsync(UserEditViewModel vm, ApplicationUser? target)
    {
        var companies = await GrantableCompaniesAsync();
        var roles = await GrantableRolesAsync();
        var postedC = vm.Companies.ToDictionary(c => c.CompanyId);
        vm.Companies = companies.Select(c => new CompanyRow { CompanyId = c.CompanyId, Name = c.Name,
            Selected = postedC.TryGetValue(c.CompanyId, out var p) && p.Selected, IsAdmin = postedC.TryGetValue(c.CompanyId, out p) && p.IsAdmin }).ToList();
        vm.RoleOptions = roles;
        vm.CanDelete = target != null && UserIndexViewModel.CanDelete(target, cu.User!.Id, cu.IsSuperAdmin, cu.AdminCompanyIds);
        vm.RoleLocked = target != null && !target.IsSuperAdmin && roles.All(r => r.Id != target.RoleId) && !string.IsNullOrEmpty(target.RoleId);
        if (vm.RoleLocked) vm.RoleId = target!.RoleId;
        vm.CanSetSuperAdmin = cu.IsSuperAdmin;
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        await cu.LoadAsync();
        var vm = new UserEditViewModel();
        if (id != null)
        {
            var u = await LoadTargetAsync(id);
            if (u == null) return NotFound();
            vm.UserId = u.Id;
            vm.UpdatedOn = u.UpdatedOn; vm.UpdatedBy = u.UpdatedBy;
            vm.Input = new UserEditViewModel.InputModel { FullName = u.FullName, UserName = u.UserName ?? "", Email = u.Email, IsActive = u.IsActive, IsSuperAdmin = u.IsSuperAdmin };
            vm.Companies = u.Companies.Select(c => new CompanyRow { CompanyId = c.CompanyId, Selected = true, IsAdmin = c.IsCompanyAdmin }).ToList();
            vm.RoleId = u.RoleId;
        }
        await FillNamesAsync(vm, id == null ? null : await LoadTargetAsync(id));
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(UserEditViewModel vm)
    {
        await cu.LoadAsync();
        var input = vm.Input;
        ApplicationUser? target = null;
        if (!vm.IsNew)
        {
            target = await LoadTargetAsync(vm.UserId!);
            if (target == null) return NotFound();
        }
        if (target != null) input.UserName = target.UserName!;   // the User ID is the key and cannot be changed
        if (vm.IsNew && string.IsNullOrWhiteSpace(input.Password)) ModelState.AddModelError("Input.Password", "Password is required for new users.");

        var grantableCompanies = (await GrantableCompaniesAsync()).Select(c => c.CompanyId).ToHashSet();
        var grantableRoles = (await GrantableRolesAsync()).Select(r => r.Id).ToHashSet();
        var selectedCompanies = vm.Companies.Where(c => c.Selected && grantableCompanies.Contains(c.CompanyId)).DistinctBy(c => c.CompanyId).ToList();
        vm.RoleId = string.IsNullOrWhiteSpace(vm.RoleId) ? null : vm.RoleId;
        var roleLocked = target is { IsSuperAdmin: false } && !string.IsNullOrEmpty(target.RoleId) && !grantableRoles.Contains(target.RoleId);
        var makingSuper = cu.IsSuperAdmin ? input.IsSuperAdmin : (target?.IsSuperAdmin ?? false);
        if (!makingSuper && !roleLocked && vm.RoleId != null && !grantableRoles.Contains(vm.RoleId))
            ModelState.AddModelError("RoleId", "Select a valid role.");

        var makeSuper = makingSuper;
        var isSelf = target?.Id == cu.User!.Id;
        // A role is compulsory. Super Admins already have every module and get the SUPERADMIN role automatically.
        if (!roleLocked && !makeSuper && (vm.RoleId == null || vm.RoleId == AppRole.SuperAdminRole)) ModelState.AddModelError("RoleId", "Role is required.");

        if (!cu.IsSuperAdmin && selectedCompanies.Count == 0 && (vm.IsNew || !target!.Companies.Any(c => cu.AdminCompanyIds.Contains(c.CompanyId) && vm.Companies.Any(r => r.CompanyId == c.CompanyId && r.Selected))))
            ModelState.AddModelError("", "Assign at least one company that you administer.");
        if (isSelf && (!input.IsActive || (target!.IsSuperAdmin && !makeSuper)))
            ModelState.AddModelError("", "You cannot deactivate or demote your own account.");
        if (target is { IsSuperAdmin: true } && (!makeSuper || !input.IsActive) &&
            !await db.Users.AnyAsync(u => u.IsSuperAdmin && u.IsActive && u.Id != target.Id))
            ModelState.AddModelError("", "At least one active Super Admin must remain.");
        if (await db.Users.AnyAsync(u => u.Id == input.UserName.Trim() && u.Id != vm.UserId))
            ModelState.AddModelError("Input.UserName", "This User ID is already used.");

        if (!ModelState.IsValid) { await FillNamesAsync(vm, target); return View(vm); }

        var user = target ?? new ApplicationUser();
        user.FullName = input.FullName.Trim();
        if (target == null) user.UserName = input.UserName.Trim();
        user.Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        user.IsActive = input.IsActive;
        user.IsSuperAdmin = makeSuper;
        user.UpdatedOn = DateTime.UtcNow;
        user.UpdatedBy = cu.User.Id;
        if (makeSuper) user.RoleId = AppRole.SuperAdminRole;
        else if (!roleLocked) user.RoleId = vm.RoleId;   // a role this admin cannot grant is left unchanged

        IdentityResult res;
        if (target == null) res = await um.CreateAsync(user, input.Password!);
        else
        {
            res = await um.UpdateAsync(user);
            if (res.Succeeded && !string.IsNullOrWhiteSpace(input.Password))
            {
                var token = await um.GeneratePasswordResetTokenAsync(user);
                res = await um.ResetPasswordAsync(user, token, input.Password);
            }
            if (res.Succeeded && !input.IsActive) await um.UpdateSecurityStampAsync(user);
        }
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            await FillNamesAsync(vm, target);
            return View(vm);
        }

        // Sync company links — only within the set this admin is allowed to grant.
        var links = await db.UserCompanies.Where(x => x.UserId == user.Id).ToListAsync();
        foreach (var l in links.Where(l => grantableCompanies.Contains(l.CompanyId) && selectedCompanies.All(s => s.CompanyId != l.CompanyId)))
            db.UserCompanies.Remove(l);
        foreach (var s in selectedCompanies)
        {
            var existing = links.FirstOrDefault(l => l.CompanyId == s.CompanyId);
            if (existing == null) db.UserCompanies.Add(new UserCompany { UserId = user.Id, CompanyId = s.CompanyId, IsCompanyAdmin = s.IsAdmin });
            else existing.IsCompanyAdmin = s.IsAdmin;
        }
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
