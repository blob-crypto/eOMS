using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using ConvRow = OMS.Web.ViewModels.ItemEditViewModel.ConvRow;
using Raw = OMS.Web.ViewModels.ItemImportViewModel.Raw;
using Line = OMS.Web.ViewModels.ItemImportViewModel.Line;

namespace OMS.Web.Controllers;

/// <summary>Items of the current company: list, create/edit (with image and unit conversions), image download and Excel import.</summary>
[Route("Items"), Authorize(Policy = "Items")]
public class ItemsController(AppDbContext db, CurrentUserContext cu, ImageStore images, IDataProtectionProvider dp) : OmsController
{
    const int MaxImageBytes = 2 * 1024 * 1024;

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? category, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new ItemIndexViewModel { Company = cu.CurrentCompany!, Q = q, Category = category, Status = status };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var sorts = new SortMap<Item>("itemid", false)
            .Add("itemid", i => i.ItemNo).Add("description", i => i.Description)
            .Add("category", i => i.Category)
            .Add("available", i => db.RemainingQuantities.Where(r => r.CompanyId == i.CompanyId && r.ItemNo == i.ItemNo).Sum(r => (int?)r.Quantity) ?? 0)
            .Add("expiry", i => i.IsExpiry).Add("oversized", i => i.IsOverSized).Add("status", i => i.IsActive)
            .TieBreak(i => i.ItemNo);
        vm.Sort = sorts.Resolve(sort, dir);
        var query = db.Items.AsNoTracking().Where(i => i.CompanyId == cid);
        vm.Categories = await query.Where(i => i.Category != "").Select(i => i.Category!).Distinct().OrderBy(c => c).ToListAsync();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(i => i.ItemNo.Contains(q) || i.Description!.Contains(q) || i.Barcode!.Contains(q) || i.Brand!.Contains(q));
        if (!string.IsNullOrEmpty(category)) query = query.Where(i => i.Category == category);
        if (status == "active") query = query.Where(i => i.IsActive);
        if (status == "inactive") query = query.Where(i => !i.IsActive);

        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(i => new ItemIndexViewModel.Row(i.ItemNo, i.Brand, i.Category, i.Description, i.IsExpiry,
                i.IsActive, i.ImagePath != null && i.ImagePath != "", i.UpdatedOn, 0, i.IsOverSized)).ToPagedAsync(pageNo, pageSize);

        // Available quantity per item: stock of this company (all locations, bins and lots).
        var ids = vm.Items.Select(i => i.ItemNo).ToList();
        var qty = await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && ids.Contains(r.ItemNo))
            .GroupBy(r => r.ItemNo).Select(g => new { g.Key, Total = g.Sum(r => r.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Total);
        vm.Items = vm.Items.Select(i => i with { Available = qty.GetValueOrDefault(i.ItemNo) }).ToList();
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var item = await db.Items.FirstOrDefaultAsync(i => i.CompanyId == cid && i.ItemNo == id);
        if (item == null) Flash("Item not found.", true);
        else if (await db.RemainingQuantities.AnyAsync(r => r.CompanyId == cid && r.ItemNo == id) || await db.ItemLedgers.AnyAsync(l => l.CompanyId == cid && l.ItemNo == id)) Flash($"Item '{id}' has stock or stock history and cannot be deleted. Mark it inactive instead.", true);
        else if (await db.SalesLines.AnyAsync(l => l.CompanyId == cid && l.ItemNo == id)) Flash($"Item '{id}' is used on sales orders and cannot be deleted. Mark it inactive instead.", true);
        else if (await db.SalesLineDrafts.AnyAsync(l => l.CompanyId == cid && l.ItemNo == id)) Flash($"Item '{id}' is used on draft sales orders and cannot be deleted. Mark it inactive instead.", true);
        else if (await db.PurchaseLines.AnyAsync(l => l.CompanyId == cid && l.ItemNo == id) || await db.PurchaseLineDrafts.AnyAsync(l => l.CompanyId == cid && l.ItemNo == id)) Flash($"Item '{id}' is used on purchase orders and cannot be deleted. Mark it inactive instead.", true);
        else if (await db.RmaLines.AnyAsync(l => l.CompanyId == cid && l.ItemNo == id)) Flash($"Item '{id}' is used on customer returns and cannot be deleted. Mark it inactive instead.", true);
        else if (await db.RtvLines.AnyAsync(l => l.CompanyId == cid && l.ItemNo == id)) Flash($"Item '{id}' is used on returns to vendor and cannot be deleted. Mark it inactive instead.", true);
        else if (await db.ItemBundles.AnyAsync(x => (x.ItemNo == id || x.BundleItemNo == id) && db.CompanyWebStores.Any(w => w.WebStoreId == x.WebStoreId && w.CompanyId == cid))) Flash($"Item '{id}' is used in item bundles and cannot be deleted.", true);
        else { var path = item.ImagePath; db.Items.Remove(item); await db.SaveChangesAsync(); images.Delete(path, cid); Flash($"Item '{id}' deleted."); }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadEditContextAsync(ItemEditViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        vm.Categories = await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == vm.Company.CompanyId).OrderBy(s => s.StoreId).Select(s => s.StoreId).ToListAsync();
        vm.Uoms = await db.Uoms.AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.UOM).Select(u => u.UOM).ToListAsync();
        vm.Brands = await db.Brands.AsNoTracking().Where(b => b.CompanyId == vm.Company.CompanyId).OrderBy(b => b.Brand).Select(b => b.Brand).ToListAsync();
        vm.Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
        vm.MeqPortalOptions = await MeqPortals.ListAsync(db);
        // Primary bin choices: bins (active or not) of the locations of the company's stores, never an MRB location.
        var cid = vm.Company.CompanyId;
        vm.Bins = await db.LocationBins.AsNoTracking()
            .Where(b => !b.LocationId.StartsWith("MRB")
                && db.LocationStores.Any(ls => ls.LocationId == b.LocationId && db.CompanyStores.Any(s => s.StoreId == ls.StoreId && s.CompanyId == cid)))
            .Select(b => b.BinCode).Distinct().OrderBy(b => b).ToListAsync();
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new ItemEditViewModel();
        await LoadEditContextAsync(vm);
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var i = await db.Items.AsNoTracking().Where(x => x.CompanyId == vm.Company.CompanyId && x.ItemNo == id)
            .Select(x => new { Item = x, HasImage = x.ImagePath != null && x.ImagePath != "" }).FirstOrDefaultAsync();
        if (i == null) return NotFound();
        var it = i.Item;
        vm.Input = new ItemEditViewModel.InputModel
        {
            ItemNo = it.ItemNo, Description = it.Description, HSCode = it.HSCode, CountryOfOrigin = it.CountryOfOrigin, Barcode = it.Barcode, Category = it.Category,
            Brand = it.Brand, UOM = it.UOM, RSP = it.RSP, WeightKg = it.WeightKg, ShipmentWeightKg = it.ShipmentWeightKg,
            LengthCm = it.LengthCm, WidthCm = it.WidthCm, HeightCm = it.HeightCm, IsExpiry = it.IsExpiry, IsOverSized = it.IsOverSized, IsActive = it.IsActive,
            PrimaryBinCode = it.PrimaryBinCode, MEQ = it.MEQ, MEQPortal = it.MEQPortal
        };
        vm.SavedBin = it.PrimaryBinCode ?? "";
        vm.SavedMeqPortal = it.MEQPortal ?? "";
        vm.SavedBrand = it.Brand ?? "";
        vm.SavedCategory = it.Category ?? "";
        vm.Conversions = await db.ItemUoms.AsNoTracking().Where(c => c.CompanyId == vm.Company.CompanyId && c.ItemNo == id).OrderBy(c => c.Factor).ThenBy(c => c.UOM)
            .Select(c => new ConvRow { UOM = c.UOM, Factor = c.Factor }).ToListAsync();
        vm.Uoms = vm.Uoms.Union(vm.Conversions.Select(c => c.UOM!)).Union(new[] { it.UOM }).OrderBy(u => u).ToList();
        vm.HasImage = i.HasImage; vm.UpdatedOn = it.UpdatedOn; vm.UpdatedBy = it.UpdatedBy;
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(ItemEditViewModel vm)
    {
        await LoadEditContextAsync(vm);
        var input = vm.Input;
        var cid = vm.Company.CompanyId;
        var itemNo = input.ItemNo.Trim().ToUpperInvariant();
        ModelState.Remove("Input.ItemNo");
        if (itemNo.Length == 0) ModelState.AddModelError("Input.ItemNo", "Item No is required.");
        else if (vm.Creating && !Regex.IsMatch(itemNo, "^[A-Z0-9._-]{1,50}$"))
            ModelState.AddModelError("Input.ItemNo", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (vm.Creating && await db.Items.AnyAsync(i => i.CompanyId == cid && i.ItemNo == itemNo))
            ModelState.AddModelError("Input.ItemNo", "This Item No already exists in this company.");

        input.UOM = (input.UOM ?? "").Trim().ToUpperInvariant();
        if (!await db.Uoms.AnyAsync(u => u.UOM == input.UOM && (u.IsActive || db.Items.Any(i => i.CompanyId == cid && i.ItemNo == itemNo && i.UOM == u.UOM))))
            ModelState.AddModelError("Input.UOM", "Choose a valid unit of measure.");

        input.CountryOfOrigin = (input.CountryOfOrigin ?? "").Trim().ToUpperInvariant();
        if (input.CountryOfOrigin.Length > 0 && !await db.Countries.AnyAsync(c => c.CountryCode == input.CountryOfOrigin))
            ModelState.AddModelError("Input.CountryOfOrigin", "Choose a country from the list.");

        // Barcode is compulsory and unique within the company (other companies may reuse it).
        input.Barcode = (input.Barcode ?? "").Trim();
        ModelState.Remove("Input.Barcode");
        if (input.Barcode.Length == 0) ModelState.AddModelError("Input.Barcode", "Barcode is required.");
        else if (await db.Items.AnyAsync(i => i.CompanyId == cid && i.Barcode == input.Barcode && i.ItemNo != itemNo))
            ModelState.AddModelError("Input.Barcode", "Another item of this company already uses this barcode.");

        // Primary bin: empty, one of the offered bins, or left as it already was.
        vm.SavedBin = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.ItemNo == itemNo).Select(i => i.PrimaryBinCode).FirstOrDefaultAsync() ?? "";
        input.PrimaryBinCode = (input.PrimaryBinCode ?? "").Trim();
        if (input.PrimaryBinCode.Length > 0)
        {
            var bin = vm.Bins.FirstOrDefault(b => b.Equals(input.PrimaryBinCode, StringComparison.OrdinalIgnoreCase))
                ?? (!vm.Creating && vm.SavedBin.Equals(input.PrimaryBinCode, StringComparison.OrdinalIgnoreCase) ? vm.SavedBin : null);
            if (bin == null) ModelState.AddModelError("Input.PrimaryBinCode", "Choose a bin from the list.");
            else input.PrimaryBinCode = bin;
        }

        // Category: empty, one of the company's Store IDs (tblCompanyStore), or left as it already was.
        vm.SavedCategory = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.ItemNo == itemNo).Select(i => i.Category).FirstOrDefaultAsync() ?? "";
        input.Category = (input.Category ?? "").Trim();
        if (input.Category.Length > 0)
        {
            var cat = vm.Categories.FirstOrDefault(c => c.Equals(input.Category, StringComparison.OrdinalIgnoreCase))
                ?? (!vm.Creating && vm.SavedCategory.Equals(input.Category, StringComparison.OrdinalIgnoreCase) ? vm.SavedCategory : null);
            if (cat == null) ModelState.AddModelError("Input.Category", "Choose a category from the list.");
            else input.Category = cat;
        }

        // Brand: empty, one of the company's brands (tblBrand), or left as it already was.
        vm.SavedBrand = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.ItemNo == itemNo).Select(i => i.Brand).FirstOrDefaultAsync() ?? "";
        input.Brand = (input.Brand ?? "").Trim();
        if (input.Brand.Length > 0)
        {
            var brand = vm.Brands.FirstOrDefault(b => b.Equals(input.Brand, StringComparison.OrdinalIgnoreCase))
                ?? (!vm.Creating && vm.SavedBrand.Equals(input.Brand, StringComparison.OrdinalIgnoreCase) ? vm.SavedBrand : null);
            if (brand == null) ModelState.AddModelError("Input.Brand", "Choose a brand from the list.");
            else input.Brand = brand;
        }

        // MEQ Portal: empty, a portal of a web store, or left as it already was.
        vm.SavedMeqPortal = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.ItemNo == itemNo).Select(i => i.MEQPortal).FirstOrDefaultAsync() ?? "";
        var meqPortal = MeqPortals.Accept(input.MEQPortal, vm.MeqPortalOptions, vm.SavedMeqPortal);
        if (meqPortal == null) ModelState.AddModelError("Input.MEQPortal", "Choose a portal from the list.");
        else input.MEQPortal = meqPortal;

        // Per-item conversions: blank rows are ignored; each unit once, never the base unit, factor > 0.
        var convs = new List<ConvRow>();
        for (var n = 0; n < vm.Conversions.Count; n++)
        {
            var c = vm.Conversions[n]; var u = (c.UOM ?? "").Trim().ToUpperInvariant();
            if (u.Length == 0 && c.Factor == null) continue;
            if (u.Length == 0) { ModelState.AddModelError("Conversions", "Choose a unit for each conversion row."); continue; }
            if (u == input.UOM) ModelState.AddModelError("Conversions", $"{u} is the base unit; it does not need a conversion.");
            else if (convs.Any(x => x.UOM == u)) ModelState.AddModelError("Conversions", $"{u} is listed more than once.");
            else if (c.Factor is not > 0 || c.Factor % 1 != 0 || c.Factor > 2000000000m) ModelState.AddModelError("Conversions", $"Enter a whole number of {input.UOM} in 1 {u} (1 or more).");
            else convs.Add(new ConvRow { UOM = u, Factor = c.Factor });
        }
        if (convs.Count > 0)
        {
            var codes = convs.Select(x => x.UOM!).ToList();
            var known = await db.Uoms.AsNoTracking().Where(u => codes.Contains(u.UOM)).Select(u => u.UOM).ToListAsync();
            foreach (var u in codes.Except(known)) ModelState.AddModelError("Conversions", $"{u} is not a known unit of measure.");
        }
        vm.Conversions = convs;

        Item? item = null;
        if (!vm.Creating)
        {
            item = await db.Items.Include(i => i.Conversions).FirstOrDefaultAsync(i => i.CompanyId == cid && i.ItemNo == itemNo);
            if (item == null) return NotFound();
        }

        // Image: validate by size and by file signature, not by the client-supplied name or type.
        byte[]? newImage = null; string? newType = null;
        if (vm.Image is { Length: > 0 })
        {
            if (vm.Image.Length > MaxImageBytes) ModelState.AddModelError("Image", "The image is larger than 2 MB.");
            else
            {
                using var ms = new MemoryStream();
                await vm.Image.CopyToAsync(ms);
                newImage = ms.ToArray();
                newType = ImageTypes.Detect(newImage);
                if (newType == null) ModelState.AddModelError("Image", "Use a PNG, JPEG, GIF or WebP image.");
            }
        }

        if (!ModelState.IsValid)
        {
            vm.Uoms = vm.Uoms.Union(vm.Conversions.Select(c => c.UOM!)).OrderBy(u => u).ToList();
            input.ItemNo = itemNo;
            vm.HasImage = item != null && await db.Items.AnyAsync(i => i.CompanyId == cid && i.ItemNo == itemNo && i.ImagePath != null && i.ImagePath != "");
            return View(vm);
        }

        if (vm.Creating)
        {
            item = new Item { CompanyId = cid, ItemNo = itemNo };
            db.Items.Add(item);
        }
        item!.Description = input.Description?.Trim();
        item.HSCode = input.HSCode?.Trim();
        item.CountryOfOrigin = input.CountryOfOrigin;
        item.Barcode = input.Barcode;
        item.PrimaryBinCode = input.PrimaryBinCode;
        item.Category = input.Category?.Trim();
        item.Brand = input.Brand?.Trim();
        item.UOM = input.UOM;
        item.RSP = input.RSP;
        item.WeightKg = input.WeightKg; item.ShipmentWeightKg = input.ShipmentWeightKg; item.LengthCm = input.LengthCm; item.WidthCm = input.WidthCm; item.HeightCm = input.HeightCm;
        item.IsExpiry = input.IsExpiry;
        item.IsOverSized = input.IsOverSized;
        item.MEQ = input.MEQ ?? 0;
        item.MEQPortal = input.MEQPortal;
        item.IsActive = input.IsActive;
        // Replace the item's conversion set: update changed factors, add new units, remove dropped ones.
        var now = DateTime.UtcNow;
        foreach (var existing in item.Conversions.Where(e => convs.All(c => c.UOM != e.UOM)).ToList()) db.ItemUoms.Remove(existing);
        foreach (var c in convs)
        {
            var row = item.Conversions.FirstOrDefault(e => e.UOM == c.UOM);
            if (row == null) { db.ItemUoms.Add(new ItemUom { CompanyId = cid, ItemNo = itemNo, UOM = c.UOM!, Factor = (int)c.Factor!.Value, UpdatedOn = now, UpdatedBy = cu.User?.Id }); }
            else if (row.Factor != (int)c.Factor!.Value) { row.Factor = (int)c.Factor.Value; row.UpdatedOn = now; row.UpdatedBy = cu.User?.Id; }
        }
        // Image file: written to Images/{CompanyId}/ first; the old file is removed only after the database save succeeds.
        var oldPath = item.ImagePath; string? savedPath = null; var deleteOld = false;
        try
        {
            if (newImage != null)
            {
                savedPath = await images.SaveAsync(cid, itemNo, newImage, newType!);
                item.ImagePath = savedPath; deleteOld = true;
            }
            else if (vm.RemoveImage) { item.ImagePath = ""; deleteOld = true; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (vm.Creating) db.Entry(item).State = EntityState.Detached;
            ModelState.AddModelError("Image", "The image could not be saved to the Images folder. Check that the application can write to it.");
            input.ItemNo = itemNo;
            vm.HasImage = !string.IsNullOrEmpty(oldPath);
            return View(vm);
        }
        item.UpdatedOn = DateTime.UtcNow;
        item.UpdatedBy = cu.User?.Id;
        try { await db.SaveChangesAsync(); }
        catch { images.Delete(savedPath, cid); throw; }
        if (deleteOld) images.Delete(oldPath, cid);
        return RedirectBack();
    }

    /// <summary>Serves an item's image from the path in tblItem.ImagePath. Only for the selected company, and only files inside Images/{CompanyId}/.</summary>
    [HttpGet("Image/{id}")]
    public async Task<IActionResult> Image(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var path = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.ItemNo == id).Select(i => i.ImagePath).FirstOrDefaultAsync();
        var physical = images.Resolve(path, cid);
        if (physical == null || ImageStore.ContentTypeFor(physical) is not { } type) return NotFound();
        Response.Headers.CacheControl = "private, max-age=3600";   // URL carries a version (?v=) that changes with each update
        return PhysicalFile(physical, type);
    }

    // ---- Import: mass import of new items (current company) from an Excel file: upload, review every row, then accept.
    // Same flow as the bin import: any invalid row blocks the whole import; rows are re-validated on accept.
    const int MaxImportRows = 2000;
    const long MaxImportBytes = 2 * 1024 * 1024;
    const decimal MaxDec = 9999999999999999.99m;
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");
    IDataProtector Protector => dp.CreateProtector("OMS.Items.Import");

    /// <summary>Column key, header text, header note, accepted header spellings (letters/digits only, lower case).</summary>
    static readonly (string Key, string Header, string Note, string[] Aliases)[] Cols =
    [
        ("ItemNo", "Item No", "Required. Letters, numbers, dot, dash or underscore, max 50. Must not already exist in this company.", ["itemid", "sku", "itemidsku"]),
        ("Description", "Description", "Required. Max 1000 characters.", ["description", "description1", "name", "itemname"]),
        ("Barcode", "Barcode", "Required. Max 50. Must be unique within the company (also inside this file).", ["barcode"]),
        ("Category", "Category", "Optional. Max 50 characters; must be a Store ID of this company (Setup > Stores).", ["category"]),
        ("Brand", "Brand", "Optional. Max 50 characters; must be one of the brands under Setup > Brands.", ["brand"]),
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
        ("IsOverSized", "Over-sized", "Optional. Yes or No. Blank = No.", ["oversized", "isoversized", "overs-ized"]),
        ("IsActive", "Active", "Optional. Yes or No. Blank = Yes.", ["active", "isactive"]),
    ];

    private async Task<ItemImportViewModel> NewImportAsync() { await cu.LoadAsync(); return new ItemImportViewModel { Company = cu.CurrentCompany! }; }

    [HttpGet("Import")]
    public async Task<IActionResult> Import() => View(await NewImportAsync());

    [HttpGet("Import/Template")]
    public IActionResult Template()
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

    [HttpPost("Import/Preview")]
    public async Task<IActionResult> Preview(IFormFile? file)
    {
        var vm = await NewImportAsync();
        IActionResult Review() => View(nameof(Import), vm);
        if (file == null || file.Length == 0) { vm.FileError = "Choose an Excel (.xlsx) file."; return Review(); }
        if (file.Length > MaxImportBytes) { vm.FileError = "The file is larger than 2 MB."; return Review(); }
        if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) { vm.FileError = "Only .xlsx files are supported."; return Review(); }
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
            var missing = new[] { "ItemNo", "Description", "Barcode" }.Where(k => !map.ContainsKey(k)).ToList();
            if (missing.Count > 0) { vm.FileError = "The first row must contain the headers 'Item No', 'Description' and 'Barcode' (other columns are optional). Use the template."; return Review(); }
            var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
            for (var r = 2; r <= lastRow; r++)
            {
                var f = Cols.ToDictionary(x => x.Key, x => map.TryGetValue(x.Key, out var c) ? ws.Cell(r, c).GetFormattedString().Trim() : "");
                if (f.Values.All(v => v.Length == 0)) continue;   // blank row
                raws.Add(new Raw(r, f));
                if (raws.Count > MaxImportRows) { vm.FileError = $"The file has more than {MaxImportRows} rows. Split it into smaller files."; return Review(); }
            }
        }
        catch (Exception) { vm.FileError = "The file could not be read as an Excel workbook."; return Review(); }
        if (raws.Count == 0) { vm.FileError = "The file has no data rows below the header."; return Review(); }
        vm.Lines = await ValidateImportAsync(vm.Company.CompanyId, raws);
        vm.Payload = Protector.Protect(JsonSerializer.Serialize(raws));
        return Review();
    }

    [HttpPost("Import/Accept")]
    public async Task<IActionResult> Accept(string payload)
    {
        var vm = await NewImportAsync();
        List<Raw>? raws;
        try { raws = JsonSerializer.Deserialize<List<Raw>>(Protector.Unprotect(payload)); } catch (Exception) { raws = null; }
        if (raws == null || raws.Count == 0) { vm.FileError = "The reviewed data expired or is invalid. Upload the file again."; return View(nameof(Import), vm); }
        vm.Lines = await ValidateImportAsync(vm.Company.CompanyId, raws);   // data may have changed since the preview
        if (vm.HasErrors) { vm.Payload = payload; return View(nameof(Import), vm); }
        foreach (var l in vm.Lines) db.Items.Add(l.Item!);
        await db.SaveChangesAsync();
        Flash($"{vm.Lines.Count} item(s) imported.");
        return RedirectBack();
    }

    static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    async Task<List<Line>> ValidateImportAsync(string cid, List<Raw> raws)
    {
        var existingIds = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid).Select(i => i.ItemNo).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingBarcodes = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.Barcode != "").Select(i => i.Barcode!).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var uoms = (await db.Uoms.AsNoTracking().Where(u => u.IsActive).Select(u => u.UOM).ToListAsync()).ToHashSet();
        var stores = (await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == cid).Select(s => s.StoreId).ToListAsync()).ToDictionary(s => s, StringComparer.OrdinalIgnoreCase);
        var brands = (await db.Brands.AsNoTracking().Where(b => b.CompanyId == cid).Select(b => b.Brand).ToListAsync()).ToDictionary(b => b, StringComparer.OrdinalIgnoreCase);
        var countries = await db.Countries.AsNoTracking().ToListAsync();
        var seenIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var seenBarcodes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = new List<Line>();
        foreach (var r in raws)
        {
            var errs = new List<string>();
            string F(string k) => r.F.TryGetValue(k, out var v) ? v.Trim() : "";
            var id = F("ItemNo").ToUpperInvariant();
            var description = F("Description"); var barcode = F("Barcode");
            if (id.Length == 0) errs.Add("Item No is missing.");
            else if (!IdRx.IsMatch(id)) errs.Add("Item No may only use letters, numbers, dot, dash or underscore (max 50).");
            else
            {
                if (existingIds.Contains(id)) errs.Add("This Item No already exists in this company.");
                if (seenIds.TryGetValue(id, out var firstId)) errs.Add($"Item No repeats row {firstId} of the file.");
                else seenIds[id] = r.Row;
            }
            if (description.Length == 0) errs.Add("Description is missing."); else if (description.Length > 1000) errs.Add("Description is longer than 1000 characters.");
            if (barcode.Length == 0) errs.Add("Barcode is missing.");
            else if (barcode.Length > 50) errs.Add("Barcode is longer than 50 characters.");
            else
            {
                if (existingBarcodes.Contains(barcode)) errs.Add("Another item of this company already uses this barcode.");
                if (seenBarcodes.TryGetValue(barcode, out var firstBc)) errs.Add($"Barcode repeats row {firstBc} of the file.");
                else seenBarcodes[barcode] = r.Row;
            }
            void Max(string k, string label, int max) { if (F(k).Length > max) errs.Add($"{label} is longer than {max} characters."); }
            Max("Description", "Description", 1000);
            Max("Category", "Category", 50); Max("Brand", "Brand", 50); Max("HSCode", "HS Code", 20);

            var categoryName = F("Category");
            if (categoryName.Length > 0)
            {
                if (stores.TryGetValue(categoryName, out var knownStore)) categoryName = knownStore;
                else errs.Add($"Category '{categoryName}' is not a Store ID of this company (Setup > Stores).");
            }
            var brandName = F("Brand");
            if (brandName.Length > 0)
            {
                if (brands.TryGetValue(brandName, out var known)) brandName = known;
                else errs.Add($"Brand '{brandName}' is not one of this company's brands (Setup > Brands).");
            }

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
            var overSized = YesNo("IsOverSized", "Over-sized", false);
            var active = YesNo("IsActive", "Active", true);

            var item = errs.Count > 0 ? null : new Item
            {
                CompanyId = cid, ItemNo = id, Barcode = barcode, Description = description,
                Category = categoryName, Brand = brandName, UOM = uom, RSP = rsp, WeightKg = wt, ShipmentWeightKg = swt,
                LengthCm = len, WidthCm = wid, HeightCm = hgt, HSCode = F("HSCode"), CountryOfOrigin = coCode,
                IsExpiry = expiry, IsOverSized = overSized, IsActive = active, UpdatedOn = DateTime.UtcNow, UpdatedBy = cu.User?.Id
            };
            var show = new Dictionary<string, string> { ["ItemNo"] = id, ["Description"] = description, ["Barcode"] = barcode, ["Category"] = categoryName,
                ["Brand"] = brandName, ["UOM"] = uom, ["RSP"] = rsp.ToString("N2"), ["Expiry"] = expiry ? "Yes" : "No", ["OverSized"] = overSized ? "Yes" : "No", ["Active"] = active ? "Yes" : "No" };
            result.Add(new Line(r.Row, show, item, errs));
        }
        return result;
    }
}
