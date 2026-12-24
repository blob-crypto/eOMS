using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.Services.Marketplace;
using OMS.Web.ViewModels;
using static OMS.Web.ViewModels.SOOverviewViewModel;

namespace OMS.Web.Controllers;

/// <summary>Open and released sales orders with bulk actions (Release, Re-Open, Generate Picklist) and the Scan page of a released order. Uses the Sales Orders module.</summary>
// Own rights: SOV001 opens the screen (and order View pages); Release, Re-Open and Scan each need their own module.
[Route("SOOverview"), Authorize(Policy = "SOOverview")]
public partial class SOOverviewController(AppDbContext db, CurrentUserContext cu, InventoryService inventory, ILogger<SOOverviewController> log) : OmsController
{
    private const int MaxMessages = 30;

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? webStore, string? tab, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new SOOverviewViewModel { Company = cu.CurrentCompany!, Q = q, WebStore = webStore, Sort = SalesOrderList.Sort(sort, dir),
            Message = TempData["Message"] as string, MessageBold = TempData["MessageBold"] as string, Errors = TempData["Errors"] as string[] };
        (vm.Items, vm.Pager, vm.WebStoreOptions) = await SalesOrderList.LoadAsync(db, vm.Company.CompanyId, q, webStore, pageNo, pageSize, ["OPEN", "RELEASED"], vm.Sort);
        if (cu.HasModule(Modules.SOOverviewMarketplaces))   // the Marketplaces section is shown only with SOV005
        {
            var stores = await db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == vm.Company.CompanyId).OrderBy(w => w.WebStoreId).ToListAsync();
            vm.PortalTabs = WebStorePortals.All.Where(p => p != WebStorePortals.Offline)
                .Select(p => (p, stores.Where(w => string.Equals(w.Portal, p, StringComparison.OrdinalIgnoreCase)).ToList())).ToList();
            vm.Tab = vm.PortalTabs.Any(t => t.Portal == tab) ? tab : vm.PortalTabs.FirstOrDefault().Portal;
            var storeIds = stores.Select(w => w.StoreId).Distinct().ToList();
            var links = await db.LocationStores.AsNoTracking()
                .Where(ls => storeIds.Contains(ls.StoreId) && !ls.LocationId.StartsWith(NoImportLocationPrefix))
                .OrderBy(ls => ls.LocationId).ToListAsync();
            vm.WebStoreLocations = stores.ToDictionary(w => w.WebStoreId, w => links.Where(l => l.StoreId == w.StoreId).Select(l => l.LocationId).ToList(), StringComparer.OrdinalIgnoreCase);
        }
        return View(vm);
    }

    /// <summary>Locations whose ID starts with this are never offered or accepted for a marketplace import (user rule).</summary>
    public const string NoImportLocationPrefix = "MRB";

    /// <summary>Import button of a marketplace tab. LAZADA imports the web store's pending, packed and repacked Lazada orders and SHOPEE its READY_TO_SHIP Shopee orders and SHOPIFY its open, unfulfilled, paid Shopify orders
    /// as sales orders into the chosen location (<see cref="OMS.Web.Services.Lazada.LazadaOrderImport"/>, <see cref="OMS.Web.Services.Shopee.ShopeeOrderImport"/>);
    /// ZALORA, WOOCOMMERCE and TIKTOK go through <see cref="MarketplaceImport"/>.</summary>
    [HttpPost("Import"), Authorize(Policy = "SOOverviewMarketplaces")]
    public async Task<IActionResult> Import(string? webStoreId, string? locationId, string? companyId, Guid? progressId, [FromServices] ImportProgress progress,
        [FromServices] OMS.Web.Services.Lazada.LazadaOrderImport lazadaImport, [FromServices] OMS.Web.Services.Shopee.ShopeeOrderImport shopeeImport, [FromServices] OMS.Web.Services.Shopify.ShopifyOrderImport shopifyImport,
        [FromServices] ZaloraImport zaloraImport, [FromServices] WooCommerceImport wooImport, [FromServices] TikTokImport tikTokImport)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var back = new RouteValueDictionary(Request.Query.ToDictionary(x => x.Key, x => (object?)x.Value.ToString()));
        var w = companyId != cid ? null
            : await db.CompanyWebStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == cid && x.WebStoreId == webStoreId);
        if (companyId != cid) { TempData["Errors"] = new[] { "The selected company changed. Choose the web store again." }; return RedirectToAction(nameof(Index), back); }
        if (w == null || w.Portal == WebStorePortals.Offline) { TempData["Errors"] = new[] { "Choose a web store." }; return RedirectToAction(nameof(Index), back); }
        back["tab"] = w.Portal;
        MarketplaceImport? other = w.Portal switch { WebStorePortals.Zalora => zaloraImport, WebStorePortals.WooCommerce => wooImport, WebStorePortals.TikTok => tikTokImport, _ => null };
        if (other == null && w.Portal is not (WebStorePortals.Lazada or WebStorePortals.Shopee or WebStorePortals.Shopify)) { TempData["Errors"] = new[] { $"Import from {w.Portal} ({w.WebStoreId}) is not available yet." }; return RedirectToAction(nameof(Index), back); }

        // The location must be one of the web store's own store's locations, and not an MRB one.
        var location = await db.LocationStores.AsNoTracking()
            .Where(ls => ls.StoreId == w.StoreId && ls.LocationId == locationId && !ls.LocationId.StartsWith(NoImportLocationPrefix))
            .Select(ls => ls.LocationId).FirstOrDefaultAsync();
        if (location == null) { TempData["Errors"] = new[] { $"Choose a location of web store {w.WebStoreId}'s store." }; return RedirectToAction(nameof(Index), back); }

        var name = other != null ? other.Name : w.Portal == WebStorePortals.Shopee ? "Shopee" : w.Portal == WebStorePortals.Shopify ? "Shopify" : "Lazada";
        if (progressId is Guid run) progress.Start(cu.User!.Id, run);   // the page's "Processing" prompt reads it while this request runs
        try
        {
            string label; int found, already; List<string> created, skipped;
            if (other != null)
            {
                var r = await other.ImportAsync(cid, cu.User!.Id, w, location);
                (label, found, already, created, skipped) = ($"{other.Which} order{(r.Found == 1 ? "" : "s")} in the last {MarketplaceImport.LookBackDays} days", r.Found, r.AlreadyImported, r.Created, r.Skipped);
            }
            else if (w.Portal == WebStorePortals.Shopify)
            {
                var r = await shopifyImport.ImportAsync(cid, cu.User!.Id, w, location);
                (label, found, already, created, skipped) = ($"open, unfulfilled, paid order{(r.Found == 1 ? "" : "s")} in the last {OMS.Web.Services.Shopify.ShopifyOrderImport.LookBackDays} days", r.Found, r.AlreadyImported, r.Created, r.Skipped);
            }
            else if (w.Portal == WebStorePortals.Shopee)
            {
                var r = await shopeeImport.ImportAsync(cid, cu.User!.Id, w, location);
                (label, found, already, created, skipped) = ($"READY_TO_SHIP order{(r.Found == 1 ? "" : "s")} in the last {OMS.Web.Services.Shopee.ShopeeOrderImport.LookBackDays} days", r.Found, r.AlreadyImported, r.Created, r.Skipped);
            }
            else
            {
                var r = await lazadaImport.ImportAsync(cid, cu.User!.Id, w, location);
                (label, found, already, created, skipped) = ($"pending/packed/repacked order{(r.Found == 1 ? "" : "s")} in the last {OMS.Web.Services.Lazada.LazadaOrderImport.LookBackDays} days", r.Found, r.AlreadyImported, r.Created, r.Skipped);
                if (r.Packed > 0) label += $", {r.Packed} packed on Lazada";
            }
            var parts = new List<string> { $"{name} {w.WebStoreId}: {found} {label}" };
            if (already > 0) parts.Add($"{already} already imported");
            var createdText = created.Count == 0 ? "no new sales orders" : $"{created.Count} sales order{(created.Count == 1 ? "" : "s")} created";
            TempData["MessageBold"] = createdText;   // the view shows this part of the message in bold
            parts.Add(created.Count == 0 ? createdText
                : $"{createdText}: {string.Join(", ", created.Take(MaxMessages))}{(created.Count > MaxMessages ? ", ..." : "")}");
            TempData["Message"] = string.Join("; ", parts) + ".";
            if (skipped.Count > 0)
                TempData["Errors"] = skipped.Count > MaxMessages ? [.. skipped.Take(MaxMessages), $"... and {skipped.Count - MaxMessages} more."] : skipped.ToArray();
        }
        catch (MarketplaceException ex) { TempData["Errors"] = new[] { ex.Message + " Nothing was imported." }; }
        catch (OMS.Web.Services.Lazada.LazadaException ex) { TempData["Errors"] = new[] { ex.Message + " Nothing was imported." }; }
        catch (OMS.Web.Services.Shopee.ShopeeException ex) { TempData["Errors"] = new[] { ex.Message + " Nothing was imported." }; }
        catch (OMS.Web.Services.Shopify.ShopifyException ex) { TempData["Errors"] = new[] { ex.Message + " Nothing was imported." }; }
        catch (Exception ex)
        {
            log.LogError(ex, "{Portal} import of {Company} {WebStore} failed", name, cid, w.WebStoreId);
            TempData["Errors"] = new[] { $"The {name} import failed: something went wrong. Nothing was imported. Try again." };
        }
        return RedirectToAction(nameof(Index), back);
    }

    /// <summary>The steps so far of one of the signed-in user's running imports, for the "Processing" prompt.</summary>
    [HttpGet("ImportProgress")]   // the screen's own policy: carrier bookings show the same prompt
    public async Task<IActionResult> Progress(Guid id, [FromServices] ImportProgressStore store)
    {
        await cu.LoadAsync();
        Response.Headers.CacheControl = "no-store";
        return Json(store.Read(cu.User!.Id, id).Select(s => new { api = s.Api, text = s.Text }));
    }

    [HttpPost("Run")]
    public async Task<IActionResult> Run(string? bulkAction, string[] selected, string? companyId, string? carrier, Guid? progressId, [FromServices] OMS.Web.Services.Carriers.CarrierBookingService carrierBooking, [FromServices] ImportProgress progress)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var userId = cu.User!.Id;
        var orders = selected.Where(s => !string.IsNullOrEmpty(s)).Distinct().OrderBy(s => s).ToList();   // oldest order gets stock first
        string[]? errorList = null;

        // The list was shown for one company; document numbers repeat across companies, so never run it against another.
        if (companyId != cid) errorList = ["The selected company changed. Tick the orders again."];
        else if (!Actions.Contains(bulkAction)) errorList = ["Choose an action."];
        else if (orders.Count == 0) errorList = ["Tick at least one order."];
        else if (bulkAction == GeneratePicklist)   // the picklist page, with the list's filter for its Back link
        {
            var route = new RouteValueDictionary(Request.Query.ToDictionary(x => x.Key, x => (object?)x.Value.ToString()));
            route["ids"] = orders.ToArray();
            route["companyId"] = cid;
            return RedirectToAction(nameof(Picklist), route);
        }
        else if (bulkAction == ManualSo && !CarrierConfig.All.Any(c => c.Name == carrier)) errorList = ["Choose a carrier."];
        else if (bulkAction == ManualSo && !cu.HasModule(Modules.SOOverviewRelease)) errorList = [$"You do not have the right to {ManualSo}."];
        else if (bulkAction == ManualSo)   // book each ticked order with the carrier: tracking no on the order, AWB as a PDF under C:\Temp\AWB
        {
            if (progressId is Guid run) progress.Start(userId, run);   // the page's "Processing" prompt reads it while this request runs
            var booked = new List<string>();
            var errors = new List<string>();
            foreach (var no in orders)   // one order at a time: a failure leaves the others alone
            {
                progress.Work($"Booking {no} with {carrier} (order {orders.IndexOf(no) + 1} of {orders.Count})");
                try
                {
                    var r = await carrierBooking.BookAsync(cid, userId, no, carrier!);
                    booked.Add($"{no} ({r.TrackingNo})");
                    if (r.Warning != null) errors.Add($"{no}: {r.Warning}");
                }
                catch (OMS.Web.Services.Carriers.CarrierException ex) { errors.Add($"{no} not booked: {ex.Message}"); }
                catch (Exception ex)
                {
                    db.ChangeTracker.Clear();
                    log.LogError(ex, "{Action} of {Company} {DocumentNo} failed", bulkAction, cid, no);
                    errors.Add($"{no} not booked: something went wrong. Try again.");
                }
            }
            if (booked.Count > 0) TempData["Message"] = $"Booked {booked.Count} order{(booked.Count == 1 ? "" : "s")} with {carrier}: {string.Join(", ", booked.Take(MaxMessages))}{(booked.Count > MaxMessages ? ", ..." : "")}. AWBs are in {OMS.Web.Services.Carriers.CarrierBookingService.AwbRoot}\\{carrier}.";
            if (errors.Count > MaxMessages) errors = [.. errors.Take(MaxMessages), $"... and {errors.Count - MaxMessages} more."];
            if (errors.Count > 0) errorList = [.. errors];
        }
        else if (bulkAction == RtsPortal && !cu.HasModule(Modules.SOOverviewRelease)) errorList = [$"You do not have the right to {RtsPortal}."];
        else if (bulkAction == RtsPortal)   // ready to ship on Lazada: tracking no, tracking URL, portal status and AWB
        {
            if (progressId is Guid run) progress.Start(userId, run);
            var rts = HttpContext.RequestServices.GetRequiredService<OMS.Web.Services.Lazada.LazadaRts>();
            var done = new List<string>();
            var errors = new List<string>();
            foreach (var no in orders)   // one order at a time: a failure leaves the others alone
            {
                progress.Work($"Ready to ship: {no} (order {orders.IndexOf(no) + 1} of {orders.Count})");
                try
                {
                    var r = await rts.RunAsync(cid, userId, no);
                    done.Add(r.TrackingNo == "" ? no : $"{no} ({r.TrackingNo})");
                    if (r.Warning != null) errors.Add($"{no}: {r.Warning}");
                }
                catch (OMS.Web.Services.Lazada.LazadaException ex) { errors.Add($"{no} not done: {ex.Message}"); }
                catch (Exception ex)
                {
                    db.ChangeTracker.Clear();
                    log.LogError(ex, "{Action} of {Company} {DocumentNo} failed", bulkAction, cid, no);
                    errors.Add($"{no} not done: something went wrong. Try again.");
                }
            }
            if (done.Count > 0) TempData["Message"] = $"Ready to ship: {done.Count} order{(done.Count == 1 ? "" : "s")}: {string.Join(", ", done.Take(MaxMessages))}{(done.Count > MaxMessages ? ", ..." : "")}.";
            if (errors.Count > MaxMessages) errors = [.. errors.Take(MaxMessages), $"... and {errors.Count - MaxMessages} more."];
            if (errors.Count > 0) errorList = [.. errors];
        }
        else if (!IsRelease(bulkAction) && bulkAction != ReOpen) errorList = [$"{bulkAction} is not available yet."];
        else if (!cu.HasModule(IsRelease(bulkAction) ? Modules.SOOverviewRelease : Modules.SOOverviewReopen))
            errorList = [$"You do not have the right to {bulkAction} orders."];
        else
        {
            var (done, verb) = IsRelease(bulkAction) ? ("Released", "released") : ("Re-opened", "re-opened");
            var prefer = bulkAction switch { ReleasePrimaryBin => ReleasePreference.PrimaryBin, ReleaseActiveBin => ReleasePreference.ActiveBin, ReleaseCustLotRef => ReleasePreference.DraftLotRef, ReleaseDraftExpiry => ReleasePreference.DraftExpiry, _ => ReleasePreference.None };
            var changed = new List<string>();
            var errors = new List<string>();
            foreach (var no in orders)   // each order on its own: a failure leaves the others alone
            {
                try
                {
                    var problems = IsRelease(bulkAction)
                        ? await inventory.ReleaseOrderAsync(cid, userId, no, prefer)
                        : await inventory.ReopenOrderAsync(cid, userId, no);
                    if (problems.Count == 0) changed.Add(no);
                    else errors.AddRange(problems.Select(p => $"{no} not {verb}, {p}"));
                }
                catch (Exception ex)
                {
                    db.ChangeTracker.Clear();
                    log.LogError(ex, "{Action} of {Company} {DocumentNo} failed", bulkAction, cid, no);
                    errors.Add($"{no} not {verb}: something went wrong. Try again.");
                }
            }
            if (changed.Count > 0) TempData["Message"] = $"{done} {changed.Count} order{(changed.Count == 1 ? "" : "s")}: {string.Join(", ", changed.Take(MaxMessages))}{(changed.Count > MaxMessages ? ", ..." : "")}.";
            if (errors.Count > MaxMessages) errors = [.. errors.Take(MaxMessages), $"... and {errors.Count - MaxMessages} more."];
            if (errors.Count > 0) errorList = [.. errors];
        }
        if (errorList != null) TempData["Errors"] = errorList;
        // Back to the same filter and page (the form posts them in its query string).
        var back = new RouteValueDictionary(Request.Query.ToDictionary(x => x.Key, x => (object?)x.Value.ToString()));
        return RedirectToAction(nameof(Index), back);
    }

    // ---- Picklist: the lots to pick for released orders, on screen and as a PDF.

    [HttpGet("Picklist")]
    public async Task<IActionResult> Picklist(string[] ids, string? companyId, [FromServices] PicklistService picklists)
    {
        await cu.LoadAsync();
        var company = cu.CurrentCompany!;
        var back = new RouteValueDictionary(Request.Query.Where(x => x.Key is not ("ids" or "companyId")).ToDictionary(x => x.Key, x => (object?)x.Value.ToString()));
        // Document numbers repeat across companies, so never show another company's order under the same number.
        if (companyId != company.CompanyId) { TempData["Errors"] = new[] { "The selected company changed. Tick the orders again." }; return RedirectToAction(nameof(Index), back); }
        var list = await picklists.LoadAsync(company.CompanyId, ids);
        if (list.Orders.Count == 0)
        {
            TempData["Errors"] = list.Problems.Count == 0 ? ["Tick at least one order."] : list.Problems.Take(MaxMessages).ToArray();
            return RedirectToAction(nameof(Index), back);
        }
        // Every load of the picklist counts, a reload too. Only the count: UpdatedOn stays, so a scan in progress is not thrown out.
        var listed = list.Orders.Select(o => o.Order.DocumentNo).ToList();
        await db.SalesHeaders.Where(h => h.CompanyId == company.CompanyId && listed.Contains(h.DocumentNo))
            .ExecuteUpdateAsync(s => s.SetProperty(h => h.PickListGenCount, h => h.PickListGenCount + 1));
        return View(new PicklistViewModel { Company = company, List = list });
    }

    [HttpPost("Picklist/Export")]
    public async Task<IActionResult> ExportPicklist(string[] ids, string? companyId, [FromServices] PicklistService picklists)
    {
        await cu.LoadAsync();
        var company = cu.CurrentCompany!;
        var list = companyId == company.CompanyId ? await picklists.LoadAsync(company.CompanyId, ids) : null;
        if (list == null || list.Orders.Count == 0 || list.Problems.Count > 0)   // never a PDF that silently lacks an order
        {
            TempData["Errors"] = list == null ? ["The selected company changed. Tick the orders again."]
                : list.Problems.Append("No PDF was made. Generate the picklist again.").ToArray();
            return RedirectToAction(nameof(Index));
        }
        var now = DateTime.Now;
        var pdf = PicklistPdf.Build(list, company.Name, $"Printed {now:d MMM yyyy HH:mm} by {cu.User!.Id}");
        var numbers = list.Orders.Select(o => o.Order.DocumentNo).ToList();
        return File(pdf, "application/pdf", $"Picklist-{(numbers.Count == 1 ? numbers[0] : now.ToString("yyyyMMdd-HHmm"))}.pdf");
    }

    // ---- Scan: count the physical items of a RELEASED order by barcode (camera, scanner or typed), then Post.

    private async Task<SOScanViewModel?> LoadScanAsync(string id)
    {
        await cu.LoadAsync();
        var vm = new SOScanViewModel { Company = cu.CurrentCompany! };
        var cid = vm.Company.CompanyId;
        var order = await db.SalesHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        if (order == null) return null;
        vm.Order = order;
        var ids = order.Lines.Select(l => l.ItemNo).Distinct().ToList();
        var items = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemNo))
            .ToDictionaryAsync(i => i.ItemNo, StringComparer.OrdinalIgnoreCase);
        vm.Items = order.Lines.GroupBy(l => l.ItemNo, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var item = items.GetValueOrDefault(g.Key);
                var first = g.OrderBy(l => l.DocumentLineNo).First();
                return new SOScanViewModel.ScanItem(item?.ItemNo ?? g.Key, (item != null ? item.Description : first.ItemName) ?? "", item?.Barcode ?? "",
                    first.BaseUOM ?? item?.UOM ?? "", g.Sum(l => l.BaseQuantity));
            })
            .OrderBy(x => order.Lines.Where(l => string.Equals(l.ItemNo, x.ItemNo, StringComparison.OrdinalIgnoreCase)).Min(l => l.DocumentLineNo))
            .ToList();
        return vm;
    }

    private IActionResult NotReleased(SalesHeader order)
    {
        TempData["Errors"] = new[] { $"{order.DocumentNo} is {order.Status}; only RELEASED orders can be scanned." };
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Scan/{id}"), Authorize(Policy = "SOOverviewScan")]
    public async Task<IActionResult> Scan(string id)
    {
        var vm = await LoadScanAsync(id);
        if (vm == null) return NotFound();
        return vm.Order.Status != "RELEASED" ? NotReleased(vm.Order) : View(vm);
    }

    [HttpPost("Scan/{id}"), Authorize(Policy = "SOOverviewScan")]
    public async Task<IActionResult> Scan(string id, string? companyId, long version, Dictionary<string, int>? scanned)
    {
        var vm = await LoadScanAsync(id);
        if (vm == null) return NotFound();
        if (vm.Order.Status != "RELEASED") return NotReleased(vm.Order);
        vm.Scanned = scanned ?? new();
        // Document numbers repeat across companies, and the order must still be the one that was scanned against.
        if (companyId != vm.Company.CompanyId) vm.Errors.Add("The selected company changed since the page was opened. Nothing was posted.");
        else if (version != vm.Order.UpdatedOn.Ticks) vm.Errors.Add("The order changed since the page was opened. Nothing was posted; check the counts and post again.");
        else
        {
            try { vm.Errors = await inventory.IssueOrderAsync(vm.Company.CompanyId, cu.User!.Id, id, vm.Scanned); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); vm.Errors.Add("The order was changed by someone else. Nothing was posted; try again."); }
        }
        if (vm.Errors.Count > 0) return View(vm);
        TempData["Message"] = $"{id} posted: reserved stock issued and the order is COMPLETED.";
        return RedirectToAction(nameof(Index));
    }
}
