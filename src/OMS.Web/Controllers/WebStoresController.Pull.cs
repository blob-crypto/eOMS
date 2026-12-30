using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Models;
using OMS.Web.Services.ItemPull;
using OMS.Web.Services.Lazada;
using OMS.Web.Services.Marketplace;
using OMS.Web.Services.Shopee;
using OMS.Web.Services.Shopify;

namespace OMS.Web.Controllers;

/// <summary>The Pull button of a web store row: its portal's products into tblItemPortal (<see cref="ItemPullService"/>).</summary>
public partial class WebStoresController
{
    private const int MaxListed = 20;

    [HttpPost("Pull")]
    public async Task<IActionResult> Pull(string? id, string? companyId, Guid? progressId, [FromServices] ItemPullService pull,
        [FromServices] ImportProgress progress, [FromServices] ILogger<WebStoresController> log)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        // The grid's filters, sort and page travel on the form's address.
        var back = LocalRedirect("/WebStores" + Request.QueryString);
        if (companyId != cid) { Flash("The selected company changed. Press Pull again.", true); return back; }
        var w = await db.CompanyWebStores.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == cid && x.WebStoreId == id);
        if (w == null || w.Portal == WebStorePortals.Offline || string.IsNullOrEmpty(w.Portal)) { Flash("Web store not found, or it has no portal to pull from.", true); return back; }

        if (progressId is Guid run) progress.Start(cu.User!.Id, run);   // the page's "Processing" prompt reads it while this request runs
        try
        {
            var r = await pull.PullAsync(cid, cu.User!.Id, w);
            var parts = new List<string> { $"{w.WebStoreId}: {r.Found} item(s) pulled, {r.Added} added and {r.Updated} updated" };
            if (r.NoSku > 0) parts.Add($"{r.NoSku} not saved for having no seller SKU");
            if (r.Repeated.Count > 0) parts.Add($"not saved because the seller SKU is used more than once: {Listed(r.Repeated)}");
            if (r.TooLong.Count > 0) parts.Add($"not saved because the seller SKU is over 100 characters: {Listed(r.TooLong)}");
            Flash(string.Join("; ", parts) + ".", r.Found > 0 && r.Added + r.Updated == 0);
        }
        catch (Exception ex) when (ex is LazadaException or ShopeeException or ShopifyException or MarketplaceException)
        {
            Flash($"{w.WebStoreId}: {ex.Message} Nothing was saved.", true);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Item pull of {WebStore} failed", w.WebStoreId);
            Flash($"{w.WebStoreId}: the pull failed unexpectedly. Nothing was saved.", true);
        }
        return back;
    }

    private static string Listed(List<string> values) => string.Join(", ", values.Take(MaxListed)) + (values.Count > MaxListed ? $" and {values.Count - MaxListed} more" : "");

    /// <summary>What the running pull is doing (own pulls only), for the "Processing" prompt.</summary>
    [HttpGet("PullProgress")]
    public async Task<IActionResult> Progress(Guid id, [FromServices] ImportProgressStore store)
    {
        await cu.LoadAsync();
        Response.Headers.CacheControl = "no-store";
        return Json(store.Read(cu.User!.Id, id).Select(s => new { api = s.Api, text = s.Text }));
    }
}
