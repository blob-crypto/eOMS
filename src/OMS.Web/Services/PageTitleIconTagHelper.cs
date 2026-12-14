using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace OMS.Web.Services;

/// <summary>Puts the screen's sidebar icon in front of every h1 page title.</summary>
[HtmlTargetElement("h1")]
public class PageTitleIconTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var icon = NavIcons.ForPage(ScreenKey(ViewContext.RouteData.Values));
        if (icon != null) output.PreContent.SetHtmlContent(NavIcons.Svg(icon));
    }

    /// <summary>The screen's path as NavIcons knows it: "/Items", "/Admin/Uom"; the dashboard is "/Index".</summary>
    internal static string? ScreenKey(Microsoft.AspNetCore.Routing.RouteValueDictionary route)
    {
        var controller = route["controller"] as string;
        if (controller == null) return null;
        if (controller == "Home") return route["action"] as string == "Index" ? "/Index" : null;
        return route["area"] is string area && area.Length > 0 ? $"/{area}/{controller}" : $"/{controller}";
    }
}
