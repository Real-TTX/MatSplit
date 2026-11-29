using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// One tab of a <c>ms-tabs</c> bar: <c>a.mat-tab</c>, the current one <c>is-active</c> with <c>aria-current="page"</c>,
/// with an optional count as a soft badge ("Mitglieder 5").
/// </summary>
[HtmlTargetElement("ms-tab", ParentTag = "ms-tabs", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class MsTabTagHelper : MsTagHelperBase
{
    protected override string ControlName => "tab";

    /// <summary>The caption; alternatively the child content.</summary>
    public string? Label { get; set; }

    /// <summary>Target of the tab (required).</summary>
    public string Href { get; set; } = "#";

    /// <summary>The current tab.</summary>
    public bool Active { get; set; }

    /// <summary>Optional count after the caption (<c>mat-badge--soft</c>).</summary>
    public int? Count { get; set; }

    /// <summary>Optional icon in front of the caption.</summary>
    public string? Icon { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var children = await output.GetChildContentAsync();

        var tab = new TagBuilder("a");

        if (!string.IsNullOrWhiteSpace(Id))
        {
            tab.Attributes["id"] = Id!;
        }

        tab.AddCssClass(MsHtml.Classes("mat-tab", Active ? "is-active" : null, CssClass));
        tab.Attributes["href"] = Href;

        if (Active)
        {
            tab.Attributes["aria-current"] = "page";
        }

        if (!string.IsNullOrWhiteSpace(Icon))
        {
            tab.InnerHtml.AppendHtml(MsHtml.Icon(Icon));
        }

        tab.InnerHtml.AppendHtml(MsHtml.Caption(Label, children, wrap: !string.IsNullOrWhiteSpace(Icon) || Count.HasValue));

        if (Count.HasValue)
        {
            tab.InnerHtml.AppendHtml(MsHtml.SoftBadge(Count.Value));
        }

        MsHtml.CopyAttributes(output, tab);
        output.TagName = null;
        output.Content.SetHtmlContent(tab);
    }
}
