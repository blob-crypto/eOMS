using OMS.Web.Models;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace OMS.Web.Pages.Account;

public class ChangePasswordModel(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : PageModel
{
    [BindProperty] public InputModel Input { get; set; } = new();
    public bool Done { get; set; }

    public class InputModel
    {
        [Required, DataType(DataType.Password), Display(Name = "Current password")] public string Current { get; set; } = "";
        [Required, DataType(DataType.Password), Display(Name = "New password")] public string New { get; set; } = "";
        [DataType(DataType.Password), Display(Name = "Confirm new password"), Compare(nameof(New), ErrorMessage = "Passwords do not match.")] public string Confirm { get; set; } = "";
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        user.UpdatedOn = DateTime.UtcNow;
        user.UpdatedBy = user.Id;
        var res = await users.ChangePasswordAsync(user, Input.Current, Input.New);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            return Page();
        }
        await signIn.RefreshSignInAsync(user);
        Done = true;
        Input = new();
        ModelState.Clear();
        return Page();
    }
}
