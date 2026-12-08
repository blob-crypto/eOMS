using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Users;

public class EditModel(AppDbContext db, UserManager<ApplicationUser> um, CurrentUserContext cu) : PageModel
{
    [BindProperty(SupportsGet = false)] public string? UserId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty] public List<CompanyRow> Companies { get; set; } = new();
    [BindProperty] public string? RoleId { get; set; }
    public List<AppRole> RoleOptions { get; set; } = new();
    public bool RoleLocked { get; set; }   // user's current role is outside what this admin may grant
    public bool IsNew => string.IsNullOrEmpty(UserId);
    public bool CanSetSuperAdmin => cu.IsSuperAdmin;
    public DateTime? UpdatedOn { get; set; }
    public string? UpdatedBy { get; set; }

    public class InputModel
    {
        [Required, MaxLength(150), Display(Name = "Full name")] public string FullName { get; set; } = "";
        [Required, MaxLength(50), RegularExpression(@"^[A-Za-z0-9._-]+$", ErrorMessage = "Use letters, numbers, dot, dash or underscore only."), Display(Name = "User ID")] public string UserName { get; set; } = "";
        [EmailAddress] public string? Email { get; set; }
        [DataType(DataType.Password)] public string? Password { get; set; }
        public bool IsActive { get; set; } = true;
        public bool IsSuperAdmin { get; set; }
    }
    public class CompanyRow { public string CompanyId { get; set; } = ""; public bool Selected { get; set; } public bool IsAdmin { get; set; } public string Name { get; set; } = ""; }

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

    private async Task FillNamesAsync(ApplicationUser? target)
    {
        var companies = await GrantableCompaniesAsync();
        var roles = await GrantableRolesAsync();
        var postedC = Companies.ToDictionary(c => c.CompanyId);
        Companies = companies.Select(c => new CompanyRow { CompanyId = c.CompanyId, Name = c.Name,
            Selected = postedC.TryGetValue(c.CompanyId, out var p) && p.Selected, IsAdmin = postedC.TryGetValue(c.CompanyId, out p) && p.IsAdmin }).ToList();
        RoleOptions = roles;
        RoleLocked = target != null && !target.IsSuperAdmin && roles.All(r => r.Id != target.RoleId) && !string.IsNullOrEmpty(target.RoleId);
        if (RoleLocked) RoleId = target!.RoleId;
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        await cu.LoadAsync();
        if (id != null)
        {
            var u = await LoadTargetAsync(id);
            if (u == null) return NotFound();
            UserId = u.Id;
            UpdatedOn = u.UpdatedOn; UpdatedBy = u.UpdatedBy;
            Input = new InputModel { FullName = u.FullName, UserName = u.UserName ?? "", Email = u.Email, IsActive = u.IsActive, IsSuperAdmin = u.IsSuperAdmin };
            Companies = u.Companies.Select(c => new CompanyRow { CompanyId = c.CompanyId, Selected = true, IsAdmin = c.IsCompanyAdmin }).ToList();
            RoleId = u.RoleId;
        }
        await FillNamesAsync(id == null ? null : await LoadTargetAsync(id));
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await cu.LoadAsync();
        ApplicationUser? target = null;
        if (!IsNew)
        {
            target = await LoadTargetAsync(UserId!);
            if (target == null) return NotFound();
        }
        if (target != null) Input.UserName = target.UserName!;   // the User ID is the key and cannot be changed
        if (IsNew && string.IsNullOrWhiteSpace(Input.Password)) ModelState.AddModelError("Input.Password", "Password is required for new users.");

        var grantableCompanies = (await GrantableCompaniesAsync()).Select(c => c.CompanyId).ToHashSet();
        var grantableRoles = (await GrantableRolesAsync()).Select(r => r.Id).ToHashSet();
        var selectedCompanies = Companies.Where(c => c.Selected && grantableCompanies.Contains(c.CompanyId)).DistinctBy(c => c.CompanyId).ToList();
        RoleId = string.IsNullOrWhiteSpace(RoleId) ? null : RoleId;
        var roleLocked = target is { IsSuperAdmin: false } && !string.IsNullOrEmpty(target.RoleId) && !grantableRoles.Contains(target.RoleId);
        var makingSuper = cu.IsSuperAdmin ? Input.IsSuperAdmin : (target?.IsSuperAdmin ?? false);
        if (!makingSuper && !roleLocked && RoleId != null && !grantableRoles.Contains(RoleId))
            ModelState.AddModelError("RoleId", "Select a valid role.");

        var makeSuper = makingSuper;
        var isSelf = target?.Id == cu.User!.Id;
        // A role is compulsory. Super Admins already have every module and get the SUPERADMIN role automatically.
        if (!roleLocked && !makeSuper && (RoleId == null || RoleId == AppRole.SuperAdminRole)) ModelState.AddModelError("RoleId", "Role is required.");

        if (!cu.IsSuperAdmin && selectedCompanies.Count == 0 && (IsNew || !target!.Companies.Any(c => cu.AdminCompanyIds.Contains(c.CompanyId) && Companies.Any(r => r.CompanyId == c.CompanyId && r.Selected))))
            ModelState.AddModelError("", "Assign at least one company that you administer.");
        if (isSelf && (!Input.IsActive || (target!.IsSuperAdmin && !makeSuper)))
            ModelState.AddModelError("", "You cannot deactivate or demote your own account.");
        if (target is { IsSuperAdmin: true } && (!makeSuper || !Input.IsActive) &&
            !await db.Users.AnyAsync(u => u.IsSuperAdmin && u.IsActive && u.Id != target.Id))
            ModelState.AddModelError("", "At least one active Super Admin must remain.");
        if (await db.Users.AnyAsync(u => u.Id == Input.UserName.Trim() && u.Id != UserId))
            ModelState.AddModelError("Input.UserName", "This User ID is already used.");

        if (!ModelState.IsValid) { await FillNamesAsync(target); return Page(); }

        var user = target ?? new ApplicationUser();
        user.FullName = Input.FullName.Trim();
        if (target == null) user.UserName = Input.UserName.Trim();
        user.Email = string.IsNullOrWhiteSpace(Input.Email) ? null : Input.Email.Trim();
        user.IsActive = Input.IsActive;
        user.IsSuperAdmin = makeSuper;
        user.UpdatedOn = DateTime.UtcNow;
        user.UpdatedBy = cu.User.Id;
        if (makeSuper) user.RoleId = AppRole.SuperAdminRole;
        else if (!roleLocked) user.RoleId = RoleId;   // a role this admin cannot grant is left unchanged

        IdentityResult res;
        if (target == null) res = await um.CreateAsync(user, Input.Password!);
        else
        {
            res = await um.UpdateAsync(user);
            if (res.Succeeded && !string.IsNullOrWhiteSpace(Input.Password))
            {
                var token = await um.GeneratePasswordResetTokenAsync(user);
                res = await um.ResetPasswordAsync(user, token, Input.Password);
            }
            if (res.Succeeded && !Input.IsActive) await um.UpdateSecurityStampAsync(user);
        }
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            await FillNamesAsync(target);
            return Page();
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
        return RedirectToPage("Index");
    }
}
