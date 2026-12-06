using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OMS.Web.Services;

namespace OMS.Web.Pages;

public class SwitchCompanyModel(CurrentUserContext cu) : PageModel
{
    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostAsync(string companyId, string? returnUrl)
    {
        await cu.SwitchCompanyAsync(companyId);   // validates access server-side
        // Admin edit pages are record-specific; return to their list instead.
        if (returnUrl != null && returnUrl.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase)) returnUrl = "/";
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }
}
