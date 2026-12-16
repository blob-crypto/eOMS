using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;
using ItemOption = OMS.Web.ViewModels.OrderEditViewModel.ItemOption;
using LineInput = OMS.Web.ViewModels.OrderEditViewModel.LineInput;
using UomOption = OMS.Web.ViewModels.OrderEditViewModel.UomOption;

namespace OMS.Web.Controllers;

/// <summary>Create/edit logic shared by sales orders and draft sales orders; the two controllers differ only in the tables used and a few labels.
/// The Edit actions are routed under each derived controller's prefix (/SalesOrders/Edit, /DraftOrders/Edit).</summary>
public abstract class OrderControllerBase(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OmsController
{
    protected readonly AppDbContext Db = db;
    protected readonly CurrentUserContext Cu = cu;
    /// <summary>"sales order" / "draft sales order".</summary>
    protected abstract string Noun { get; }
    /// <summary>False for drafts: they have no Ship-To columns, so the customer is always typed in.</summary>
    protected virtual bool UsesShipTo => true;
    /// <summary>Which of the company's web stores this kind of order can be placed on.</summary>
    protected virtual bool AllowsWebStore(CompanyWebStore webStore) => true;
    /// <summary>The list that Save and Cancel go back to.</summary>
    protected abstract string ListUrl(string? from);
    protected abstract string NumberCode { get; }
    protected abstract string ActionSuffix { get; }
    protected abstract SalesHeaderBase NewHeader();
    protected abstract Task<SalesHeaderBase?> FindAsync(string companyId, string? documentNo, bool tracked);
    protected abstract IEnumerable<SalesLineBase> LinesOf(SalesHeaderBase header);
    protected abstract SalesLineBase CreateLine();
    /// <summary>Adds the lines to the header (and to the context), replacing any it already has.</summary>
    protected abstract void SetLines(SalesHeaderBase header, List<SalesLineBase> lines);
    protected abstract Task<string?> LastDocumentNoAsync(string companyId, string prefix);

    // Excel import of new orders of this kind (shared flow in Services/Import; routed under the derived controller's prefix).
    private Services.Import.SalesOrderImporter Importer => new(Db, inventory, draft: NewHeader() is SalesHeaderDraft);
    private const string BackLabel = "Back to list";
    [HttpGet("Import")] public Task<IActionResult> Import() => Imports.PageAsync(this, Importer, ListUrl(null), BackLabel);
    [HttpGet("Import/Template")] public IActionResult Template() => Imports.Template(this, Importer);
    [HttpPost("Import/Preview")] public Task<IActionResult> Preview(IFormFile? file) => Imports.PreviewAsync(this, Importer, file, ListUrl(null), BackLabel);
    [HttpPost("Import/Accept")] public Task<IActionResult> Accept(string? payload) => Imports.AcceptAsync(this, Importer, payload, ListUrl(null), BackLabel);

    private async Task LoadAsync(OrderEditViewModel vm)
    {
        await Cu.LoadAsync();
        vm.Company = Cu.CurrentCompany!;
        vm.Noun = Noun;
        vm.UsesShipTo = UsesShipTo;
        vm.ListUrl = ReturnUrl ?? ListUrl(vm.From);
        vm.Order = NewHeader();
        vm.PickLotRef = vm.Order is SalesHeaderDraft;
        var cid = vm.Company.CompanyId;
        vm.WebStoreOptions = await Db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid).OrderBy(w => w.WebStoreId).ToListAsync();
        vm.WebStoreOptions = vm.WebStoreOptions.Where(AllowsWebStore).ToList();
        vm.ShipToOptions = await Db.ShipTos.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.ShipToId).ToListAsync();
        vm.Countries = await Db.Countries.AsNoTracking().OrderBy(c => c.Country).Select(c => c.Country).ToListAsync();
        vm.LocationOptions = await inventory.NonMrbLocationIds(cid).Distinct().OrderBy(l => l).ToListAsync();
        var stock = await Db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid)
            .GroupBy(r => r.ItemNo).Select(g => new { g.Key, Total = g.Sum(r => r.Quantity) }).ToDictionaryAsync(x => x.Key, x => x.Total);
        var conversions = (await Db.ItemUoms.AsNoTracking().Where(u => u.CompanyId == cid).OrderBy(u => u.Factor).ToListAsync()).ToLookup(u => u.ItemNo);
        // Customer lot refs the company has in stock, per item (any location); only the draft form offers them.
        var lotRefs = (!vm.PickLotRef ? [] : await Db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.Quantity > 0 && r.CustomerLotRef != "")
                .Select(r => new { r.ItemNo, r.CustomerLotRef }).Distinct().ToListAsync())
            .ToLookup(r => r.ItemNo, r => r.CustomerLotRef!, StringComparer.OrdinalIgnoreCase);
        // Expiration dates the company has in stock, per item (any location); only the draft form offers them.
        var expiries = (!vm.PickLotRef ? [] : await Db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.Quantity > 0 && r.ExpirationDate > new DateTime(1900, 1, 1))
                .Select(r => new { r.ItemNo, r.ExpirationDate }).Distinct().ToListAsync())
            .Select(r => (r.ItemNo, Date: r.ExpirationDate.Date.ToString("yyyy-MM-dd"))).Distinct().ToLookup(r => r.ItemNo, r => r.Date, StringComparer.OrdinalIgnoreCase);
        // Only this company's own items can be picked; inactive ones too, so they can still be sold (user rule, 2026-12-16).
        vm.ItemOptions = (await Db.Items.AsNoTracking().Where(i => i.CompanyId == cid).OrderBy(i => i.ItemNo)
            .Select(i => new { i.ItemNo, i.Description, i.UOM, i.RSP, i.WeightKg, i.ShipmentWeightKg }).ToListAsync())
            // Units an item can be ordered in: its base unit (factor 1) and its own tblItemUOM conversions.
            .Select(i => new ItemOption(i.ItemNo, ItemText.Snapshot(i.Description), i.UOM, i.RSP, stock.GetValueOrDefault(i.ItemNo),
                conversions[i.ItemNo].Select(u => new UomOption(u.UOM, u.Factor)).Prepend(new UomOption(i.UOM, 1)).ToList(), i.WeightKg, i.ShipmentWeightKg,
                lotRefs?[i.ItemNo].Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).ToList() ?? [],
                expiries[i.ItemNo].OrderBy(x => x).ToList())).ToList();
        var bundles = await Services.Bundles.LoadAsync(Db, cid);
        var infos = await Services.Import.OrderImportSupport.ItemsAsync(Db, cid);
        foreach (var bundle in bundles.All.Where(b => vm.WebStoreOptions.Any(w => w.WebStoreId.Equals(b.WebStoreId, StringComparison.OrdinalIgnoreCase))))
            if (Services.Bundles.AsItem(bundle, infos) is { } info)
                vm.Bundles.Add(new(bundle.WebStoreId, new ItemOption(info.Id, info.Name, info.BaseUom, info.Rsp,
                    bundle.Parts.Min(p => stock.GetValueOrDefault(p.ItemNo) / p.Quantity), [new UomOption(info.BaseUom, 1)], 0, 0, [], [])));
    }

    /// <summary>The country as the list spells it, or null when it is not in the list.</summary>
    private static string? ListedCountry(OrderEditViewModel vm, string? country) =>
        vm.Countries.FirstOrDefault(c => c.Equals(country?.Trim(), StringComparison.OrdinalIgnoreCase));

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id, string? from)
    {
        var vm = new OrderEditViewModel { From = from };
        await LoadAsync(vm);
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; vm.Input.OrderDate = DateTime.Today; return View(vm); }
        var h = await FindAsync(vm.Company.CompanyId, id, tracked: false);
        if (h == null) return NotFound();
        if (h.Status != "OPEN") { TempData["Error"] = $"Order {id} is {h.Status} and can no longer be edited."; return RedirectToAction("View", new { id, from = vm.From }); }
        vm.DocumentNo = h.DocumentNo;
        vm.Order = h;
        // A saved location stays selectable even if no store uses it any more.
        if (h.LocationId != "" && !h.LocationId.StartsWith("MRB", StringComparison.OrdinalIgnoreCase) && !vm.LocationOptions.Contains(h.LocationId)) vm.LocationOptions.Add(h.LocationId);
        var so = h as SalesHeader;
        vm.Input = new OrderEditViewModel.InputModel
        {
            WebStoreId = h.WebStoreId, OrderDate = h.OrderDate, ExternalDocumentNo = h.ExternalDocumentNo,
            CustomerName1 = h.CustomerName1, CustomerName2 = h.CustomerName2, Phone = h.Phone, Email = h.Email, Address1 = h.Address1, Address2 = h.Address2, City = h.City, State = h.State,
            PostalCode = h.PostalCode, Country = ListedCountry(vm, h.Country) ?? h.Country, Remarks = h.Remarks, OrderNotes = h.OrderNotes, LocationId = h.LocationId,
            CarrierName = h.CarrierName, PackageTrackingNo = h.PackageTrackingNo, IsAdHoc = so?.IsAdHoc ?? true, ShipToId = so?.ShipToId
        };
        vm.Lines = LinesOf(h).OrderBy(l => l.DocumentLineNo).Select(l => new LineInput { ItemNo = l.ItemNo, UOM = l.UOM, Quantity = l.Quantity, UnitPrice = l.UnitPrice, CustomerLotRef = (l as SalesLineDraft)?.CustomerLotRef, ExpirationDate = l is SalesLineDraft { ExpirationDate.Year: > 1900 } dl ? dl.ExpirationDate.ToString("yyyy-MM-dd") : "", SourceLineNo = l.DocumentLineNo }).ToList();
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id, OrderEditViewModel vm)
    {
        await LoadAsync(vm);
        var input = vm.Input;
        var cid = vm.Company.CompanyId;
        var items = vm.ItemOptions.ToDictionary(i => i.Id, StringComparer.OrdinalIgnoreCase);

        SalesHeaderBase? existing = null;
        if (!vm.Creating)
        {
            existing = await FindAsync(cid, id, tracked: true);
            if (existing == null) return NotFound();
            if (existing.Status != "OPEN") { TempData["Error"] = $"Order {id} is {existing.Status} and can no longer be edited."; return RedirectToAction("View", new { id, from = vm.From }); }
            vm.DocumentNo = existing.DocumentNo;
            vm.Order = existing;
            if (existing.LocationId != "" && !existing.LocationId.StartsWith("MRB", StringComparison.OrdinalIgnoreCase) && !vm.LocationOptions.Contains(existing.LocationId)) vm.LocationOptions.Add(existing.LocationId);
        }

        if (string.IsNullOrEmpty(input.WebStoreId) || vm.WebStoreOptions.All(w => w.WebStoreId != input.WebStoreId))
            ModelState.AddModelError("Input.WebStoreId", "Choose one of this company's web stores.");
        input.OrderDate ??= DateTime.Today;
        if (string.IsNullOrEmpty(input.LocationId) || !vm.LocationOptions.Contains(input.LocationId))
            ModelState.AddModelError("Input.LocationId", "Choose a location of this company's stores.");

        if (!UsesShipTo) input.IsAdHoc = true;
        // Customer: either a Ship-To of this company (its details are copied) or an ad hoc address typed in.
        Models.ShipTo? shipTo = null;
        if (!input.IsAdHoc)
        {
            shipTo = vm.ShipToOptions.FirstOrDefault(s => s.ShipToId == input.ShipToId);
            if (shipTo == null) ModelState.AddModelError("Input.ShipToId", "Choose a Ship-To, or tick Ad hoc to enter the address manually.");
        }

        // A typed-in address takes its country from the list only (a dropdown on the form).
        if (input.IsAdHoc && !string.IsNullOrWhiteSpace(input.Country))
        {
            if (ListedCountry(vm, input.Country) is { } listed) input.Country = listed;
            else ModelState.AddModelError("Input.Country", "Choose a country from the list.");
        }

        // Compulsory customer fields, whether typed in (ad hoc) or copied from the Ship-To.
        if (input.IsAdHoc || shipTo != null)
        {
            foreach (var (field, label, value) in new[]
            {
                ("CustomerName1", "Customer name 1", shipTo != null ? shipTo.CustomerName1 : input.CustomerName1),
                ("Address1", "Address line 1", shipTo != null ? shipTo.Address1 : input.Address1),
                ("PostalCode", "Postal code", shipTo != null ? shipTo.PostalCode : input.PostalCode),
                ("Country", "Country", shipTo != null ? shipTo.Country : input.Country)
            })
                if (string.IsNullOrWhiteSpace(value))
                    ModelState.AddModelError("Input." + field, shipTo == null ? $"{label} is required."
                        : $"Ship-To {shipTo.ShipToId} has no {label.ToLowerInvariant()}. Add it under Setup → Ship-To, or tick Ad hoc.");
        }

        // The refs already saved per draft line, so a kept one is accepted even when its stock is gone.
        var savedLines = existing == null ? new Dictionary<int, (string Item, string LotRef)>()
            : LinesOf(existing).OfType<SalesLineDraft>().ToDictionary(x => x.DocumentLineNo, x => (Item: x.ItemNo, LotRef: x.CustomerLotRef));
        var savedExpiry = existing == null ? new Dictionary<int, (string Item, string Date)>()
            : LinesOf(existing).OfType<SalesLineDraft>().ToDictionary(x => x.DocumentLineNo, x => (Item: x.ItemNo, Date: x.ExpirationDate.Year > 1900 ? x.ExpirationDate.ToString("yyyy-MM-dd") : ""));
        // A row naming a bundle of the chosen web store (looked up before the items) is that bundle; a saved sales line keeps its own item.
        var bundles = await Services.Bundles.LoadAsync(Db, cid);
        var savedItems = existing == null ? new Dictionary<int, string>() : LinesOf(existing).OfType<SalesLine>().ToDictionary(x => x.DocumentLineNo, x => x.ItemNo);
        var picked = new Dictionary<LineInput, ItemOption>();
        var bundleRows = new HashSet<LineInput>();
        // Blank rows are ignored; every other row needs one of this company's items (or a bundle) and a positive quantity.
        var lines = vm.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemNo) || l.Quantity != null).ToList();
        if (lines.Count == 0) ModelState.AddModelError("", "Add at least one item line.");
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i]; var n = i + 1;
            var iid = (l.ItemNo ?? "").Trim();
            var kept = l.SourceLineNo is int was && savedItems.TryGetValue(was, out var wasItem) && wasItem.Equals(iid, StringComparison.OrdinalIgnoreCase);
            var it = kept ? null : vm.Bundles.FirstOrDefault(b => b.Store.Equals(input.WebStoreId, StringComparison.OrdinalIgnoreCase) && b.Item.Id.Equals(iid, StringComparison.OrdinalIgnoreCase))?.Item;
            if (it != null)
            {
                bundleRows.Add(l);
                if (l.Quantity is > 0 && (long)l.Quantity.Value * bundles.Find(input.WebStoreId, iid)!.Parts.Max(p => p.Quantity) > int.MaxValue) ModelState.AddModelError("", $"Line {n}: quantity is too large.");
            }
            else if (!items.TryGetValue(iid, out it)) { ModelState.AddModelError("", $"Line {n}: '{iid}' is not an item of {vm.Company.Name}."); continue; }
            l.ItemNo = it.Id;
            picked[l] = it;
            if (string.IsNullOrWhiteSpace(l.UOM)) l.UOM = it.Uom;
            // Customer lot ref (drafts only, optional): one the item has in stock, or the one the line already had.
            if (vm.PickLotRef && !string.IsNullOrWhiteSpace(l.CustomerLotRef))
            {
                var typed = l.CustomerLotRef.Trim();
                var saved = l.SourceLineNo is int src && savedLines.TryGetValue(src, out var s) && s.Item == it.Id ? s.LotRef : "";
                var match = it.LotRefs.FirstOrDefault(x => x.Equals(typed, StringComparison.OrdinalIgnoreCase)) ?? (saved.Equals(typed, StringComparison.OrdinalIgnoreCase) ? saved : null);
                if (match == null) ModelState.AddModelError("", $"Line {n}: '{typed}' is not a customer lot ref of item {it.Id} in stock.");
                else l.CustomerLotRef = match;
            }
            // Expiration date (drafts only, optional): one the item has in stock, or the one the line already had.
            if (vm.PickLotRef && !string.IsNullOrWhiteSpace(l.ExpirationDate))
            {
                var typed = l.ExpirationDate.Trim();
                var savedDate = l.SourceLineNo is int src2 && savedExpiry.TryGetValue(src2, out var se) && se.Item == it.Id ? se.Date : "";
                if (it.Expiries.Contains(typed) || (typed == savedDate && typed != "")) l.ExpirationDate = typed;
                else ModelState.AddModelError("", $"Line {n}: '{typed}' is not an expiration date of item {it.Id} in stock.");
            }
            var unit = it.Uoms.FirstOrDefault(u => u.Uom == l.UOM);
            if (unit == null) ModelState.AddModelError("", $"Line {n}: unit '{l.UOM}' is not defined for item {it.Id}.");
            if (l.Quantity is null or < 1) ModelState.AddModelError("", $"Line {n}: quantity must be at least 1.");
            else if (unit != null && (long)l.Quantity.Value * unit.Factor > int.MaxValue) ModelState.AddModelError("", $"Line {n}: quantity is too large.");
            if (l.UnitPrice is < 0) ModelState.AddModelError("", $"Line {n}: price cannot be negative.");
            else if (unit != null && l.Quantity is > 0 && (l.UnitPrice ?? it.Price * unit.Factor) > 9_999_999_999_999_999m / l.Quantity.Value) ModelState.AddModelError("", $"Line {n}: the line total is too large.");
        }
        if (!ModelState.IsValid) return View(vm);

        void Fill(SalesHeaderBase h)
        {
            h.WebStoreId = input.WebStoreId!; h.OrderDate = input.OrderDate!.Value.Date;
            h.ExternalDocumentNo = input.ExternalDocumentNo?.Trim(); h.Remarks = input.Remarks?.Trim();
            h.OrderNotes = input.OrderNotes?.Trim() ?? ""; h.LocationId = input.LocationId ?? "";
            h.CarrierName = input.CarrierName?.Trim() ?? ""; h.PackageTrackingNo = input.PackageTrackingNo?.Trim() ?? "";
            if (h is SalesHeader so)
            {
                so.IsAdHoc = input.IsAdHoc; so.ShipToId = shipTo?.ShipToId ?? "";
            }
            if (shipTo != null)
            {
                h.CustomerName1 = shipTo.CustomerName1; h.CustomerName2 = shipTo.CustomerName2; h.Phone = shipTo.Phone; h.Email = shipTo.Email;
                h.Address1 = shipTo.Address1; h.Address2 = shipTo.Address2; h.City = shipTo.City; h.State = shipTo.State;
                h.PostalCode = shipTo.PostalCode; h.Country = shipTo.Country;
            }
            else
            {
                h.CustomerName1 = input.CustomerName1?.Trim(); h.CustomerName2 = input.CustomerName2?.Trim(); h.Phone = input.Phone?.Trim(); h.Email = input.Email?.Trim();
                h.Address1 = input.Address1?.Trim(); h.Address2 = input.Address2?.Trim(); h.City = input.City?.Trim(); h.State = input.State?.Trim();
                h.PostalCode = input.PostalCode?.Trim(); h.Country = input.Country?.Trim();
            }
            h.UpdatedOn = DateTime.UtcNow; h.UpdatedBy = Cu.User?.Id ?? "";
        }
        // Quantities above the available stock are allowed by design.
        SalesLineBase NewLine(string documentNo, int no, LineInput l)
        {
            var it = picked[l];
            var factor = it.Uoms.First(u => u.Uom == l.UOM).Factor;
            var price = Math.Round(l.UnitPrice ?? it.Price * factor, 2);   // a typed price wins; RSP is per base unit
            var line = CreateLine();
            line.CompanyId = cid; line.DocumentNo = documentNo; line.DocumentLineNo = no; line.ItemNo = it.Id; line.ItemName = it.Name; line.UOM = l.UOM; line.Quantity = l.Quantity!.Value;
            line.BaseUOM = it.Uom; line.BaseQuantity = l.Quantity.Value * factor; line.UnitPrice = price; line.TotalPrice = price * l.Quantity.Value;
            if (line is SalesLineDraft draftLine)
            {
                draftLine.CustomerLotRef = l.CustomerLotRef?.Trim() ?? "";
                draftLine.ExpirationDate = DateTime.TryParseExact(l.ExpirationDate, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var exp) ? exp.Date : new DateTime(1900, 1, 1);
            }
            return line;
        }

        // Sales orders only: Local/Export from the customer country against tblCompanyMaster (drafts have no LocalExport column).
        var localExport = NewHeader() is SalesHeader ? await LocalExport.LoadAsync(Db) : null;

        // Item weights are per base unit, so each line weighs weight x BaseQuantity.
        void Weigh(SalesHeaderBase h, List<SalesLineBase> saved)
        {
            if (h is not SalesHeader so) return;   // drafts keep no weights; Finalize works them out
            so.TotalItemWeightKg = saved.Sum(l => items[l.ItemNo].WeightKg * l.BaseQuantity);
            so.TotalShipWeight = saved.Sum(l => items[l.ItemNo].ShipWeightKg * l.BaseQuantity);
            so.LocalExport = localExport!.For(so.Country);
        }

        // Sales orders take the child items of a bundle; a draft keeps the bundle as one line until it is finalized.
        async Task<List<SalesLineBase>> ExpandAsync(List<SalesLineBase> entered, HashSet<SalesLineBase> toExpand)
        {
            if (NewHeader() is not SalesHeader || toExpand.Count == 0) return entered;
            var infos = await Services.Import.OrderImportSupport.ItemsAsync(Db, cid);
            return bundles.Expand(entered.Cast<SalesLine>(), input.WebStoreId!, infos, toExpand.Contains).Cast<SalesLineBase>().ToList();
        }

        if (existing != null)
        {
            Fill(existing);
            existing.ActionTaken = "Edit " + ActionSuffix;
            var no = 0;
            var replaced = lines.Select(l => NewLine(existing.DocumentNo, no += DocumentLines.Step, l)).ToList();
            var toExpand = replaced.Where((_, i) => bundleRows.Contains(lines[i])).ToHashSet();
            // A line that came from a draft or a marketplace keeps its references while its row stays and keeps the same item.
            if (existing is SalesHeader stored)
            {
                var referenced = stored.Lines.Where(x => x.DraftDocumentLineNo != "" || !string.IsNullOrEmpty(x.PortalOrderId) || x.BundleItemNo != "").ToDictionary(x => x.DocumentLineNo);
                for (var i = 0; i < replaced.Count; i++)
                    if (lines[i].SourceLineNo is int source && referenced.Remove(source, out var old) && old.ItemNo == replaced[i].ItemNo)
                    {
                        var line = (SalesLine)replaced[i];
                        line.DraftDocumentNo = old.DraftDocumentNo; line.DraftDocumentLineNo = old.DraftDocumentLineNo;
                        line.PortalOrderId = old.PortalOrderId; line.PortalOrderLineId = old.PortalOrderLineId;
                        line.PortalLineItemId = old.PortalLineItemId; line.PortalLineItemVariantId = old.PortalLineItemVariantId;
                        line.PortalPackNo = old.PortalPackNo; line.PortalOrderType = old.PortalOrderType; line.PortalSLA = old.PortalSLA;
                        line.ShippingProviderType = old.ShippingProviderType;
                        line.BundleItemNo = old.BundleItemNo; line.BundleQuantity = old.BundleQuantity; line.PortalLineNo = old.PortalLineNo;
                        // A bundle's price may not divide evenly over its units: an unchanged line keeps its exact total.
                        if (line.Quantity == old.Quantity && line.UnitPrice == old.UnitPrice) line.TotalPrice = old.TotalPrice;
                    }
            }
            replaced = await ExpandAsync(replaced, toExpand);
            SetLines(existing, replaced);   // the line set is replaced
            Weigh(existing, replaced);
            try { await Db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException) { TempData["Error"] = $"Order {id} was changed by someone else, so your edit was not saved."; return RedirectToAction("View", new { id, from = vm.From }); }
            TempData["Message"] = $"{char.ToUpper(Noun[0])}{Noun[1..]} {existing.DocumentNo} updated.";
            return LocalRedirect(ReturnUrl ?? vm.ListUrl);
        }

        for (var attempt = 0; ; attempt++)
        {
            var prefix = DocumentNumbers.Prefix(NumberCode);
            var documentNo = DocumentNumbers.Next(prefix, await LastDocumentNoAsync(cid, prefix));
            var h = NewHeader();
            h.CompanyId = cid; h.DocumentNo = documentNo; h.Status = "OPEN"; h.ActionTaken = "Insert " + ActionSuffix; h.DocumentDate = DateTime.Now;
            Fill(h);
            var no = 0;
            var added = lines.Select(l => NewLine(documentNo, no += DocumentLines.Step, l)).ToList();
            added = await ExpandAsync(added, added.Where((_, i) => bundleRows.Contains(lines[i])).ToHashSet());
            SetLines(h, added);
            Weigh(h, added);
            Db.Add(h);
            try { await Db.SaveChangesAsync(); }
            catch (DbUpdateException) when (attempt < 3) { Db.ChangeTracker.Clear(); continue; }   // someone else took this number: try the next
            TempData["Message"] = $"{char.ToUpper(Noun[0])}{Noun[1..]} {documentNo} created.";
            return ReturnUrl is { } back ? LocalRedirect(back) : RedirectToAction("View", new { id = documentNo, from = vm.From });
        }
    }
}
