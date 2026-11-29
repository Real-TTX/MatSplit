using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Round avatar (<c>mat-avatar</c>) built from a member's initials. Purely decorative:
/// the name is expected to appear next to the avatar in the surrounding markup,
/// so the glyph is hidden from assistive tech and the full name is exposed via
/// the title attribute. Its colour is the one of the toolkit: no colour is made up per person.
/// A state dot (<c>status</c>) is drawn at its corner; with <c>status-label</c> the avatar becomes an image whose name says
/// the state in words ("Anna, online"), since the colour alone never says it (COLOR-04).
/// </summary>
[HtmlTargetElement("ms-avatar")]
public sealed class MsAvatarTagHelper : MsTagHelperBase
{
    protected override string ControlName => "avatar";

    /// <summary>Display name the initials are derived from.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>sm, md (default), lg or xl.</summary>
    public string Size { get; set; } = "md";

    /// <summary>Marks the current user; adds a highlighted ring.</summary>
    public bool You { get; set; }

    /// <summary>ok (green), warn (amber), error (red) or off (grey): a dot at the corner of the avatar.</summary>
    public string? Status { get; set; }

    /// <summary>The state in words; makes the avatar an image named "Name, state" for screen readers.</summary>
    [HtmlAttributeName("status-label")]
    public string? StatusLabel { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (!string.IsNullOrWhiteSpace(Id))
        {
            output.Attributes.SetAttribute("id", Id!);
        }

        MsHtml.AddClass(output, MsHtml.Classes(
            "mat-avatar",
            SizeClass(Size),
            You ? "ms-avatar--you" : null,
            CssClass));

        var status = StatusClass(Status);
        var spoken = status is not null && !string.IsNullOrWhiteSpace(StatusLabel);

        if (spoken)
        {
            output.Attributes.SetAttribute("role", "img");
            output.Attributes.SetAttribute("aria-label", string.IsNullOrWhiteSpace(Name) ? StatusLabel! : Name + ", " + StatusLabel);
        }
        else
        {
            output.Attributes.SetAttribute("aria-hidden", "true");
        }

        if (!string.IsNullOrWhiteSpace(Name))
        {
            output.Attributes.SetAttribute("title", Name);
        }

        output.Content.SetContent(MsAvatar.Initials(Name));

        if (status is not null)
        {
            var dot = new TagBuilder("span");
            dot.AddCssClass(status);
            output.Content.AppendHtml(dot);
        }
    }

    /// <summary>The size class of an avatar: sm, lg and xl have one, md is the default size.</summary>
    internal static string? SizeClass(string? size) => size?.Trim().ToLowerInvariant() switch
    {
        "sm" => "mat-avatar--sm",
        "lg" => "mat-avatar--lg",
        "xl" => "mat-avatar--xl",
        _ => null
    };

    private static string? StatusClass(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        null or "" => null,
        "ok" or "online" or "success" => "mat-avatar__status mat-avatar__status--ok",
        "warn" or "away" or "warning" => "mat-avatar__status mat-avatar__status--warn",
        "error" or "danger" => "mat-avatar__status mat-avatar__status--error",
        "off" or "offline" or "plain" => "mat-avatar__status",
        var other => throw new InvalidOperationException($"ms-avatar: status=\"{other}\" is not a MatUi avatar state (ok, warn, error, off).")
    };
}
