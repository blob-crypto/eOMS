using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace OMS.Web.Services;

/// <summary>
/// The title card at the top of a page: &lt;oms-title&gt; around the heading block and any buttons.
/// It adds the screen's sidebar icon as an icon tile and as a faded watermark; "icon" names one for a page that has no sidebar entry.
/// </summary>
[HtmlTargetElement("oms-title")]
public class PageTitleCardTagHelper : TagHelper
{
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public string? Icon { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var svg = NavIcons.Svg(Icon ?? NavIcons.ForPage(PageTitleIconTagHelper.ScreenKey(ViewContext.RouteData.Values)) ?? "file-text");
        var extra = output.Attributes["class"]?.Value?.ToString();
        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", $"oms-card oms-stat oms-title mb-3 {extra}".TrimEnd());
        output.PreContent.SetHtmlContent($"<span class=\"oms-stat-icon\">{svg}</span>");
        output.PostContent.SetHtmlContent($"<span class=\"oms-stat-mark\">{svg}</span>");
    }
}
