using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OMS.Web.Models;
using OMS.Web.ViewModels;

namespace OMS.Web.Controllers;

[Route("Account")]
public class AccountController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users) : OmsController
{
    [HttpGet("Login"), AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return LocalRedirect("/");
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost("Login"), AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel vm, string? returnUrl = null)
    {
        vm.ReturnUrl = returnUrl;
        if (!ModelState.IsValid) return View(vm);

        var user = await users.FindByNameAsync(vm.Input.UserId.Trim());
        if (user == null || !user.IsActive)
        {
            ModelState.AddModelError("", "Invalid User ID or password.");
            return View(vm);
        }
        var result = await signIn.PasswordSignInAsync(user, vm.Input.Password, false, lockoutOnFailure: false);
        if (result.Succeeded)
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
        ModelState.AddModelError("", "Invalid User ID or password.");
        return View(vm);
    }

    [HttpGet("Logout")]
    public IActionResult Logout() => Redirect("/");

    [HttpPost("Logout"), ActionName("Logout")]
    public async Task<IActionResult> LogoutPost()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [HttpGet("AccessDenied"), AllowAnonymous]
    public IActionResult AccessDenied() => View();

    [HttpGet("ChangePassword")]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost("ChangePassword")]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await users.GetUserAsync(User);
        if (user == null) return Challenge();
        user.UpdatedOn = DateTime.UtcNow;
        user.UpdatedBy = user.Id;
        var res = await users.ChangePasswordAsync(user, vm.Input.Current, vm.Input.New);
        if (!res.Succeeded)
        {
            foreach (var e in res.Errors) ModelState.AddModelError("", e.Description);
            return View(vm);
        }
        await signIn.RefreshSignInAsync(user);
        ModelState.Clear();
        return View(new ChangePasswordViewModel { Done = true });
    }
}
