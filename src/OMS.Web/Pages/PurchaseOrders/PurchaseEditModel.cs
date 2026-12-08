using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.PurchaseOrders;

/// <summary>Create/edit logic shared by purchase orders and draft purchase orders; the two pages differ only in the tables used and a few labels.</summary>
public abstract class PurchaseEditModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : PageModel
{
    protected readonly AppDbContext Db = db;
    /// <summary>"purchase order" / "draft purchase order".</summary>
    public abstract string Noun { get; }
    public abstract string ListPage { get; }
    protected abstract string NumberCode { get; }
    protected abstract string ActionSuffix { get; }
    protected abstract PurchaseHeaderBase NewHeader();
    protected abstract Task<PurchaseHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked);
    protected abstract IEnumerable<PurchaseLineBase> LinesOf(PurchaseHeaderBase header);
    protected abstract PurchaseLineBase CreateLine();
    /// <summary>Adds the lines to the header (and to the context), replacing any it already has.</summary>
    protected abstract void SetLines(PurchaseHeaderBase header, List<PurchaseLineBase> lines);
    protected abstract Task<string?> LastDocumentNoAsync(string companyId, string prefix);

    public Company Company { get; private set; } = null!;
    public List<Models.Supplier> SupplierOptions { get; private set; } = new();
    public List<string> Countries { get; private set; } = new();
    public record UomOption(string Uom, int Factor);
    /// <summary>Price is always null: purchase costs are typed, there is no default (RSP is a selling price).</summary>
    public record ItemOption(string Id, string Name, string Uom, decimal? Price, int Available, List<UomOption> Uoms);
    public List<ItemOption> ItemOptions { get; private set; } = new();
    public string? DocumentNo { get; private set; }
    /// <summary>Locations of the company's stores.</summary>
    public List<string> LocationOptions { get; private set; } = new();

    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    [BindProperty] public List<LineInput> Lines { get; set; } = new();

    public class InputModel
    {
        [Display(Name = "Order date")] public DateTime? OrderDate { get; set; }
        [Display(Name = "Expected date")] public DateTime? ExpectedDate { get; set; }
        [MaxLength(100), Display(Name = "External Document No")] public string? ExternalDocumentNo { get; set; }
        [Display(Name = "Ad hoc (enter the supplier manually)")] public bool IsAdHoc { get; set; }
        [Display(Name = "Supplier")] public string? SupplierId { get; set; }
        [MaxLength(200), Display(Name = "Supplier name")] public string? SupplierName { get; set; }
        [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [MaxLength(150), EmailAddress] public string? Email { get; set; }
        [MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [MaxLength(100)] public string? Country { get; set; }
        [MaxLength(1000)] public string? Remarks { get; set; }
        [MaxLength(50), Display(Name = "Order notes")] public string? OrderNotes { get; set; }
        [MaxLength(50), Display(Name = "Receiving location")] public string? LocationId { get; set; }
    }

    public class LineInput
    {
        public string? ItemId { get; set; }
        public string? UOM { get; set; }
        public int? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        /// <summary>The saved line this row came from; empty for a new row.</summary>
        public int? SourceLineNo { get; set; }
    }

    private async Task LoadAsync()
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        var cid = Company.CompanyId;
        SupplierOptions = await Db.Suppliers.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.SupplierId).ToListAsync();
        Countries = await Db.Countries.AsNoTracking().OrderBy(c => c.Country).Select(c => c.Country).ToListAsync();
        LocationOptions = await inventory.GrantedLocationIds(cid).Distinct().OrderBy(l => l).ToListAsync();
        var stock = await Db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid)
            .GroupBy(r => r.ItemId).Select(g => new { g.Key, Total = g.Sum(r => r.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Total);
        var conversions = (await Db.ItemUoms.AsNoTracking().Where(u => u.CompanyId == cid).OrderBy(u => u.Factor).ToListAsync()).ToLookup(u => u.ItemId);
        // Only this company's own (active) items can be picked.
        ItemOptions = (await Db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.IsActive).OrderBy(i => i.ItemId)
            .Select(i => new { i.ItemId, i.Name, i.UOM }).ToListAsync())
            .Select(i => new ItemOption(i.ItemId, i.Name, i.UOM, null, stock.GetValueOrDefault(i.ItemId),
                conversions[i.ItemId].Select(u => new UomOption(u.UOM, u.Factor)).Prepend(new UomOption(i.UOM, 1)).ToList())).ToList();
    }

    private IActionResult Locked(string id, string status)
    {
        TempData["Error"] = $"Order {id} is {status} and can no longer be edited.";
        return RedirectToPage("View", new { id });
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        await LoadAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; Input.OrderDate = DateTime.Today; return Page(); }
        var h = await FindAsync(Company.CompanyId, id, tracked: false);
        if (h == null) return NotFound();
        if (h.Status != "OPEN") return Locked(id, h.Status);
        DocumentNo = h.DocumentNo;
        // A saved location stays selectable even if no store uses it any more.
        if (h.LocationId != "" && !LocationOptions.Contains(h.LocationId)) LocationOptions.Add(h.LocationId);
        Input = new InputModel
        {
            OrderDate = h.OrderDate, ExpectedDate = h.ExpectedDate.Year > 1900 ? h.ExpectedDate : null, ExternalDocumentNo = h.ExternalDocumentNo,
            IsAdHoc = h.IsAdHoc, SupplierId = h.SupplierId, SupplierName = h.SupplierName, ContactPerson = h.ContactPerson, Phone = h.Phone, Email = h.Email,
            Address1 = h.Address1, Address2 = h.Address2, City = h.City, State = h.State, PostalCode = h.PostalCode, Country = h.Country,
            Remarks = h.Remarks, OrderNotes = h.OrderNotes, LocationId = h.LocationId
        };
        Lines = LinesOf(h).OrderBy(l => l.DocumentLineNo).Select(l => new LineInput { ItemId = l.ItemId, UOM = l.UOM, Quantity = l.Quantity, UnitPrice = l.UnitPrice, SourceLineNo = l.DocumentLineNo }).ToList();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? id)
    {
        await LoadAsync();
        var cid = Company.CompanyId;
        var items = ItemOptions.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);

        PurchaseHeaderBase? existing = null;
        if (!Creating)
        {
            existing = await FindAsync(cid, id, tracked: true);
            if (existing == null) return NotFound();
            if (existing.Status != "OPEN") return Locked(id!, existing.Status);
            DocumentNo = existing.DocumentNo;
            if (existing.LocationId != "" && !LocationOptions.Contains(existing.LocationId)) LocationOptions.Add(existing.LocationId);
        }

        Input.OrderDate ??= DateTime.Today;
        if (Input.ExpectedDate is { Year: <= 1900 }) ModelState.AddModelError("Input.ExpectedDate", "Enter a valid expected date or leave it blank.");
        if (string.IsNullOrEmpty(Input.LocationId) || !LocationOptions.Contains(Input.LocationId))
            ModelState.AddModelError("Input.LocationId", "Choose a location of this company's stores.");

        // Supplier: either one of this company's suppliers (its details are copied) or typed in ad hoc.
        Models.Supplier? supplier = null;
        if (!Input.IsAdHoc)
        {
            supplier = SupplierOptions.FirstOrDefault(s => s.SupplierId == Input.SupplierId);
            if (supplier == null) ModelState.AddModelError("Input.SupplierId", "Choose a supplier, or tick Ad hoc to enter one manually.");
        }
        if (Input.IsAdHoc || supplier != null)
        {
            foreach (var (field, label, value) in new[]
            {
                ("SupplierName", "Supplier name", supplier != null ? supplier.Name : Input.SupplierName),
                ("Address1", "Address line 1", supplier != null ? supplier.Address1 : Input.Address1),
                ("PostalCode", "Postal code", supplier != null ? supplier.PostalCode : Input.PostalCode),
                ("Country", "Country", supplier != null ? supplier.Country : Input.Country)
            })
                if (string.IsNullOrWhiteSpace(value))
                    ModelState.AddModelError("Input." + field, supplier == null ? $"{label} is required."
                        : $"Supplier {supplier.SupplierId} has no {label.ToLowerInvariant()}. Add it under Setup → Suppliers, or tick Ad hoc.");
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
            else if (l.Quantity is > 0 && (l.UnitPrice ?? 0) > 9_999_999_999_999_999m / l.Quantity.Value) ModelState.AddModelError("", $"Line {n}: the line total is too large.");
        }
        if (!ModelState.IsValid) return Page();

        void Fill(PurchaseHeaderBase h)
        {
            h.OrderDate = Input.OrderDate!.Value.Date; h.ExpectedDate = Input.ExpectedDate?.Date ?? new DateTime(1900, 1, 1);
            h.ExternalDocumentNo = Input.ExternalDocumentNo?.Trim(); h.Remarks = Input.Remarks?.Trim();
            h.OrderNotes = Input.OrderNotes?.Trim() ?? ""; h.LocationId = Input.LocationId ?? "";
            h.IsAdHoc = Input.IsAdHoc; h.SupplierId = supplier?.SupplierId ?? "";
            if (supplier != null)
            {
                h.SupplierName = supplier.Name; h.ContactPerson = supplier.ContactPerson; h.Phone = supplier.Phone; h.Email = supplier.Email;
                h.Address1 = supplier.Address1; h.Address2 = supplier.Address2; h.City = supplier.City; h.State = supplier.State;
                h.PostalCode = supplier.PostalCode; h.Country = supplier.Country;
            }
            else
            {
                h.SupplierName = Input.SupplierName?.Trim(); h.ContactPerson = Input.ContactPerson?.Trim(); h.Phone = Input.Phone?.Trim(); h.Email = Input.Email?.Trim();
                h.Address1 = Input.Address1?.Trim(); h.Address2 = Input.Address2?.Trim(); h.City = Input.City?.Trim(); h.State = Input.State?.Trim();
                h.PostalCode = Input.PostalCode?.Trim(); h.Country = Input.Country?.Trim();
            }
            h.UpdatedOn = DateTime.UtcNow; h.UpdatedBy = cu.User?.Id ?? "";
        }
        PurchaseLineBase NewLine(string documentNo, int no, LineInput l)
        {
            var it = items[l.ItemId!];
            var factor = it.Uoms.First(u => u.Uom == l.UOM).Factor;
            var price = Math.Round(l.UnitPrice ?? 0, 2);
            var line = CreateLine();
            line.CompanyId = cid; line.DocumentNo = documentNo; line.DocumentLineNo = no; line.ItemId = it.Id; line.ItemName = it.Name; line.UOM = l.UOM; line.Quantity = l.Quantity!.Value;
            line.BaseUOM = it.Uom; line.BaseQuantity = l.Quantity.Value * factor; line.UnitPrice = price; line.TotalPrice = price * l.Quantity.Value;
            return line;
        }

        if (existing != null)
        {
            Fill(existing);
            existing.ActionTaken = "Edit " + ActionSuffix;
            var no = 0;
            var replaced = lines.Select(l => NewLine(existing.DocumentNo, ++no, l)).ToList();
            // A line that came from a draft keeps saying so while its row stays and keeps the same item.
            if (existing is PurchaseHeader stored)
            {
                var fromDraft = stored.Lines.Where(x => x.DraftDocumentLineNo != "").ToDictionary(x => x.DocumentLineNo);
                for (var i = 0; i < replaced.Count; i++)
                    if (lines[i].SourceLineNo is int source && fromDraft.Remove(source, out var old) && old.ItemId == replaced[i].ItemId)
                    {
                        var line = (PurchaseLine)replaced[i];
                        line.DraftDocumentNo = old.DraftDocumentNo; line.DraftDocumentLineNo = old.DraftDocumentLineNo;
                    }
            }
            SetLines(existing, replaced);   // the line set is replaced
            try { await Db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = $"Order {id} was changed by someone else, so your edit was not saved."; return RedirectToPage("View", new { id }); }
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
            SetLines(h, lines.Select(l => NewLine(documentNo, ++no, l)).ToList());
            Db.Add(h);
            try { await Db.SaveChangesAsync(); }
            catch (DbUpdateException) when (attempt < 3) { Db.ChangeTracker.Clear(); continue; }   // someone else took this number: try the next
            TempData["Message"] = $"{char.ToUpper(Noun[0])}{Noun[1..]} {documentNo} created.";
            return RedirectToPage("View", new { id = documentNo });
        }
    }
}
