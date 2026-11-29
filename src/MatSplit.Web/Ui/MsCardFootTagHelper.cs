using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// The foot of a <c>ms-card</c> (<c>mat-card__foot</c>): a line under the body for small actions or facts ("Angelegt am …",
/// a secondary button). Wherever it is written inside the card, it is drawn after the body.
/// </summary>
[HtmlTargetElement("ms-card-foot", ParentTag = "ms-card")]
public sealed class MsCardFootTagHelper : TagHelper
{
    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var children = await output.GetChildContentAsync();

        if (context.Items.TryGetValue(typeof(MsCardContext), out var raw) && raw is MsCardContext card)
        {
            var content = new HtmlContentBuilder();

            if (card.Foot is not null)
            {
                content.AppendHtml(card.Foot);
            }

            content.AppendHtml(children);
            card.Foot = content;
        }

        output.SuppressOutput();
    }
}

/// <summary>What the children of a ms-card hand to it: the content of its foot.</summary>
public sealed class MsCardContext
{
    public IHtmlContent? Foot { get; set; }
}
