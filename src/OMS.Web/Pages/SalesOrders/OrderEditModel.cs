using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.SalesOrders;

/// <summary>Create/edit logic shared by sales orders and draft sales orders; the two pages differ only in the tables used and a few labels.</summary>
public abstract class OrderEditModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : PageModel
{
    protected readonly AppDbContext Db = db;
    /// <summary>"sales order" / "draft sales order".</summary>
    public abstract string Noun { get; }
    /// <summary>False for drafts: they have no Ship-To columns, so the customer is always typed in.</summary>
    public virtual bool UsesShipTo => true;
    /// <summary>Which of the company's web stores this kind of order can be placed on.</summary>
    protected virtual bool AllowsWebStore(CompanyWebStore webStore) => true;
    public abstract string ListPage { get; }
    protected abstract string NumberCode { get; }
    protected abstract string ActionSuffix { get; }
    protected abstract SalesHeaderBase NewHeader();
    protected abstract Task<SalesHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked);
    protected abstract IEnumerable<SalesLineBase> LinesOf(SalesHeaderBase header);
    protected abstract SalesLineBase CreateLine();
    /// <summary>Adds the lines to the header (and to the context), replacing any it already has.</summary>
    protected abstract void SetLines(SalesHeaderBase header, List<SalesLineBase> lines);
    protected abstract Task<string?> LastDocumentNoAsync(string companyId, string prefix);
    public Company Company { get; private set; } = null!;
    public List<CompanyWebStore> WebStoreOptions { get; private set; } = new();
    public List<Models.ShipTo> ShipToOptions { get; private set; } = new();
    public List<string> Countries { get; private set; } = new();
    /// <summary>Active items of the current company with their available quantity (for the picker).</summary>
    public record UomOption(string Uom, int Factor);
    public record ItemOption(string Id, string Name, string Uom, decimal Price, int Available, List<UomOption> Uoms, decimal WeightKg, decimal ShipWeightKg);
    public List<ItemOption> ItemOptions { get; private set; } = new();
    public string? DocumentNo { get; private set; }
    /// <summary>The stored order (or a new one), for the fields users cannot edit.</summary>
    public SalesHeaderBase Order { get; private set; } = null!;
    /// <summary>Locations of the company's stores.</summary>
    public List<string> LocationOptions { get; private set; } = new();

    /// <summary>Sales orders only: "overview" when the order was opened from SO Overview, so Save and Cancel go back there.</summary>
    [BindProperty(SupportsGet = true)] public string? From { get; set; }
    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty] public List<LineInput> Lines { get; set; } = new();

    public class InputModel
    {
        [Display(Name = "Web Store")] public string? WebStoreId { get; set; }
        [Display(Name = "Order date")] public DateTime? OrderDate { get; set; }
        [MaxLength(100), Display(Name = "External Document No")] public string? ExternalOrderNo { get; set; }
        [Display(Name = "Ad hoc (enter the address manually)")] public bool IsAdHoc { get; set; }
        [Display(Name = "Ship-To")] public string? ShipToId { get; set; }
        [MaxLength(200), Display(Name = "Customer name")] public string? CustomerName { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [MaxLength(200), EmailAddress] public string? Email { get; set; }
        [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [MaxLength(100)] public string? Country { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        [MaxLength(50), Display(Name = "Order notes")] public string? OrderNotes { get; set; }
        [MaxLength(50), Display(Name = "Location")] public string? LocationId { get; set; }
        [MaxLength(50), Display(Name = "Carrier name")] public string? CarrierName { get; set; }
        [MaxLength(50), Display(Name = "Package tracking no")] public string? PackageTrackingNo { get; set; }
    }
    public class LineInput { public string? ItemId { get; set; } public string? UOM { get; set; } public int? Quantity { get; set; } public decimal? UnitPrice { get; set; } /* the saved line this row came from; empty for a new row */ public int? SourceLineNo { get; set; } }

    private async Task LoadAsync()
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Order = NewHeader();
        var cid = Company.CompanyId;
        WebStoreOptions = await Db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid).OrderBy(w => w.WebStoreId).ToListAsync();
        WebStoreOptions = WebStoreOptions.Where(AllowsWebStore).ToList();
        ShipToOptions = await Db.ShipTos.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.ShipToId).ToListAsync();
        Countries = await Db.Countries.AsNoTracking().OrderBy(c => c.Country).Select(c => c.Country).ToListAsync();
        LocationOptions = await inventory.GrantedLocationIds(cid).Distinct().OrderBy(l => l).ToListAsync();
        var stock = await Db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid)
            .GroupBy(r => r.ItemId).Select(g => new { g.Key, Total = g.Sum(r => r.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Total);
        var conversions = (await Db.ItemUoms.AsNoTracking().Where(u => u.CompanyId == cid).OrderBy(u => u.Factor).ToListAsync()).ToLookup(u => u.ItemId);
        // Only this company's own (active) items can be picked.
        ItemOptions = (await Db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.IsActive).OrderBy(i => i.ItemId)
            .Select(i => new { i.ItemId, i.Name, i.UOM, i.RSP, i.WeightKg, i.ShipmentWeightKg }).ToListAsync())
            // Units an item can be ordered in: its base unit (factor 1) and its own tblItemUOM conversions.
            .Select(i => new ItemOption(i.ItemId, i.Name, i.UOM, i.RSP, stock.GetValueOrDefault(i.ItemId),
                conversions[i.ItemId].Select(u => new UomOption(u.UOM, u.Factor)).Prepend(new UomOption(i.UOM, 1)).ToList(), i.WeightKg, i.ShipmentWeightKg)).ToList();
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        await LoadAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; Input.OrderDate = DateTime.Today; return Page(); }
        var h = await FindAsync(Company.CompanyId, id, tracked: false);
        if (h == null) return NotFound();
        if (h.Status != "OPEN") { TempData["Error"] = $"Order {id} is {h.Status} and can no longer be edited."; return RedirectToPage("View", new { id, from = From }); }
        DocumentNo = h.DocumentNo;
        Order = h;
        // A saved location stays selectable even if no store uses it any more.
        if (h.LocationId != "" && !LocationOptions.Contains(h.LocationId)) LocationOptions.Add(h.LocationId);
        var so = h as SalesHeader;
        Input = new InputModel
        {
            WebStoreId = h.WebStoreId, OrderDate = h.OrderDate, ExternalOrderNo = h.ExternalOrderNo,
            CustomerName = h.CustomerName, Phone = h.Phone, Email = h.Email, Address1 = h.Address1, Address2 = h.Address2, City = h.City, State = h.State,
            PostalCode = h.PostalCode, Country = h.Country, Remarks = h.Remarks, OrderNotes = h.OrderNotes, LocationId = h.LocationId,
            CarrierName = so?.CarrierName, PackageTrackingNo = so?.PackageTrackingNo, IsAdHoc = so?.IsAdHoc ?? true, ShipToId = so?.ShipToId
        };
        Lines = LinesOf(h).OrderBy(l => l.DocumentLineNo).Select(l => new LineInput { ItemId = l.ItemId, UOM = l.UOM, Quantity = l.Quantity, UnitPrice = l.UnitPrice, SourceLineNo = l.DocumentLineNo }).ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? id)
    {
        await LoadAsync();
        var cid = Company.CompanyId;
        var items = ItemOptions.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);

        SalesHeaderBase? existing = null;
        if (!Creating)
        {
            existing = await FindAsync(cid, id, tracked: true);
            if (existing == null) return NotFound();
            if (existing.Status != "OPEN") { TempData["Error"] = $"Order {id} is {existing.Status} and can no longer be edited."; return RedirectToPage("View", new { id, from = From }); }
            DocumentNo = existing.DocumentNo;
            Order = existing;
            if (existing.LocationId != "" && !LocationOptions.Contains(existing.LocationId)) LocationOptions.Add(existing.LocationId);
        }

        if (string.IsNullOrEmpty(Input.WebStoreId) || WebStoreOptions.All(w => w.WebStoreId != Input.WebStoreId))
            ModelState.AddModelError("Input.WebStoreId", "Choose one of this company's web stores.");
        Input.OrderDate ??= DateTime.Today;
        if (string.IsNullOrEmpty(Input.LocationId) || !LocationOptions.Contains(Input.LocationId))
            ModelState.AddModelError("Input.LocationId", "Choose a location of this company's stores.");

        if (!UsesShipTo) Input.IsAdHoc = true;
        // Customer: either a Ship-To of this company (its details are copied) or an ad hoc address typed in.
        Models.ShipTo? shipTo = null;
        if (!Input.IsAdHoc)
        {
            shipTo = ShipToOptions.FirstOrDefault(s => s.ShipToId == Input.ShipToId);
            if (shipTo == null) ModelState.AddModelError("Input.ShipToId", "Choose a Ship-To, or tick Ad hoc to enter the address manually.");
        }

        // Compulsory customer fields, whether typed in (ad hoc) or copied from the Ship-To.
        if (Input.IsAdHoc || shipTo != null)
        {
            foreach (var (field, label, value) in new[]
            {
                ("CustomerName", "Customer name", shipTo != null ? shipTo.Name : Input.CustomerName),
                ("Address1", "Address line 1", shipTo != null ? shipTo.Address1 : Input.Address1),
                ("PostalCode", "Postal code", shipTo != null ? shipTo.PostalCode : Input.PostalCode),
                ("Country", "Country", shipTo != null ? shipTo.Country : Input.Country)
            })
                if (string.IsNullOrWhiteSpace(value))
                    ModelState.AddModelError("Input." + field, shipTo == null ? $"{label} is required."
                        : $"Ship-To {shipTo.ShipToId} has no {label.ToLowerInvariant()}. Add it under Setup → Ship-To, or tick Ad hoc.");
        }

        // Blank rows are ignored; every other row needs one of this company's items and a positive quantity.
        var lines = Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemId) || l.Quantity != null).ToList();
        if (lines.Count == 0) ModelState.AddModelError("", "Add at least one item line.");
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i]; var n = i + 1;
            var iid = (l.ItemId ?? "").Trim();
            if (!items.TryGetValue(iid, out var it)) { ModelState.AddModelError("", $"Line {n}: '{iid}' is not an active item of {Company.Name}."); continue; }
            l.ItemId = it.Id;
            if (string.IsNullOrWhiteSpace(l.UOM)) l.UOM = it.Uom;
            var unit = it.Uoms.FirstOrDefault(u => u.Uom == l.UOM);
            if (unit == null) ModelState.AddModelError("", $"Line {n}: unit '{l.UOM}' is not defined for item {it.Id}.");
            if (l.Quantity is null or < 1) ModelState.AddModelError("", $"Line {n}: quantity must be at least 1.");
            else if (unit != null && (long)l.Quantity.Value * unit.Factor > int.MaxValue) ModelState.AddModelError("", $"Line {n}: quantity is too large.");
            if (l.UnitPrice is < 0) ModelState.AddModelError("", $"Line {n}: price cannot be negative.");
            else if (unit != null && l.Quantity is > 0 && (l.UnitPrice ?? it.Price * unit.Factor) > 9_999_999_999_999_999m / l.Quantity.Value) ModelState.AddModelError("", $"Line {n}: the line total is too large.");
        }
        if (!ModelState.IsValid) return Page();

        void Fill(SalesHeaderBase h)
        {
            h.WebStoreId = Input.WebStoreId!; h.OrderDate = Input.OrderDate!.Value.Date;
            h.ExternalOrderNo = Input.ExternalOrderNo?.Trim(); h.Remarks = Input.Remarks?.Trim();
            h.OrderNotes = Input.OrderNotes?.Trim() ?? ""; h.LocationId = Input.LocationId ?? "";
            if (h is SalesHeader so)
            {
                so.IsAdHoc = Input.IsAdHoc; so.ShipToId = shipTo?.ShipToId ?? "";
                so.CarrierName = Input.CarrierName?.Trim() ?? ""; so.PackageTrackingNo = Input.PackageTrackingNo?.Trim() ?? "";
            }
            if (shipTo != null)
            {
                h.CustomerName = shipTo.Name; h.Phone = shipTo.Phone; h.Email = shipTo.Email;
                h.Address1 = shipTo.Address1; h.Address2 = shipTo.Address2; h.City = shipTo.City; h.State = shipTo.State;
                h.PostalCode = shipTo.PostalCode; h.Country = shipTo.Country;
            }
            else
            {
                h.CustomerName = Input.CustomerName?.Trim(); h.Phone = Input.Phone?.Trim(); h.Email = Input.Email?.Trim();
                h.Address1 = Input.Address1?.Trim(); h.Address2 = Input.Address2?.Trim(); h.City = Input.City?.Trim(); h.State = Input.State?.Trim();
                h.PostalCode = Input.PostalCode?.Trim(); h.Country = Input.Country?.Trim();
            }
            h.UpdatedOn = DateTime.UtcNow; h.UpdatedBy = cu.User?.Id ?? "";
        }
        // Quantities above the available stock are allowed by design.
        SalesLineBase NewLine(string documentNo, int no, LineInput l)
        {
            var it = items[l.ItemId!];
            var factor = it.Uoms.First(u => u.Uom == l.UOM).Factor;
            var price = Math.Round(l.UnitPrice ?? it.Price * factor, 2);   // a typed price wins; RSP is per base unit
            var line = CreateLine();
            line.CompanyId = cid; line.DocumentNo = documentNo; line.DocumentLineNo = no; line.ItemId = it.Id; line.ItemName = it.Name; line.UOM = l.UOM; line.Quantity = l.Quantity!.Value;
            line.BaseUOM = it.Uom; line.BaseQuantity = l.Quantity.Value * factor; line.UnitPrice = price; line.TotalPrice = price * l.Quantity.Value;
            return line;
        }

        // Item weights are per base unit, so each line weighs weight x BaseQuantity.
        void Weigh(SalesHeaderBase h, List<SalesLineBase> saved)
        {
            if (h is not SalesHeader so) return;   // drafts keep no weights; Finalize works them out
            so.TotalItemWeightKg = saved.Sum(l => items[l.ItemId].WeightKg * l.BaseQuantity);
            so.TotalShipWeight = saved.Sum(l => items[l.ItemId].ShipWeightKg * l.BaseQuantity);
        }

        if (existing != null)
        {
            Fill(existing);
            existing.ActionTaken = "Edit " + ActionSuffix;
            var no = 0;
            var replaced = lines.Select(l => NewLine(existing.DocumentNo, ++no, l)).ToList();
            // A line that came from a draft keeps saying so while its row stays and keeps the same item.
            if (existing is SalesHeader stored)
            {
                var fromDraft = stored.Lines.Where(x => x.DraftDocumentLineNo != "").ToDictionary(x => x.DocumentLineNo);
                for (var i = 0; i < replaced.Count; i++)
                    if (lines[i].SourceLineNo is int source && fromDraft.Remove(source, out var old) && old.ItemId == replaced[i].ItemId)
                    {
                        var line = (SalesLine)replaced[i];
                        line.DraftDocumentNo = old.DraftDocumentNo; line.DraftDocumentLineNo = old.DraftDocumentLineNo;
                    }
            }
            SetLines(existing, replaced);   // the line set is replaced
            Weigh(existing, replaced);
            try { await Db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = $"Order {id} was changed by someone else, so your edit was not saved."; return RedirectToPage("View", new { id, from = From }); }
            TempData["Message"] = $"{char.ToUpper(Noun[0])}{Noun[1..]} {existing.DocumentNo} updated.";
            return RedirectToPage(ListPage);
        }

        for (var attempt = 0; ; attempt++)
        {
            var prefix = DocumentNumbers.Prefix(NumberCode);
            var documentNo = DocumentNumbers.Next(prefix, await LastDocumentNoAsync(cid, prefix));
            var h = NewHeader();
            h.CompanyId = cid; h.DocumentNo = documentNo; h.Status = "OPEN"; h.ActionTaken = "Insert " + ActionSuffix; h.DocumentDate = DateTime.Now;
            Fill(h);
            var no = 0;
            var added = lines.Select(l => NewLine(documentNo, ++no, l)).ToList();
            SetLines(h, added);
            Weigh(h, added);
            Db.Add(h);
            try { await Db.SaveChangesAsync(); }
            catch (DbUpdateException) when (attempt < 3) { Db.ChangeTracker.Clear(); continue; }   // someone else took this number: try the next
            TempData["Message"] = $"{char.ToUpper(Noun[0])}{Noun[1..]} {documentNo} created.";
            return RedirectToPage("View", new { id = documentNo });
        }
    }
}
