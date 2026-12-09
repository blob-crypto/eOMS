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
public class WebStoresController(AppDbContext db, CurrentUserContext cu) : OmsController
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
        // Lazada web stores show tblConfigLazada.Status (a table the user created by hand, not in the EF model; only these two columns are read, never the secrets), or OFFLINE without a row.
        if (vm.Items.Any(w => w.Portal == WebStorePortals.Lazada))
            vm.LazadaStatus = (await db.Database.SqlQuery<LazadaStatusRow>($"""
                SELECT l.WebStoreId, l.Status FROM dbo.tblConfigLazada l
                JOIN dbo.tblCompanyWebStore w ON w.WebStoreId = l.WebStoreId WHERE w.CompanyId = {cid}
                """).ToListAsync()).ToDictionary(r => r.WebStoreId, r => r.Status, StringComparer.OrdinalIgnoreCase);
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
        else
        {
            // A Lazada web store takes its tblConfigLazada row (the user's own table, not in the EF model) with it, in the same transaction.
            await using var tx = await db.Database.BeginTransactionAsync();
            var lazada = w.Portal == WebStorePortals.Lazada
                ? await db.Database.ExecuteSqlAsync($"DELETE FROM dbo.tblConfigLazada WHERE WebStoreId = {w.WebStoreId}") : 0;
            db.CompanyWebStores.Remove(w);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            Flash($"Web store '{id}' deleted." + (lazada > 0 ? " Its Lazada configuration was deleted too." : ""));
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
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>One row of tblConfigLazada as the Web Stores grid reads it.</summary>
public class LazadaStatusRow
{
    public string WebStoreId { get; set; } = "";
    public string Status { get; set; } = "";
}
