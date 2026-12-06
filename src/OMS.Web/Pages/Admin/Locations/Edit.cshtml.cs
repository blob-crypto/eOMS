using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Pages.Admin.Locations;

public class EditModel(AppDbContext db) : PageModel
{
    static readonly Regex CodeRx = new("^[A-Z0-9._-]{1,50}$");

    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Location ID")] public string LocationId { get; set; } = "";
        [Required, MaxLength(200), Display(Name = "Location name")] public string LocationName { get; set; } = "";
        [MaxLength(1000)] public string? Description { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var l = await db.Locations.AsNoTracking().FirstOrDefaultAsync(x => x.LocationId == id);
        if (l == null) return NotFound();
        Input = new InputModel { LocationId = l.LocationId, LocationName = l.LocationName, Description = l.Description };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var id = Input.LocationId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.LocationId");
        if (id.Length == 0) ModelState.AddModelError("Input.LocationId", "Location ID is required.");
        else if (Creating && !CodeRx.IsMatch(id)) ModelState.AddModelError("Input.LocationId", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (Creating && await db.Locations.AnyAsync(x => x.LocationId == id)) ModelState.AddModelError("Input.LocationId", "This Location ID already exists.");

        Location? loc = null;
        if (!Creating) { loc = await db.Locations.FirstOrDefaultAsync(x => x.LocationId == id); if (loc == null) return NotFound(); }
        if (!ModelState.IsValid) { Input.LocationId = id; return Page(); }

        if (Creating) { loc = new Location { LocationId = id }; db.Locations.Add(loc); }
        loc!.LocationName = Input.LocationName.Trim();
        loc.Description = Input.Description?.Trim();
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
