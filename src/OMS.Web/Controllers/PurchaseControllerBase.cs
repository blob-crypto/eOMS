using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using ItemOption = OMS.Web.ViewModels.PurchaseEditViewModel.ItemOption;
using LineInput = OMS.Web.ViewModels.PurchaseEditViewModel.LineInput;
using UomOption = OMS.Web.ViewModels.PurchaseEditViewModel.UomOption;

namespace OMS.Web.Controllers;

/// <summary>Create/edit logic shared by purchase orders and draft purchase orders; the two controllers differ only in the tables used and a few labels.
/// The Edit actions are routed under each derived controller's prefix (/PurchaseOrders/Edit, /DraftPurchaseOrders/Edit).</summary>
public abstract class PurchaseControllerBase(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OmsController
{
    protected readonly AppDbContext Db = db;
    protected readonly CurrentUserContext Cu = cu;
    /// <summary>"purchase order" / "draft purchase order".</summary>
    protected abstract string Noun { get; }
    /// <summary>The list that Save and Cancel go back to.</summary>
    protected abstract string ListUrl { get; }
    protected abstract string NumberCode { get; }
    protected abstract string ActionSuffix { get; }
    protected abstract PurchaseHeaderBase NewHeader();
    protected abstract Task<PurchaseHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked);
    protected abstract IEnumerable<PurchaseLineBase> LinesOf(PurchaseHeaderBase header);
    protected abstract PurchaseLineBase CreateLine();
    /// <summary>Adds the lines to the header (and to the context), replacing any it already has.</summary>
    protected abstract void SetLines(PurchaseHeaderBase header, List<PurchaseLineBase> lines);
    protected abstract Task<string?> LastDocumentNoAsync(string companyId, string prefix);

    // Excel import of new orders of this kind (shared flow in Services/Import; routed under the derived controller's prefix).
    private Services.Import.PurchaseOrderImporter Importer => new(Db, inventory, draft: NewHeader() is PurchaseHeaderDraft);
    private const string BackLabel = "Back to list";
    [HttpGet("Import")] public Task<IActionResult> Import() => Imports.PageAsync(this, Importer, ListUrl, BackLabel);
    [HttpGet("Import/Template")] public IActionResult Template() => Imports.Template(this, Importer);
    [HttpPost("Import/Preview")] public Task<IActionResult> Preview(IFormFile? file) => Imports.PreviewAsync(this, Importer, file, ListUrl, BackLabel);
    [HttpPost("Import/Accept")] public Task<IActionResult> Accept(string? payload) => Imports.AcceptAsync(this, Importer, payload, ListUrl, BackLabel);

    private async Task LoadAsync(PurchaseEditViewModel vm)
    {
        await Cu.LoadAsync();
        vm.Company = Cu.CurrentCompany!;
        vm.Noun = Noun;
        vm.ListUrl = ReturnUrl ?? ListUrl;
        var cid = vm.Company.CompanyId;
        vm.SupplierOptions = await Db.Suppliers.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.SupplierId).ToListAsync();
        vm.Countries = await Db.Countries.AsNoTracking().OrderBy(c => c.Country).Select(c => c.Country).ToListAsync();
        vm.LocationOptions = await inventory.NonMrbLocationIds(cid).Distinct().OrderBy(l => l).ToListAsync();
        var stock = await Db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid)
            .GroupBy(r => r.ItemNo).Select(g => new { g.Key, Total = g.Sum(r => r.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Total);
        var conversions = (await Db.ItemUoms.AsNoTracking().Where(u => u.CompanyId == cid).OrderBy(u => u.Factor).ToListAsync()).ToLookup(u => u.ItemNo);
        // Only this company's own (active) items can be picked.
        vm.ItemOptions = (await Db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.IsActive).OrderBy(i => i.ItemNo)
            .Select(i => new { i.ItemNo, i.Description, i.UOM }).ToListAsync())
            .Select(i => new ItemOption(i.ItemNo, ItemText.Snapshot(i.Description), i.UOM, stock.GetValueOrDefault(i.ItemNo),
                conversions[i.ItemNo].Select(u => new UomOption(u.UOM, u.Factor)).Prepend(new UomOption(i.UOM, 1)).ToList())).ToList();
    }

    private IActionResult Locked(string id, string status)
    {
        TempData["Error"] = $"Order {id} is {status} and can no longer be edited.";
        return RedirectToAction("View", new { id });
    }

    /// <summary>The country as the list spells it, or null when it is not in the list.</summary>
    private static string? ListedCountry(PurchaseEditViewModel vm, string? country) =>
        vm.Countries.FirstOrDefault(c => c.Equals(country?.Trim(), StringComparison.OrdinalIgnoreCase));

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new PurchaseEditViewModel();
        await LoadAsync(vm);
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; vm.Input.OrderDate = DateTime.Today; return View(vm); }
        var h = await FindAsync(vm.Company.CompanyId, id, tracked: false);
        if (h == null) return NotFound();
        if (h.Status != "OPEN") return Locked(id, h.Status);
        vm.DocumentNo = h.DocumentNo;
        // A saved location stays selectable even if no store uses it any more (never an MRB one).
        if (h.LocationId != "" && !h.LocationId.StartsWith("MRB", StringComparison.OrdinalIgnoreCase) && !vm.LocationOptions.Contains(h.LocationId)) vm.LocationOptions.Add(h.LocationId);
        vm.Input = new PurchaseEditViewModel.InputModel
        {
            OrderDate = h.OrderDate, ExpectedDate = h.ExpectedDate.Year > 1900 ? h.ExpectedDate : null, ExternalDocumentNo = h.ExternalDocumentNo,
            IsAdHoc = h.IsAdHoc, SupplierId = h.SupplierId, SupplierName1 = h.SupplierName1, SupplierName2 = h.SupplierName2, ContactPerson = h.ContactPerson, Phone = h.Phone, Email = h.Email,
            Address1 = h.Address1, Address2 = h.Address2, City = h.City, State = h.State, PostalCode = h.PostalCode, Country = ListedCountry(vm, h.Country) ?? h.Country,
            Remarks = h.Remarks, OrderNotes = h.OrderNotes, LocationId = h.LocationId
        };
        vm.Lines = LinesOf(h).OrderBy(l => l.DocumentLineNo).Select(l => new LineInput { ItemNo = l.ItemNo, UOM = l.UOM, Quantity = l.Quantity, SourceLineNo = l.DocumentLineNo }).ToList();
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id, PurchaseEditViewModel vm)
    {
        await LoadAsync(vm);
        var input = vm.Input;
        var cid = vm.Company.CompanyId;
        var items = vm.ItemOptions.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);

        PurchaseHeaderBase? existing = null;
        if (!vm.Creating)
        {
            existing = await FindAsync(cid, id, tracked: true);
            if (existing == null) return NotFound();
            if (existing.Status != "OPEN") return Locked(id!, existing.Status);
            vm.DocumentNo = existing.DocumentNo;
            if (existing.LocationId != "" && !existing.LocationId.StartsWith("MRB", StringComparison.OrdinalIgnoreCase) && !vm.LocationOptions.Contains(existing.LocationId)) vm.LocationOptions.Add(existing.LocationId);
        }

        input.OrderDate ??= DateTime.Today;
        if (input.ExpectedDate is { Year: <= 1900 }) ModelState.AddModelError("Input.ExpectedDate", "Enter a valid expected date or leave it blank.");
        if (string.IsNullOrEmpty(input.LocationId) || !vm.LocationOptions.Contains(input.LocationId))
            ModelState.AddModelError("Input.LocationId", "Choose a location of this company's stores.");

        // Supplier: either one of this company's suppliers (its details are copied) or typed in ad hoc.
        Supplier? supplier = null;
        if (!input.IsAdHoc)
        {
            supplier = vm.SupplierOptions.FirstOrDefault(s => s.SupplierId == input.SupplierId);
            if (supplier == null) ModelState.AddModelError("Input.SupplierId", "Choose a supplier, or tick Ad hoc to enter one manually.");
        }
        // A typed-in address takes its country from the list only (a dropdown on the form).
        if (input.IsAdHoc && !string.IsNullOrWhiteSpace(input.Country))
        {
            if (ListedCountry(vm, input.Country) is { } listed) input.Country = listed;
            else ModelState.AddModelError("Input.Country", "Choose a country from the list.");
        }
        if (input.IsAdHoc || supplier != null)
        {
            foreach (var (field, label, value) in new[]
            {
                ("SupplierName1", "Supplier name 1", supplier != null ? supplier.Name : input.SupplierName1),
                ("Address1", "Address line 1", supplier != null ? supplier.Address1 : input.Address1),
                ("PostalCode", "Postal code", supplier != null ? supplier.PostalCode : input.PostalCode),
                ("Country", "Country", supplier != null ? supplier.Country : input.Country)
            })
                if (string.IsNullOrWhiteSpace(value))
                    ModelState.AddModelError("Input." + field, supplier == null ? $"{label} is required."
                        : $"Supplier {supplier.SupplierId} has no {label.ToLowerInvariant()}. Add it under Setup → Suppliers, or tick Ad hoc.");
            if (supplier != null && supplier.Name.Length > 100)
                ModelState.AddModelError("Input.SupplierId", $"Supplier {supplier.SupplierId} has a name longer than 100 characters, which does not fit supplier name 1. Shorten it under Setup → Suppliers, or tick Ad hoc.");
        }

        // Blank rows are ignored; every other row needs one of this company's items and a positive quantity.
        var lines = vm.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemNo) || l.Quantity != null).ToList();
        if (lines.Count == 0) ModelState.AddModelError("", "Add at least one item line.");
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i]; var n = i + 1;
            var iid = (l.ItemNo ?? "").Trim();
            if (!items.TryGetValue(iid, out var it)) { ModelState.AddModelError("", $"Line {n}: '{iid}' is not an active item of {vm.Company.Name}."); continue; }
            l.ItemNo = it.Id;
            if (string.IsNullOrWhiteSpace(l.UOM)) l.UOM = it.Uom;
            var unit = it.Uoms.FirstOrDefault(u => u.Uom == l.UOM);
            if (unit == null) ModelState.AddModelError("", $"Line {n}: unit '{l.UOM}' is not defined for item {it.Id}.");
            if (l.Quantity is null or < 1) ModelState.AddModelError("", $"Line {n}: quantity must be at least 1.");
            else if (unit != null && (long)l.Quantity.Value * unit.Factor > int.MaxValue) ModelState.AddModelError("", $"Line {n}: quantity is too large.");
        }
        if (!ModelState.IsValid) return View(vm);

        void Fill(PurchaseHeaderBase h)
        {
            h.OrderDate = input.OrderDate!.Value.Date; h.ExpectedDate = input.ExpectedDate?.Date ?? new DateTime(1900, 1, 1);
            h.ExternalDocumentNo = input.ExternalDocumentNo?.Trim(); h.Remarks = input.Remarks?.Trim();
            h.OrderNotes = input.OrderNotes?.Trim() ?? ""; h.LocationId = input.LocationId ?? "";
            h.IsAdHoc = input.IsAdHoc; h.SupplierId = supplier?.SupplierId ?? "";
            if (supplier != null)
            {
                h.SupplierName1 = supplier.Name; h.SupplierName2 = ""; h.ContactPerson = supplier.ContactPerson; h.Phone = supplier.Phone; h.Email = supplier.Email;
                h.Address1 = supplier.Address1; h.Address2 = supplier.Address2; h.City = supplier.City; h.State = supplier.State;
                h.PostalCode = supplier.PostalCode; h.Country = supplier.Country;
            }
            else
            {
                h.SupplierName1 = input.SupplierName1?.Trim(); h.SupplierName2 = input.SupplierName2?.Trim(); h.ContactPerson = input.ContactPerson?.Trim(); h.Phone = input.Phone?.Trim(); h.Email = input.Email?.Trim();
                h.Address1 = input.Address1?.Trim(); h.Address2 = input.Address2?.Trim(); h.City = input.City?.Trim(); h.State = input.State?.Trim();
                h.PostalCode = input.PostalCode?.Trim(); h.Country = input.Country?.Trim();
            }
            h.UpdatedOn = DateTime.UtcNow; h.UpdatedBy = Cu.User?.Id ?? "";
        }
        PurchaseLineBase NewLine(string documentNo, int no, LineInput l)
        {
            var it = items[l.ItemNo!];
            var factor = it.Uoms.First(u => u.Uom == l.UOM).Factor;
            var line = CreateLine();
            line.CompanyId = cid; line.DocumentNo = documentNo; line.DocumentLineNo = no; line.ItemNo = it.Id; line.ItemName = it.Name; line.UOM = l.UOM; line.Quantity = l.Quantity!.Value;
            line.BaseUOM = it.Uom; line.BaseQuantity = l.Quantity.Value * factor;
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
                    if (lines[i].SourceLineNo is int source && fromDraft.Remove(source, out var old) && old.ItemNo == replaced[i].ItemNo)
                    {
                        var line = (PurchaseLine)replaced[i];
                        line.DraftDocumentNo = old.DraftDocumentNo; line.DraftDocumentLineNo = old.DraftDocumentLineNo;
                    }
            }
            SetLines(existing, replaced);   // the line set is replaced
            try { await Db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = $"Order {id} was changed by someone else, so your edit was not saved."; return RedirectToAction("View", new { id }); }
            TempData["Message"] = $"{char.ToUpper(Noun[0])}{Noun[1..]} {existing.DocumentNo} updated.";
            return LocalRedirect(ReturnUrl ?? ListUrl);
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
            return ReturnUrl is { } back ? LocalRedirect(back) : RedirectToAction("View", new { id = documentNo });
        }
    }
}
