using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services.Lazada;
using OMS.Web.Services.Marketplace;
using OMS.Web.Services.Shopee;
using OMS.Web.Services.Shopify;

namespace OMS.Web.Services.ItemPull;

/// <summary>What one pull did.</summary>
public sealed class ItemPullResult
{
    public int Found { get; set; }
    public int Added { get; set; }
    public int Updated { get; set; }
    /// <summary>Variations without a seller SKU (they cannot be stored).</summary>
    public int NoSku { get; set; }
    /// <summary>Seller SKUs used by more than one variation, and SKUs too long for the table; neither is stored.</summary>
    public List<string> Repeated { get; } = new();
    public List<string> TooLong { get; } = new();
}

/// <summary>Web Stores → Pull (user request, 2026-12-30): reads every product of a web store from its portal (inactive and sold-out ones
/// included, deleted ones not) and inserts or updates one tblItemPortal row per variation, keyed by CompanyId + WebStoreId + seller SKU.
/// Rows the portal no longer returns are left as they are. Nothing is saved unless the whole catalogue was read.</summary>
public partial class ItemPullService(AppDbContext db, LazadaClient lazada, ShopeeClient shopee, ShopifyClient shopify,
    ZaloraImport zalora, WooCommerceImport woo, TikTokImport tikTok, ImportProgress progress)
{
    private const int SkuLength = 100;
    private const decimal MaxPrice = 99999999.99m;

    public async Task<ItemPullResult> PullAsync(string companyId, string userId, CompanyWebStore webStore)
    {
        var id = webStore.WebStoreId;
        progress.Work("Reading the web store's API settings");
        List<PulledItem> items;
        switch (webStore.Portal)
        {
            case WebStorePortals.Lazada:
                await lazada.OpenAsync(id, userId);
                items = await LazadaAsync();
                break;
            case WebStorePortals.Shopee:
                await shopee.OpenAsync(id, userId);
                items = await ShopeeAsync();
                break;
            case WebStorePortals.Shopify:
                await shopify.OpenAsync(id, userId);
                items = await ShopifyAsync();
                break;
            case WebStorePortals.Zalora:
                await zalora.OpenForTestAsync(id, userId);
                items = await zalora.ProductsAsync();
                break;
            case WebStorePortals.WooCommerce:
                await woo.OpenForTestAsync(id, userId);
                items = await woo.ProductsAsync();
                break;
            case WebStorePortals.TikTok:
                await tikTok.OpenForTestAsync(id, userId);
                items = await tikTok.ProductsAsync();
                break;
            default:
                throw new MarketplaceException($"Items cannot be pulled for the portal '{webStore.Portal}'.");
        }
        return await SaveAsync(companyId, userId, id, items);
    }

    /// <summary>Stores the pulled variations. IsBundle: the SKU is a bundle number of this web store (each web store has its own bill of
    /// materials); IsLinked: it is one, or else an Item No anywhere in the company (tblItemBundle is looked at first). Quantity: the OMS available
    /// quantity (locations starting MRB not counted; for a bundle the whole bundles the stock makes), 0 when not linked. IsSynced is false on new
    /// rows and left alone on existing ones.</summary>
    public async Task<ItemPullResult> SaveAsync(string companyId, string userId, string webStoreId, List<PulledItem> items)
    {
        var result = new ItemPullResult { Found = items.Count };
        result.NoSku = items.Count(i => i.Sku.Trim() == "");
        var rows = new List<PulledItem>();
        foreach (var g in items.Where(i => i.Sku.Trim() != "").GroupBy(i => i.Sku.Trim(), StringComparer.OrdinalIgnoreCase))
        {
            if (g.Count() > 1) result.Repeated.Add(g.Key);
            else if (g.Key.Length > SkuLength) result.TooLong.Add(g.Key);
            else rows.Add(g.First() with { Sku = g.Key });
        }
        if (rows.Count == 0) return result;
        progress.Work($"Saving {rows.Count} item(s)");

        var itemNos = (await db.Items.AsNoTracking().Where(i => i.CompanyId == companyId).Select(i => i.ItemNo).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var available = (await db.RemainingQuantities.AsNoTracking()
                .Where(q => q.CompanyId == companyId && !q.LocationId.StartsWith("MRB"))
                .GroupBy(q => q.ItemNo).Select(g => new { g.Key, Quantity = g.Sum(q => q.Quantity) }).ToListAsync())
            .ToDictionary(x => x.Key, x => x.Quantity, StringComparer.OrdinalIgnoreCase);
        var bundles = await Bundles.LoadAsync(db, companyId);
        var now = DateTime.UtcNow;

        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var r in rows)
        {
            var bundle = bundles.Find(webStoreId, r.Sku);
            var linked = bundle != null || itemNos.Contains(r.Sku);
            var quantity = bundle != null ? bundle.Parts.Min(p => available.GetValueOrDefault(p.ItemNo) / p.Quantity) : available.GetValueOrDefault(r.Sku);
            var isBundle = bundle != null;
            var portalQuantity = (int)Math.Clamp(r.Quantity, 0, int.MaxValue);
            var price = Math.Round(Math.Clamp(r.Price, 0, MaxPrice), 2);
            var (name, itemId, variant, inventory) = (Cut(r.Name, 2000), Cut(r.ItemId, 50), Cut(r.VariantId, 50), Cut(r.InventoryItemId, 50));
            var (status, image, location, user) = (Cut(r.Status, 50), Cut(r.ImageUrl, 2000), Cut(r.LocationId, 50), Cut(userId, 50));

            var updated = await db.Database.ExecuteSqlAsync($"""
                UPDATE dbo.tblItemPortal SET PortalProductName = {name}, PortalItemId = {itemId}, PortalItemVariant = {variant},
                    PortalInventoryItemId = {inventory}, IsBundle = {isBundle}, Quantity = {quantity}, PortalQuantity = {portalQuantity},
                    PortalStatus = {status}, PortalPrice = {price}, ImageURL = {image}, PortalLocationId = {location}, IsLinked = {linked},
                    UpdatedBy = {user}, UpdatedOn = {now}
                WHERE CompanyId = {companyId} AND WebStoreId = {webStoreId} AND ItemNoPortal = {r.Sku}
                """);
            if (updated > 0) { result.Updated++; continue; }
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.tblItemPortal (CompanyId, WebStoreId, ItemNoPortal, PortalProductName, PortalItemId, PortalItemVariant,
                    PortalInventoryItemId, IsBundle, Quantity, PortalQuantity, PortalStatus, PortalPrice, ImageURL, PortalLocationId,
                    IsLinked, IsSynced, UpdatedBy, UpdatedOn)
                VALUES ({companyId}, {webStoreId}, {r.Sku}, {name}, {itemId}, {variant}, {inventory}, {isBundle}, {quantity}, {portalQuantity},
                    {status}, {price}, {image}, {location}, {linked}, 0, {user}, {now})
                """);
            result.Added++;
        }
        await tx.CommitAsync();
        return result;
    }

    private static string Cut(string? s, int max) { s = (s ?? "").Trim(); return s.Length <= max ? s : s[..max]; }
}
