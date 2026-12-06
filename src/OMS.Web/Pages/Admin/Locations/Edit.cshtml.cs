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
    [BindProperty] public List<BinRow> Bins { get; set; } = new();
    [BindProperty, Display(Name = "Add bins")] public string? NewBins { get; set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Location ID")] public string LocationId { get; set; } = "";
        [Required, MaxLength(200), Display(Name = "Location name")] public string LocationName { get; set; } = "";
        [MaxLength(1000)] public string? Description { get; set; }
    }
    public class BinRow { public string BinCode { get; set; } = ""; public bool IsActiveBin { get; set; } = true; public bool Remove { get; set; } }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var l = await db.Locations.AsNoTracking().Include(x => x.Bins).FirstOrDefaultAsync(x => x.LocationId == id);
        if (l == null) return NotFound();
        Input = new InputModel { LocationId = l.LocationId, LocationName = l.LocationName, Description = l.Description };
        Bins = l.Bins.OrderBy(b => b.BinCode).Select(b => new BinRow { BinCode = b.BinCode, IsActiveBin = b.IsActiveBin }).ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var id = Input.LocationId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.LocationId");
        if (id.Length == 0) ModelState.AddModelError("Input.LocationId", "Location ID is required.");
        else if (Creating && !CodeRx.IsMatch(id)) ModelState.AddModelError("Input.LocationId", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (Creating && await db.Locations.AnyAsync(x => x.LocationId == id)) ModelState.AddModelError("Input.LocationId", "This Location ID already exists.");

        // New bins: one per line (commas also work); codes are upper-cased, duplicates ignored.
        var added = (NewBins ?? "").Split(new[] { '\n', '\r', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => s.ToUpperInvariant()).Distinct().ToList();
        foreach (var code in added.Where(c => !CodeRx.IsMatch(c)))
            ModelState.AddModelError(nameof(NewBins), $"Bin code '{code}' is not valid: use letters, numbers, dot, dash or underscore (max 50).");

        Location? loc = null;
        if (!Creating) { loc = await db.Locations.Include(x => x.Bins).FirstOrDefaultAsync(x => x.LocationId == id); if (loc == null) return NotFound(); }
        if (!Creating)
            foreach (var code in added.Where(c => loc!.Bins.Any(b => b.BinCode == c)))
                ModelState.AddModelError(nameof(NewBins), $"Bin '{code}' already exists in this location.");
        if (!ModelState.IsValid) { Input.LocationId = id; return Page(); }

        if (Creating) { loc = new Location { LocationId = id }; db.Locations.Add(loc); }
        loc!.LocationName = Input.LocationName.Trim();
        loc.Description = Input.Description?.Trim();
        foreach (var row in Bins)
        {
            var bin = loc.Bins.FirstOrDefault(b => b.BinCode == row.BinCode);
            if (bin == null) continue;
            if (row.Remove) db.LocationBins.Remove(bin); else bin.IsActiveBin = row.IsActiveBin;
        }
        foreach (var code in added) db.LocationBins.Add(new LocationBin { LocationId = id, BinCode = code, IsActiveBin = true });
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
