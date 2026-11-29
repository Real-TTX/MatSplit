using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Form wrapper for the edit pages (<c>mat-form</c>). Adds the antiforgery token, the validation
/// summary and, for two columns, the field grid. Children are ms-field and ms-button-row elements
/// and are rendered in markup order. MatUi validates the form on submit and writes the messages
/// (<c>data-msg-*</c> of the fields) itself.
/// </summary>
[HtmlTargetElement("ms-form")]
public sealed class MsFormTagHelper : MsTagHelperBase
{
    private readonly IAntiforgery _antiforgery;

    public MsFormTagHelper(IAntiforgery antiforgery) => _antiforgery = antiforgery;

    protected override string ControlName => "form";

    /// <summary>Form target, defaults to the current url.</summary>
    public string? Action { get; set; }

    /// <summary>Http method, post by default.</summary>
    public string Method { get; set; } = "post";

    /// <summary>Named razor page handler, appended as ?handler=.</summary>
    public string? Handler { get; set; }

    /// <summary>Set to true when the form contains a file input.</summary>
    public bool HasFiles { get; set; }

    /// <summary>Explicit enctype, overrides has-files.</summary>
    public string? Enctype { get; set; }

    /// <summary>Renders the antiforgery token, on by default for post forms.</summary>
    public bool Antiforgery { get; set; } = true;

    /// <summary>all, modelonly or none.</summary>
    public string ValidationSummary { get; set; } = "all";

    /// <summary>Number of columns of the field grid (1 or 2).</summary>
    public int Columns { get; set; } = 1;

    /// <summary>Switches the client side validation off completely.</summary>
    public bool NoValidate { get; set; }

    /// <summary>Value of the autocomplete attribute.</summary>
    public string? Autocomplete { get; set; }

    /// <summary>
    /// A set-up of several steps in one form (FORM-26, <c>data-wizard</c>): the children are <c>ms-wizard-step</c>s, the form
    /// draws the status line ("Schritt 1 von 3: Gruppe"), the bar of the steps and the row of buttons (Weiter, Fertig,
    /// Überspringen, Zurück and, with <see cref="CancelUrl"/>, the way out). The script of MatUi shows one step at a time.
    /// </summary>
    public bool Wizard { get; set; }

    /// <summary>Wizard: a heading above the status line (an h2); leave it out under the h1 of a page that says the same.</summary>
    [HtmlAttributeName("wizard-title")]
    public string? WizardTitle { get; set; }

    /// <summary>Wizard: the step shown first, counted from 1 (<c>data-start</c>); a step with an error is shown first anyway.</summary>
    [HtmlAttributeName("wizard-start")]
    public int? WizardStart { get; set; }

    /// <summary>Wizard: the caption of the button that sends the form on the last step ("Gruppe anlegen"); "Fertig" by default.</summary>
    [HtmlAttributeName("submit-label")]
    public string SubmitLabel { get; set; } = "Fertig";

    /// <summary>Wizard: the icon of the submit button, check by default.</summary>
    [HtmlAttributeName("submit-icon")]
    public string SubmitIcon { get; set; } = "check";

    /// <summary>Wizard: where the way out ("Abbrechen", a ghost button at the far end) leads; without it there is none.</summary>
    [HtmlAttributeName("cancel-url")]
    public string? CancelUrl { get; set; }

    /// <summary>Wizard: the caption of the way out.</summary>
    [HtmlAttributeName("cancel-label")]
    public string CancelLabel { get; set; } = "Abbrechen";

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var id = ResolveId();
        var form = new MsFormContext();
        context.Items[typeof(MsFormContext)] = form;
        var wizard = Wizard ? new MsWizardContext(id) : null;

        if (wizard is not null)
        {
            context.Items[typeof(MsWizardContext)] = wizard;
        }

        var children = await output.GetChildContentAsync();
        var method = string.IsNullOrWhiteSpace(Method) ? "post" : Method.ToLowerInvariant();
        var isPost = string.Equals(method, "post", StringComparison.Ordinal);

        output.TagName = "form";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("id", id);
        output.Attributes.SetAttribute("method", method);
        MsHtml.AddClass(output, MsHtml.Classes("mat-form", wizard is null ? null : "mat-wizard", CssClass));

        if (wizard is not null)
        {
            output.Attributes.SetAttribute("data-wizard", "true");

            if (WizardStart is > 1)
            {
                output.Attributes.SetAttribute("data-start", WizardStart.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        var action = Action;

        if (!string.IsNullOrWhiteSpace(Handler))
        {
            var basePath = string.IsNullOrWhiteSpace(action)
                ? ViewContext.HttpContext.Request.Path.Value ?? "/"
                : action!;
            var separator = basePath.Contains('?', StringComparison.Ordinal) ? "&" : "?";
            action = basePath + separator + "handler=" + Uri.EscapeDataString(Handler!);
        }

        if (!string.IsNullOrWhiteSpace(action))
        {
            output.Attributes.SetAttribute("action", action!);
        }

        var enctype = Enctype;

        if (string.IsNullOrWhiteSpace(enctype) && HasFiles)
        {
            enctype = "multipart/form-data";
        }

        if (!string.IsNullOrWhiteSpace(enctype))
        {
            output.Attributes.SetAttribute("enctype", enctype!);
        }

        // The native bubbles are always off: MatUi checks the same rules, in German, and feeds the summary.
        output.Attributes.SetAttribute("novalidate", "novalidate");

        if (NoValidate)
        {
            // Opt out of the check of MatUi for this form (only forms with mat-form or data-validate are checked).
            output.Attributes.SetAttribute("data-ms-novalidate", "true");
        }

        if (!string.IsNullOrWhiteSpace(Autocomplete))
        {
            output.Attributes.SetAttribute("autocomplete", Autocomplete!);
        }

        var mode = ValidationSummary?.Trim().ToLowerInvariant() ?? "all";

        // The children are drawn above (GetChildContentAsync), so every ms-field has told the form which control it is.
        if (!string.Equals(mode, "none", StringComparison.Ordinal))
        {
            output.PreContent.AppendHtml(BuildSummary(id, string.Equals(mode, "modelonly", StringComparison.Ordinal), form));
        }

        if (wizard is not null)
        {
            output.Content.SetHtmlContent(BuildWizard(id, wizard, children));
        }
        else if (Columns >= 2)
        {
            var grid = new TagBuilder("div");
            grid.AddCssClass("mat-form__grid");
            grid.InnerHtml.AppendHtml(children);
            output.Content.SetHtmlContent(grid);
        }
        else
        {
            output.Content.SetHtmlContent(children);
        }

        if (isPost && Antiforgery)
        {
            var tokens = _antiforgery.GetAndStoreTokens(ViewContext.HttpContext);
            var hidden = new TagBuilder("input")
            {
                TagRenderMode = TagRenderMode.SelfClosing
            };
            hidden.Attributes["type"] = "hidden";
            hidden.Attributes["name"] = tokens.FormFieldName;
            hidden.Attributes["value"] = tokens.RequestToken ?? string.Empty;
            output.PostContent.AppendHtml(hidden);
        }
    }

    /// <summary>
    /// The inside of a wizard (FORM-26), as MatUi draws it: the head with the status line, the bar of the steps, the steps,
    /// what else the form holds (hidden fields, the page's own buttons) and the row of buttons. The bar and the status are
    /// drawn for the first step; the script moves them along.
    /// </summary>
    private HtmlContentBuilder BuildWizard(string id, MsWizardContext wizard, TagHelperContent children)
    {
        var content = new HtmlContentBuilder();
        var steps = wizard.Steps;
        var count = steps.Count;
        var current = Math.Clamp(WizardStart ?? 1, 1, Math.Max(1, count));
        string N(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var head = new TagBuilder("div");
        head.AddCssClass("mat-wizard__head");

        if (!string.IsNullOrWhiteSpace(WizardTitle))
        {
            var title = new TagBuilder("h2");
            title.InnerHtml.Append(WizardTitle!);
            head.InnerHtml.AppendHtml(title);
        }

        var status = new TagBuilder("p");
        status.AddCssClass("mat-muted");
        status.Attributes["id"] = id + "-status";
        status.Attributes["data-wizard-status"] = "true";
        status.InnerHtml.Append(count == 0 ? string.Empty : $"Schritt {N(current)} von {N(count)}: {steps[current - 1].Label}");
        head.InnerHtml.AppendHtml(status);
        content.AppendHtml(head);

        var bar = new TagBuilder("ol");
        bar.AddCssClass("mat-steps");
        bar.Attributes["aria-label"] = "Fortschritt";

        for (var index = 1; index <= count; index++)
        {
            var item = new TagBuilder("li");
            var spoken = $"Schritt {N(index)}, {steps[index - 1].Label}";

            if (index < current)
            {
                item.AddCssClass("is-done");
                spoken += ", erledigt";
            }
            else if (index == current)
            {
                item.AddCssClass("is-active");
                item.Attributes["aria-current"] = "step";
                spoken += ", aktuell";
            }

            var hidden = new TagBuilder("span");
            hidden.AddCssClass("mat-sr-only");
            hidden.InnerHtml.Append(spoken);
            item.InnerHtml.AppendHtml(hidden);
            bar.InnerHtml.AppendHtml(item);
        }

        content.AppendHtml(bar);

        foreach (var step in steps)
        {
            content.AppendHtml(step.Html);
        }

        content.AppendHtml(children);

        if (!wizard.HasButtons)
        {
            content.AppendHtml(BuildWizardActions(id, steps.Any(static step => step.Optional)));
        }

        return content;
    }

    /// <summary>Weiter, Fertig, Überspringen, Zurück, a spacer and the way out: the fixed order of the toolkit's row.</summary>
    private TagBuilder BuildWizardActions(string id, bool anyOptional)
    {
        var row = new TagBuilder("div");
        row.AddCssClass("mat-btn-row mat-wizard__actions");
        row.Attributes["id"] = id + "-actions";

        row.InnerHtml.AppendHtml(WizardButton(id + "-next", "button", "mat-btn mat-btn--primary", "data-wizard-next", null, "Weiter", "arrow-right"));
        row.InnerHtml.AppendHtml(WizardButton(id + "-submit", "submit", "mat-btn mat-btn--primary", "data-wizard-submit", SubmitIcon, SubmitLabel, null));

        if (anyOptional)
        {
            row.InnerHtml.AppendHtml(WizardButton(id + "-skip", "button", "mat-btn mat-btn--secondary", "data-wizard-skip", null, "Überspringen", null));
        }

        row.InnerHtml.AppendHtml(WizardButton(id + "-back", "button", "mat-btn mat-btn--secondary", "data-wizard-back", "back", "Zurück", null));

        if (!string.IsNullOrWhiteSpace(CancelUrl))
        {
            var spacer = new TagBuilder("span");
            spacer.AddCssClass("mat-btn-row__spacer");
            row.InnerHtml.AppendHtml(spacer);

            var cancel = new TagBuilder("a");
            cancel.AddCssClass("mat-btn mat-btn--ghost mat-btn--end");
            cancel.Attributes["id"] = id + "-cancel";
            cancel.Attributes["href"] = CancelUrl!;
            cancel.InnerHtml.AppendHtml(MsHtml.Icon("x"));
            var caption = new TagBuilder("span");
            caption.InnerHtml.Append(CancelLabel);
            cancel.InnerHtml.AppendHtml(caption);
            row.InnerHtml.AppendHtml(cancel);
        }

        return row;
    }

    private static TagBuilder WizardButton(string id, string type, string cssClass, string role, string? icon, string label, string? iconEnd)
    {
        var button = new TagBuilder("button");
        button.Attributes["type"] = type;
        button.Attributes["id"] = id;
        button.AddCssClass(cssClass);
        button.Attributes[role] = "true";

        // Continue, Skip and Back are shown by the script where they belong; without it the steps are all shown and the submit button sends.
        if (!string.Equals(role, "data-wizard-submit", StringComparison.Ordinal))
        {
            button.Attributes["hidden"] = "hidden";
        }

        if (!string.IsNullOrWhiteSpace(icon))
        {
            button.InnerHtml.AppendHtml(MsHtml.Icon(icon));
        }

        var caption = new TagBuilder("span");
        caption.InnerHtml.Append(label);
        button.InnerHtml.AppendHtml(caption);

        if (!string.IsNullOrWhiteSpace(iconEnd))
        {
            button.InnerHtml.AppendHtml(MsHtml.Icon(iconEnd));
        }

        return button;
    }

    /// <summary>
    /// The summary at the top of the form (FORM-03): an alert that lists what the server did not accept. A message about a
    /// field of the form is a link to its control ("Label: message"), as MatUi writes the same box on submit; MatUi moves
    /// the focus there when the link is followed. A message about the whole form, or a field the form does not show, is text.
    /// </summary>
    private TagBuilder BuildSummary(string id, bool modelOnly, MsFormContext form)
    {
        var errors = new List<(string Key, string Message)>();

        foreach (var (key, entry) in ViewContext.ViewData.ModelState)
        {
            if (modelOnly && !string.IsNullOrEmpty(key))
            {
                continue;
            }

            foreach (var error in entry.Errors)
            {
                if (!string.IsNullOrWhiteSpace(error.ErrorMessage))
                {
                    errors.Add((key, error.ErrorMessage));
                }
            }
        }

        var box = new TagBuilder("div");
        box.AddCssClass("mat-alert mat-alert--danger");
        box.Attributes["id"] = id + "-summary";
        box.Attributes["role"] = "alert";
        box.Attributes["data-validation-summary"] = "true";

        if (errors.Count == 0)
        {
            box.Attributes["hidden"] = "hidden";
        }

        box.InnerHtml.AppendHtml(MsHtml.Icon("x-circle"));

        var body = new TagBuilder("div");
        body.AddCssClass("mat-alert__body");

        var title = new TagBuilder("strong");
        title.InnerHtml.Append("Bitte prüfe die Eingaben.");
        body.InnerHtml.AppendHtml(title);

        var list = new TagBuilder("ul");
        list.AddCssClass("mat-alert__list");

        foreach (var (key, message) in errors)
        {
            var item = new TagBuilder("li");

            if (!string.IsNullOrEmpty(key) && form.Fields.TryGetValue(key, out var field))
            {
                var link = new TagBuilder("a");
                link.Attributes["href"] = "#" + field.ControlId;
                link.InnerHtml.Append(string.IsNullOrWhiteSpace(field.Label) ? message : field.Label.Trim() + ": " + message);
                item.InnerHtml.AppendHtml(link);
            }
            else
            {
                item.InnerHtml.Append(message);
            }

            list.InnerHtml.AppendHtml(item);
        }

        body.InnerHtml.AppendHtml(list);
        box.InnerHtml.AppendHtml(body);
        return box;
    }
}
