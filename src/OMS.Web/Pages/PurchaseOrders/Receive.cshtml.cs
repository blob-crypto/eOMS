using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.PurchaseOrders;

/// <summary>Receiving a whole purchase order into stock: a bin (and expiry date) per line, in one go.</summary>
public class ReceiveModel(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : PageModel
{
    public Company Company { get; private set; } = null!;
    public PurchaseHeader Order { get; private set; } = null!;
    /// <summary>Active bins of the order's location.</summary>
    public List<string> Bins { get; private set; } = new();
    public HashSet<string> ExpiringItems { get; private set; } = new();
    public List<string> Errors { get; private set; } = new();

    [BindProperty] public List<ReceiptLine> Lines { get; set; } = new();

    private async Task<bool> LoadAsync(string id)
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        var cid = Company.CompanyId;
        var order = await db.PurchaseHeaders.AsNoTracking().Include(h => h.Lines).FirstOrDefaultAsync(h => h.CompanyId == cid && h.DocumentNo == id);
        if (order == null) return false;
        Order = order;
        Bins = await db.LocationBins.AsNoTracking().Where(b => b.LocationId == order.LocationId && b.IsActiveBin).OrderBy(b => b.BinCode).Select(b => b.BinCode).ToListAsync();
        var ids = order.Lines.Select(l => l.ItemId).Distinct().ToList();
        ExpiringItems = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && ids.Contains(i.ItemId) && i.IsExpiry).Select(i => i.ItemId).ToListAsync()).ToHashSet();
        return true;
    }

    private IActionResult NotOpen()
    {
        TempData["Error"] = $"Order {Order.DocumentNo} is {Order.Status}; only OPEN orders can be received.";
        return RedirectToPage("View", new { id = Order.DocumentNo });
    }

    public async Task<IActionResult> OnGetAsync(string id)
    {
        if (!await LoadAsync(id)) return NotFound();
        return Order.Status != "OPEN" ? NotOpen() : Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, string? companyId, long version)
    {
        if (!await LoadAsync(id)) return NotFound();
        if (Order.Status != "OPEN") return NotOpen();
        // The lines on screen must still be the ones stored, and belong to the same company.
        if (companyId != Company.CompanyId || version != Order.UpdatedOn.Ticks)
        {
            TempData["Error"] = "The order or the selected company changed since the page was opened. Nothing was received; try again.";
            return RedirectToPage("View", new { id });
        }
        Errors = await inventory.ReceivePurchaseOrderAsync(Company.CompanyId, cu.User!.Id, id, Lines);
        if (Errors.Count > 0) return Page();
        TempData["Message"] = $"{id} received into stock.";
        return RedirectToPage("View", new { id });
    }
}
