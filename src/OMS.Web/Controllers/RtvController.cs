using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Return to vendor: list, create/edit (OPEN only), view, delete, and Release / Re-Open / Post (stock changes live in InventoryService).</summary>
[Route("Rtv"), Authorize(Policy = "ReturnToVendor")]
public class RtvController(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OmsController
{
    private const int MaxLines = 500;

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new RtvIndexViewModel { Company = cu.CurrentCompany!, Q = q, Status = status };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var query = db.RtvHeaders.AsNoTracking().Where(h => h.CompanyId == cid);
        var sorts = new SortMap<RtvHeader>("date", true)
            .Add("documentno", h => h.DocumentNo).Add("date", h => h.OrderDate).Add("supplier", h => h.SupplierName)
            .Add("po", h => h.PurchaseDocumentNo).Add("lines", h => h.Lines.Count).Add("qty", h => h.Lines.Sum(l => (int?)l.Quantity) ?? 0)
            .Add("status", h => h.Status)
            .TieBreak(h => h.DocumentNo);
        vm.Sort = sorts.Resolve(sort, dir);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalDocumentNo!.Contains(q) || h.SupplierName!.Contains(q) || h.PurchaseDocumentNo!.Contains(q));
        if (!string.IsNullOrEmpty(status)) query = query.Where(h => h.Status == status);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(h => new RtvIndexViewModel.Row(h.DocumentNo, h.OrderDate, h.SupplierName, h.ExternalDocumentNo, h.PurchaseDocumentNo, h.Status,
                h.Lines.Count, h.Lines.Sum(l => (int?)l.Quantity) ?? 0))
            .ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpGet("View/{id}"), ActionName("View")]
    public async Task<IActionResult> Details(string id)
    {
        await cu.LoadAsync();
        var vm = new RtvDetailsViewModel { Company = cu.CurrentCompany! };
        var rtv = await db.RtvHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == vm.Company.CompanyId && h.DocumentNo == id);
        if (rtv == null) return NotFound();
        vm.Order = rtv;
        return View(vm);
    }

    [HttpPost("Release/{id}")]
    public Task<IActionResult> Release(string id, string? companyId, long version) => ActAsync(id, companyId, version, inventory.ReleaseReturnAsync, "released");

    [HttpPost("ReOpen/{id}")]
    public Task<IActionResult> ReOpen(string id, string? companyId, long version) => ActAsync(id, companyId, version, inventory.ReopenReturnAsync, "re-opened");

    [HttpPost("Post/{id}")]
    public Task<IActionResult> Post(string id, string? companyId, long version) => ActAsync(id, companyId, version, inventory.PostReturnAsync, "posted");

    // The page shown must still be the stored return, of the selected company (another tab may have changed either).
    private async Task<IActionResult> ActAsync(string id, string? companyId, long version, Func<string, string, string, Task<List<string>>> act, string done)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var current = await db.RtvHeaders.AsNoTracking().Where(h => h.CompanyId == cid && h.DocumentNo == id).Select(h => (DateTime?)h.UpdatedOn).FirstOrDefaultAsync();
        if (companyId != cid || current == null || current.Value.Ticks != version)
            TempData["Error"] = "The return or the selected company changed since the page was opened. Nothing was done; try again.";
        else
        {
            var errors = await act(cid, cu.User!.Id, id);
            if (errors.Count > 0) TempData["Error"] = $"{id} was not {done}. " + string.Join(" ", errors);
            else TempData["Message"] = $"{id} {done}.";
        }
        return RedirectToAction("View", new { id });
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var h = await db.RtvHeaders.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) Flash("Return not found.", true);
        else if (h.Status != "OPEN") Flash($"Return '{id}' is {h.Status} and can no longer be deleted.", true);
        else
        {
            db.RtvHeaders.Remove(h);
            try { await db.SaveChangesAsync(); Flash($"Return '{id}' deleted."); }
            catch (DbUpdateConcurrencyException) { Flash($"Return '{id}' was changed by someone else and was not deleted.", true); }
        }
        return RedirectToAction(nameof(Index));
    }

    // ---- Create / edit

    private async Task LoadAsync(RtvEditViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        vm.ListUrl = ReturnUrl ?? "/Rtv";
        var cid = vm.Company.CompanyId;
        vm.SupplierOptions = await db.Suppliers.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.SupplierId).ToListAsync();
        vm.Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).Select(c => c.Country).ToListAsync();
        vm.PurchaseOrders = await db.PurchaseHeaders.AsNoTracking().Where(h => h.CompanyId == cid && h.Status == "COMPLETED")
            .OrderByDescending(h => h.DocumentNo).Select(h => h.DocumentNo).ToListAsync();
        // Any stock the company holds can be returned, MRB locations included; inactive items too.
        vm.Stock = (await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.Quantity > 0)
                .OrderBy(r => r.LocationId).ThenBy(r => r.BinCode).ThenBy(r => r.LotNo).ThenBy(r => r.CustomerLotRef).ToListAsync())
            .Select(r => new RtvEditViewModel.StockOption(r.ItemNo, r.LocationId, r.BinCode, r.LotNo, r.CustomerLotRef,
                r.ExpirationDate.Year > 1900 ? r.ExpirationDate.ToString("yyyy-MM-dd") : "", r.Quantity)).ToList();
        vm.ItemOptions = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid).OrderBy(i => i.ItemNo)
                .Select(i => new { i.ItemNo, i.Description, i.UOM }).ToListAsync())
            .Select(i => new RtvEditViewModel.ItemOption(i.ItemNo, ItemText.Snapshot(i.Description) ?? "", i.UOM)).ToList();
    }

    private IActionResult Locked(string id, string status)
    {
        TempData["Error"] = $"Return {id} is {status} and can no longer be edited.";
        return RedirectToAction("View", new { id });
    }

    private static string[]? ParseFrom(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 1000) return null;
        try { return JsonSerializer.Deserialize<string[]>(value) is { Length: 4 } parts && parts.All(p => p != null) ? parts : null; }
        catch (JsonException) { return null; }
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new RtvEditViewModel();
        await LoadAsync(vm);
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; vm.Input.OrderDate = DateTime.Today; return View(vm); }
        var h = await db.RtvHeaders.AsNoTracking().Include(x => x.Lines).FirstOrDefaultAsync(x => x.CompanyId == vm.Company.CompanyId && x.DocumentNo == id);
        if (h == null) return NotFound();
        if (h.Status != "OPEN") return Locked(id, h.Status);
        vm.DocumentNo = h.DocumentNo;
        vm.Input = new RtvEditViewModel.InputModel
        {
            OrderDate = h.OrderDate, ExternalDocumentNo = h.ExternalDocumentNo, PurchaseDocumentNo = h.PurchaseDocumentNo, Remarks = h.Remarks,
            CarrierName = h.CarrierName, PackageTrackingNo = h.PackageTrackingNo, IsAdHoc = h.IsAdHoc, SupplierId = h.SupplierId, SupplierName = h.SupplierName,
            ContactPerson = h.ContactPerson, Phone = h.Phone, Email = h.Email, Address1 = h.Address1, Address2 = h.Address2, City = h.City, State = h.State,
            PostalCode = h.PostalCode, Country = h.Country
        };
        vm.Lines = h.Lines.OrderBy(l => l.DocumentLineNo).Select(l => new RtvEditViewModel.LineInput
        {
            ItemNo = l.ItemNo, From = JsonSerializer.Serialize(new[] { l.LocationId, l.BinCode, l.LotNo, l.CustomerLotRef }), Quantity = l.Quantity, Reason = l.Reason
        }).ToList();
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id, RtvEditViewModel vm)
    {
        await LoadAsync(vm);
        var input = vm.Input;
        var cid = vm.Company.CompanyId;

        RtvHeader? existing = null;
        if (!vm.Creating)
        {
            existing = await db.RtvHeaders.Include(x => x.Lines).FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
            if (existing == null) return NotFound();
            if (existing.Status != "OPEN") return Locked(id!, existing.Status);
            vm.DocumentNo = existing.DocumentNo;
        }

        input.OrderDate ??= DateTime.Today;
        var purchaseNo = (input.PurchaseDocumentNo ?? "").Trim();
        if (purchaseNo.Length > 0)
        {
            var found = vm.PurchaseOrders.FirstOrDefault(p => p.Equals(purchaseNo, StringComparison.OrdinalIgnoreCase));
            if (found == null) ModelState.AddModelError("Input.PurchaseDocumentNo", "Not a received purchase order of this company. Choose one, or leave it blank.");
            else purchaseNo = found;
        }

        // Supplier: the same rules as on a purchase order.
        Supplier? supplier = null;
        if (!input.IsAdHoc)
        {
            supplier = vm.SupplierOptions.FirstOrDefault(s => s.SupplierId == input.SupplierId);
            if (supplier == null) ModelState.AddModelError("Input.SupplierId", "Choose a supplier, or tick Ad hoc to enter one manually.");
        }
        if (input.IsAdHoc && !string.IsNullOrWhiteSpace(input.Country))
        {
            if (vm.Countries.FirstOrDefault(c => c.Equals(input.Country.Trim(), StringComparison.OrdinalIgnoreCase)) is { } listed) input.Country = listed;
            else ModelState.AddModelError("Input.Country", "Choose a country from the list.");
        }
        if (input.IsAdHoc || supplier != null)
        {
            foreach (var (field, label, value) in new[]
            {
                ("SupplierName", "Supplier name", supplier != null ? supplier.Name : input.SupplierName),
                ("Address1", "Address line 1", supplier != null ? supplier.Address1 : input.Address1),
                ("PostalCode", "Postal code", supplier != null ? supplier.PostalCode : input.PostalCode),
                ("Country", "Country", supplier != null ? supplier.Country : input.Country)
            })
                if (string.IsNullOrWhiteSpace(value))
                    ModelState.AddModelError("Input." + field, supplier == null ? $"{label} is required."
                        : $"Supplier {supplier.SupplierId} has no {label.ToLowerInvariant()}. Add it under Setup → Suppliers, or tick Ad hoc.");
            if (supplier != null && supplier.Name.Length > 100)
                ModelState.AddModelError("Input.SupplierId", $"Supplier {supplier.SupplierId} has a name longer than 100 characters. Shorten it under Setup → Suppliers, or tick Ad hoc.");
        }

        // Blank rows are ignored. Several rows may take from the same stock row, but not more than it holds together.
        var rows = vm.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemNo) || l.Quantity != null).ToList();
        if (rows.Count == 0) ModelState.AddModelError("", "Add at least one item line.");
        if (rows.Count > MaxLines) ModelState.AddModelError("", $"A return is limited to {MaxLines} lines.");
        var items = vm.ItemOptions.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
        var lines = new List<RtvLine>();
        var wanted = new Dictionary<RtvEditViewModel.StockOption, long>();
        for (var i = 0; i < Math.Min(rows.Count, MaxLines); i++)
        {
            var l = rows[i]; var n = i + 1;
            var itemNo = (l.ItemNo ?? "").Trim();
            if (!items.TryGetValue(itemNo, out var item)) { ModelState.AddModelError("", $"Line {n}: '{itemNo}' is not an item of {vm.Company.Name}."); continue; }
            l.ItemNo = item.Id;
            if (ParseFrom(l.From) is not { } from) { ModelState.AddModelError("", $"Line {n}: choose the stock to return."); continue; }
            var stock = vm.Stock.FirstOrDefault(s => Same(s.ItemNo, item.Id) && Same(s.LocationId, from[0]) && Same(s.BinCode, from[1]) && Same(s.LotNo, from[2]) && Same(s.CustomerLotRef, from[3]));
            if (stock == null) { ModelState.AddModelError("", $"Line {n}: that stock of {item.Id} is no longer there; choose again."); continue; }
            if (l.Quantity is null or < 1) { ModelState.AddModelError("", $"Line {n}: quantity must be at least 1."); continue; }
            var total = wanted.GetValueOrDefault(stock) + l.Quantity.Value;
            wanted[stock] = total;
            if (total > stock.Quantity) { ModelState.AddModelError("", $"Line {n}: only {stock.Quantity} {item.Uom} of {item.Id} in {stock.LocationId} / {stock.BinCode} / lot {stock.LotNo}."); continue; }
            var reason = (l.Reason ?? "").Trim();
            if (reason.Length > 50) { ModelState.AddModelError("", $"Line {n}: the reason is limited to 50 characters."); continue; }
            lines.Add(new RtvLine
            {
                CompanyId = cid, DocumentLineNo = n * DocumentLines.Step, ItemNo = item.Id, ItemName = item.Name, LocationId = stock.LocationId, BinCode = stock.BinCode,
                LotNo = stock.LotNo, CustomerLotRef = stock.CustomerLotRef, Quantity = l.Quantity.Value, UOM = item.Uom, Reason = reason,
                ExpirationDate = DateTime.TryParseExact(stock.Expiry, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry) ? expiry : new DateTime(1900, 1, 1)
            });
        }
        if (!ModelState.IsValid) return View(vm);

        void Fill(RtvHeader h)
        {
            h.OrderDate = input.OrderDate!.Value.Date; h.ExternalDocumentNo = input.ExternalDocumentNo?.Trim(); h.PurchaseDocumentNo = purchaseNo;
            h.Remarks = input.Remarks?.Trim(); h.CarrierName = input.CarrierName?.Trim(); h.PackageTrackingNo = input.PackageTrackingNo?.Trim();
            h.IsAdHoc = input.IsAdHoc; h.SupplierId = supplier?.SupplierId ?? "";
            if (supplier != null)
            {
                h.SupplierName = supplier.Name; h.ContactPerson = supplier.ContactPerson; h.Phone = supplier.Phone; h.Email = supplier.Email;
                h.Address1 = supplier.Address1; h.Address2 = supplier.Address2; h.City = supplier.City; h.State = supplier.State;
                h.PostalCode = supplier.PostalCode; h.Country = supplier.Country;
            }
            else
            {
                h.SupplierName = input.SupplierName?.Trim(); h.ContactPerson = input.ContactPerson?.Trim(); h.Phone = input.Phone?.Trim(); h.Email = input.Email?.Trim();
                h.Address1 = input.Address1?.Trim(); h.Address2 = input.Address2?.Trim(); h.City = input.City?.Trim(); h.State = input.State?.Trim();
                h.PostalCode = input.PostalCode?.Trim(); h.Country = input.Country?.Trim();
            }
            h.UpdatedOn = DateTime.UtcNow; h.UpdatedBy = cu.User?.Id ?? "";
        }

        if (existing != null)
        {
            // The line set is replaced; the old rows are removed first, as the new ones reuse their keys.
            await using var tx = await db.Database.BeginTransactionAsync();
            try
            {
                db.RtvLines.RemoveRange(existing.Lines);
                await db.SaveChangesAsync();
                Fill(existing);
                existing.ActionTaken = "Edit RTV";
                foreach (var line in lines) line.DocumentNo = existing.DocumentNo;
                db.RtvLines.AddRange(lines);
                db.Entry(existing).Property(x => x.Status).IsModified = true;   // fails if it was released meanwhile
                await db.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = $"Return {id} was changed by someone else, so your edit was not saved."; return RedirectToAction("View", new { id }); }
            TempData["Message"] = $"Return to vendor {existing.DocumentNo} updated.";
            return LocalRedirect(ReturnUrl ?? "/Rtv");
        }

        for (var attempt = 0; ; attempt++)
        {
            var prefix = DocumentNumbers.Prefix("RTV");
            var documentNo = DocumentNumbers.Next(prefix, await DocumentNumbers.LastReturnAsync(db, prefix));
            var h = new RtvHeader { CompanyId = cid, DocumentNo = documentNo, ActionTaken = "Insert RTV", DocumentDate = DateTime.Now };
            Fill(h);
            foreach (var line in lines) line.DocumentNo = documentNo;
            h.Lines = lines;
            db.RtvHeaders.Add(h);
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException) when (attempt < 3) { db.ChangeTracker.Clear(); continue; }   // someone else took this number: try the next
            TempData["Message"] = $"Return to vendor {documentNo} created.";
            return ReturnUrl is { } back ? LocalRedirect(back) : RedirectToAction("View", new { id = documentNo });
        }
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
