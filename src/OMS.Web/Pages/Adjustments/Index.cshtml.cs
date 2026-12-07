using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Adjustments;

public class IndexModel(AppDbContext db, CurrentUserContext cu, AdjustmentDraftStore drafts, InventoryService inventory) : PageModel
{
    private const int MaxLines = 500;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Company Company { get; private set; } = null!;
    public List<AdjustmentLine> Lines { get; private set; } = new();
    public List<string> Errors { get; private set; } = new();
    public string DataJson { get; private set; } = "{}";
    public bool HasDraft { get; private set; }
    [TempData] public string? Message { get; set; }

    public async Task OnGetAsync()
    {
        await LoadContextAsync();
        Lines = Parse(await drafts.LoadAsync(Company.CompanyId, cu.User!.Id)) ?? new();
        HasDraft = Lines.Count > 0;
        await BuildDataAsync();
    }

    /// <summary>Autosave of the work in progress (called by site.js).</summary>
    public async Task<IActionResult> OnPostSaveAsync(string? payload, string? companyId)
    {
        await LoadContextAsync();
        var lines = Parse(payload);
        if (lines == null || companyId != Company.CompanyId) return BadRequest();
        if (lines.Count == 0) drafts.Delete(Company.CompanyId, cu.User!.Id);
        else await drafts.SaveAsync(Company.CompanyId, cu.User!.Id, JsonSerializer.Serialize(lines, Json));
        return new JsonResult(new { ok = true });
    }

    public async Task<IActionResult> OnPostDiscardAsync()
    {
        await LoadContextAsync();
        drafts.Delete(Company.CompanyId, cu.User!.Id);
        Message = "Draft discarded.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostPostAsync(string? payload, string? companyId)
    {
        await LoadContextAsync();
        var cid = Company.CompanyId;
        Lines = Parse(payload) ?? new();
        // The page was filled for one company; never post it into another (company switched in a second tab).
        if (companyId != cid) { Errors.Add("The selected company changed. Reload the page before posting."); Lines = new(); }
        else
        {
            var (documentNo, errors) = await inventory.PostAdjustmentAsync(cid, cu.User!.Id, Lines);
            if (documentNo != null)
            {
                drafts.Delete(cid, cu.User!.Id);
                Message = $"Adjustment {documentNo} posted ({Lines.Count} line{(Lines.Count == 1 ? "" : "s")}).";
                return RedirectToPage();
            }
            Errors = errors;
            if (Lines.Count > 0) await drafts.SaveAsync(cid, cu.User!.Id, JsonSerializer.Serialize(Lines, Json));
        }
        HasDraft = Lines.Count > 0;
        await BuildDataAsync();
        return Page();
    }

    private async Task LoadContextAsync()
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
    }

    private static List<AdjustmentLine>? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 500_000) return null;
        try
        {
            var list = JsonSerializer.Deserialize<List<AdjustmentLine>>(json, Json);
            return list == null || list.Count > MaxLines || list.Any(l => l == null) ? null : list;
        }
        catch (JsonException) { return null; }
    }

    private async Task BuildDataAsync()
    {
        var cid = Company.CompanyId;
        var items = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid).OrderBy(i => i.ItemId)
            .Select(i => new { id = i.ItemId, name = i.Name, uom = i.UOM, expiry = i.IsExpiry }).ToListAsync();
        var stock = (await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.Quantity > 0)
                .OrderBy(r => r.LocationId).ThenBy(r => r.BinCode).ThenBy(r => r.LotNo).ToListAsync())
            .Select(r => new { itemId = r.ItemId, locationId = r.LocationId, binCode = r.BinCode, lotNo = r.LotNo, quantity = r.Quantity,
                expiry = r.ExpirationDate.Year > 1900 ? r.ExpirationDate.ToString("yyyy-MM-dd") : "", customerLotRef = r.CustomerLotRef });
        var granted = inventory.GrantedLocationIds(cid);
        var bins = await db.LocationBins.AsNoTracking().Where(b => b.IsActiveBin && granted.Contains(b.LocationId))
            .OrderBy(b => b.LocationId).ThenBy(b => b.BinCode).Select(b => new { locationId = b.LocationId, binCode = b.BinCode }).ToListAsync();
        // The default encoder escapes < and >, so the JSON cannot break out of its script element.
        DataJson = JsonSerializer.Serialize(new { items, stock, bins, lines = Lines }, Json);
    }
}
