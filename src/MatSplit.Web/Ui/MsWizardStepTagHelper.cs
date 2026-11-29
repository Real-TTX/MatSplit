using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// One step of a <c>ms-form wizard="true"</c> (<c>section.mat-wizard__step</c>, FORM-26): a title with an icon, a sentence
/// that says what the step is for, and its fields. The script of MatUi shows one step at a time and checks its fields before
/// Continue; without the script every step is shown and the form still works. All fields of all steps are posted.
/// </summary>
[HtmlTargetElement("ms-wizard-step", ParentTag = "ms-form")]
public sealed class MsWizardStepTagHelper : MsTagHelperBase
{
    protected override string ControlName => "step";

    /// <summary>The short name of the step in the status line ("Schritt 2 von 4: Währung") and the bar.</summary>
    public string? Label { get; set; }

    /// <summary>The heading of the step; the label by default.</summary>
    public string? Title { get; set; }

    /// <summary>Icon in front of the heading.</summary>
    public string? Icon { get; set; }

    /// <summary>One or two sentences under the heading: what the step is for, what can be changed later.</summary>
    public string? Text { get; set; }

    /// <summary>The step can be skipped (<c>data-optional</c>): the script offers Skip on it and checks nothing then.</summary>
    public bool Optional { get; set; }

    /// <summary>Heading level of the step title, 2 by default (the page has the h1).</summary>
    public int Level { get; set; } = 2;

    /// <summary>2, 3 or 4: the fields of the step in the field grid (<c>mat-form__grid</c>), one column below 700 px.</summary>
    public int Columns { get; set; } = 1;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var wizard = context.Items.TryGetValue(typeof(MsWizardContext), out var raw) ? raw as MsWizardContext : null;

        if (wizard is null)
        {
            throw new InvalidOperationException("ms-wizard-step belongs into a <ms-form wizard=\"true\">.");
        }

        var number = wizard.Steps.Count + 1;

        if (string.IsNullOrWhiteSpace(Id))
        {
            Id = wizard.FormId + "-step" + number.ToString(CultureInfo.InvariantCulture);
        }

        var id = ResolveId();
        var children = await output.GetChildContentAsync();
        var label = !string.IsNullOrWhiteSpace(Label) ? Label!.Trim() : Title?.Trim() ?? "Schritt " + number.ToString(CultureInfo.InvariantCulture);
        var title = !string.IsNullOrWhiteSpace(Title) ? Title!.Trim() : label;

        var step = new TagBuilder("section");
        step.Attributes["id"] = id;
        step.AddCssClass(MsHtml.Classes("mat-wizard__step", CssClass));
        step.Attributes["data-label"] = label;

        if (Optional)
        {
            step.Attributes["data-optional"] = "true";
        }

        step.Attributes["aria-labelledby"] = id + "-title";

        var level = Level is >= 2 and <= 6 ? Level : 2;
        var heading = new TagBuilder("h" + level.ToString(CultureInfo.InvariantCulture));
        heading.AddCssClass("mat-wizard__title");
        heading.Attributes["id"] = id + "-title";

        if (!string.IsNullOrWhiteSpace(Icon))
        {
            heading.InnerHtml.AppendHtml(MsHtml.Icon(Icon));
        }

        var headingText = new TagBuilder("span");
        headingText.InnerHtml.Append(title);
        heading.InnerHtml.AppendHtml(headingText);
        step.InnerHtml.AppendHtml(heading);

        if (!string.IsNullOrWhiteSpace(Text))
        {
            var text = new TagBuilder("p");
            text.AddCssClass("mat-wizard__text");
            text.InnerHtml.Append(Text!);
            step.InnerHtml.AppendHtml(text);
        }

        if (Columns >= 2)
        {
            var grid = new TagBuilder("div");
            grid.AddCssClass(MsHtml.Classes("mat-form__grid", Columns is 3 or 4 ? "mat-form__grid--" + Columns.ToString(CultureInfo.InvariantCulture) : null));
            grid.InnerHtml.AppendHtml(children);
            step.InnerHtml.AppendHtml(grid);
        }
        else
        {
            step.InnerHtml.AppendHtml(children);
        }

        MsHtml.CopyAttributes(output, step);
        wizard.Steps.Add(new MsWizardStep(label, Optional, step));
        output.SuppressOutput();
    }
}
