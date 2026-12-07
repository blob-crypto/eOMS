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
        var icon = NavIcons.ForPage(ViewContext.RouteData.Values["page"] as string);
        if (icon != null) output.PreContent.SetHtmlContent(NavIcons.Svg(icon));
    }
}
