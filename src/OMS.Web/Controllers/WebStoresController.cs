using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Company sales channels (tblCompanyWebStore).</summary>
[Route("WebStores"), Authorize(Policy = "WebStores")]
public partial class WebStoresController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? store, string? portal, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new WebStoreIndexViewModel { Company = cu.CurrentCompany!, Q = q, Store = store, Portal = portal };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        vm.StoreOptions = await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == cid).OrderBy(s => s.StoreId).ToListAsync();
        var query = db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid);
        var sorts = new SortMap<CompanyWebStore>("store", false)
            .Add("webstoreid", w => w.WebStoreId).Add("store", w => w.StoreId).Add("portal", w => w.Portal).Add("updated", w => w.UpdatedOn)
            .TieBreak(w => w.WebStoreId);
        vm.Sort = sorts.Resolve(sort, dir);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(w => w.WebStoreId.Contains(q));
        if (!string.IsNullOrEmpty(store)) query = query.Where(w => w.StoreId == store);
        if (!string.IsNullOrEmpty(portal)) query = query.Where(w => w.Portal == portal);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.Statuses = await PortalConfig.StatusesAsync(db, cid);
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var w = await db.CompanyWebStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.WebStoreId == id);
        if (w == null) Flash("Web store not found.", true);
        else if (await db.SalesHeaders.AnyAsync(h => h.WebStoreId == id)) Flash($"Web store '{id}' has sales orders and cannot be deleted.", true);
        else if (await db.SalesHeaderDrafts.AnyAsync(h => h.WebStoreId == id)) Flash($"Web store '{id}' has draft sales orders and cannot be deleted.", true);
        else if (await db.ItemBundles.AnyAsync(x => x.WebStoreId == id)) Flash($"Web store '{id}' is used in item bundles and cannot be deleted.", true);
        else
        {
            // Its portal configuration rows (tblConfig*) and pulled items (tblItemPortal), the user's own tables outside the EF model, go with it,
            // in the same transaction.
            await using var tx = await db.Database.BeginTransactionAsync();
            var configs = await PortalConfig.DeleteAsync(db, w.WebStoreId);
            var pulled = await db.Database.ExecuteSqlAsync($"IF OBJECT_ID(N'dbo.tblItemPortal') IS NOT NULL DELETE FROM dbo.tblItemPortal WHERE CompanyId = {cid} AND WebStoreId = {w.WebStoreId}");
            db.CompanyWebStores.Remove(w);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            Flash($"Web store '{id}' deleted." + (configs > 0 ? " Its portal configuration was deleted too." : "") + (pulled > 0 ? $" {pulled} pulled item(s) were deleted too." : ""));
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadContextAsync(WebStoreEditViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        vm.StoreOptions = await db.CompanyStores.AsNoTracking().Where(s => s.CompanyId == vm.Company.CompanyId).OrderBy(s => s.StoreId).ToListAsync();
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        var vm = new WebStoreEditViewModel();
        await LoadContextAsync(vm);
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var w = await db.CompanyWebStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == vm.Company.CompanyId && x.WebStoreId == id);
        if (w == null) return NotFound();
        vm.Input = new WebStoreEditViewModel.InputModel { WebStoreId = w.WebStoreId, StoreId = w.StoreId, Portal = w.Portal };
        vm.UpdatedOn = w.UpdatedOn; vm.UpdatedBy = w.UpdatedBy;
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(WebStoreEditViewModel vm)
    {
        await LoadContextAsync(vm);
        var input = vm.Input;
        var cid = vm.Company.CompanyId;
        var id = input.WebStoreId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.WebStoreId");
        if (id.Length == 0) ModelState.AddModelError("Input.WebStoreId", "Web Store ID is required.");
        else if (vm.Creating && !IdRx.IsMatch(id)) ModelState.AddModelError("Input.WebStoreId", "Use letters, numbers, dot, dash or underscore (max 50).");
        // WebStoreId is the table's only key, so it must be unique across every company.
        if (vm.Creating && id.Length > 0 && await db.CompanyWebStores.AnyAsync(x => x.WebStoreId == id))
            ModelState.AddModelError("Input.WebStoreId", "This Web Store ID is already used.");
        if (string.IsNullOrEmpty(input.StoreId) || vm.StoreOptions.All(s => s.StoreId != input.StoreId))
            ModelState.AddModelError("Input.StoreId", "Choose one of this company's stores.");
        if (string.IsNullOrEmpty(input.Portal) || !WebStorePortals.All.Contains(input.Portal))
            ModelState.AddModelError("Input.Portal", "Choose a portal.");

        CompanyWebStore? w = null;
        if (!vm.Creating)
        {
            w = await db.CompanyWebStores.FirstOrDefaultAsync(x => x.CompanyId == cid && x.WebStoreId == id);
            if (w == null) return NotFound();
        }
        if (!ModelState.IsValid) { input.WebStoreId = id; return View(vm); }

        if (vm.Creating) { w = new CompanyWebStore { WebStoreId = id, CompanyId = cid }; db.CompanyWebStores.Add(w); }
        w!.StoreId = input.StoreId; w.Portal = input.Portal;
        w.UpdatedOn = DateTime.UtcNow; w.UpdatedBy = cu.User?.Id ?? "";
        await db.SaveChangesAsync();
        return RedirectBack();
    }
}

