using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Segmented control (<c>mat-seg</c>): one of a few exclusive choices in one line, such as the filter "Alle / Ausgaben /
/// Zahlungen" of a list. Its items are <c>ms-seg-item</c>. When every item is a link (the filter is a query value) it is a
/// <c>nav</c> whose current item has <c>aria-current="page"</c>; items without a link are toggle buttons
/// (<c>aria-pressed</c>, for a choice the page's script applies, such as <c>data-theme-set</c>) and the control is a
/// <c>div role="group"</c>. The control does not wrap: keep it to four short items, more belong in <c>ms-tabs variant="pills"</c>.
/// </summary>
[HtmlTargetElement("ms-seg")]
[RestrictChildren("ms-seg-item")]
public sealed class MsSegTagHelper : MsTagHelperBase
{
    protected override string ControlName => "seg";

    /// <summary>What is chosen, for screen readers (aria-label), for example "Nach Typ filtern".</summary>
    [HtmlAttributeName("aria-label")]
    public string? AriaLabel { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var seg = new MsSegContext();
        context.Items[typeof(MsSegContext)] = seg;

        var children = await output.GetChildContentAsync();

        output.TagName = seg.HasButtons ? "div" : "nav";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (!string.IsNullOrWhiteSpace(Id))
        {
            output.Attributes.SetAttribute("id", Id!);
        }

        // In a stack or a column the control keeps its own width instead of stretching (mat-self-start).
        MsHtml.AddClass(output, MsHtml.Classes("mat-seg mat-self-start", CssClass));

        if (seg.HasButtons)
        {
            output.Attributes.SetAttribute("role", "group");
        }

        output.Attributes.SetAttribute("aria-label", string.IsNullOrWhiteSpace(AriaLabel) ? "Auswahl" : AriaLabel!);
        output.Content.SetHtmlContent(children);
    }
}

/// <summary>What the items of a ms-seg tell their control: whether one of them is a button instead of a link.</summary>
public sealed class MsSegContext
{
    public bool HasButtons { get; set; }
}
