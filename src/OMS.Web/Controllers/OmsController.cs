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

    /// <summary>Reads (and so consumes) the message left by <see cref="Flash"/> or by another screen.</summary>
    protected (string? Message, bool IsError) TakeFlash() => (TempData["Message"] as string, TempData["IsError"] as bool? ?? false);
}
