using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.Transfers;

public class IndexModel(AppDbContext db, CurrentUserContext cu, DraftStore drafts, InventoryService inventory) : PageModel
{
    private const int MaxLines = 500;
    private const string Kind = "transfer";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Company Company { get; private set; } = null!;
    public List<TransferLine> Lines { get; private set; } = new();
    public List<string> Errors { get; private set; } = new();
    public string DataJson { get; private set; } = "{}";
    public bool HasDraft { get; private set; }
    [TempData] public string? Message { get; set; }

    public async Task OnGetAsync()
    {
        await LoadContextAsync();
        Lines = Parse(await drafts.LoadAsync(Company.CompanyId, cu.User!.Id, Kind)) ?? new();
        HasDraft = Lines.Count > 0;
        await BuildDataAsync();
    }

    /// <summary>Autosave of the work in progress (called by site.js).</summary>
    public async Task<IActionResult> OnPostSaveAsync(string? payload, string? companyId)
    {
        await LoadContextAsync();
        var lines = Parse(payload);
        if (lines == null || companyId != Company.CompanyId) return BadRequest();
        if (lines.Count == 0) drafts.Delete(Company.CompanyId, cu.User!.Id, Kind);
        else await drafts.SaveAsync(Company.CompanyId, cu.User!.Id, JsonSerializer.Serialize(lines, Json), Kind);
        return new JsonResult(new { ok = true });
    }

    public async Task<IActionResult> OnPostDiscardAsync()
    {
        await LoadContextAsync();
        drafts.Delete(Company.CompanyId, cu.User!.Id, Kind);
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
            var (documentNo, errors) = await inventory.PostTransferAsync(cid, cu.User!.Id, Lines);
            if (documentNo != null)
            {
                drafts.Delete(cid, cu.User!.Id, Kind);
                Message = $"Transfer {documentNo} posted ({Lines.Count} line{(Lines.Count == 1 ? "" : "s")}).";
                return RedirectToPage();
            }
            Errors = errors;
            if (Lines.Count > 0) await drafts.SaveAsync(cid, cu.User!.Id, JsonSerializer.Serialize(Lines, Json), Kind);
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

    private static List<TransferLine>? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 500_000) return null;
        try
        {
            var list = JsonSerializer.Deserialize<List<TransferLine>>(json, Json);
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
        // Destinations: every bin of the granted locations, plus those of locations already holding stock (moves within them).
        var granted = await inventory.GrantedLocationIds(cid).ToListAsync();
        var stocked = await db.RemainingQuantities.Where(r => r.CompanyId == cid && r.Quantity > 0).Select(r => r.LocationId).Distinct().ToListAsync();
        var bins = (await db.LocationBins.AsNoTracking().Where(b => granted.Contains(b.LocationId) || stocked.Contains(b.LocationId))
                .OrderBy(b => b.LocationId).ThenBy(b => b.BinCode).ToListAsync())
            .Select(b => new { locationId = b.LocationId, binCode = b.BinCode, granted = granted.Contains(b.LocationId, StringComparer.OrdinalIgnoreCase) });
        // The default encoder escapes < and >, so the JSON cannot break out of its script element.
        DataJson = JsonSerializer.Serialize(new { items, stock, bins, lines = Lines }, Json);
    }
}
