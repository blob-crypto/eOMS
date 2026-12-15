using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

/// <summary>Company brands (tblBrand): the list Items/Edit offers under Brand.</summary>
[Route("Brands"), Authorize(Policy = "Brands")]
public class BrandsController(AppDbContext db, CurrentUserContext cu) : OmsController
{
    [HttpGet(""), HttpGet("Index", Order = 1)]
    public async Task<IActionResult> Index(string? q, string? sort, string? dir, int pageNo = 1, int pageSize = Paging.DefaultSize)
    {
        await cu.LoadAsync();
        var vm = new BrandIndexViewModel { Company = cu.CurrentCompany!, Q = q };
        (vm.Message, vm.IsError) = TakeFlash();
        var cid = vm.Company.CompanyId;
        var query = db.Brands.AsNoTracking().Where(b => b.CompanyId == cid);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(b => b.Brand.Contains(q));
        var sorts = new SortMap<BrandInfo>("brand", false)
            .Add("brand", b => b.Brand)
            .Add("items", b => db.Items.Count(i => i.CompanyId == cid && i.Brand == b.Brand))
            .TieBreak(b => b.Brand);
        vm.Sort = sorts.Resolve(sort, dir);
        var (rows, pager) = await sorts.Apply(query, vm.Sort).ToPagedAsync(pageNo, pageSize);
        vm.Pager = pager;
        var names = rows.Select(r => r.Brand).ToList();
        var counts = await db.Items.AsNoTracking().Where(i => i.CompanyId == cid && names.Contains(i.Brand!))
            .GroupBy(i => i.Brand!).Select(g => new { Brand = g.Key, N = g.Count() }).ToListAsync();
        vm.Items = rows.Select(r => new BrandIndexViewModel.Row(r.Brand, counts.FirstOrDefault(c => c.Brand.Equals(r.Brand, StringComparison.OrdinalIgnoreCase))?.N ?? 0)).ToList();
        return View(vm);
    }

    [HttpPost("Delete")]
    public async Task<IActionResult> Delete(string id)
    {
        await cu.LoadAsync();
        var cid = cu.CurrentCompany!.CompanyId;
        var b = await db.Brands.FirstOrDefaultAsync(x => x.CompanyId == cid && x.Brand == id);
        if (b == null) Flash("Brand not found.", true);
        else if (await db.Items.AnyAsync(i => i.CompanyId == cid && i.Brand == b.Brand)) Flash($"Brand '{b.Brand}' is used by items and cannot be deleted.", true);
        else { db.Brands.Remove(b); await db.SaveChangesAsync(); Flash($"Brand '{b.Brand}' deleted."); }
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("Edit/{id?}")]
    public async Task<IActionResult> Edit(string? id)
    {
        await cu.LoadAsync();
        var vm = new BrandEditViewModel { Company = cu.CurrentCompany! };
        if (string.IsNullOrEmpty(id)) { vm.Creating = true; return View(vm); }
        var cid = vm.Company.CompanyId;
        var b = await db.Brands.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == cid && x.Brand == id);
        if (b == null) return NotFound();
        vm.Input.Brand = b.Brand; vm.OriginalBrand = b.Brand;
        vm.ItemCount = await db.Items.CountAsync(i => i.CompanyId == cid && i.Brand == b.Brand);
        return View(vm);
    }

    [HttpPost("Edit/{id?}")]
    public async Task<IActionResult> Edit(BrandEditViewModel vm)
    {
        await cu.LoadAsync();
        vm.Company = cu.CurrentCompany!;
        var cid = vm.Company.CompanyId;
        var name = (vm.Input.Brand ?? "").Trim();
        ModelState.Remove("Input.Brand");
        if (name.Length == 0) ModelState.AddModelError("Input.Brand", "Brand is required.");
        else if (name.Length > 50) ModelState.AddModelError("Input.Brand", "Brand can be at most 50 characters.");

        BrandInfo? existing = null;
        if (!vm.Creating)
        {
            existing = await db.Brands.FirstOrDefaultAsync(x => x.CompanyId == cid && x.Brand == vm.OriginalBrand);
            if (existing == null) return NotFound();
            vm.ItemCount = await db.Items.CountAsync(i => i.CompanyId == cid && i.Brand == existing.Brand);
        }
        // The comparison is case-insensitive (database collation); the brand being renamed does not clash with itself.
        if (name.Length > 0 && await db.Brands.AnyAsync(x => x.CompanyId == cid && x.Brand == name && (vm.Creating || x.Brand != vm.OriginalBrand)))
            ModelState.AddModelError("Input.Brand", "This brand already exists.");
        if (!ModelState.IsValid) { vm.Input.Brand = name; return View(vm); }

        if (vm.Creating)
        {
            db.Brands.Add(new BrandInfo { CompanyId = cid, Brand = name });
            await db.SaveChangesAsync();
        }
        else if (!string.Equals(existing!.Brand, name, StringComparison.Ordinal))
        {
            // Renaming changes the key, so the brand row and the items that carry it are updated together.
            var old = existing.Brand;
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Items.Where(i => i.CompanyId == cid && i.Brand == old).ExecuteUpdateAsync(s => s
                .SetProperty(i => i.Brand, name).SetProperty(i => i.UpdatedOn, DateTime.UtcNow).SetProperty(i => i.UpdatedBy, cu.User!.Id));
            await db.Brands.Where(x => x.CompanyId == cid && x.Brand == old).ExecuteUpdateAsync(s => s.SetProperty(x => x.Brand, name));
            await tx.CommitAsync();
        }
        return RedirectToAction(nameof(Index));
    }
}
