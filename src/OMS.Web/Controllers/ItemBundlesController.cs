using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Item bundles (tblItemBundle): the items that make up a bundle sold on a web store. One row per component; the edit page
/// works on a whole bundle (web store + bundle item no). The table has no CompanyId, so every query goes through the current company's web stores.</summary>
[Route("ItemBundles"), Authorize(Policy = "ItemBundles")]
public class ItemBundlesController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    private IQueryable<ItemBundle> Company(string companyId) =>
        db.ItemBundles.Where(x => db.CompanyWebStores.Any(w => w.WebStoreId == x.WebStoreId && w.CompanyId == companyId));

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? webStore, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new ItemBundleIndexViewModel { Company = cu.CurrentCompany!, Q = q, WebStore = webStore };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        vm.WebStores = await WebStoresAsync(cid);
        var query = Company(cid).AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(x => x.BundleItemNo.Contains(q) || x.ItemNo.Contains(q));
        if (!string.IsNullOrEmpty(webStore)) query = query.Where(x => x.WebStoreId == webStore);
        // Components of one bundle stay together: web store, bundle, primary first, item.
        var sorts = new SortMap<ItemBundle>("webstore", false)
            .Add("webstore", x => x.WebStoreId).Add("portal", x => x.Portal).Add("bundle", x => x.BundleItemNo).Add("item", x => x.ItemNo)
            .Add("qty", x => x.Quantity).Add("primary", x => x.IsPrimary).Add("meq", x => x.MEQ).Add("meqportal", x => x.MEQPortal).Add("updated", x => x.UpdatedOn)
            .TieBreak(x => x.WebStoreId).TieBreak(x => x.BundleItemNo).TieBreak(x => x.ItemNo);
        vm.Sort = sorts.Resolve(sort, dir);
        var (rows, pager) = await sorts.Apply(query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.Pager = pager;
        var itemNos = rows.Select(r => r.ItemNo).ToList();
        var names = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && itemNos.Contains(i.ItemNo)).Select(i => new { i.ItemNo, i.Description }).ToListAsync())
            .ToDictionary(i => i.ItemNo, i => i.Description ?? "", StringComparer.OrdinalIgnoreCase);
        vm.Rows = rows.Select(r => new ItemBundleIndexViewModel.Row(r, names.GetValueOrDefault(r.ItemNo, ""))).ToList();
        return View(vm);
    }

    [HttpGet("Edit")]
    public async Task<IActionResult> Edit(string? webStore, string? bundle)
    {
        await cu.LoadAsync();
        var vm = new ItemBundleEditViewModel();
        await LoadListsAsync(vm);
        if (string.IsNullOrEmpty(bundle))
        {
            vm.Creating = true; vm.Input.WebStoreId = webStore ?? ""; vm.Input.Lines.Add(new() { Key = "0" });
            return View(vm);
        }
        var rows = await Company(vm.Company.CompanyId).AsNoTracking().Where(x => x.WebStoreId == webStore && x.BundleItemNo == bundle)
            .OrderByDescending(x => x.IsPrimary).ThenBy(x => x.ItemNo).ToListAsync();
        if (rows.Count == 0) return NotFound();
        // MEQ and MEQ Portal belong to the bundle on this page; the primary row's values are shown.
        var first = rows[0];
        vm.Input = new ItemBundleEditViewModel.InputModel
        {
            WebStoreId = first.WebStoreId, BundleItemNo = first.BundleItemNo, MEQ = first.MEQ, MEQPortal = first.MEQPortal,
            Lines = rows.Select((r, n) => new ItemBundleEditViewModel.LineModel { Key = n.ToString(), ItemNo = r.ItemNo, Quantity = r.Quantity }).ToList(),
            Primary = rows.FindIndex(r => r.IsPrimary) is var p && p >= 0 ? p.ToString() : null
        };
        var latest = rows.MaxBy(r => r.UpdatedOn)!;
        vm.UpdatedOn = latest.UpdatedOn; vm.UpdatedBy = latest.UpdatedBy;
        vm.SavedMeqPortal = first.MEQPortal ?? "";
        return View(vm);
    }

    [HttpPost("Edit")]
    public async Task<IActionResult> Edit(ItemBundleEditViewModel vm)
    {
        await cu.LoadAsync();
        await LoadListsAsync(vm);
        var cid = vm.Company.CompanyId;
        var input = vm.Input;
        input.BundleItemNo = (input.BundleItemNo ?? "").Trim();

        var store = vm.WebStores.FirstOrDefault(w => w.WebStoreId.Equals(input.WebStoreId ?? "", StringComparison.OrdinalIgnoreCase));
        if (store == null) ModelState.AddModelError("Input.WebStoreId", "Choose one of this company's web stores.");
        // The portal comes from the web store, so a new bundle needs a store that has one.
        else if (vm.Creating && !ItemBundleEditViewModel.HasPortal(store)) ModelState.AddModelError("Input.WebStoreId", "Choose a web store that has a portal.");

        var rows = new List<ItemBundle>();
        if (!vm.Creating)
        {
            rows = await Company(cid).Where(x => x.WebStoreId == input.WebStoreId && x.BundleItemNo == input.BundleItemNo).ToListAsync();
            if (rows.Count == 0) return NotFound();
        }
        else if (input.BundleItemNo.Length == 0) ModelState.AddModelError("Input.BundleItemNo", "Bundle Item No is required.");
        else if (store != null && await db.ItemBundles.AnyAsync(x => x.WebStoreId == store.WebStoreId && x.BundleItemNo == input.BundleItemNo))
            ModelState.AddModelError("Input.BundleItemNo", "This bundle already exists for this web store. Open it from the list to change it.");

        // Item lines: rows left completely blank are ignored; each item once, quantity 1 or more, exactly one of them primary.
        var lines = input.Lines.Where(l => !string.IsNullOrWhiteSpace(l.ItemNo) || l.Quantity != null || l.Key == input.Primary).ToList();
        input.Lines = lines;
        var typed = lines.Select(l => (l.ItemNo ?? "").Trim()).ToList();
        var known = (await db.Items.Where(i => i.CompanyId == cid && typed.Contains(i.ItemNo)).Select(i => i.ItemNo).ToListAsync())
            .ToDictionary(i => i, i => i, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (lines.Count == 0) ModelState.AddModelError("", "Add at least one item.");
        for (var n = 0; n < lines.Count; n++)
        {
            var line = lines[n];
            var itemNo = typed[n];
            if (itemNo.Length == 0) ModelState.AddModelError("", $"Line {n + 1}: Item No is required.");
            else if (!known.TryGetValue(itemNo, out var spelling)) ModelState.AddModelError("", $"Line {n + 1}: item '{itemNo}' does not exist.");
            else
            {
                line.ItemNo = spelling;   // the item's own spelling
                if (!seen.Add(spelling)) ModelState.AddModelError("", $"Line {n + 1}: item '{spelling}' is listed more than once.");
            }
            if (line.Quantity is null or < 1) ModelState.AddModelError("", $"Line {n + 1}: Quantity must be a whole number, 1 or more.");
        }
        if (lines.Count > 0 && lines.Count(l => l.Key == input.Primary) != 1) ModelState.AddModelError("", "Choose one item as the primary item.");
        if (input.MEQ < 0) ModelState.AddModelError("Input.MEQ", "MEQ cannot be negative.");
        vm.SavedMeqPortal = rows.OrderByDescending(r => r.IsPrimary).FirstOrDefault()?.MEQPortal ?? "";
        var meqPortal = MeqPortals.Accept(input.MEQPortal, vm.MeqPortalOptions, vm.SavedMeqPortal);
        if (meqPortal == null) ModelState.AddModelError("Input.MEQPortal", "Choose a portal from the list.");
        else input.MEQPortal = meqPortal;
        if (!ModelState.IsValid)
        {
            if (input.Lines.Count == 0) input.Lines.Add(new() { Key = "0" });
            return View(vm);
        }

        // The posted lines replace the bundle's rows: matching rows are updated, the rest added or removed, in one save.
        var storeId = store!.StoreId ?? "";
        var bundleNo = vm.Creating ? input.BundleItemNo : rows[0].BundleItemNo;
        var now = DateTime.UtcNow;
        var kept = new HashSet<ItemBundle>();
        foreach (var line in lines)
        {
            var row = rows.FirstOrDefault(r => r.StoreId == storeId && r.ItemNo.Equals(line.ItemNo, StringComparison.OrdinalIgnoreCase));
            if (row == null)
            {
                row = new ItemBundle { StoreId = storeId, WebStoreId = store.WebStoreId, BundleItemNo = bundleNo, ItemNo = line.ItemNo! };
                db.ItemBundles.Add(row);
            }
            else kept.Add(row);
            row.Portal = store.Portal;
            row.Quantity = line.Quantity!.Value; row.IsPrimary = line.Key == input.Primary;
            row.MEQ = input.MEQ ?? 0; row.MEQPortal = input.MEQPortal ?? "";
            row.UpdatedOn = now; row.UpdatedBy = cu.User?.Id ?? "";
        }
        db.ItemBundles.RemoveRange(rows.Where(r => !kept.Contains(r)));
        await db.SaveChangesAsync();
        Flash($"Bundle '{bundleNo}' saved with {lines.Count} item{(lines.Count == 1 ? "" : "s")}.");
        return RedirectBack();
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string webStore, string bundle)
    {
        await cu.LoadAsync();
        var rows = await Company(cu.CurrentCompany!.CompanyId).Where(x => x.WebStoreId == webStore && x.BundleItemNo == bundle).ToListAsync();
        if (rows.Count == 0) Flash("Bundle not found.", true);
        else
        {
            db.ItemBundles.RemoveRange(rows);
            await db.SaveChangesAsync();
            Flash($"Bundle '{rows[0].BundleItemNo}' deleted from web store '{rows[0].WebStoreId}'.");
        }
        return RedirectToAction(nameof(Index));
    }

    private Task<List<CompanyWebStore>> WebStoresAsync(string companyId) =>
        db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == companyId).OrderBy(w => w.WebStoreId).ToListAsync();

    private async Task LoadListsAsync(ItemBundleEditViewModel vm)
    {
        vm.Company = cu.CurrentCompany!;
        var cid = vm.Company.CompanyId;
        vm.WebStores = await WebStoresAsync(cid);
        vm.MeqPortalOptions = await MeqPortals.ListAsync(db);
        vm.Items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid).OrderBy(i => i.ItemNo).Select(i => new { i.ItemNo, i.Description }).ToListAsync())
            .Select(i => (i.ItemNo, i.Description ?? "")).ToList();
    }
}
