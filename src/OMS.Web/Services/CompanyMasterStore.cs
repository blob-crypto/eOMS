using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;

namespace OMS.Web.Services;

/// <summary>The one row of tblCompanyMaster: the master company that runs the app (not one of the tenant companies).</summary>
public sealed class CompanyMaster
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address1 { get; set; } = "";
    public string Address2 { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string Country { get; set; } = "";
    public string CountryCode { get; set; } = "";
    public string CurrencyCode { get; set; } = "";
    public string UpdatedBy { get; set; } = "";
    public DateTime UpdatedOn { get; set; }
    public string FullAddress { get; set; } = "";   // computed column in the database
}

/// <summary>Reads and saves tblCompanyMaster. The table is the user's own (no key, computed FullAddress), so it is not in the EF model:
/// it is read and written with SQL. It holds at most one row. Scoped: the row is read once per request.
/// <see cref="CurrencyAsync"/> is the currency code used app-wide.</summary>
public class CompanyMasterStore(AppDbContext db)
{
    /// <summary>Used only when the master row or its currency code is missing.</summary>
    public const string FallbackCurrency = "SGD";

    private Task<CompanyMaster?>? cached;

    public Task<CompanyMaster?> GetAsync() => cached ??= db.Database.SqlQuery<CompanyMaster>($"""
        SELECT TOP (1) Name, Email, Phone, Address1, Address2, City, State, PostalCode, Country, CountryCode, CurrencyCode, UpdatedBy, UpdatedOn, FullAddress
        FROM dbo.tblCompanyMaster
        """).AsNoTracking().FirstOrDefaultAsync();

    /// <summary>The app-wide currency code: tblCompanyMaster.CurrencyCode (or <see cref="FallbackCurrency"/> if it is not set).</summary>
    public async Task<string> CurrencyAsync() => (await GetAsync())?.CurrencyCode is { Length: > 0 } c ? c : FallbackCurrency;

    /// <summary>Updates the single row, or inserts it if the table is empty. FullAddress is computed by the database.</summary>
    public async Task SaveAsync(CompanyMaster m, string userId)
    {
        var now = DateTime.UtcNow;
        var updated = await db.Database.ExecuteSqlAsync($"""
            UPDATE dbo.tblCompanyMaster SET Name = {m.Name}, Email = {m.Email}, Phone = {m.Phone}, Address1 = {m.Address1}, Address2 = {m.Address2},
                City = {m.City}, State = {m.State}, PostalCode = {m.PostalCode}, Country = {m.Country}, CountryCode = {m.CountryCode},
                CurrencyCode = {m.CurrencyCode}, UpdatedBy = {userId}, UpdatedOn = {now}
            """);
        if (updated == 0)
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO dbo.tblCompanyMaster (Name, Email, Phone, Address1, Address2, City, State, PostalCode, Country, CountryCode, CurrencyCode, UpdatedBy, UpdatedOn)
                VALUES ({m.Name}, {m.Email}, {m.Phone}, {m.Address1}, {m.Address2}, {m.City}, {m.State}, {m.PostalCode}, {m.Country}, {m.CountryCode}, {m.CurrencyCode}, {userId}, {now})
                """);
        cached = null;
    }
}
