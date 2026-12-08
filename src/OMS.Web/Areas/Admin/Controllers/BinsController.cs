using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Controllers;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using Raw = OMS.Web.ViewModels.BinImportViewModel.Raw;
using Line = OMS.Web.ViewModels.BinImportViewModel.Line;

namespace OMS.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("Admin/Bins"), Authorize(Policy = "Bins")]
public class BinsController(AppDbContext db, IDataProtectionProvider dp) : OmsController
{
    static readonly Regex CodeRx = new("^[A-Z0-9._-]{1,50}$");

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? location, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        var vm = new BinIndexViewModel { Q = q, Location = location, Status = status };
        var sorts = new SortMap<LocationBin>("location", false)
            .Add("location", b => b.LocationId).Add("bincode", b => b.BinCode).Add("description", b => b.Description).Add("active", b => b.IsActiveBin)
            .TieBreak(b => b.LocationId + "|" + b.BinCode);
        vm.Sort = sorts.Resolve(sort, dir);
        (vm.Message, vm.IsError) = TakeFlash();
        vm.LocationOptions = await db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();
        var query = db.LocationBins.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(b => b.BinCode.Contains(q) || b.Description.Contains(q));
        if (!string.IsNullOrEmpty(location)) query = query.Where(b => b.LocationId == location);
        if (status == "active") query = query.Where(b => b.IsActiveBin);
        if (status == "inactive") query = query.Where(b => !b.IsActiveBin);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(b => new BinIndexViewModel.Row(b.LocationId, db.Locations.Where(l => l.LocationId == b.LocationId).Select(l => l.LocationName).FirstOrDefault() ?? "",
                b.BinCode, b.Description, b.IsActiveBin))
            .ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string locationId, string binCode, string? location)
    {
        var bin = await db.LocationBins.FindAsync(locationId, binCode);
        if (bin == null) return RedirectToAction(nameof(Index), new { location });
        if (await db.RemainingQuantities.AnyAsync(r => r.LocationId == locationId && r.BinCode == binCode)
            || await db.ReservedQuantities.AnyAsync(r => r.LocationId == locationId && r.BinCode == binCode))
        {
            Flash($"Bin '{binCode}' of {locationId} holds stock and cannot be deleted.", true);
            return RedirectToAction(nameof(Index), new { location });
        }
        db.LocationBins.Remove(bin); await db.SaveChangesAsync();
        Flash($"Bin '{binCode}' of {locationId} deleted.");
        return RedirectToAction(nameof(Index), new { location });
    }

    private Task<List<Location>> LocationsAsync() => db.Locations.AsNoTracking().OrderBy(l => l.LocationName).ToListAsync();

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string? locationId, string? binCode)
    {
        var vm = new BinEditViewModel { LocationOptions = await LocationsAsync() };
        if (string.IsNullOrEmpty(binCode)) { vm.Creating = true; vm.Input.LocationId = locationId ?? ""; return View(vm); }
        var b = await db.LocationBins.AsNoTracking().FirstOrDefaultAsync(x => x.LocationId == locationId && x.BinCode == binCode);
        if (b == null) return NotFound();
        vm.Input = new BinEditViewModel.InputModel { LocationId = b.LocationId, BinCode = b.BinCode, Description = b.Description, IsActiveBin = b.IsActiveBin };
        return View(vm);
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(BinEditViewModel vm)
    {
        vm.LocationOptions = await LocationsAsync();
        var lid = vm.Input.LocationId.Trim().ToUpperInvariant();
        var code = vm.Input.BinCode.Trim().ToUpperInvariant();
        ModelState.Remove("Input.BinCode"); ModelState.Remove("Input.LocationId");
        if (!vm.LocationOptions.Any(l => l.LocationId == lid)) ModelState.AddModelError("Input.LocationId", "Choose a location.");
        if (code.Length == 0) ModelState.AddModelError("Input.BinCode", "Bin code is required.");
        else if (vm.Creating && !CodeRx.IsMatch(code)) ModelState.AddModelError("Input.BinCode", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (vm.Creating && await db.LocationBins.AnyAsync(x => x.LocationId == lid && x.BinCode == code))
            ModelState.AddModelError("Input.BinCode", "This bin already exists in that location.");

        LocationBin? bin = null;
        if (!vm.Creating) { bin = await db.LocationBins.FindAsync(lid, code); if (bin == null) return NotFound(); }
        if (!ModelState.IsValid) { vm.Input.LocationId = lid; vm.Input.BinCode = code; return View(vm); }

        if (vm.Creating) { bin = new LocationBin { LocationId = lid, BinCode = code }; db.LocationBins.Add(bin); }
        bin!.Description = vm.Input.Description?.Trim() ?? "";
        bin.IsActiveBin = vm.Input.IsActiveBin;
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index), new { location = lid });
    }

    // Mass import of new bins from an Excel file: upload, review every row (missing data, duplicates), then accept.
    // Nothing is saved unless every row is valid; the reviewed rows travel in a protected hidden field and are validated again on accept.
    const int MaxImportRows = 5000;
    const long MaxImportBytes = 2 * 1024 * 1024;
    IDataProtector Protector => dp.CreateProtector("OMS.Bins.Import");

    [HttpGet("Import")]
    public IActionResult Import() => View(new BinImportViewModel());

    [HttpGet("Import/Template")]
    public IActionResult Template()
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Bins");
        string[] heads = ["Location ID", "Bin Code", "Description", "Active Bin"];
        for (var i = 0; i < heads.Length; i++) { ws.Cell(1, i + 1).Value = heads[i]; ws.Cell(1, i + 1).Style.Font.Bold = true; }
        string[] notes = [
            "Required. The ID of an existing location (see Setup > Locations), for example WH1. Not case sensitive.",
            "Required. The bin code: letters, numbers, dot, dash or underscore, max 50 characters. Must not already exist in that location or repeat in this file.",
            "Optional. Description of the bin, max 50 characters.",
            "Optional. Yes or No. Leave blank for No."];
        for (var i = 0; i < notes.Length; i++) ws.Cell(1, i + 1).CreateComment().AddText(notes[i]);
        // Headers are locked; the data area (columns A to D) stays editable. Sheet password: ipsoft!
        for (var i = 1; i <= heads.Length; i++) ws.Column(i).Style.Protection.Locked = false;
        for (var i = 1; i <= heads.Length; i++) ws.Cell(1, i).Style.Protection.Locked = true;
        ws.Protect("ipsoft!");
        ws.Column(1).Width = 16; ws.Column(2).Width = 16; ws.Column(3).Width = 40; ws.Column(4).Width = 12;
        using var ms = new MemoryStream(); wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "bins-import-template.xlsx");
    }

    [HttpPost("Import/Preview")]
    public async Task<IActionResult> Preview(IFormFile? file)
    {
        var vm = new BinImportViewModel();
        IActionResult Review() => View(nameof(Import), vm);
        if (file == null || file.Length == 0) { vm.FileError = "Choose an Excel (.xlsx) file."; return Review(); }
        vm.FileName = file.FileName;
        if (file.Length > MaxImportBytes) { vm.FileError = "The file is larger than 2 MB."; return Review(); }
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) { vm.FileError = "Only .xlsx files are supported."; return Review(); }
        var raws = new List<Raw>();
        try
        {
            await using var s = file.OpenReadStream();
            using var wb = new XLWorkbook(s);
            var ws = wb.Worksheets.First();
            var head = ws.Row(1);
            var last = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
            int Col(params string[] names)
            {
                for (var c = 1; c <= last; c++)
                {
                    var h = Norm(head.Cell(c).GetFormattedString());
                    if (names.Contains(h)) return c;
                }
                return 0;
            }
            int cLoc = Col("locationid", "location"), cBin = Col("bincode", "bin"), cDesc = Col("description"), cAct = Col("activebin", "active");
            if (cLoc == 0 || cBin == 0) { vm.FileError = "The first row must contain the headers 'Location ID' and 'Bin Code' (optional: 'Description', 'Active Bin'). Use the template."; return Review(); }
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (var r = 2; r <= lastRow; r++)
            {
                string V(int c) => c == 0 ? "" : ws.Cell(r, c).GetFormattedString().Trim();
                var raw = new Raw(r, V(cLoc), V(cBin), V(cDesc), V(cAct));
                if (raw.LocationId.Length + raw.BinCode.Length + raw.Description.Length + raw.Active.Length == 0) continue;   // blank row
                raws.Add(raw);
                if (raws.Count > MaxImportRows) { vm.FileError = $"The file has more than {MaxImportRows} rows. Split it into smaller files."; return Review(); }
            }
        }
        catch (Exception) { vm.FileError = "The file could not be read as an Excel workbook."; return Review(); }
        if (raws.Count == 0) { vm.FileError = "The file has no data rows below the header."; return Review(); }
        vm.Lines = await ValidateAsync(raws);
        vm.Payload = Protector.Protect(JsonSerializer.Serialize(raws));
        return Review();
    }

    [HttpPost("Import/Accept")]
    public async Task<IActionResult> Accept(string payload)
    {
        var vm = new BinImportViewModel();
        List<Raw>? raws;
        try { raws = JsonSerializer.Deserialize<List<Raw>>(Protector.Unprotect(payload)); }
        catch (Exception) { raws = null; }
        if (raws == null || raws.Count == 0) { vm.FileError = "The reviewed data expired or is invalid. Upload the file again."; return View(nameof(Import), vm); }
        vm.Lines = await ValidateAsync(raws);   // data may have changed since the preview
        if (vm.HasErrors) { vm.Payload = payload; return View(nameof(Import), vm); }
        foreach (var l in vm.Lines) db.LocationBins.Add(new LocationBin { LocationId = l.LocationId, BinCode = l.BinCode, Description = l.Description, IsActiveBin = l.Active });
        await db.SaveChangesAsync();
        Flash($"{vm.Lines.Count} bin(s) imported.");
        return RedirectToAction(nameof(Index));
    }

    static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z]", "");

    async Task<List<Line>> ValidateAsync(List<Raw> raws)
    {
        var locations = (await db.Locations.AsNoTracking().Select(l => l.LocationId).ToListAsync()).ToHashSet();
        var existing = (await db.LocationBins.AsNoTracking().Select(b => b.LocationId + "\u0001" + b.BinCode).ToListAsync()).ToHashSet();
        var seen = new Dictionary<string, int>();
        var result = new List<Line>();
        foreach (var r in raws)
        {
            var errs = new List<string>();
            var lid = r.LocationId.Trim().ToUpperInvariant();
            var code = r.BinCode.Trim().ToUpperInvariant();
            var desc = r.Description.Trim();
            if (lid.Length == 0) errs.Add("Location ID is missing.");
            else if (!locations.Contains(lid)) errs.Add($"Location '{lid}' does not exist.");
            if (code.Length == 0) errs.Add("Bin code is missing.");
            else if (!CodeRx.IsMatch(code)) errs.Add("Bin code may only use letters, numbers, dot, dash or underscore (max 50).");
            if (desc.Length > 50) errs.Add("Description is longer than 50 characters.");
            var active = false;
            switch (r.Active.Trim().ToLowerInvariant())
            {
                case "": case "no": case "n": case "false": case "0": break;
                case "yes": case "y": case "true": case "1": active = true; break;
                default: errs.Add("Active Bin must be Yes or No."); break;
            }
            if (lid.Length > 0 && code.Length > 0)
            {
                var key = lid + "\u0001" + code;
                if (existing.Contains(key)) errs.Add("This bin already exists in that location.");
                if (seen.TryGetValue(key, out var first)) errs.Add($"Duplicate of row {first} in the file.");
                else seen[key] = r.Row;
            }
            result.Add(new Line(r.Row, lid, code, desc, active, errs));
        }
        return result;
    }
}
