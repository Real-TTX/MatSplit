using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// A stack of overlapping avatars (<c>span.mat-avatars</c>), for the members of a group or the two people of a settlement.
/// The first <see cref="Max"/> names are drawn as initials, the rest as one "+n" avatar. The stack is a group with one
/// name for screen readers ("Mitglieder: Anna, Ben, Carla und 2 weitere"); the single avatars are hidden from them.
/// </summary>
[HtmlTargetElement("ms-avatars", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class MsAvatarsTagHelper : MsTagHelperBase
{
    protected override string ControlName => "avatars";

    /// <summary>The display names, in the order they are shown.</summary>
    public IEnumerable<string>? Names { get; set; }

    /// <summary>How many avatars are drawn before the "+n" one; 4 by default.</summary>
    public int Max { get; set; } = 4;

    /// <summary>What the people are, the start of the accessible name ("Mitglieder"). The names follow after a colon.</summary>
    public string Label { get; set; } = "Mitglieder";

    /// <summary>A full accessible name instead of the one built from <see cref="Label"/> and the names ("Anna an Ben").</summary>
    [HtmlAttributeName("aria-label")]
    public string? AriaLabel { get; set; }

    /// <summary>sm, md (default) or lg.</summary>
    public string? Size { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var names = (Names ?? []).Where(static name => !string.IsNullOrWhiteSpace(name)).ToList();

        if (names.Count == 0)
        {
            output.SuppressOutput();
            return;
        }

        var shown = Math.Min(names.Count, Math.Max(1, Max));
        var rest = names.Count - shown;
        var size = MsAvatarTagHelper.SizeClass(Size);

        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (!string.IsNullOrWhiteSpace(Id))
        {
            output.Attributes.SetAttribute("id", Id!);
        }

        MsHtml.AddClass(output, MsHtml.Classes("mat-avatars", CssClass));
        output.Attributes.SetAttribute("role", "group");
        output.Attributes.SetAttribute("aria-label", string.IsNullOrWhiteSpace(AriaLabel) ? GroupLabel(names, shown, rest) : AriaLabel!);

        output.Content.Clear();

        foreach (var name in names.Take(shown))
        {
            output.Content.AppendHtml(Avatar(MsAvatar.Initials(name), size));
        }

        if (rest > 0)
        {
            output.Content.AppendHtml(Avatar("+" + MsHtml.FormatCount(rest), size));
        }
    }

    private string GroupLabel(IReadOnlyList<string> names, int shown, int rest)
    {
        var listed = string.Join(", ", names.Take(shown));
        var text = rest switch
        {
            0 => listed,
            1 => listed + " und 1 weitere Person",
            _ => listed + " und " + MsHtml.FormatCount(rest) + " weitere"
        };

        return string.IsNullOrWhiteSpace(Label) ? text : Label.Trim() + ": " + text;
    }

    private static TagBuilder Avatar(string text, string? size)
    {
        var avatar = new TagBuilder("span");
        avatar.AddCssClass(MsHtml.Classes("mat-avatar", size));
        avatar.Attributes["aria-hidden"] = "true";
        avatar.InnerHtml.Append(text);
        return avatar;
    }
}
