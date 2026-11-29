using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// One choice of a <c>ms-seg</c>: <c>a.mat-seg__btn</c> with <c>href</c> (the current one is <c>is-active</c> and
/// <c>aria-current="page"</c>), or without <c>href</c> a toggle button (<c>aria-pressed</c>). Further attributes, such as
/// <c>data-theme-set="dark"</c>, go onto the link or the button.
/// </summary>
[HtmlTargetElement("ms-seg-item", ParentTag = "ms-seg", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class MsSegItemTagHelper : MsTagHelperBase
{
    protected override string ControlName => "segitem";

    /// <summary>The caption; alternatively the child content.</summary>
    public string? Label { get; set; }

    /// <summary>Target of the choice; without it the item is a toggle button.</summary>
    public string? Href { get; set; }

    /// <summary>The current choice.</summary>
    public bool Active { get; set; }

    /// <summary>Optional count after the caption (a soft badge), for example the number of entries of this type.</summary>
    public int? Count { get; set; }

    /// <summary>Optional icon in front of the caption.</summary>
    public string? Icon { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var children = await output.GetChildContentAsync();
        var isLink = !string.IsNullOrWhiteSpace(Href);

        if (!isLink && context.Items.TryGetValue(typeof(MsSegContext), out var raw) && raw is MsSegContext seg)
        {
            seg.HasButtons = true;
        }

        var item = new TagBuilder(isLink ? "a" : "button");

        if (!string.IsNullOrWhiteSpace(Id))
        {
            item.Attributes["id"] = Id!;
        }

        item.AddCssClass(MsHtml.Classes("mat-seg__btn", isLink && Active ? "is-active" : null, CssClass));

        if (isLink)
        {
            item.Attributes["href"] = Href!;

            if (Active)
            {
                item.Attributes["aria-current"] = "page";
            }
        }
        else
        {
            item.Attributes["type"] = "button";
            item.Attributes["aria-pressed"] = Active ? "true" : "false";
        }

        if (!string.IsNullOrWhiteSpace(Icon))
        {
            item.InnerHtml.AppendHtml(MsHtml.Icon(Icon));
        }

        item.InnerHtml.AppendHtml(MsHtml.Caption(Label, children, wrap: !string.IsNullOrWhiteSpace(Icon) || Count.HasValue));

        if (Count.HasValue)
        {
            item.InnerHtml.AppendHtml(MsHtml.SoftBadge(Count.Value));
        }

        MsHtml.CopyAttributes(output, item);
        output.TagName = null;
        output.Content.SetHtmlContent(item);
    }
}
