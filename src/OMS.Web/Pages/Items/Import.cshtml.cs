using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Items;

/// <summary>Mass import of new items (current company) from an Excel file: upload, review every row, then accept.
/// Same flow as the bin import: any invalid row blocks the whole import; rows are re-validated on accept.</summary>
public class ImportModel(AppDbContext db, CurrentUserContext cu, IDataProtectionProvider dp) : PageModel
{
    const int MaxRows = 2000;
    const long MaxBytes = 2 * 1024 * 1024;
    const decimal MaxDec = 9999999999999999.99m;
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");
    IDataProtector Protector => dp.CreateProtector("OMS.Items.Import");

    /// <summary>Column key, header text, header note, accepted header spellings (letters/digits only, lower case).</summary>
    static readonly (string Key, string Header, string Note, string[] Aliases)[] Cols =
    [
        ("ItemId", "Item ID", "Required. Letters, numbers, dot, dash or underscore, max 50. Must not already exist in this company.", ["itemid", "sku", "itemidsku"]),
        ("Name", "Name", "Required. Max 200 characters.", ["name", "itemname"]),
        ("Barcode", "Barcode", "Required. Max 50. Must be unique within the company (also inside this file).", ["barcode"]),
        ("Description1", "Description 1", "Optional. Max 1000 characters.", ["description1"]),
        ("Description2", "Description 2", "Optional. Max 1000 characters.", ["description2"]),
        ("Category", "Category", "Optional. Max 100 characters.", ["category"]),
        ("Brand", "Brand", "Optional. Max 100 characters.", ["brand"]),
        ("UOM", "Base UOM", "Optional. An active unit of measure code (see Setup > Units of measure). Blank = PCS.", ["baseuom", "uom"]),
        ("RSP", "RSP", "Optional number, 0 or more (rounded to 2 decimals). Blank = 0.", ["rsp"]),
        ("WeightKg", "Weight (kg)", "Optional number, 0 or more. Blank = 0.", ["weightkg", "weight"]),
        ("ShipmentWeightKg", "Shipment weight (kg)", "Optional number, 0 or more. Blank = 0.", ["shipmentweightkg", "shipmentweight"]),
        ("LengthCm", "Length (cm)", "Optional number, 0 or more. Blank = 0.", ["lengthcm", "length"]),
        ("WidthCm", "Width (cm)", "Optional number, 0 or more. Blank = 0.", ["widthcm", "width"]),
        ("HeightCm", "Height (cm)", "Optional number, 0 or more. Blank = 0.", ["heightcm", "height"]),
        ("HSCode", "HS Code", "Optional. Customs tariff code, max 20 characters.", ["hscode"]),
        ("CountryOfOrigin", "Country of Origin", "Optional. 2-letter country code from the country list, for example SG (a country name also works).", ["countryoforigin", "origin", "countrycode"]),
        ("IsExpiry", "Item Can Expire", "Optional. Yes or No. Blank = No.", ["itemcanexpire", "isexpiry", "expiry", "canexpire"]),
        ("IsActive", "Active", "Optional. Yes or No. Blank = Yes.", ["active", "isactive"]),
    ];

    public record Raw(int Row, Dictionary<string, string> F);
    public record Line(int Row, Dictionary<string, string> Show, Item? Item, List<string> Errors);

    public List<Line>? Lines { get; private set; }
    public string? Payload { get; private set; }
    public string? FileError { get; private set; }
    public Company Company { get; private set; } = null!;
    public bool HasErrors => Lines != null && Lines.Any(l => l.Errors.Count > 0);

    public async Task OnGetAsync() { await cu.LoadAsync(); Company = cu.CurrentCompany!; }

    public IActionResult OnGetTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet("Items");
        for (var i = 0; i < Cols.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = Cols[i].Header; c.Style.Font.Bold = true;
            c.CreateComment().AddText(Cols[i].Note);
            ws.Column(i + 1).Width = Math.Max(14, Cols[i].Header.Length + 4);
            ws.Column(i + 1).Style.Protection.Locked = false;   // data area editable
        }
        for (var i = 1; i <= Cols.Length; i++) ws.Cell(1, i).Style.Protection.Locked = true;   // headers locked
        ws.Protect("ipsoft!");
        using var ms = new MemoryStream(); wb.SaveAs(ms);
        return File(ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "items-import-template.xlsx");
    }

    public async Task<IActionResult> OnPostPreviewAsync(IFormFile? file)
    {
        await cu.LoadAsync(); Company = cu.CurrentCompany!;
        if (file == null || file.Length == 0) { FileError = "Choose an Excel (.xlsx) file."; return Page(); }
        if (file.Length > MaxBytes) { FileError = "The file is larger than 2 MB."; return Page(); }
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) { FileError = "Only .xlsx files are supported."; return Page(); }
        var raws = new List<Raw>();
        try
        {
            await using var s = file.OpenReadStream();
            using var wb = new XLWorkbook(s);
            var ws = wb.Worksheets.First();
            var last = ws.LastColumnUsed()?.ColumnNumber() ?? 0;
            var map = new Dictionary<string, int>();   // column key -> column number
            for (var c = 1; c <= last; c++)
            {
                var h = Norm(ws.Cell(1, c).GetFormattedString());
                var col = Cols.FirstOrDefault(x => x.Aliases.Contains(h));
                if (col.Key != null && !map.ContainsKey(col.Key)) map[col.Key] = c;
            }
            var missing = new[] { "ItemId", "Name", "Barcode" }.Where(k => !map.ContainsKey(k)).ToList();
            if (missing.Count > 0) { FileError = "The first row must contain the headers 'Item ID', 'Name' and 'Barcode' (other columns are optional). Use the template."; return Page(); }
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (var r = 2; r <= lastRow; r++)
            {
                var f = Cols.ToDictionary(x => x.Key, x => map.TryGetValue(x.Key, out var c) ? ws.Cell(r, c).GetFormattedString().Trim() : "");
                if (f.Values.All(v => v.Length == 0)) continue;   // blank row
                raws.Add(new Raw(r, f));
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
        await cu.LoadAsync(); Company = cu.CurrentCompany!;
        List<Raw>? raws;
        try { raws = JsonSerializer.Deserialize<List<Raw>>(Protector.Unprotect(payload)); } catch (Exception) { raws = null; }
        if (raws == null || raws.Count == 0) { FileError = "The reviewed data expired or is invalid. Upload the file again."; return Page(); }
        Lines = await ValidateAsync(raws);   // data may have changed since the preview
        if (HasErrors) { Payload = payload; return Page(); }
        foreach (var l in Lines) db.Items.Add(l.Item!);
        await db.SaveChangesAsync();
        TempData["Message"] = $"{Lines.Count} item(s) imported.";
        return RedirectToPage("Index");
    }

    static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    async Task<List<Line>> ValidateAsync(List<Raw> raws)
    {
        var cid = Company.CompanyId;
        var existingIds = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid).Select(i => i.ItemId).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingBarcodes = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.Barcode != "").Select(i => i.Barcode!).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var uoms = (await db.Uoms.AsNoTracking().Where(u => u.IsActive).Select(u => u.UOM).ToListAsync()).ToHashSet();
        var countries = await db.Countries.AsNoTracking().ToListAsync();
        var seenIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var seenBarcodes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = new List<Line>();
        foreach (var r in raws)
        {
            var errs = new List<string>();
            string F(string k) => r.F.TryGetValue(k, out var v) ? v.Trim() : "";
            var id = F("ItemId").ToUpperInvariant();
            var name = F("Name"); var barcode = F("Barcode");
            if (id.Length == 0) errs.Add("Item ID is missing.");
            else if (!IdRx.IsMatch(id)) errs.Add("Item ID may only use letters, numbers, dot, dash or underscore (max 50).");
            else
            {
                if (existingIds.Contains(id)) errs.Add("This Item ID already exists in this company.");
                if (seenIds.TryGetValue(id, out var firstId)) errs.Add($"Item ID repeats row {firstId} of the file.");
                else seenIds[id] = r.Row;
            }
            if (name.Length == 0) errs.Add("Name is missing."); else if (name.Length > 200) errs.Add("Name is longer than 200 characters.");
            if (barcode.Length == 0) errs.Add("Barcode is missing.");
            else if (barcode.Length > 50) errs.Add("Barcode is longer than 50 characters.");
            else
            {
                if (existingBarcodes.Contains(barcode)) errs.Add("Another item of this company already uses this barcode.");
                if (seenBarcodes.TryGetValue(barcode, out var firstBc)) errs.Add($"Barcode repeats row {firstBc} of the file.");
                else seenBarcodes[barcode] = r.Row;
            }
            void Max(string k, string label, int max) { if (F(k).Length > max) errs.Add($"{label} is longer than {max} characters."); }
            Max("Description1", "Description 1", 1000); Max("Description2", "Description 2", 1000);
            Max("Category", "Category", 100); Max("Brand", "Brand", 100); Max("HSCode", "HS Code", 20);

            var uom = F("UOM").ToUpperInvariant(); if (uom.Length == 0) uom = "PCS";
            if (!uoms.Contains(uom)) errs.Add($"Base UOM '{uom}' is not an active unit of measure.");

            decimal Num(string k, string label)
            {
                var t = F(k); if (t.Length == 0) return 0m;
                if (!decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) { errs.Add($"{label} is not a number."); return 0m; }
                if (d < 0 || d > MaxDec) { errs.Add($"{label} must be 0 or more."); return 0m; }
                return Math.Round(d, 2);
            }
            var rsp = Num("RSP", "RSP"); var wt = Num("WeightKg", "Weight"); var swt = Num("ShipmentWeightKg", "Shipment weight");
            var len = Num("LengthCm", "Length"); var wid = Num("WidthCm", "Width"); var hgt = Num("HeightCm", "Height");

            var co = F("CountryOfOrigin"); var coCode = "";
            if (co.Length > 0)
            {
                var hit = countries.FirstOrDefault(c => c.CountryCode.Equals(co, StringComparison.OrdinalIgnoreCase))
                          ?? countries.FirstOrDefault(c => c.Country.Equals(co, StringComparison.OrdinalIgnoreCase));
                if (hit == null) errs.Add($"Country of Origin '{co}' is not in the country list."); else coCode = hit.CountryCode;
            }
            bool YesNo(string k, string label, bool blank)
            {
                switch (F(k).ToLowerInvariant())
                {
                    case "": return blank;
                    case "yes": case "y": case "true": case "1": return true;
                    case "no": case "n": case "false": case "0": return false;
                    default: errs.Add($"{label} must be Yes or No."); return blank;
                }
            }
            var expiry = YesNo("IsExpiry", "Item Can Expire", false);
            var active = YesNo("IsActive", "Active", true);

            var item = errs.Count > 0 ? null : new Item
            {
                CompanyId = cid, ItemId = id, Name = name, Barcode = barcode, Description1 = F("Description1"), Description2 = F("Description2"),
                Category = F("Category"), Brand = F("Brand"), UOM = uom, RSP = rsp, WeightKg = wt, ShipmentWeightKg = swt,
                LengthCm = len, WidthCm = wid, HeightCm = hgt, HSCode = F("HSCode"), CountryOfOrigin = coCode,
                IsExpiry = expiry, IsActive = active, UpdatedOn = DateTime.UtcNow, UpdatedBy = cu.User?.Id
            };
            var show = new Dictionary<string, string> { ["ItemId"] = id, ["Name"] = name, ["Barcode"] = barcode, ["Category"] = F("Category"),
                ["Brand"] = F("Brand"), ["UOM"] = uom, ["RSP"] = rsp.ToString("N2"), ["Expiry"] = expiry ? "Yes" : "No", ["Active"] = active ? "Yes" : "No" };
            result.Add(new Line(r.Row, show, item, errs));
        }
        return result;
    }
}
