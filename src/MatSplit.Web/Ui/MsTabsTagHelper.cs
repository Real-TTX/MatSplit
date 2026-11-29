using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Tabs that are links (<c>nav.mat-tabs</c>): several pages, or several views of one page chosen by a query value, that
/// belong together. The items are <c>ms-tab</c>; the current one has <c>aria-current="page"</c>. On a phone the bar
/// scrolls sideways. <c>variant="pills"</c> is the pill form for a switch between periods or filters with more items than
/// a <c>ms-seg</c> holds, <c>variant="fill"</c> spreads the tabs over the width.
/// </summary>
[HtmlTargetElement("ms-tabs")]
[RestrictChildren("ms-tab")]
public sealed class MsTabsTagHelper : MsTagHelperBase
{
    protected override string ControlName => "tabs";

    /// <summary>What the tabs choose, for screen readers (aria-label), for example "Bereiche der Gruppe".</summary>
    [HtmlAttributeName("aria-label")]
    public string? AriaLabel { get; set; }

    /// <summary>Empty (the line under the tabs), pills or fill.</summary>
    public string? Variant { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var variant = Variant?.Trim().ToLowerInvariant() switch
        {
            null or "" or "line" or "default" => null,
            "pills" => "mat-tabs--pills",
            "fill" => "mat-tabs--fill",
            var other => throw new InvalidOperationException($"ms-tabs: variant=\"{other}\" is not a MatUi tab bar (pills, fill).")
        };

        output.TagName = "nav";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (!string.IsNullOrWhiteSpace(Id))
        {
            output.Attributes.SetAttribute("id", Id!);
        }

        MsHtml.AddClass(output, MsHtml.Classes("mat-tabs", variant, CssClass));
        output.Attributes.SetAttribute("aria-label", string.IsNullOrWhiteSpace(AriaLabel) ? "Bereiche" : AriaLabel!);
    }
}
