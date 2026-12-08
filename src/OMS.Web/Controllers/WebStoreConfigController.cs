using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Setup → Web Store Config: maintains tblCompanyWebStoreConfig, one row of connection settings per web store
/// (key WebStoreId). Company-scoped through the web store: only the current company's web stores are listed or accepted.
/// Stored tokens are never sent back to the browser; a blank token field keeps the stored one.</summary>
[Route("WebStoreConfig"), Authorize(Policy = "WebStoreConfig")]
public class WebStoreConfigController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    static readonly DateTime None = new(1900, 1, 1);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? portal, string? configured, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new WebStoreConfigIndexViewModel { Company = cu.CurrentCompany!, Q = q, Portal = portal, Configured = configured };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;

        // Every web store of the company except OFFLINE ones (no marketplace connection), with its config row if there is one.
        var query =
            from w in db.CompanyWebStores.AsNoTracking().Where(w => w.CompanyId == cid && w.Portal != WebStorePortals.Offline)
            join c in db.CompanyWebStoreConfigs.AsNoTracking() on w.WebStoreId equals c.WebStoreId into cs
            from c in cs.DefaultIfEmpty()
            select new WebStoreConfigIndexViewModel.Row
            {
                WebStoreId = w.WebStoreId, StoreId = w.StoreId, Portal = w.Portal, Configured = c != null,
                HostURL = c != null ? c.HostURL : "", Warehouse = c != null ? c.Warehouse : "",
                HasAccessToken = c != null && c.AccessToken != "", AccessTokenExpiry = c != null ? c.AccessTokenExpiry : None,
                HasRefreshToken = c != null && c.RefreshToken != "", RefreshTokenExpiry = c != null ? c.RefreshTokenExpiry : None
            };
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(r => r.WebStoreId.Contains(q) || r.Warehouse!.Contains(q) || r.HostURL!.Contains(q));
        if (!string.IsNullOrEmpty(portal)) query = query.Where(r => r.Portal == portal);
        if (configured == "yes") query = query.Where(r => r.Configured);
        else if (configured == "no") query = query.Where(r => !r.Configured);

        var sorts = new SortMap<WebStoreConfigIndexViewModel.Row>("webstoreid", false)
            .Add("webstoreid", r => r.WebStoreId).Add("store", r => r.StoreId).Add("portal", r => r.Portal).Add("configured", r => r.Configured)
            .Add("host", r => r.HostURL).Add("warehouse", r => r.Warehouse)
            .Add("accessexpiry", r => r.AccessTokenExpiry).Add("refreshexpiry", r => r.RefreshTokenExpiry)
            .TieBreak(r => r.WebStoreId);
        vm.Sort = sorts.Resolve(sort, dir);
        (vm.Items, vm.Pager) = await sorts.Apply(query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        foreach (var r in vm.Items) r.HostURL = r.HostURL?.Trim();   // nchar pads with spaces
        return View(vm);
    }

    /// <summary>Deletes the web store's config row only; the web store itself stays.</summary>
    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var c = await (from x in db.CompanyWebStoreConfigs
                       join w in db.CompanyWebStores on x.WebStoreId equals w.WebStoreId
                       where w.CompanyId == cid && x.WebStoreId == id
                       select x).FirstOrDefaultAsync();
        if (c == null) Flash("This web store has no configuration.", true);
        else { db.CompanyWebStoreConfigs.Remove(c); await db.SaveChangesAsync(); Flash($"Configuration of web store '{id}' deleted."); }
        return RedirectToAction(nameof(Index));
    }

    /// <summary>The current company's web store, or null (another company's web store is a 404; so is an OFFLINE one, which has nothing to connect to).</summary>
    private async Task<CompanyWebStore?> WebStoreAsync(WebStoreConfigEditViewModel vm, string? id)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        if (string.IsNullOrEmpty(id)) return null;
        var w = await db.CompanyWebStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == vm.Company.CompanyId && x.WebStoreId == id && x.Portal != WebStorePortals.Offline);
        if (w != null) vm.WebStore = w;
        return w;
    }

    private static void ShowStored(WebStoreConfigEditViewModel vm, CompanyWebStoreConfig? c)
    {
        vm.Exists = c != null;
        vm.HasAccessToken = !string.IsNullOrEmpty(c?.AccessToken);
        vm.HasRefreshToken = !string.IsNullOrEmpty(c?.RefreshToken);
    }

    [HttpGet("Edit/{id}")]
    public async Task<IActionResult> Edit(string id)
    {
        var vm = new WebStoreConfigEditViewModel();
        if (await WebStoreAsync(vm, id) == null) return NotFound();
        var c = await db.CompanyWebStoreConfigs.AsNoTracking().FirstOrDefaultAsync(x => x.WebStoreId == id);
        ShowStored(vm, c);
        if (c != null)
            vm.Input = new WebStoreConfigEditViewModel.InputModel
            {
                HostURL = c.HostURL?.Trim(), Warehouse = c.Warehouse, APIInfo = c.APIInfo,
                AccessTokenExpiry = c.AccessTokenExpiry.Year > 1900 ? c.AccessTokenExpiry : null,
                RefreshTokenExpiry = c.RefreshTokenExpiry.Year > 1900 ? c.RefreshTokenExpiry : null
            };
        vm.Pairs = (c?.GetPairs() ?? new (string?, string?)[WebStoreConfigEditViewModel.PairCount])
            .Select(p => new WebStoreConfigEditViewModel.Pair { Field = p.Field, Value = p.Value }).ToList();
        return View(vm);
    }

    [HttpPost("Edit/{id}")]
    public async Task<IActionResult> Edit(string id, WebStoreConfigEditViewModel vm)
    {
        if (await WebStoreAsync(vm, id) == null) return NotFound();
        var c = await db.CompanyWebStoreConfigs.FirstOrDefaultAsync(x => x.WebStoreId == id);
        var input = vm.Input;
        static string T(string? s) => s?.Trim() ?? "";

        // Always ten rows, in place: Field01..Field10 keep their positions (a blank row stays blank).
        while (vm.Pairs.Count < WebStoreConfigEditViewModel.PairCount) vm.Pairs.Add(new());
        vm.Pairs = vm.Pairs.Take(WebStoreConfigEditViewModel.PairCount).ToList();
        for (var i = 0; i < vm.Pairs.Count; i++)
        {
            var p = vm.Pairs[i];
            if (T(p.Field).Length == 0 && T(p.Value).Length > 0) ModelState.AddModelError($"Pairs[{i}].Field", $"Row {i + 1}: give the field a name, or clear its value.");
        }
        var names = vm.Pairs.Select(p => T(p.Field)).Where(f => f.Length > 0).GroupBy(f => f, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (names.Count > 0) ModelState.AddModelError("", $"Each custom field name may be used once ({string.Join(", ", names)} repeats).");

        if (!ModelState.IsValid) { ShowStored(vm, c); return View(vm); }

        if (c == null) { c = new CompanyWebStoreConfig { WebStoreId = id }; db.CompanyWebStoreConfigs.Add(c); }
        c.HostURL = T(input.HostURL); c.Warehouse = T(input.Warehouse); c.APIInfo = T(input.APIInfo);
        // A blank token box keeps the stored token; the tick box removes it.
        if (input.ClearAccessToken) c.AccessToken = ""; else if (T(input.AccessToken).Length > 0) c.AccessToken = T(input.AccessToken);
        if (input.ClearRefreshToken) c.RefreshToken = ""; else if (T(input.RefreshToken).Length > 0) c.RefreshToken = T(input.RefreshToken);
        c.AccessTokenExpiry = input.AccessTokenExpiry ?? None;
        c.RefreshTokenExpiry = input.RefreshTokenExpiry ?? None;
        c.SetPairs(vm.Pairs.Select(p => (T(p.Field), T(p.Value))).ToList());
        await db.SaveChangesAsync();
        Flash($"Configuration of web store '{id}' saved.");
        return RedirectToAction(nameof(Index));
    }
}
