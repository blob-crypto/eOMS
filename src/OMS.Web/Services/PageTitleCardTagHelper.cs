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

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        var svg = NavIcons.Svg(Icon ?? NavIcons.ForPage(PageTitleIconTagHelper.ScreenKey(ViewContext.RouteData.Values)) ?? "file-text");
        var extra = output.Attributes["class"]?.Value?.ToString();
        var content = (await output.GetChildContentAsync()).GetContent();
        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", $"oms-card oms-stat oms-title mb-3 {extra}".TrimEnd());
        output.PreContent.SetHtmlContent($"<span class=\"oms-stat-icon\">{svg}</span>");
        // A page opened from another page gets a Back button to it, unless the page already has its own Back link (data-oms-back).
        var back = ReturnTo.From(ViewContext.HttpContext.Request);
        var backButton = back != null && !content.Contains("data-oms-back")
            ? $"<a class=\"btn btn-outline-secondary btn-sm oms-title-back\" data-oms-back href=\"{System.Net.WebUtility.HtmlEncode(back)}\">&larr; Back</a>" : "";
        output.Content.SetHtmlContent(content + backButton);
        output.PostContent.SetHtmlContent($"<span class=\"oms-stat-mark\">{svg}</span>");
    }
}
