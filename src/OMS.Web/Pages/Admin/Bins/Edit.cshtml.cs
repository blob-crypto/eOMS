using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Pages.Admin.Bins;

public class EditModel(AppDbContext db) : PageModel
{
    static readonly Regex CodeRx = new("^[A-Z0-9._-]{1,50}$");

    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public List<Models.Location> LocationOptions { get; private set; } = new();

    public class InputModel
    {
        [Required, MaxLength(50), Display(Name = "Location")] public string LocationId { get; set; } = "";
        [MaxLength(50), Display(Name = "Bin code")] public string BinCode { get; set; } = "";
        [MaxLength(50)] public string? Description { get; set; }
        [Display(Name = "Active Bin")] public bool IsActiveBin { get; set; }   // new bins start off
    }

    private async Task LoadLocationsAsync() => LocationOptions = await db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();

    public async Task<IActionResult> OnGetAsync(string? locationId, string? binCode)
    {
        await LoadLocationsAsync();
        if (string.IsNullOrEmpty(binCode)) { Creating = true; Input.LocationId = locationId ?? ""; return Page(); }
        var b = await db.LocationBins.AsNoTracking().FirstOrDefaultAsync(x => x.LocationId == locationId && x.BinCode == binCode);
        if (b == null) return NotFound();
        Input = new InputModel { LocationId = b.LocationId, BinCode = b.BinCode, Description = b.Description, IsActiveBin = b.IsActiveBin };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadLocationsAsync();
        var lid = Input.LocationId.Trim().ToUpperInvariant();
        var code = Input.BinCode.Trim().ToUpperInvariant();
        ModelState.Remove("Input.BinCode"); ModelState.Remove("Input.LocationId");
        if (!LocationOptions.Any(l => l.LocationId == lid)) ModelState.AddModelError("Input.LocationId", "Choose a location.");
        if (code.Length == 0) ModelState.AddModelError("Input.BinCode", "Bin code is required.");
        else if (Creating && !CodeRx.IsMatch(code)) ModelState.AddModelError("Input.BinCode", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (Creating && await db.LocationBins.AnyAsync(x => x.LocationId == lid && x.BinCode == code))
            ModelState.AddModelError("Input.BinCode", "This bin already exists in that location.");

        LocationBin? bin = null;
        if (!Creating) { bin = await db.LocationBins.FindAsync(lid, code); if (bin == null) return NotFound(); }
        if (!ModelState.IsValid) { Input.LocationId = lid; Input.BinCode = code; return Page(); }

        if (Creating) { bin = new LocationBin { LocationId = lid, BinCode = code }; db.LocationBins.Add(bin); }
        bin!.Description = Input.Description?.Trim() ?? "";
        bin.IsActiveBin = Input.IsActiveBin;
        await db.SaveChangesAsync();
        return RedirectToPage("Index", new { location = lid });
    }
}
