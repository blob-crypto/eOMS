using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Pages.Admin.Bins;

/// <summary>Mass import of new bins from an Excel file: upload, review every row (missing data, duplicates), then accept.
/// Nothing is saved unless every row is valid; the reviewed rows travel in a protected hidden field and are validated again on accept.</summary>
public class ImportModel(AppDbContext db, IDataProtectionProvider dp) : PageModel
{
    const int MaxRows = 5000;
    const long MaxBytes = 2 * 1024 * 1024;
    static readonly Regex CodeRx = new("^[A-Z0-9._-]{1,50}$");
    IDataProtector Protector => dp.CreateProtector("OMS.Bins.Import");

    public record Raw(int Row, string LocationId, string BinCode, string Description, string Active);
    public record Line(int Row, string LocationId, string BinCode, string Description, bool Active, List<string> Errors);

    public List<Line>? Lines { get; private set; }
    public string? Payload { get; private set; }
    public string? FileError { get; private set; }
    public string FileName { get; private set; } = "";
    public bool HasErrors => Lines != null && Lines.Any(l => l.Errors.Count > 0);

    public void OnGet() { }

    public IActionResult OnGetTemplate()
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

    public async Task<IActionResult> OnPostPreviewAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0) { FileError = "Choose an Excel (.xlsx) file."; return Page(); }
        FileName = file.FileName;
        if (file.Length > MaxBytes) { FileError = "The file is larger than 2 MB."; return Page(); }
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) { FileError = "Only .xlsx files are supported."; return Page(); }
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
            if (cLoc == 0 || cBin == 0) { FileError = "The first row must contain the headers 'Location ID' and 'Bin Code' (optional: 'Description', 'Active Bin'). Use the template."; return Page(); }
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (var r = 2; r <= lastRow; r++)
            {
                string V(int c) => c == 0 ? "" : ws.Cell(r, c).GetFormattedString().Trim();
                var raw = new Raw(r, V(cLoc), V(cBin), V(cDesc), V(cAct));
                if (raw.LocationId.Length + raw.BinCode.Length + raw.Description.Length + raw.Active.Length == 0) continue;   // blank row
                raws.Add(raw);
                if (raws.Count > MaxRows) { FileError = $"The file has more than {MaxRows} rows. Split it into smaller files."; return Page(); }
            }
        }
        catch (Exception) { FileError = "The file could not be read as an Excel workbook."; return Page(); }
        if (raws.Count == 0) { FileError = "The file has no data rows below the header."; return Page(); }
        Lines = await ValidateAsync(raws);
        Payload = Protector.Protect(JsonSerializer.Serialize(raws));
        return Page();
    }

    public async Task<IActionResult> OnPostAcceptAsync(string payload)
    {
        List<Raw>? raws;
        try { raws = JsonSerializer.Deserialize<List<Raw>>(Protector.Unprotect(payload)); }
        catch (Exception) { raws = null; }
        if (raws == null || raws.Count == 0) { FileError = "The reviewed data expired or is invalid. Upload the file again."; return Page(); }
        Lines = await ValidateAsync(raws);   // data may have changed since the preview
        if (HasErrors) { Payload = payload; return Page(); }
        foreach (var l in Lines) db.LocationBins.Add(new LocationBin { LocationId = l.LocationId, BinCode = l.BinCode, Description = l.Description, IsActiveBin = l.Active });
        await db.SaveChangesAsync();
        TempData["Message"] = $"{Lines.Count} bin(s) imported.";
        return RedirectToPage("Index");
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
