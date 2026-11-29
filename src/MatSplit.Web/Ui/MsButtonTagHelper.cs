using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// MatUi button (<c>mat-btn</c>) or link with icon. Inside ms-button-row / ms-actions the button
/// registers itself with its parent so the parent can enforce the order
/// positive to negative; outside it renders in place.
/// </summary>
[HtmlTargetElement("ms-button")]
public sealed class MsButtonTagHelper : MsTagHelperBase
{
    protected override string ControlName => "button";

    /// <summary>primary, secondary (the default), ghost or danger. A wizard button takes the kind of its role.</summary>
    public string? Kind { get; set; }

    /// <summary>Button caption, alternatively use the child content.</summary>
    public string? Label { get; set; }

    /// <summary>Icon name from the sprite, in front of the caption.</summary>
    public string? Icon { get; set; }

    /// <summary>Icon after the caption, for a button that leads on ("Weiter" with arrow-right).</summary>
    [HtmlAttributeName("icon-end")]
    public string? IconEnd { get; set; }

    /// <summary>
    /// The way out at the far end of a button row (<c>mat-btn--end</c>): "Abbrechen" of a wizard or a dialog, after the spacer.
    /// Usually <c>kind="ghost"</c>.
    /// </summary>
    public bool End { get; set; }

    /// <summary>
    /// A button of a wizard (<c>ms-form wizard="true"</c>, FORM-26): next ("Weiter"), back ("Zurück"), skip ("Überspringen")
    /// or submit ("Fertig"). The script shows each one where it belongs, so next, back and skip are written hidden. The
    /// caption, icon and kind follow the toolkit unless the page sets them. A ms-form wizard draws these four itself as long
    /// as the page writes none.
    /// </summary>
    public string? Wizard { get; set; }

    /// <summary>When set an anchor is rendered instead of a button.</summary>
    public string? Href { get; set; }

    /// <summary>submit, button or reset. Defaults to submit for buttons.</summary>
    public string Type { get; set; } = "submit";

    /// <summary>Name of the submit button, used for razor page handlers.</summary>
    public string? Name { get; set; }

    /// <summary>Value of the submit button.</summary>
    public string? Value { get; set; }

    /// <summary>Overrides the form action of this button.</summary>
    public string? FormAction { get; set; }

    /// <summary>Id of the form this button submits, for buttons outside the form.</summary>
    public string? Form { get; set; }

    /// <summary>Razor page handler, rendered as formaction=?handler=name.</summary>
    public string? Handler { get; set; }

    /// <summary>Confirmation question shown in a MatUi dialog before the action runs.</summary>
    public string? Confirm { get; set; }

    public bool Disabled { get; set; }

    /// <summary>sm or md.</summary>
    public string? Size { get; set; }

    /// <summary>Renders the button full width, used on mobile forms.</summary>
    [HtmlAttributeName("full-width")]
    public bool FullWidth { get; set; }

    /// <summary>Icon only button, the label becomes the aria-label.</summary>
    [HtmlAttributeName("icon-only")]
    public bool IconOnly { get; set; }

    /// <summary>Target attribute for links.</summary>
    public string? Target { get; set; }

    /// <summary>Title / tooltip.</summary>
    public string? Title { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var id = ResolveId();
        var children = await output.GetChildContentAsync();
        var wizard = WizardRole(Wizard);
        var kind = ParseKind(Kind ?? (wizard is "next" or "submit" ? "primary" : null));
        var isLink = !string.IsNullOrWhiteSpace(Href);

        if (wizard is not null)
        {
            ApplyWizardDefaults(wizard);

            if (context.Items.TryGetValue(typeof(MsWizardContext), out var rawWizard) && rawWizard is MsWizardContext wizardForm)
            {
                wizardForm.HasButtons = true;
            }
        }

        var tag = new TagBuilder(isLink ? "a" : "button");
        tag.Attributes["id"] = id;
        tag.AddCssClass(MsHtml.Classes(
            "mat-btn",
            "mat-btn--" + KindClass(kind),
            string.Equals(Size, "sm", StringComparison.OrdinalIgnoreCase) ? "mat-btn--sm" : null,
            string.Equals(Size, "lg", StringComparison.OrdinalIgnoreCase) ? "mat-btn--lg" : null,
            FullWidth ? "mat-btn--block" : null,
            IconOnly ? "mat-btn--icon" : null,
            End ? "mat-btn--end" : null,
            CssClass));

        if (wizard is not null)
        {
            // The script shows Continue, Back and Skip where they belong; the submit button is the one that is there without it.
            tag.Attributes["data-wizard-" + wizard] = "true";

            if (wizard is not "submit")
            {
                tag.Attributes["hidden"] = "hidden";
            }
        }

        if (isLink)
        {
            tag.Attributes["href"] = Disabled ? "#" : Href!;

            if (Disabled)
            {
                tag.Attributes["aria-disabled"] = "true";
                tag.AddCssClass("is-disabled");
            }

            if (!string.IsNullOrWhiteSpace(Target))
            {
                tag.Attributes["target"] = Target!;
                tag.Attributes["rel"] = "noopener";
            }
        }
        else
        {
            tag.Attributes["type"] = string.IsNullOrWhiteSpace(Type) ? "submit" : Type!;

            if (!string.IsNullOrWhiteSpace(Name))
            {
                tag.Attributes["name"] = Name!;
            }

            if (Value is not null)
            {
                tag.Attributes["value"] = Value;
            }

            if (!string.IsNullOrWhiteSpace(Form))
            {
                tag.Attributes["form"] = Form!;
            }

            var formAction = FormAction;

            if (string.IsNullOrWhiteSpace(formAction) && !string.IsNullOrWhiteSpace(Handler))
            {
                var path = ViewContext.HttpContext.Request.Path.Value ?? "/";
                var queryString = ViewContext.HttpContext.Request.QueryString.Value ?? string.Empty;
                var separator = string.IsNullOrEmpty(queryString) ? "?" : "&";
                formAction = path + queryString + separator + "handler=" + Uri.EscapeDataString(Handler!);
            }

            if (!string.IsNullOrWhiteSpace(formAction))
            {
                tag.Attributes["formaction"] = formAction!;
            }

            // Delete and the other buttons that name a handler send the form without the check of the fields (FORM-05).
            if (kind == MsButtonKind.Danger || !string.IsNullOrWhiteSpace(formAction))
            {
                tag.Attributes["formnovalidate"] = "formnovalidate";
            }

            if (Disabled)
            {
                tag.Attributes["disabled"] = "disabled";
            }
        }

        var caption = Label;

        if (string.IsNullOrWhiteSpace(caption) && MsHtml.HasContent(children))
        {
            // The child content comes html encoded; the caption is encoded once more when it is written.
            caption = System.Net.WebUtility.HtmlDecode(children.GetContent().Trim());
        }

        if (!string.IsNullOrWhiteSpace(Confirm))
        {
            // A dialog of MatUi instead of window.confirm (DIALOG-01); the red button names the action.
            tag.Attributes["data-confirm"] = Confirm!;

            if (kind == MsButtonKind.Danger && !string.IsNullOrWhiteSpace(caption))
            {
                tag.Attributes["data-confirm-ok"] = caption!;
            }
        }

        if (!string.IsNullOrWhiteSpace(Title))
        {
            tag.Attributes["title"] = Title!;
        }

        if (!string.IsNullOrWhiteSpace(Icon))
        {
            tag.InnerHtml.AppendHtml(MsHtml.Icon(Icon));
        }

        if (IconOnly)
        {
            if (!string.IsNullOrWhiteSpace(caption))
            {
                tag.Attributes["aria-label"] = caption!;
                tag.Attributes["data-tip"] = caption!;
            }
        }
        else if (!string.IsNullOrWhiteSpace(caption))
        {
            var span = new TagBuilder("span");
            span.InnerHtml.Append(caption!);
            tag.InnerHtml.AppendHtml(span);
        }

        if (!string.IsNullOrWhiteSpace(IconEnd))
        {
            tag.InnerHtml.AppendHtml(MsHtml.Icon(IconEnd));
        }

        MsHtml.CopyAttributes(output, tag);

        if (context.Items.TryGetValue(typeof(MsButtonRowContext), out var raw) && raw is MsButtonRowContext row)
        {
            row.Add(kind, tag, End);
            output.SuppressOutput();
            return;
        }

        output.TagName = null;
        output.Content.SetHtmlContent(tag);
    }

    private static string? WizardRole(string? wizard) => wizard?.Trim().ToLowerInvariant() switch
    {
        null or "" => null,
        "next" or "continue" => "next",
        "back" => "back",
        "skip" => "skip",
        "submit" or "finish" => "submit",
        var other => throw new InvalidOperationException($"ms-button: wizard=\"{other}\" is not a wizard button (next, back, skip, submit).")
    };

    /// <summary>The caption, the icons and the type the toolkit gives a wizard button, where the page does not set them.</summary>
    private void ApplyWizardDefaults(string role)
    {
        Type = role == "submit" ? "submit" : "button";

        switch (role)
        {
            case "next":
                Label ??= "Weiter";
                IconEnd ??= Icon is null ? "arrow-right" : null;
                break;
            case "back":
                Label ??= "Zurück";
                Icon ??= "back";
                break;
            case "skip":
                Label ??= "Überspringen";
                break;
            default:
                Label ??= "Fertig";
                Icon ??= "check";
                break;
        }
    }

    private static MsButtonKind ParseKind(string? kind) => kind?.Trim().ToLowerInvariant() switch
    {
        "primary" or "save" or "positive" => MsButtonKind.Primary,
        "danger" or "delete" or "destructive" => MsButtonKind.Danger,
        "ghost" or "link" => MsButtonKind.Ghost,
        _ => MsButtonKind.Secondary
    };

    private static string KindClass(MsButtonKind kind) => kind switch
    {
        MsButtonKind.Primary => "primary",
        MsButtonKind.Danger => "danger",
        MsButtonKind.Ghost => "ghost",
        _ => "secondary"
    };
}
