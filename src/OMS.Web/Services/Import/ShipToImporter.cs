using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;

namespace OMS.Web.Services.Import;

/// <summary>Imports new Ship-To addresses into the current company (same rules as the Ship-To edit screen). Existing IDs are refused, not updated.</summary>
public class ShipToImporter(AppDbContext db) : IImporter
{
    private static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");
    private static readonly EmailAddressAttribute EmailCheck = new();

    public string Title => "Import Ship-Tos";
    public string Purpose => "OMS.ShipTo.Import";
    public string TemplateFileName => "ship-to-import-template.xlsx";
    public string SheetName => "Ship-To";
    public int MaxRows => 2000;
    public string Help => "Adds new Ship-To addresses to this company. Ship-To ID, Customer Name 1, Address Line 1, Postal Code and Country are required; an ID that already exists or repeats in the file is refused (existing Ship-Tos are not updated).";
    public string AcceptLabel(ImportCheck check) => $"Accept and import {check.Lines.Count} Ship-To(s)";

    public IReadOnlyList<ImportColumn> Columns { get; } =
    [
        new("ShipToId", "Ship-To ID", "Required. Letters, numbers, dot, dash or underscore, max 50 (saved in upper case). Must not already exist in this company or repeat in this file.", true, "shiptoid", "id"),
        new("CustomerName1", "Customer Name 1", "Required. Max 100 characters.", true, "name", "customername", "shiptoname"),
        new("CustomerName2", "Customer Name 2", "Optional. Max 100 characters.", false, "name2"),
        new("ContactPerson", "Contact Person", "Optional. Max 150 characters.", false, "contact"),
        new("Email", "Email", "Optional. A valid email address, max 150 characters."),
        new("Phone", "Phone", "Optional. Max 50 characters."),
        new("Address1", "Address Line 1", "Required. Max 300 characters.", true, "address", "address1"),
        new("Address2", "Address Line 2", "Optional. Max 300 characters.", false, "address2"),
        new("City", "City", "Optional. Max 100 characters."),
        new("State", "State", "Optional. Max 100 characters."),
        new("PostalCode", "Postal Code", "Required. Max 20 characters.", true, "postcode", "zip", "zipcode"),
        new("Country", "Country", "Required. A country name or 2-letter code from the country list, for example Singapore or SG.", true, "countrycode")
    ];

    public IReadOnlyList<(string Key, string Header, string? Css)> ReviewColumns { get; } =
    [
        ("ShipToId", "Ship-To ID", "fw-semibold"), ("CustomerName1", "Customer Name 1", null), ("CustomerName2", "Customer Name 2", null), ("ContactPerson", "Contact", null), ("Phone", "Phone", null), ("Email", "Email", null),
        ("Address1", "Address 1", null), ("City", "City", null), ("PostalCode", "Postal code", null), ("Country", "Country", null)
    ];

    public async Task<ImportCheck> CheckAsync(string companyId, List<ImportRaw> rows)
    {
        var check = new ImportCheck();
        var existing = (await db.ShipTos.AsNoTracking().Where(s => s.CompanyId == companyId).Select(s => s.ShipToId).ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var countries = await Lookups.CountriesAsync(db);
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var plan = new List<Models.ShipTo>();
        foreach (var r in rows)
        {
            var errs = new List<string>();
            var id = r["ShipToId"].ToUpperInvariant();
            if (id.Length == 0) errs.Add("Ship-To ID is missing.");
            else if (!IdRx.IsMatch(id)) errs.Add("Ship-To ID may only use letters, numbers, dot, dash or underscore (max 50).");
            else
            {
                if (existing.Contains(id)) errs.Add("This Ship-To ID already exists in this company.");
                if (seen.TryGetValue(id, out var first)) errs.Add($"Ship-To ID repeats row {first} of the file."); else seen[id] = r.Row;
            }
            Lookups.Require(errs, r, "CustomerName1", "Customer name 1", 100);
            Lookups.Optional(errs, r, "CustomerName2", "Customer name 2", 100);
            Lookups.Optional(errs, r, "ContactPerson", "Contact person", 150);
            Lookups.Optional(errs, r, "Email", "Email", 150);
            if (r["Email"].Length > 0 && !EmailCheck.IsValid(r["Email"])) errs.Add("Email is not a valid email address.");
            Lookups.Optional(errs, r, "Phone", "Phone", 50);
            Lookups.Require(errs, r, "Address1", "Address line 1", 300);
            Lookups.Optional(errs, r, "Address2", "Address line 2", 300);
            Lookups.Optional(errs, r, "City", "City", 100);
            Lookups.Optional(errs, r, "State", "State", 100);
            Lookups.Require(errs, r, "PostalCode", "Postal code", 20);
            var country = Lookups.Country(errs, countries, r["Country"], required: true);
            var show = new Dictionary<string, string>(r.F) { ["ShipToId"] = id, ["Country"] = country?.Country ?? r["Country"] };
            check.Lines.Add(new ImportLine(r.Row, show, errs));
            if (errs.Count == 0)
                plan.Add(new Models.ShipTo
                {
                    CompanyId = companyId, ShipToId = id, CustomerName1 = r["CustomerName1"], CustomerName2 = r["CustomerName2"], ContactPerson = r["ContactPerson"], Email = r["Email"], Phone = r["Phone"],
                    Address1 = r["Address1"], Address2 = r["Address2"], City = r["City"], State = r["State"], PostalCode = r["PostalCode"],
                    Country = country!.Country, CountryCode = country.CountryCode
                });
        }
        check.Plan = plan;
        check.Summary = $"{plan.Count} new Ship-To(s)";
        return check;
    }

    public async Task<(string? Message, List<string> Errors)> SaveAsync(string companyId, string userId, ImportCheck check)
    {
        var plan = (List<Models.ShipTo>)check.Plan!;
        var now = DateTime.UtcNow;
        foreach (var s in plan) { s.UpdatedOn = now; s.UpdatedBy = userId; db.ShipTos.Add(s); }
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); return (null, ["Someone added one of these Ship-To IDs meanwhile. Load the file again."]); }
        return ($"{plan.Count} Ship-To(s) imported.", []);
    }
}
