using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Inventory transfers: same draft handling as adjustments (draft kind "transfer"), posted all-or-nothing.</summary>
[Route("Transfers"), Authorize(Policy = "Transfers")]
public class TransfersController(AppDbContext db, CurrentUserContext cu, DraftStore drafts, InventoryService inventory) : OmsController
{
    // Excel import: posts one document from a file (shared flow in Services/Import); the draft on this screen is left alone.
    private Services.Import.TransferImporter Importer => new(inventory);
    private const string Back = "/Transfers", BackLabel = "Back to inventory transfer";
    [HttpGet("Import")] public Task<IActionResult> Import() => Imports.PageAsync(this, Importer, Back, BackLabel);
    [HttpGet("Import/Template")] public IActionResult Template() => Imports.Template(this, Importer);
    [HttpPost("Import/Preview")] public Task<IActionResult> Preview(IFormFile? file) => Imports.PreviewAsync(this, Importer, file, Back, BackLabel);
    [HttpPost("Import/Accept")] public Task<IActionResult> Accept(string? payload) => Imports.AcceptAsync(this, Importer, payload, Back, BackLabel);

    private const int MaxLines = 500;
    private const string Kind = "transfer";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index()
    {
        var vm = await NewAsync();
        vm.Message = TakeFlash().Message;
        vm.Lines = Parse(await drafts.LoadAsync(vm.Company.CompanyId, cu.User!.Id, Kind)) ?? new();
        vm.HasDraft = vm.Lines.Count > 0;
        await BuildDataAsync(vm);
        return View(vm);
    }

    /// <summary>Autosave of the work in progress (called by site.js).</summary>
    [HttpPost("Save")]
    public async Task<IActionResult> Save(string? payload, string? companyId)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var lines = Parse(payload);
        if (lines == null || companyId != cid) return BadRequest();
        if (lines.Count == 0) drafts.Delete(cid, cu.User!.Id, Kind);
        else await drafts.SaveAsync(cid, cu.User!.Id, JsonSerializer.Serialize(lines, JsonOptions), Kind);
        return Json(new { ok = true });
    }

    [HttpPost("Discard")]
    public async Task<IActionResult> Discard()
    {
        await cu.LoadAsync();
        drafts.Delete(cu.CurrentCompany!.CompanyId, cu.User!.Id, Kind);
        Flash("Draft discarded.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("Post")]
    public async Task<IActionResult> Post(string? payload, string? companyId)
    {
        var vm = await NewAsync();
        var cid = vm.Company.CompanyId;
        vm.Lines = Parse(payload) ?? new();
        // The page was filled for one company; never post it into another (company switched in a second tab).
        if (companyId != cid) { vm.Errors.Add("The selected company changed. Reload the page before posting."); vm.Lines = new(); }
        else
        {
            var (documentNo, errors) = await inventory.PostTransferAsync(cid, cu.User!.Id, vm.Lines);
            if (documentNo != null)
            {
                drafts.Delete(cid, cu.User!.Id, Kind);
                Flash($"Transfer {documentNo} posted ({vm.Lines.Count} line{(vm.Lines.Count == 1 ? "" : "s")}).");
                return RedirectToAction(nameof(Index));
            }
            vm.Errors = errors;
            if (vm.Lines.Count > 0) await drafts.SaveAsync(cid, cu.User!.Id, JsonSerializer.Serialize(vm.Lines, JsonOptions), Kind);
        }
        vm.HasDraft = vm.Lines.Count > 0;
        await BuildDataAsync(vm);
        return View(nameof(Index), vm);
    }

    private async Task<TransferViewModel> NewAsync()
    {
        await cu.LoadAsync();
        return new TransferViewModel { Company = cu.CurrentCompany! };
    }

    private static List<TransferLine>? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 500_000) return null;
        try
        {
            var list = JsonSerializer.Deserialize<List<TransferLine>>(json, JsonOptions);
            return list == null || list.Count > MaxLines || list.Any(l => l == null) ? null : list;
        }
        catch (JsonException) { return null; }
    }

    private async Task BuildDataAsync(TransferViewModel vm)
    {
        var cid = vm.Company.CompanyId;
        var items = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid).OrderBy(i => i.ItemNo)
            .Select(i => new { i.ItemNo, i.Description, i.UOM, i.IsExpiry }).ToListAsync())
            .Select(i => new { id = i.ItemNo, name = i.Description, uom = i.UOM, expiry = i.IsExpiry }).ToList();
        var stock = (await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.Quantity > 0)
                .OrderBy(r => r.LocationId).ThenBy(r => r.BinCode).ThenBy(r => r.LotNo).ThenBy(r => r.CustomerLotRef).ToListAsync())
            .Select(r => new { itemNo = r.ItemNo, locationId = r.LocationId, binCode = r.BinCode, lotNo = r.LotNo, quantity = r.Quantity,
                expiry = r.ExpirationDate.Year > 1900 ? r.ExpirationDate.ToString("yyyy-MM-dd") : "", customerLotRef = r.CustomerLotRef });
        // Destinations: the distinct locations of the company's stores (tblLocationStore joined to tblCompanyStore) and all their bins.
        var granted = inventory.GrantedLocationIds(cid);
        var locations = await granted.Distinct().OrderBy(id => id).ToListAsync();
        var bins = await db.LocationBins.AsNoTracking().Where(b => granted.Contains(b.LocationId))
            .OrderBy(b => b.LocationId).ThenBy(b => b.BinCode).Select(b => new { locationId = b.LocationId, binCode = b.BinCode }).ToListAsync();
        // The default encoder escapes < and >, so the JSON cannot break out of its script element.
        vm.DataJson = JsonSerializer.Serialize(new { items, stock, locations, bins, lines = vm.Lines }, JsonOptions);
    }
}
