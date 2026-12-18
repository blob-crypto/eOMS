using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Customer returns (RMA): list, create/edit (OPEN only), view, delete and Receive (stock changes live in InventoryService).</summary>
[Route("Rma"), Authorize(Policy = "CustomerReturns")]
public class RmaController(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OmsController
{
    private const int MaxLines = 500;

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? status, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new RmaIndexViewModel { Company = cu.CurrentCompany!, Q = q, Status = status };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var query = db.RmaHeaders.AsNoTracking().Where(h => h.CompanyId == cid);
        var sorts = new SortMap<RmaHeader>("date", true)
            .Add("documentno", h => h.DocumentNo).Add("date", h => h.OrderDate).Add("customer", h => h.CustomerName1)
            .Add("so", h => h.SalesDocumentNo).Add("lines", h => h.Lines.Count).Add("qty", h => h.Lines.Sum(l => (int?)l.Quantity) ?? 0)
            .Add("status", h => h.Status)
            .TieBreak(h => h.DocumentNo);
        vm.Sort = sorts.Resolve(sort, dir);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(h => h.DocumentNo.Contains(q) || h.ExternalDocumentNo!.Contains(q) || h.CustomerName1!.Contains(q) || h.SalesDocumentNo!.Contains(q));
        if (!string.IsNullOrEmpty(status)) query = query.Where(h => h.Status == status);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort)
            .Select(h => new RmaIndexViewModel.Row(h.DocumentNo, h.OrderDate, h.CustomerName1, h.ExternalDocumentNo, h.SalesDocumentNo, h.Status,
                h.Lines.Count, h.Lines.Sum(l => (int?)l.Quantity) ?? 0))
            .ToPagedAsync(pageNo, pageSize);
        return View(vm);
    }

    [HttpGet("View/{id}"), ActionName("View")]
    public async Task<IActionResult> Details(string id)
    {
        await cu.LoadAsync();
        var vm = new RmaDetailsViewModel { Company = cu.CurrentCompany! };
        var rma = await db.RmaHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == vm.Company.CompanyId && h.DocumentNo == id);
        if (rma == null) return NotFound();
        vm.Order = rma;
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var h = await db.RmaHeaders.FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
        if (h == null) Flash("Return not found.", true);
        else if (h.Status != "OPEN") Flash($"Return '{id}' is {h.Status} and can no longer be deleted.", true);
        else
        {
            db.RmaHeaders.Remove(h);
            try { await db.SaveChangesAsync(); Flash($"Return '{id}' deleted."); }
            catch (DbUpdateConcurrencyException) { Flash($"Return '{id}' was changed by someone else and was not deleted.", true); }
        }
        return RedirectToAction(nameof(Index));
    }

    // ---- Create / edit

    private async Task LoadAsync(RmaEditViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        vm.ListUrl = ReturnUrl ?? "/Rma";
        var cid = vm.Company.CompanyId;
        vm.Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).Select(c => c.Country).ToListAsync();
        vm.SalesOrders = await db.SalesHeaders.AsNoTracking().Where(h => h.CompanyId == cid && h.Status == "COMPLETED")
            .OrderByDescending(h => h.DocumentNo).Select(h => h.DocumentNo).ToListAsync();
        vm.ItemOptions = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid).OrderBy(i => i.ItemNo)
                .Select(i => new { i.ItemNo, i.Description, i.UOM }).ToListAsync())
            .Select(i => new RmaEditViewModel.ItemOption(i.ItemNo, ItemText.Snapshot(i.Description) ?? "", i.UOM)).ToList();
    }

    /// <summary>The completed order of the company, with what each line shipped and what other returns already take.</summary>
    private async Task<(SalesHeader? Order, List<RmaEditViewModel.OrderLine> Lines)> OrderAsync(string companyId, string orderNo, string rmaNo)
    {
        var order = await db.SalesHeaders.AsNoTracking().Include(h => h.Lines)
            .FirstOrDefaultAsync(h => h.CompanyId == companyId && h.DocumentNo == orderNo && h.Status == "COMPLETED");
        if (order == null) return (null, new());
        var returned = (await db.RmaLines.AsNoTracking()
                .Where(l => l.CompanyId == companyId && l.DocumentNo != rmaNo && l.Header.SalesDocumentNo == order.DocumentNo)
                .GroupBy(l => l.SalesLineNo).Select(g => new { g.Key, Qty = g.Sum(l => l.Quantity) }).ToListAsync())
            .ToDictionary(x => x.Key, x => x.Qty);
        return (order, order.Lines.OrderBy(l => l.DocumentLineNo)
            .Select(l => new RmaEditViewModel.OrderLine(l.DocumentLineNo, l.ItemNo, l.ItemName, l.BaseUOM ?? "", l.BaseQuantity, returned.GetValueOrDefault(l.DocumentLineNo)))
            .ToList());
    }

    private static void CopyCustomer(SalesHeader order, RmaEditViewModel.InputModel input)
    {
        input.CustomerName1 = order.CustomerName1; input.CustomerName2 = order.CustomerName2; input.Phone = order.Phone; input.Email = order.Email;
        input.Address1 = order.Address1; input.Address2 = order.Address2; input.City = order.City; input.State = order.State;
        input.PostalCode = order.PostalCode; input.Country = order.Country;
    }

    private IActionResult Locked(string id, string status)
    {
        TempData["Error"] = $"Return {id} is {status} and can no longer be edited.";
        return RedirectToAction("View", new { id });
    }

    private static RmaEditViewModel.LineInput Blank() => new() { Key = "0", Quantity = 1 };

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id, string? order)
    {
        var vm = new RmaEditViewModel();
        await LoadAsync(vm);
        var cid = vm.Company.CompanyId;
        RmaHeader? h = null;
        if (string.IsNullOrEmpty(id))
        {
            vm.Creating = true;
            vm.Input.OrderDate = DateTime.Today;
        }
        else
        {
            h = await db.RmaHeaders.AsNoTracking().Include(x => x.Lines).FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
            if (h == null) return NotFound();
            if (h.Status != "OPEN") return Locked(id, h.Status);
            vm.DocumentNo = h.DocumentNo;
            vm.Input = new RmaEditViewModel.InputModel
            {
                OrderDate = h.OrderDate, ExternalDocumentNo = h.ExternalDocumentNo, SalesDocumentNo = h.SalesDocumentNo, Remarks = h.Remarks,
                CustomerName1 = h.CustomerName1, CustomerName2 = h.CustomerName2, Phone = h.Phone, Email = h.Email, Address1 = h.Address1,
                Address2 = h.Address2, City = h.City, State = h.State, PostalCode = h.PostalCode, Country = h.Country
            };
            order = h.SalesDocumentNo;
        }

        order = (order ?? "").Trim();
        if (order.Length > 0)
        {
            var (sales, lines) = await OrderAsync(cid, order, vm.DocumentNo);
            if (sales == null) ModelState.AddModelError("", $"'{order}' is not a completed sales order of {vm.Company.Name}.");
            else
            {
                vm.Input.SalesDocumentNo = sales.DocumentNo;
                if (h == null) CopyCustomer(sales, vm.Input);
                vm.OrderLines = lines;
                vm.Lines = lines.Select(l =>
                {
                    var mine = h?.Lines.FirstOrDefault(x => x.SalesLineNo == l.SalesLineNo);
                    return new RmaEditViewModel.LineInput { SalesLineNo = l.SalesLineNo, Quantity = mine?.Quantity, Reason = mine?.Reason };
                }).ToList();
            }
        }
        if (vm.OrderLines.Count == 0)
            vm.Lines = h == null ? new() { Blank() }
                : h.Lines.OrderBy(l => l.DocumentLineNo).Select((l, i) => new RmaEditViewModel.LineInput { Key = i.ToString(), ItemNo = l.ItemNo, Quantity = l.Quantity, Reason = l.Reason }).ToList();
        return View(vm);
    }

    // "Load order": show the page again with the order's lines.
    [HttpPost("Load")]
    public IActionResult Load([FromForm(Name = "Input.SalesDocumentNo")] string? order) =>
        RedirectToAction("Edit", new { order = order?.Trim(), returnUrl = ReturnUrl });

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id, RmaEditViewModel vm)
    {
        await LoadAsync(vm);
        var input = vm.Input;
        var cid = vm.Company.CompanyId;

        // Serializable: two returns saved at once must not claim the same shipped quantity.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        RmaHeader? existing = null;
        if (!vm.Creating)
        {
            existing = await db.RmaHeaders.Include(x => x.Lines).FirstOrDefaultAsync(x => x.CompanyId == cid && x.DocumentNo == id);
            if (existing == null) return NotFound();
            if (existing.Status != "OPEN") return Locked(id!, existing.Status);
            vm.DocumentNo = existing.DocumentNo;
            input.SalesDocumentNo = existing.SalesDocumentNo;   // the order of a return is fixed once saved
        }
        input.OrderDate ??= DateTime.Today;
        var orderNo = (input.SalesDocumentNo ?? "").Trim();
        var items = vm.ItemOptions.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);
        var lines = new List<RmaLine>();
        string Reason(string? value, string where)
        {
            var r = (value ?? "").Trim();
            if (r.Length > 50) ModelState.AddModelError("", $"{where}: the reason is limited to 50 characters.");
            return r;
        }

        if (orderNo.Length > 0)
        {
            var (sales, orderLines) = await OrderAsync(cid, orderNo, vm.DocumentNo);
            if (sales == null) ModelState.AddModelError("", $"'{orderNo}' is not a completed sales order of {vm.Company.Name}.");
            else
            {
                orderNo = sales.DocumentNo;
                CopyCustomer(sales, input);   // taken from the order, never from the form
                foreach (var key in ModelState.Keys.Where(k => k.StartsWith("Input.")).ToList()) ModelState.Remove(key);   // show what was copied
                vm.OrderLines = orderLines;
                foreach (var l in orderLines)
                {
                    var posted = vm.Lines.FirstOrDefault(x => x.SalesLineNo == l.SalesLineNo);
                    var qty = posted?.Quantity ?? 0;
                    if (qty == 0) continue;
                    var where = $"Order line {l.SalesLineNo} ({l.ItemNo})";
                    if (qty < 0) { ModelState.AddModelError("", $"{where}: quantity cannot be negative."); continue; }
                    if (qty > l.Shipped - l.Returned) { ModelState.AddModelError("", $"{where}: only {Math.Max(0, l.Shipped - l.Returned)} can still be returned."); continue; }
                    if (!items.TryGetValue(l.ItemNo, out var item)) { ModelState.AddModelError("", $"{where}: the item no longer exists."); continue; }
                    lines.Add(new RmaLine { CompanyId = cid, SalesLineNo = l.SalesLineNo, ItemNo = item.Id, ItemName = l.ItemName, Quantity = qty, UOM = item.Uom, Reason = Reason(posted!.Reason, where) });
                }
                if (lines.Count == 0 && ModelState.IsValid) ModelState.AddModelError("", "Enter a return quantity on at least one order line.");
                // Rebuild the rows so the page comes back with every order line.
                vm.Lines = orderLines.Select(l => vm.Lines.FirstOrDefault(x => x.SalesLineNo == l.SalesLineNo) ?? new RmaEditViewModel.LineInput { SalesLineNo = l.SalesLineNo }).ToList();
            }
        }
        else
        {
            foreach (var (field, label, value) in new[]
            {
                ("CustomerName1", "Customer name 1", input.CustomerName1), ("Address1", "Address line 1", input.Address1),
                ("PostalCode", "Postal code", input.PostalCode), ("Country", "Country", input.Country)
            })
                if (string.IsNullOrWhiteSpace(value)) ModelState.AddModelError("Input." + field, $"{label} is required.");
            if (!string.IsNullOrWhiteSpace(input.Country))
            {
                if (vm.Countries.FirstOrDefault(c => c.Equals(input.Country.Trim(), StringComparison.OrdinalIgnoreCase)) is { } listed) input.Country = listed;
                else ModelState.AddModelError("Input.Country", "Choose a country from the list.");
            }
            var rows = vm.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemNo)).ToList();
            if (rows.Count == 0) ModelState.AddModelError("", "Add at least one item line.");
            if (rows.Count > MaxLines) ModelState.AddModelError("", $"A return is limited to {MaxLines} lines.");
            for (var i = 0; i < Math.Min(rows.Count, MaxLines); i++)
            {
                var l = rows[i]; var where = $"Line {i + 1}";
                if (!items.TryGetValue(l.ItemNo!.Trim(), out var item)) { ModelState.AddModelError("", $"{where}: '{l.ItemNo}' is not an item of {vm.Company.Name}."); continue; }
                if (l.Quantity is null or < 1) { ModelState.AddModelError("", $"{where}: quantity must be at least 1."); continue; }
                lines.Add(new RmaLine { CompanyId = cid, ItemNo = item.Id, ItemName = item.Name, Quantity = l.Quantity.Value, UOM = item.Uom, Reason = Reason(l.Reason, where) });
            }
            if (vm.Lines.Count == 0) vm.Lines.Add(Blank());
        }
        if (!ModelState.IsValid) return View(vm);

        for (var i = 0; i < lines.Count; i++) lines[i].DocumentLineNo = (i + 1) * DocumentLines.Step;
        void Fill(RmaHeader h)
        {
            h.OrderDate = input.OrderDate!.Value.Date; h.ExternalDocumentNo = input.ExternalDocumentNo?.Trim(); h.SalesDocumentNo = orderNo;
            h.Remarks = input.Remarks?.Trim();
            h.CustomerName1 = input.CustomerName1?.Trim(); h.CustomerName2 = input.CustomerName2?.Trim(); h.Phone = input.Phone?.Trim(); h.Email = input.Email?.Trim();
            h.Address1 = input.Address1?.Trim(); h.Address2 = input.Address2?.Trim(); h.City = input.City?.Trim(); h.State = input.State?.Trim();
            h.PostalCode = input.PostalCode?.Trim(); h.Country = input.Country?.Trim();
            h.UpdatedOn = DateTime.UtcNow; h.UpdatedBy = cu.User?.Id ?? "";
        }

        try
        {
            if (existing != null)
            {
                // The line set is replaced; the old rows are removed first, as the new ones reuse their keys.
                db.RmaLines.RemoveRange(existing.Lines);
                await db.SaveChangesAsync();
                Fill(existing);
                existing.ActionTaken = "Edit RMA";
                foreach (var line in lines) line.DocumentNo = existing.DocumentNo;
                db.RmaLines.AddRange(lines);
                db.Entry(existing).Property(x => x.Status).IsModified = true;   // fails if it was received meanwhile
                await db.SaveChangesAsync();
                await tx.CommitAsync();
                TempData["Message"] = $"Customer return {existing.DocumentNo} updated.";
                return ReturnUrl is { } back ? LocalRedirect(back) : RedirectToAction("View", new { id = existing.DocumentNo });
            }

            var prefix = DocumentNumbers.Prefix("RMA");
            var documentNo = DocumentNumbers.Next(prefix, await DocumentNumbers.LastRmaAsync(db, prefix));
            var h = new RmaHeader { CompanyId = cid, DocumentNo = documentNo, ActionTaken = "Insert RMA", DocumentDate = DateTime.Now };
            Fill(h);
            foreach (var line in lines) line.DocumentNo = documentNo;
            h.Lines = lines;
            db.RmaHeaders.Add(h);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            TempData["Message"] = $"Customer return {documentNo} created.";
            return ReturnUrl is { } opener ? LocalRedirect(opener) : RedirectToAction("View", new { id = documentNo });
        }
        catch (Exception ex) when (ex is DbUpdateException || ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException)
        {
            // A clash with another save (same number, deadlock, or a change to this return): nothing was saved.
            ModelState.AddModelError("", "Someone else saved at the same time, so nothing was saved. Press Save again.");
            return View(vm);
        }
    }

    // ---- Receive: the whole return into stock, each line into the chosen location and bin, under a new lot.

    private async Task<RmaReceiveViewModel?> LoadReceiveAsync(string id, RmaReceiveViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        var cid = vm.Company.CompanyId;
        var rma = await db.RmaHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        if (rma == null) return null;
        vm.Order = rma;
        var granted = inventory.GrantedLocationIds(cid);
        vm.Places = (await db.LocationBins.AsNoTracking().Where(b => granted.Contains(b.LocationId))
                .OrderBy(b => b.LocationId).ThenBy(b => b.BinCode).Select(b => new { b.LocationId, b.BinCode }).ToListAsync())
            .Select(b => (JsonSerializer.Serialize(new[] { b.LocationId, b.BinCode }), $"{b.LocationId} / {b.BinCode}")).ToList();
        var ids = rma.Lines.Select(l => l.ItemNo).Distinct().ToList();
        vm.ExpiringItems = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemNo) && i.IsExpiry).Select(i => i.ItemNo).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return vm;
    }

    private IActionResult NotOpen(RmaHeader rma)
    {
        TempData["Error"] = $"Return {rma.DocumentNo} is {rma.Status}; only OPEN returns can be received.";
        return RedirectToAction("View", new { id = rma.DocumentNo });
    }

    [HttpGet("Receive/{id}")]
    public async Task<IActionResult> Receive(string id)
    {
        var vm = await LoadReceiveAsync(id, new RmaReceiveViewModel());
        if (vm == null) return NotFound();
        if (vm.Order.Status != "OPEN") return NotOpen(vm.Order);
        // Start from what was shipped: its expiry date and customer lot ref.
        var shipped = string.IsNullOrEmpty(vm.Order.SalesDocumentNo) ? new List<IssuedQuantity>()
            : await db.IssuedQuantities.AsNoTracking().Where(r => r.CompanyId == vm.Company.CompanyId && r.DocumentNo == vm.Order.SalesDocumentNo).OrderBy(r => r.ReservedId).ToListAsync();
        vm.Lines = vm.Order.Lines.Select(l =>
        {
            var was = shipped.FirstOrDefault(r => r.DocumentLineNo == l.SalesLineNo);
            return new RmaReceiveViewModel.LineInput
            {
                DocumentLineNo = l.DocumentLineNo, CustomerLotRef = was?.CustomerLotRef,
                ExpirationDate = was is { ExpirationDate.Year: > 1900 } ? was.ExpirationDate : null
            };
        }).ToList();
        return View(vm);
    }

    [HttpPost("Receive/{id}")]
    public async Task<IActionResult> Receive(string id, string? companyId, long version, RmaReceiveViewModel posted)
    {
        var vm = await LoadReceiveAsync(id, posted);
        if (vm == null) return NotFound();
        if (vm.Order.Status != "OPEN") return NotOpen(vm.Order);
        // The lines on screen must still be the ones stored, and belong to the same company.
        if (companyId != vm.Company.CompanyId || version != vm.Order.UpdatedOn.Ticks)
        {
            TempData["Error"] = "The return or the selected company changed since the page was opened. Nothing was received; try again.";
            return RedirectToAction("View", new { id });
        }
        var receipt = vm.Lines.Select(l =>
        {
            var place = Parse(string.IsNullOrEmpty(l.Place) ? vm.DefaultPlace : l.Place);
            return new RmaReceipt(l.DocumentLineNo, place?[0] ?? "", place?[1] ?? "", l.ExpirationDate, l.CustomerLotRef);
        }).ToList();
        vm.Errors = await inventory.ReceiveRmaAsync(vm.Company.CompanyId, cu.User!.Id, id, receipt);
        if (vm.Errors.Count > 0) return View(vm);
        TempData["Message"] = $"{id} received into stock.";
        return RedirectToAction("View", new { id });
    }

    private static string[]? Parse(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > 500) return null;
        try { return JsonSerializer.Deserialize<string[]>(value) is { Length: 2 } parts && parts.All(p => p != null) ? parts : null; }
        catch (JsonException) { return null; }
    }
}
