using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;

namespace OMS.Web.Services;

/// <summary>Sales order LocalExport: "Local" when the customer address country has the same code as tblCompanyMaster.CountryCode,
/// "Export" when it differs. tblCompanyMaster is the user's own one-row table (not in the EF model). The address stores a country
/// name, which is looked up in tblCountry by name or code; when either code cannot be found the value is left empty.</summary>
public sealed class LocalExport
{
    public const string Local = "Local", Export = "Export";

    private readonly string masterCode;
    private readonly Dictionary<string, string> codes;   // country name or code → code

    private LocalExport(string masterCode, Dictionary<string, string> codes) { this.masterCode = masterCode; this.codes = codes; }

    public static async Task<LocalExport> LoadAsync(AppDbContext db)
    {
        var master = await db.Database.SqlQuery<string>($"SELECT TOP (1) CountryCode AS [Value] FROM dbo.tblCompanyMaster WHERE CountryCode <> N''")
            .FirstOrDefaultAsync() ?? "";
        var countries = await db.Countries.AsNoTracking().Select(c => new { c.Country, c.CountryCode }).ToListAsync();
        var codes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in countries) { codes.TryAdd(c.Country, c.CountryCode); codes.TryAdd(c.CountryCode, c.CountryCode); }
        return new LocalExport(master.Trim(), codes);
    }

    /// <summary>"Local", "Export", or "" when the country (or the company master's code) is unknown.</summary>
    public string For(string? country)
    {
        if (masterCode.Length == 0 || string.IsNullOrWhiteSpace(country) || !codes.TryGetValue(country.Trim(), out var code)) return "";
        return string.Equals(code, masterCode, StringComparison.OrdinalIgnoreCase) ? Local : Export;
    }
}
