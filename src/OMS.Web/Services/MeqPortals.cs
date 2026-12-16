using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>The choices of an MEQ Portal dropdown (items and item bundles): the portals used by web stores, never OFFLINE.</summary>
public static class MeqPortals
{
    public static Task<List<string>> ListAsync(AppDbContext db) =>
        db.CompanyWebStores.Where(w => w.Portal != null && w.Portal != "" && w.Portal != WebStorePortals.Offline)
            .Select(w => w.Portal!).Distinct().OrderBy(p => p).ToListAsync();

    /// <summary>The value to save: empty, an offered portal (its stored spelling), or the one already saved; null if not allowed.</summary>
    public static string? Accept(string? posted, List<string> offered, string saved) =>
        string.IsNullOrWhiteSpace(posted) ? ""
        : offered.FirstOrDefault(p => p.Equals(posted.Trim(), StringComparison.OrdinalIgnoreCase))
          ?? (saved.Equals(posted.Trim(), StringComparison.OrdinalIgnoreCase) ? saved : null);
}