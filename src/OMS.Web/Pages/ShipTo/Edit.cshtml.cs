using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using OMS.Web.Data;
using OMS.Web.Models;
using OMS.Web.Services;

namespace OMS.Web.Pages.ShipTo;

public class EditModel(AppDbContext db, CurrentUserContext cu) : PageModel
{
    static readonly Regex IdRx = new("^[A-Z0-9._-]{1,50}$");

    [BindProperty] public bool Creating { get; set; }
    [BindProperty] public InputModel Input { get; set; } = new();
    public Company Company { get; private set; } = null!;
    public List<CountryInfo> Countries { get; private set; } = new();
    public DateTime? UpdatedOn { get; private set; }
    public string? UpdatedBy { get; private set; }

    public class InputModel
    {
        [MaxLength(50), Display(Name = "Ship-To ID")] public string ShipToId { get; set; } = "";
        [Required, MaxLength(200), Display(Name = "Ship-To name")] public string Name { get; set; } = "";
        [MaxLength(150), Display(Name = "Contact person")] public string? ContactPerson { get; set; }
        [EmailAddress, MaxLength(150)] public string? Email { get; set; }
        [MaxLength(50)] public string? Phone { get; set; }
        [Required, MaxLength(300), Display(Name = "Address line 1")] public string? Address1 { get; set; }
        [MaxLength(300), Display(Name = "Address line 2")] public string? Address2 { get; set; }
        [MaxLength(100)] public string? City { get; set; }
        [MaxLength(100)] public string? State { get; set; }
        [Required, MaxLength(20), Display(Name = "Postal code")] public string? PostalCode { get; set; }
        [MaxLength(100)] public string? Country { get; set; }
        public string? CountryCode { get; set; }
    }

    private async Task LoadContextAsync()
    {
        await cu.LoadAsync();
        Company = cu.CurrentCompany!;
        Countries = await db.Countries.AsNoTracking().OrderBy(c => c.Country).ToListAsync();
    }

    public async Task<IActionResult> OnGetAsync(string? id)
    {
        await LoadContextAsync();
        if (string.IsNullOrEmpty(id)) { Creating = true; return Page(); }
        var s = await db.ShipTos.AsNoTracking().FirstOrDefaultAsync(x => x.CompanyId == Company.CompanyId && x.ShipToId == id);
        if (s == null) return NotFound();
        Input = new InputModel { ShipToId = s.ShipToId, Name = s.Name, ContactPerson = s.ContactPerson, Email = s.Email, Phone = s.Phone,
            Address1 = s.Address1, Address2 = s.Address2, City = s.City, State = s.State, PostalCode = s.PostalCode, Country = s.Country, CountryCode = s.CountryCode };
        UpdatedOn = s.UpdatedOn; UpdatedBy = s.UpdatedBy;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        await LoadContextAsync();
        var cid = Company.CompanyId;
        var id = Input.ShipToId.Trim().ToUpperInvariant();
        ModelState.Remove("Input.ShipToId"); ModelState.Remove("Input.Country"); ModelState.Remove("Input.CountryCode");
        if (id.Length == 0) ModelState.AddModelError("Input.ShipToId", "Ship-To ID is required.");
        else if (Creating && !IdRx.IsMatch(id)) ModelState.AddModelError("Input.ShipToId", "Use letters, numbers, dot, dash or underscore (max 50).");
        if (Creating && id.Length > 0 && await db.ShipTos.AnyAsync(x => x.CompanyId == cid && x.ShipToId == id))
            ModelState.AddModelError("Input.ShipToId", "This Ship-To ID already exists in this company.");

        // Country is picked from tblCountry; the (disabled, unposted) code is derived from it.
        Input.Country = string.IsNullOrWhiteSpace(Input.Country) ? null : Input.Country.Trim();
        Input.CountryCode = null;
        if (Input.Country != null)
        {
            var hit = Countries.FirstOrDefault(c => c.Country == Input.Country);
            if (hit != null) Input.CountryCode = hit.CountryCode;
            else ModelState.AddModelError("Input.Country", "Choose a country from the list.");
        }
        else ModelState.AddModelError("Input.Country", "Country is required.");

        Models.ShipTo? s = null;
        if (!Creating)
        {
            s = await db.ShipTos.FirstOrDefaultAsync(x => x.CompanyId == cid && x.ShipToId == id);
            if (s == null) return NotFound();
        }
        if (!ModelState.IsValid) { Input.ShipToId = id; return Page(); }

        if (Creating) { s = new Models.ShipTo { CompanyId = cid, ShipToId = id }; db.ShipTos.Add(s); }
        s!.Name = Input.Name.Trim();
        s.ContactPerson = Input.ContactPerson?.Trim(); s.Email = Input.Email?.Trim(); s.Phone = Input.Phone?.Trim();
        s.Address1 = Input.Address1?.Trim(); s.Address2 = Input.Address2?.Trim(); s.City = Input.City?.Trim(); s.State = Input.State?.Trim(); s.PostalCode = Input.PostalCode?.Trim();
        s.Country = Input.Country; s.CountryCode = Input.CountryCode;
        s.UpdatedOn = DateTime.UtcNow; s.UpdatedBy = cu.User?.Id;
        await db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
