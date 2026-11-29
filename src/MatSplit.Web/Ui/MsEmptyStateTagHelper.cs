using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// MatUi empty state (<c>mat-empty</c>, LIST-11): shown instead of an empty table, says why and offers the way out. Inside a
/// ms-list it is rendered between table and pagination. Two kinds: a list that has nothing yet offers its first item
/// (<c>first="true"</c>, the toolkit then hides the same primary button in the actions below), a list where nothing
/// matches the search or the filters offers to reset them (<c>reset-url</c>, a secondary button with the refresh icon).
/// </summary>
[HtmlTargetElement("ms-empty-state")]
public sealed class MsEmptyStateTagHelper : MsTagHelperBase
{
    protected override string ControlName => "empty";

    /// <summary>Headline of the placeholder.</summary>
    public string Title { get; set; } = "Noch keine Einträge";

    /// <summary>Explanation below the headline.</summary>
    public string? Text { get; set; }

    /// <summary>Icon name from the sprite; by default empty (a box), or search for the "nothing matches" kind.</summary>
    public string? Icon { get; set; }

    /// <summary>Target of the call to action button.</summary>
    [HtmlAttributeName("action-url")]
    public string? ActionUrl { get; set; }

    /// <summary>Caption of the call to action button.</summary>
    [HtmlAttributeName("action-label")]
    public string? ActionLabel { get; set; }

    /// <summary>Icon of the call to action button.</summary>
    [HtmlAttributeName("action-icon")]
    public string ActionIcon { get; set; } = "plus";

    /// <summary>
    /// The list has nothing yet (<c>mat-empty--first</c>): the empty state offers the first item and the toolkit hides the
    /// same primary button of the ms-actions below, so it is not there twice.
    /// </summary>
    public bool First { get; set; }

    /// <summary>The frame of a table, for an empty state outside a ms-list (inside a list and inside a card it needs none).</summary>
    public bool Framed { get; set; }

    /// <summary>Nothing matches the tools in effect: the address of the list without them (a secondary button).</summary>
    [HtmlAttributeName("reset-url")]
    public string? ResetUrl { get; set; }

    /// <summary>Caption of the reset button.</summary>
    [HtmlAttributeName("reset-label")]
    public string ResetLabel { get; set; } = "Filter zurücksetzen";

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var id = ResolveId();
        var children = await output.GetChildContentAsync();
        var hasReset = !string.IsNullOrWhiteSpace(ResetUrl);

        var wrap = new TagBuilder("div");
        wrap.Attributes["id"] = id;
        wrap.AddCssClass(MsHtml.Classes(
            "mat-empty",
            First ? "mat-empty--first" : null,
            Framed ? "mat-empty--framed" : null,
            CssClass));

        var iconWrap = new TagBuilder("span");
        iconWrap.AddCssClass("mat-empty__icon");
        iconWrap.InnerHtml.AppendHtml(MsHtml.Icon(!string.IsNullOrWhiteSpace(Icon) ? Icon : hasReset && !First ? "search" : "empty"));
        wrap.InnerHtml.AppendHtml(iconWrap);

        var title = new TagBuilder("div");
        title.AddCssClass("mat-empty__title");
        title.InnerHtml.Append(Title);
        wrap.InnerHtml.AppendHtml(title);

        if (!string.IsNullOrWhiteSpace(Text))
        {
            var text = new TagBuilder("p");
            text.InnerHtml.Append(Text!);
            wrap.InnerHtml.AppendHtml(text);
        }

        if (!string.IsNullOrWhiteSpace(ActionUrl))
        {
            wrap.InnerHtml.AppendHtml(Button(id + "-action", "mat-btn mat-btn--primary", ActionUrl!, ActionIcon, ActionLabel ?? "Neu anlegen"));
        }

        if (hasReset)
        {
            wrap.InnerHtml.AppendHtml(Button(id + "-reset", "mat-btn mat-btn--secondary", ResetUrl!, "refresh", ResetLabel));
        }

        if (MsHtml.HasContent(children))
        {
            wrap.InnerHtml.AppendHtml(children);
        }

        MsHtml.CopyAttributes(output, wrap);

        if (context.Items.TryGetValue(typeof(MsListContext), out var raw) && raw is MsListContext list)
        {
            list.EmptyState = wrap;
            output.SuppressOutput();
            return;
        }

        output.TagName = null;
        output.Content.SetHtmlContent(wrap);
    }

    private static TagBuilder Button(string id, string cssClass, string href, string icon, string caption)
    {
        var link = new TagBuilder("a");
        link.AddCssClass(cssClass);
        link.Attributes["href"] = href;
        link.Attributes["id"] = id;
        link.InnerHtml.AppendHtml(MsHtml.Icon(icon));

        var label = new TagBuilder("span");
        label.InnerHtml.Append(caption);
        link.InnerHtml.AppendHtml(label);
        return link;
    }
}
