using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Item Reclass: change the expiration date of a lot of an item that can expire; earlier transactions of the lot take the new date too.</summary>
[Route("ItemReclass"), Authorize(Policy = "ItemReclass")]
public class ItemReclassController(AppDbContext db, CurrentUserContext cu, InventoryService inventory) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? item)
    {
        await cu.LoadAsync();
        var vm = new ItemReclassViewModel { Company = cu.CurrentCompany! };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        vm.ItemOptions = (await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && i.IsExpiry
                    && (db.RemainingQuantities.Any(r => r.CompanyId == cid && r.ItemNo == i.ItemNo) || db.ReservedQuantities.Any(r => r.CompanyId == cid && r.ItemNo == i.ItemNo)))
                .OrderBy(i => i.ItemNo).Select(i => new { i.ItemNo, i.Description }).ToListAsync())
            .Select(i => new ItemReclassViewModel.ItemOption(i.ItemNo, ItemText.Snapshot(i.Description))).ToList();
        vm.Item = vm.ItemOptions.FirstOrDefault(i => i.ItemNo.Equals(item?.Trim(), StringComparison.OrdinalIgnoreCase))?.ItemNo;
        if (vm.Item == null) return View(vm);

        var stock = await db.RemainingQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.ItemNo == vm.Item).ToListAsync();
        var reserved = await db.ReservedQuantities.AsNoTracking().Where(r => r.CompanyId == cid && r.ItemNo == vm.Item).ToListAsync();
        var rows = stock.Select(r => (r.LotNo, r.LocationId, r.BinCode, r.CustomerLotRef, r.ExpirationDate, Available: r.Quantity, Reserved: 0))
            .Concat(reserved.Select(r => (r.LotNo, r.LocationId, r.BinCode, r.CustomerLotRef, r.ExpirationDate, Available: 0, Reserved: r.Quantity)));
        vm.Lots = rows.GroupBy(r => r.LotNo).OrderBy(g => g.Key)
            .Select(g => new ItemReclassViewModel.Lot(g.Key,
                g.Select(r => $"{r.LocationId} / {r.BinCode}").Distinct().Order().ToList(),
                g.Select(r => r.CustomerLotRef).Where(x => !string.IsNullOrEmpty(x)).Distinct().Order().ToList()!,
                g.Sum(r => r.Available), g.Sum(r => r.Reserved),
                g.Select(r => r.ExpirationDate.Date).Distinct().Order().ToList()))
            .ToList();
        return View(vm);
    }

    [HttpPost("Change")]
    public async Task<IActionResult> Change(string? item, string? lot, DateTime? expiry, string? companyId)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        if (companyId != cid) { Flash("The selected company changed. Choose the item again.", true); return RedirectToAction(nameof(Index)); }
        if (string.IsNullOrEmpty(item) || string.IsNullOrEmpty(lot) || expiry == null)
        {
            Flash("Enter the new expiration date.", true);
            return RedirectToAction(nameof(Index), new { item });
        }
        var (documentNo, error) = await inventory.ReclassExpiryAsync(cid, cu.User!.Id, item, lot, expiry.Value);
        if (error != null) Flash(error, true);
        else Flash($"{documentNo} posted: lot {lot} of {item} now expires on {expiry.Value:yyyy-MM-dd}.");
        return RedirectToAction(nameof(Index), new { item });
    }
}
