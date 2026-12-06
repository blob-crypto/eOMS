using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services;

/// <summary>Per-request view of who the user is, which companies/modules they have and which company is selected.
/// Always loaded from the database so changes by an admin apply immediately.</summary>
public class CurrentUserContext(AppDbContext db, IHttpContextAccessor accessor)
{
    /// <summary>Cookie remembering the selected company; always re-validated against the user's accessible companies.</summary>
    private const string CompanyCookie = "oms_company";
    private bool _loaded;
    public ApplicationUser? User { get; private set; }
    public List<Company> Companies { get; private set; } = new();
    public HashSet<string> ModuleKeys { get; private set; } = new();
    public HashSet<string> AdminCompanyIds { get; private set; } = new();
    public Company? CurrentCompany { get; private set; }

    public bool IsAuthenticated => User != null;
    public bool IsSuperAdmin => User?.IsSuperAdmin == true;
    public bool CanManageUsers => IsSuperAdmin || AdminCompanyIds.Count > 0;
    public bool HasModule(string key) => IsSuperAdmin || ModuleKeys.Contains(key);

    public async Task<CurrentUserContext> LoadAsync()
    {
        if (_loaded) return this;
        _loaded = true;
        var principal = accessor.HttpContext?.User;
        var id = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (id == null) return this;

        User = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (User == null || !User.IsActive) { User = null; return this; }

        var links = await db.UserCompanies.AsNoTracking()
            .Where(x => x.UserId == id && x.Company.IsActive)
            .Include(x => x.Company).ToListAsync();

        Companies = User.IsSuperAdmin
            ? await db.Companies.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync()
            : links.Select(l => l.Company).OrderBy(c => c.Name).ToList();
        AdminCompanyIds = links.Where(l => l.IsCompanyAdmin).Select(l => l.CompanyId).ToHashSet();
        ModuleKeys = User.RoleId == null ? new HashSet<string>()
            : (await db.RoleModules.AsNoTracking().Where(rm => rm.RoleId == User.RoleId)
                .Select(rm => rm.Module.ModuleGroup).Distinct().ToListAsync()).ToHashSet();

        var chosen = accessor.HttpContext?.Request.Cookies[CompanyCookie];
        CurrentCompany = Companies.FirstOrDefault(c => c.CompanyId == chosen) ?? Companies.FirstOrDefault();
        return this;
    }

    public async Task<bool> SwitchCompanyAsync(string companyId)
    {
        await LoadAsync();
        if (User == null || Companies.All(c => c.CompanyId != companyId)) return false;
        accessor.HttpContext?.Response.Cookies.Append(CompanyCookie, companyId, new CookieOptions
        {
            HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, IsEssential = true, Expires = DateTimeOffset.UtcNow.AddDays(90)
        });
        CurrentCompany = Companies.First(c => c.CompanyId == companyId);
        return true;
    }
}
