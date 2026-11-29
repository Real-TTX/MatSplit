using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// MatUi card (<c>mat-card</c>) with optional heading, a status pill in the head (<c>badge</c>) and a foot
/// (<c>ms-card-foot</c> or <c>foot</c>). Used for detail blocks, forms and dashboard tiles.
/// </summary>
[HtmlTargetElement("ms-card")]
public sealed class MsCardTagHelper : MsTagHelperBase
{
    protected override string ControlName => "card";

    /// <summary>Card heading.</summary>
    public string? Title { get; set; }

    /// <summary>Text below the heading.</summary>
    public string? Subtitle { get; set; }

    /// <summary>Icon name from the sprite.</summary>
    public string? Icon { get; set; }

    /// <summary>
    /// Empty or accent: MatUi has one card variant, the accent line (one accent card per page, for the thing to look at first).
    /// A state of the card ("Wird gelöscht", "Bleibt") is a pill in the head: <see cref="Badge"/> and <see cref="BadgeTone"/>.
    /// Any other tone is an error, so a page never relies on a colour that is not drawn.
    /// </summary>
    public string? Tone { get; set; }

    /// <summary>A state in the head, drawn as a status pill after the title (for example "Wird gelöscht").</summary>
    public string? Badge { get; set; }

    /// <summary>Tone of the <see cref="Badge"/> pill: ok, warn, error, info, accent or plain (see ms-pill).</summary>
    [HtmlAttributeName("badge-tone")]
    public string? BadgeTone { get; set; }

    /// <summary>A muted line in the foot of the card (<c>mat-card__foot</c>); for buttons or facts use a child ms-card-foot.</summary>
    public string? Foot { get; set; }

    /// <summary>Makes the whole card a link.</summary>
    public string? Href { get; set; }

    /// <summary>Removes the inner padding, e.g. when the card contains a table.</summary>
    public bool Flush { get; set; }

    /// <summary>Heading level of the title, 2 by default.</summary>
    public int Level { get; set; } = 2;

    /// <summary>
    /// Optional quick action in the card header, e.g. a plus to add an item
    /// directly. Renders a compact icon link on the right of the heading.
    /// </summary>
    public string? HeaderActionUrl { get; set; }

    /// <summary>Icon name for the header action, plus by default.</summary>
    public string? HeaderActionIcon { get; set; } = "plus";

    /// <summary>Accessible label and tooltip for the header action.</summary>
    public string? HeaderActionLabel { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var accent = IsAccent(Tone);
        var id = ResolveId();
        var card = new MsCardContext();
        context.Items[typeof(MsCardContext)] = card;

        var children = await output.GetChildContentAsync();
        var isLink = !string.IsNullOrWhiteSpace(Href);

        output.TagName = isLink ? "a" : "section";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("id", id);
        MsHtml.AddClass(output, MsHtml.Classes(
            "mat-card",
            accent ? "mat-card--accent" : null,
            Flush ? "mat-card--flush" : null,
            CssClass));

        if (isLink)
        {
            output.Attributes.SetAttribute("href", Href!);
        }

        var hasTitle = !string.IsNullOrWhiteSpace(Title);
        var hasBadge = !string.IsNullOrWhiteSpace(Badge);
        var hasHeaderAction = !string.IsNullOrWhiteSpace(HeaderActionUrl);

        if (hasTitle || hasBadge || hasHeaderAction)
        {
            var head = new TagBuilder("div");
            head.AddCssClass("mat-card__head");

            if (hasTitle)
            {
                if (!string.IsNullOrWhiteSpace(Icon))
                {
                    head.InnerHtml.AppendHtml(MsHtml.Icon(Icon));
                }

                var level = Level is >= 1 and <= 6 ? Level : 2;
                var text = new TagBuilder("div");
                text.AddCssClass("mat-flex-fill mat-min-w-0");

                var heading = new TagBuilder("h" + level.ToString(System.Globalization.CultureInfo.InvariantCulture));
                heading.AddCssClass("mat-card__title");
                heading.Attributes["id"] = id + "-title";
                heading.InnerHtml.Append(Title!);
                text.InnerHtml.AppendHtml(heading);

                if (!string.IsNullOrWhiteSpace(Subtitle))
                {
                    var subtitle = new TagBuilder("p");
                    subtitle.AddCssClass("mat-card__sub");
                    subtitle.InnerHtml.Append(Subtitle!);
                    text.InnerHtml.AppendHtml(subtitle);
                }

                head.InnerHtml.AppendHtml(text);
            }

            if (hasBadge)
            {
                var pill = MsHtml.Pill(Badge!, BadgeTone, control: "ms-card badge-tone");
                pill.AddCssClass(hasTitle ? "mat-flex-shrink-0" : "mat-flex-shrink-0 mat-ms-auto");
                head.InnerHtml.AppendHtml(pill);
            }

            if (hasHeaderAction)
            {
                var label = string.IsNullOrWhiteSpace(HeaderActionLabel) ? "Hinzufügen" : HeaderActionLabel!.Trim();
                var iconName = string.IsNullOrWhiteSpace(HeaderActionIcon) ? "plus" : HeaderActionIcon!.Trim();

                var action = new TagBuilder("a");
                action.AddCssClass("mat-btn mat-btn--ghost mat-btn--icon mat-btn--sm mat-ms-auto mat-flex-shrink-0");
                action.Attributes["href"] = HeaderActionUrl!;
                action.Attributes["aria-label"] = label;
                action.Attributes["data-tip"] = label;
                action.InnerHtml.AppendHtml(MsHtml.Icon(iconName));
                head.InnerHtml.AppendHtml(action);
            }

            output.PreContent.AppendHtml(head);

            if (hasTitle)
            {
                output.Attributes.SetAttribute("aria-labelledby", id + "-title");
            }
        }

        var body = new TagBuilder("div");
        body.AddCssClass("mat-card__body");
        body.InnerHtml.AppendHtml(children);
        output.Content.SetHtmlContent(body);

        var foot = BuildFoot(card.Foot);

        if (foot is not null)
        {
            output.PostContent.AppendHtml(foot);
        }
    }

    private TagBuilder? BuildFoot(IHtmlContent? childFoot)
    {
        if (childFoot is null && string.IsNullOrWhiteSpace(Foot))
        {
            return null;
        }

        var foot = new TagBuilder("div");
        foot.AddCssClass("mat-card__foot");

        if (!string.IsNullOrWhiteSpace(Foot))
        {
            var line = new TagBuilder("span");
            line.AddCssClass("mat-muted");
            line.InnerHtml.Append(Foot!);
            foot.InnerHtml.AppendHtml(line);
        }

        if (childFoot is not null)
        {
            foot.InnerHtml.AppendHtml(childFoot);
        }

        return foot;
    }

    private static bool IsAccent(string? tone) => tone?.Trim().ToLowerInvariant() switch
    {
        null or "" or "default" => false,
        "accent" => true,
        var other => throw new InvalidOperationException(
            $"ms-card: tone=\"{other}\" is not a MatUi card (only tone=\"accent\" exists). " +
            "Show a state in the head with badge=\"…\" badge-tone=\"ok|warn|error|info\", or put an ms-alert into the card.")
    };
}
