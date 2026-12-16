using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>The marketplace configuration (tblConfig*) of one web store of the current company, opened from the Web Stores grid.</summary>
[Route("WebStores/Config"), Authorize(Policy = "WebStores"), Authorize(Policy = "WebStoreConfig")]   // both: the grid and the separate credentials right
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]   // the page shows keys, secrets and tokens
public class WebStoreConfigController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    [HttpGet("{id}")]
    public async Task<IActionResult> Edit(string id)
    {
        var (w, portal) = await FindAsync(id);
        if (w == null || portal == null) return NotFound();
        var vm = await ViewAsync(w, portal);
        (vm.Message, vm.IsError) = TakeFlash();
        return View(vm);
    }

    [HttpPost("{id}")]
    public async Task<IActionResult> Edit(string id, Dictionary<string, string?> values)
    {
        var (w, portal) = await FindAsync(id);
        if (w == null || portal == null) return NotFound();
        var posted = values.ToDictionary(v => v.Key, v => v.Value ?? "");
        var (changes, errors) = PortalConfig.Parse(portal, posted);
        if (errors.Count > 0)
        {
            var vm = await ViewAsync(w, portal);
            (vm.Message, vm.IsError) = (string.Join(" ", errors) + " Nothing was saved.", true);
            return View(vm);
        }
        await PortalConfig.SaveAsync(db, portal, w.WebStoreId, changes);
        Flash($"Configuration of '{w.WebStoreId}' saved.");
        return ReturnUrl is { } back ? LocalRedirect(back) : RedirectToAction("Index", "WebStores");
    }

    private async Task<(CompanyWebStore?, PortalConfig.Portal?)> FindAsync(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var w = await db.CompanyWebStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == cid && x.WebStoreId == id);
        return (w, PortalConfig.For(w?.Portal));
    }

    private async Task<WebStoreConfigViewModel> ViewAsync(CompanyWebStore w, PortalConfig.Portal portal)
    {
        var row = await PortalConfig.ReadAsync(db, portal, w.WebStoreId);
        return new WebStoreConfigViewModel
        {
            Company = cu.CurrentCompany!, WebStoreId = w.WebStoreId, Portal = portal,
            Exists = row != null, Values = row ?? []
        };
    }
}
