using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Admin.Uom;

public class EditModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [MaxLength(10), Display(Name = "UOM")] public string UOM { get; set; } = "";
        [MaxLength(100)] public string? Description { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var u = await db.Uoms.AsNoTracking().FirstOrDefaultAsync(x => x.UOM == id);
        if (u == null) return NotFound();
        Input = new InputModel { UOM = u.UOM, Description = u.Description, IsActive = u.IsActive };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await cu.LoadAsync();
        var code = Input.UOM.Trim().ToUpperInvariant();
        ModelState.Remove("Input.UOM");
        if (code.Length == 0) ModelState.AddModelError("Input.UOM", "UOM is required.");
        else if (Creating && !Regex.IsMatch(code, "^[A-Z0-9]{1,10}$")) ModelState.AddModelError("Input.UOM", "Use letters and numbers only (max 10).");
        if (Creating && await db.Uoms.AnyAsync(u => u.UOM == code)) ModelState.AddModelError("Input.UOM", "This UOM already exists.");
        UnitOfMeasure? u = null;
        if (!Creating) { u = await db.Uoms.FirstOrDefaultAsync(x => x.UOM == code); if (u == null) return NotFound(); }
        if (!ModelState.IsValid) { Input.UOM = code; return Page(); }

        if (Creating) { u = new UnitOfMeasure { UOM = code }; db.Uoms.Add(u); }
        u!.Description = Input.Description?.Trim();
        u.IsActive = Input.IsActive;
        u.UpdatedOn = DateTime.UtcNow; u.UpdatedBy = cu.User?.Id;
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
