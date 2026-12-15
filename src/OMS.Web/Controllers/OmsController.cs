using Microsoft.AspNetCore.Mvc;

namespace OMS.Web.Controllers;

/// <summary>Base for the app's controllers: the one-line status message that list screens show after a redirect.</summary>
public abstract class OmsController : Controller
{
    /// <summary>Message for the next page (kept in TempData across the redirect).</summary>
    protected void Flash(string message, bool isError = false)
    {
        TempData["Message"] = message;
        TempData["IsError"] = isError;
    }

    /// <summary>The page that opened this one (its returnUrl), when it is a local address.</summary>
    protected string? ReturnUrl => Services.ReturnTo.From(Request);

    /// <summary>After a save: back to the page that opened this screen, else to the given action (default: the list).</summary>
    protected IActionResult RedirectBack(string action = "Index", object? routeValues = null) =>
        ReturnUrl is { } back ? LocalRedirect(back) : RedirectToAction(action, routeValues);

    /// <summary>The shared Excel import flow; a screen with an import adds Import, Template, Preview and Accept actions that call it.</summary>
    protected Services.Import.ImportRunner Imports => HttpContext.RequestServices.GetRequiredService<Services.Import.ImportRunner>();

    /// <summary>Reads (and so consumes) the message left by <see cref="Flash"/> or by another screen.</summary>
    protected (string? Message, bool IsError) TakeFlash() => (TempData["Message"] as string, TempData["IsError"] as bool? ?? false);
}
