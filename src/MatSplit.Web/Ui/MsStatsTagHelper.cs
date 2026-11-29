using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Strip of key figures (<c>mat-stats</c>, MatUi 0.10): compact tiles of <c>ms-stat</c>, no card around each. Five or six
/// share a row on a desktop, two on a phone, one below 340 px. Put it above the list or the content it sums up.
/// </summary>
[HtmlTargetElement("ms-stats")]
public sealed class MsStatsTagHelper : MsTagHelperBase
{
    protected override string ControlName => "stats";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (!string.IsNullOrWhiteSpace(Id))
        {
            output.Attributes.SetAttribute("id", Id!);
        }

        MsHtml.AddClass(output, MsHtml.Classes("mat-stats", CssClass));
    }
}
