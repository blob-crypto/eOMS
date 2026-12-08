using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;

namespace OMS.Web.Services.Import;

/// <summary>Small checks shared by the importers.</summary>
public static class Lookups
{
    public static Task<List<CountryInfo>> CountriesAsync(AppDbContext db) => db.Countries.AsNoTracking().ToListAsync();

    /// <summary>A country by name or 2-letter code (any case); adds an error when it is not in the list (or missing while required).</summary>
    public static CountryInfo? Country(List<string> errs, List<CountryInfo> countries, string value, bool required, string label = "Country")
    {
        var v = value.Trim();
        if (v.Length == 0) { if (required) errs.Add($"{label} is missing."); return null; }
        var hit = countries.FirstOrDefault(c => c.CountryCode.Equals(v, StringComparison.OrdinalIgnoreCase))
                  ?? countries.FirstOrDefault(c => c.Country.Equals(v, StringComparison.OrdinalIgnoreCase));
        if (hit == null) errs.Add($"{label} '{v}' is not in the country list.");
        return hit;
    }

    public static void Require(List<string> errs, ImportRaw r, string key, string label, int max)
    {
        if (r[key].Length == 0) errs.Add($"{label} is missing.");
        else if (r[key].Length > max) errs.Add($"{label} is longer than {max} characters.");
    }

    public static void Optional(List<string> errs, ImportRaw r, string key, string label, int max)
    {
        if (r[key].Length > max) errs.Add($"{label} is longer than {max} characters.");
    }
}
