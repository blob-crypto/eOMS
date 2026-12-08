using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Pages.Admin.Roles;

public class EditModel(AppDbContext db) : PageModel
{
    [BindProperty] public string? RoleId { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty] public List<ModuleRow> Modules { get; set; } = new();
    public bool IsNew => string.IsNullOrEmpty(RoleId);

    public class InputModel
    {
        [Required, MaxLength(100), RegularExpression(@"^[A-Za-z0-9 ._-]+$", ErrorMessage = "Use letters, numbers, space, dot, dash or underscore only."), Display(Name = "Role name")] public string Name { get; set; } = "";
        [MaxLength(200)] public string? Description { get; set; }
    }
    public class ModuleRow { public string ModuleId { get; set; } = ""; public bool Selected { get; set; } public string Name { get; set; } = ""; public string Group { get; set; } = ""; public bool IsAvailable { get; set; } }

    private async Task LoadModulesAsync(HashSet<string> selected)
    {
        Modules = (await db.Modules.AsNoTracking().Where(m => !m.IsAdmin).OrderBy(m => m.ModuleGroup).ThenBy(m => m.ModuleId).ToListAsync())
            .Select(m => new ModuleRow { ModuleId = m.ModuleId, Name = m.Name, Group = m.ModuleGroup, IsAvailable = m.IsAvailable, Selected = selected.Contains(m.ModuleId) }).ToList();
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        var selected = new HashSet<string>();
        if (id != null)
        {
            var r = await db.Roles.AsNoTracking().Include(x => x.Modules).FirstOrDefaultAsync(x => x.Id == id);
            if (r == null) return NotFound();
            if (r.Id == AppRole.SuperAdminRole) return RedirectToPage("Index");
            RoleId = r.Id;
            Input = new InputModel { Name = r.Name!, Description = r.Description };
            selected = r.Modules.Select(m => m.ModuleId).ToHashSet();
        }
        await LoadModulesAsync(selected);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (RoleId == AppRole.SuperAdminRole) return RedirectToPage("Index");   // built in
        // The role name is the key: it can be set only when the role is created.
        var name = IsNew ? Input.Name.Trim() : RoleId!;
        if (await db.Roles.AnyAsync(r => r.Id == name && r.Id != RoleId))
            ModelState.AddModelError("Input.Name", "A role with this name already exists.");

        var valid = await db.Modules.Where(m => !m.IsAdmin).Select(m => m.ModuleId).ToListAsync();
        var selected = Modules.Where(m => m.Selected && valid.Contains(m.ModuleId)).Select(m => m.ModuleId).Distinct().ToHashSet();
        if (!ModelState.IsValid) { await LoadModulesAsync(selected); return Page(); }

        AppRole role;
        if (IsNew) { role = new AppRole(); db.Roles.Add(role); }
        else
        {
            role = await db.Roles.Include(r => r.Modules).FirstOrDefaultAsync(r => r.Id == RoleId) ?? null!;
            if (role == null) return NotFound();
        }
        if (IsNew) role.Name = name;
        role.Description = string.IsNullOrWhiteSpace(Input.Description) ? null : Input.Description.Trim();

        db.RemoveRange(role.Modules.Where(m => !selected.Contains(m.ModuleId)));
        foreach (var mid in selected.Where(mid => role.Modules.All(m => m.ModuleId != mid)))
            role.Modules.Add(new RoleModule { ModuleId = mid });
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
