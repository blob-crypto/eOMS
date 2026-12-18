using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Setup → Carriers → Tracking URLs: tblCarrierTrackingURL (the user's own table, not in the EF model; key CarrierName).
/// The table has no company or store, so it is shared by everyone and only Super Admins may see or change it.</summary>
[Route("Carriers/TrackingUrls"), Authorize(Policy = "SuperAdmin")]
public class CarrierTrackingUrlsController(AppDbContext db) : OmsController
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var vm = new CarrierTrackingIndexViewModel { Rows = await RowsAsync() };
        (vm.Message, vm.IsError) = TakeFlash();
        return View(vm);
    }

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string? name)
    {
        if (string.IsNullOrEmpty(name)) return View(new CarrierTrackingEditViewModel { Creating = true });
        var row = await FindAsync(name);
        return row == null ? NotFound() : View(new CarrierTrackingEditViewModel { Input = row });
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(CarrierTrackingEditViewModel vm)
    {
        var i = vm.Input;
        i.CarrierName = (i.CarrierName ?? "").Trim();
        var url = (i.TrackingURL ?? "").Trim();
        if (url != "" && !(Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps))
            ModelState.AddModelError("Input.TrackingURL", "Tracking URL must be a full https:// address.");
        var existing = await FindAsync(i.CarrierName);
        if (vm.Creating && existing != null) ModelState.AddModelError("Input.CarrierName", $"'{existing.CarrierName}' already exists.");
        if (!vm.Creating && existing == null) return NotFound();
        if (!ModelState.IsValid) return View(vm);
        if (vm.Creating) await db.Database.ExecuteSqlAsync($"INSERT INTO dbo.tblCarrierTrackingURL (CarrierName, TrackingURL) VALUES ({i.CarrierName}, {url})");
        else await db.Database.ExecuteSqlAsync($"UPDATE dbo.tblCarrierTrackingURL SET TrackingURL = {url} WHERE CarrierName = {i.CarrierName}");
        Flash($"Tracking URL for '{i.CarrierName}' saved.");
        return RedirectBack("Index");
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string name)
    {
        await db.Database.ExecuteSqlAsync($"DELETE FROM dbo.tblCarrierTrackingURL WHERE CarrierName = {name}");
        Flash($"Tracking URL for '{name}' deleted.");
        return RedirectToAction(nameof(Index));
    }

    private Task<List<CarrierTrackingLink>> RowsAsync() =>
        db.Database.SqlQuery<CarrierTrackingLink>($"SELECT CarrierName, ISNULL(TrackingURL, '') AS TrackingURL FROM dbo.tblCarrierTrackingURL ORDER BY CarrierName OFFSET 0 ROWS")
            .ToListAsync();

    private async Task<CarrierTrackingLink?> FindAsync(string name) =>
        (await RowsAsync()).FirstOrDefault(r => r.CarrierName.Equals(name, StringComparison.OrdinalIgnoreCase));
}
