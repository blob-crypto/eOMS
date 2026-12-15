using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace OMS.Web.Services;

/// <summary>
/// "Return to the page that opened this one" (user rule, 2026-12-15). A link to another screen carries <c>returnUrl</c> = the page it was clicked on
/// (added automatically by <see cref="ReturnLinkTagHelper"/>); the opened page shows a Back button (<c>oms-title</c>), its Cancel button
/// (<c>oms-back</c>) goes there and a save returns there (<c>OmsController.RedirectBack</c>). Only local URLs are ever followed.
/// </summary>
public static class ReturnTo
{
    public const string Key = "returnUrl";

    /// <summary>A same-site relative URL (never another host, never a protocol-relative one).</summary>
    public static bool IsLocal(string? url) =>
        !string.IsNullOrEmpty(url) && url.Length < 2000 && url[0] == '/' && (url.Length == 1 || (url[1] != '/' && url[1] != '\\')) && !url.Contains('\n') && !url.Contains('\r');

    /// <summary>The valid returnUrl of this request (query string, or the form for a POST), else null.</summary>
    public static string? From(HttpRequest request)
    {
        string? v = request.Query[Key];
        if (string.IsNullOrEmpty(v) && request.HasFormContentType) v = request.Form[Key];
        return IsLocal(v) ? v : null;
    }

    /// <summary>The path and query of the current request.</summary>
    public static string Current(HttpRequest request) => request.Path + request.QueryString;

    /// <summary>The URL with returnUrl added (or replaced).</summary>
    public static string Add(string url, string returnUrl)
    {
        var hash = url.IndexOf('#');
        var frag = hash >= 0 ? url[hash..] : "";
        if (hash >= 0) url = url[..hash];
        return url + (url.Contains('?') ? "&" : "?") + Key + "=" + Uri.EscapeDataString(returnUrl) + frag;
    }

    public static bool Has(string url) => url.Contains("?" + Key + "=", StringComparison.OrdinalIgnoreCase) || url.Contains("&" + Key + "=", StringComparison.OrdinalIgnoreCase);

    public static string PathOf(string url)
    {
        var cut = url.IndexOfAny(['?', '#']);
        return cut >= 0 ? url[..cut] : url;
    }
}

/// <summary>Links to another screen (asp-action) remember the page they were clicked on; forms keep the returnUrl of the page they are on.</summary>
[HtmlTargetElement("a", Attributes = "asp-action")]
[HtmlTargetElement("form", Attributes = "asp-action")]
public class ReturnLinkTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override int Order => 1000;   // after the built-in anchor / form helpers have written href / action

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var request = ViewContext.HttpContext.Request;
        var isForm = output.TagName == "form";
        var attr = isForm ? "action" : "href";
        var url = output.Attributes[attr]?.Value?.ToString();
        if (!ReturnTo.IsLocal(url) || ReturnTo.Has(url!)) return;
        if (url!.StartsWith("/SwitchCompany", StringComparison.OrdinalIgnoreCase) || url.StartsWith("/Account", StringComparison.OrdinalIgnoreCase)) return;   // the top bar forms have their own returnUrl

        if (isForm)
        {
            // A form on a page that was opened from elsewhere keeps pointing back there (Preview/Accept of an import, a save, ...).
            var back = ReturnTo.From(request);
            if (back != null) output.Attributes.SetAttribute(attr, ReturnTo.Add(url!, back));
            return;
        }

        if (output.Attributes.ContainsName("oms-back") || output.Attributes.ContainsName("data-no-return")) return;
        if (string.Equals(ReturnTo.PathOf(url!), request.Path.Value, StringComparison.OrdinalIgnoreCase)) return;   // sort, page, filter: same screen
        output.Attributes.SetAttribute(attr, ReturnTo.Add(url!, ReturnTo.Current(request)));
    }
}

/// <summary>A Cancel / Back link: goes to the page that opened this one when there is one, else to its own default address.</summary>
[HtmlTargetElement("a", Attributes = "oms-back")]
public class BackLinkTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override int Order => 2000;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.Attributes.RemoveAll("oms-back");
        output.Attributes.SetAttribute("data-oms-back", "");
        var back = ReturnTo.From(ViewContext.HttpContext.Request);
        if (back != null) output.Attributes.SetAttribute("href", back);
    }
}
