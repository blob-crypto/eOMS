using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Items;

public class EditModel(AppDbContext db, CurrentUserContext cu, ImageStore images) : PageModel
{
    const int MaxImageBytes = 2 * 1024 * 1024;

    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty] public IFormFile? Image { get; set; }
    [BindProperty] public bool RemoveImage { get; set; }
    [BindProperty] public List<ConvRow> Conversions { get; set; } = new();
    public const int ExtraRows = 3;
    public Company Company { get; private set; } = null!;
    public List<string> Categories { get; private set; } = new();
    public List<string> Uoms { get; private set; } = new();
    public List<CountryInfo> Countries { get; private set; } = new();
    public bool HasImage { get; private set; }
    public DateTime? UpdatedOn { get; private set; }
    public string? UpdatedBy { get; private set; }

    public class ConvRow { public string? UOM { get; set; } public decimal? Factor { get; set; } }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Item ID / SKU")] public string ItemId { get; set; } = "";
        [Required, MaxLength(200)] public string Name { get; set; } = "";
        [MaxLength(1000), Display(Name = "Description 1")] public string? Description1 { get; set; }
        [MaxLength(1000), Display(Name = "Description 2")] public string? Description2 { get; set; }
        [MaxLength(20), Display(Name = "HS code")] public string? HSCode { get; set; }
        [MaxLength(2), Display(Name = "Country of origin")] public string? CountryOfOrigin { get; set; }
        [MaxLength(50)] public string? Barcode { get; set; }
        [MaxLength(100)] public string? Category { get; set; }
        [MaxLength(100)] public string? Brand { get; set; }
        [MaxLength(10), Display(Name = "Base UOM")] public string UOM { get; set; } = "PCS";
        [Range(0, 9999999999999999.99), Display(Name = "RSP")] public decimal RSP { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Weight (kg)")] public decimal WeightKg { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Shipment weight (kg)")] public decimal ShipmentWeightKg { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Length (cm)")] public decimal LengthCm { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Width (cm)")] public decimal WidthCm { get; set; }
        [Range(0, 9999999999999999.99), Display(Name = "Height (cm)")] public decimal HeightCm { get; set; }
        [Display(Name = "Item can expire")] public bool IsExpiry { get; set; }
        public bool IsActive { get; set; } = true;
    }

    private async Task LoadContextAsync()
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Categories = await db.Items.AsNoTracking().Where(i => i.CompanyId == Company.CompanyId && i.Category != "")
            .Select(i => i.Category!).Distinct().OrderBy(c => c).ToListAsync();
        Uoms = await db.Uoms.AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.UOM).Select(u => u.UOM).ToListAsync();
        Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        await LoadContextAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var i = await db.Items.AsNoTracking().Where(x => x.CompanyId == Company.CompanyId && x.ItemId == id)
            .Select(x => new { Item = x, HasImage = x.ImagePath != null && x.ImagePath != "" }).FirstOrDefaultAsync();
        if (i == null) return NotFound();
        var it = i.Item;
        Input = new InputModel
        {
            ItemId = it.ItemId, Name = it.Name, Description1 = it.Description1, Description2 = it.Description2, HSCode = it.HSCode, CountryOfOrigin = it.CountryOfOrigin, Barcode = it.Barcode, Category = it.Category,
            Brand = it.Brand, UOM = it.UOM, RSP = it.RSP, WeightKg = it.WeightKg, ShipmentWeightKg = it.ShipmentWeightKg,
            LengthCm = it.LengthCm, WidthCm = it.WidthCm, HeightCm = it.HeightCm, IsExpiry = it.IsExpiry, IsActive = it.IsActive
        };
        Conversions = await db.ItemUoms.AsNoTracking().Where(c => c.CompanyId == Company.CompanyId && c.ItemId == id).OrderBy(c => c.Factor).ThenBy(c => c.UOM)
            .Select(c => new ConvRow { UOM = c.UOM, Factor = c.Factor }).ToListAsync();
        Uoms = Uoms.Union(Conversions.Select(c => c.UOM!)).Union(new[] { it.UOM }).OrderBy(u => u).ToList();
        HasImage = i.HasImage; UpdatedOn = it.UpdatedOn; UpdatedBy = it.UpdatedBy;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadContextAsync();
        var cid = Company.CompanyId;
        var itemId = Input.ItemId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.ItemId");
        if (itemId.Length == 0) ModelState.AddModelError("Input.ItemId", "Item ID is required.");
        else if (Creating && !Regex.IsMatch(itemId, "^[A-Z0-9._-]{1,50}$"))
            ModelState.AddModelError("Input.ItemId", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (Creating && await db.Items.AnyAsync(i => i.CompanyId == cid && i.ItemId == itemId))
            ModelState.AddModelError("Input.ItemId", "This Item ID already exists in this company.");

        Input.UOM = (Input.UOM ?? "").Trim().ToUpperInvariant();
        if (!await db.Uoms.AnyAsync(u => u.UOM == Input.UOM && (u.IsActive || db.Items.Any(i => i.CompanyId == cid && i.ItemId == itemId && i.UOM == u.UOM))))
            ModelState.AddModelError("Input.UOM", "Choose a valid unit of measure.");

        Input.CountryOfOrigin = (Input.CountryOfOrigin ?? "").Trim().ToUpperInvariant();
        if (Input.CountryOfOrigin.Length > 0 && !await db.Countries.AnyAsync(c => c.CountryCode == Input.CountryOfOrigin))
            ModelState.AddModelError("Input.CountryOfOrigin", "Choose a country from the list.");

        // Barcode is compulsory and unique within the company (other companies may reuse it).
        Input.Barcode = (Input.Barcode ?? "").Trim();
        ModelState.Remove("Input.Barcode");
        if (Input.Barcode.Length == 0) ModelState.AddModelError("Input.Barcode", "Barcode is required.");
        else if (await db.Items.AnyAsync(i => i.CompanyId == cid && i.Barcode == Input.Barcode && i.ItemId != itemId))
            ModelState.AddModelError("Input.Barcode", "Another item of this company already uses this barcode.");

        // Per-item conversions: blank rows are ignored; each unit once, never the base unit, factor > 0.
        var convs = new List<ConvRow>();
        for (var n = 0; n < Conversions.Count; n++)
        {
            var c = Conversions[n]; var u = (c.UOM ?? "").Trim().ToUpperInvariant();
            if (u.Length == 0 && c.Factor == null) continue;
            if (u.Length == 0) { ModelState.AddModelError("Conversions", "Choose a unit for each conversion row."); continue; }
            if (u == Input.UOM) ModelState.AddModelError("Conversions", $"{u} is the base unit; it does not need a conversion.");
            else if (convs.Any(x => x.UOM == u)) ModelState.AddModelError("Conversions", $"{u} is listed more than once.");
            else if (c.Factor is not > 0 || c.Factor % 1 != 0 || c.Factor > 2000000000m) ModelState.AddModelError("Conversions", $"Enter a whole number of {Input.UOM} in 1 {u} (1 or more).");
            else convs.Add(new ConvRow { UOM = u, Factor = c.Factor });
        }
        if (convs.Count > 0)
        {
            var codes = convs.Select(x => x.UOM!).ToList();
            var known = await db.Uoms.AsNoTracking().Where(u => codes.Contains(u.UOM)).Select(u => u.UOM).ToListAsync();
            foreach (var u in codes.Except(known)) ModelState.AddModelError("Conversions", $"{u} is not a known unit of measure.");
        }
        Conversions = convs;

        Item? item = null;
        if (!Creating)
        {
            item = await db.Items.Include(i => i.Conversions).FirstOrDefaultAsync(i => i.CompanyId == cid && i.ItemId == itemId);
            if (item == null) return NotFound();
        }

        // Image: validate by size and by file signature, not by the client-supplied name or type.
        byte[]? newImage = null; string? newType = null;
        if (Image is { Length: > 0 })
        {
            if (Image.Length > MaxImageBytes) ModelState.AddModelError("Image", "The image is larger than 2 MB.");
            else
            {
                using var ms = new MemoryStream();
                await Image.CopyToAsync(ms);
                newImage = ms.ToArray();
                newType = ImageTypes.Detect(newImage);
                if (newType == null) ModelState.AddModelError("Image", "Use a PNG, JPEG, GIF or WebP image.");
            }
        }

        if (!ModelState.IsValid)
        {
            Uoms = Uoms.Union(Conversions.Select(c => c.UOM!)).OrderBy(u => u).ToList();
            Input.ItemId = itemId;
            HasImage = item != null && await db.Items.AnyAsync(i => i.CompanyId == cid && i.ItemId == itemId && i.ImagePath != null && i.ImagePath != "");
            return Page();
        }

        if (Creating)
        {
            item = new Item { CompanyId = cid, ItemId = itemId };
            db.Items.Add(item);
        }
        item!.Name = Input.Name.Trim();
        item.Description1 = Input.Description1?.Trim();
        item.Description2 = Input.Description2?.Trim();
        item.HSCode = Input.HSCode?.Trim();
        item.CountryOfOrigin = Input.CountryOfOrigin;
        item.Barcode = Input.Barcode;
        item.Category = Input.Category?.Trim();
        item.Brand = Input.Brand?.Trim();
        item.UOM = Input.UOM;
        item.RSP = Input.RSP;
        item.WeightKg = Input.WeightKg; item.ShipmentWeightKg = Input.ShipmentWeightKg; item.LengthCm = Input.LengthCm; item.WidthCm = Input.WidthCm; item.HeightCm = Input.HeightCm;
        item.IsExpiry = Input.IsExpiry;
        item.IsActive = Input.IsActive;
        // Replace the item's conversion set: update changed factors, add new units, remove dropped ones.
        var now = DateTime.UtcNow;
        foreach (var existing in item.Conversions.Where(e => convs.All(c => c.UOM != e.UOM)).ToList()) db.ItemUoms.Remove(existing);
        foreach (var c in convs)
        {
            var row = item.Conversions.FirstOrDefault(e => e.UOM == c.UOM);
            if (row == null) { db.ItemUoms.Add(new ItemUom { CompanyId = cid, ItemId = itemId, UOM = c.UOM!, Factor = (int)c.Factor!.Value, UpdatedOn = now, UpdatedBy = cu.User?.Id }); }
            else if (row.Factor != (int)c.Factor!.Value) { row.Factor = (int)c.Factor.Value; row.UpdatedOn = now; row.UpdatedBy = cu.User?.Id; }
        }
        // Image file: written to Images/{CompanyId}/ first; the old file is removed only after the database save succeeds.
        var oldPath = item.ImagePath; string? savedPath = null; var deleteOld = false;
        try
        {
            if (newImage != null)
            {
                savedPath = await images.SaveAsync(cid, itemId, newImage, newType!);
                item.ImagePath = savedPath; deleteOld = true;
            }
            else if (RemoveImage) { item.ImagePath = ""; deleteOld = true; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            if (Creating) db.Entry(item).State = EntityState.Detached;
            ModelState.AddModelError("Image", "The image could not be saved to the Images folder. Check that the application can write to it.");
            Input.ItemId = itemId;
            HasImage = !string.IsNullOrEmpty(oldPath);
            return Page();
        }
        item.UpdatedOn = DateTime.UtcNow;
        item.UpdatedBy = cu.User?.Id;
        try { await db.SaveChangesAsync(); }
        catch { images.Delete(savedPath, cid); throw; }
        if (deleteOld) images.Delete(oldPath, cid);
        return RedirectToPage("Index");
    }
}
