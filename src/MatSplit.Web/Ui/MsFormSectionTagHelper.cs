using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// A section of a long form (<c>mat-form__section</c>, FORM-10): the heading and a sentence on the left, the fields on the
/// right; below 900 px the heading goes above the fields. One Save under all sections. The first section has no line above.
/// </summary>
[HtmlTargetElement("ms-form-section")]
public sealed class MsFormSectionTagHelper : MsTagHelperBase
{
    protected override string ControlName => "section";

    /// <summary>The heading of the section ("Sitzungen").</summary>
    public string? Title { get; set; }

    /// <summary>A sentence under the heading: what the fields of this section are about.</summary>
    public string? Text { get; set; }

    /// <summary>
    /// Heading level, 2 by default: a section stands under the h1 of the page. 3 when a titled card or section (an h2)
    /// holds the form.
    /// </summary>
    public int Level { get; set; } = 2;

    /// <summary>2, 3 or 4: the fields in the field grid (<c>mat-form__grid</c>); 1 (default) one below another.</summary>
    public int Columns { get; set; } = 1;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var id = ResolveId();

        // MatUi drops the line above the first section only when it is the first child; in a ms-form the summary comes first.
        var form = context.Items.TryGetValue(typeof(MsFormContext), out var raw) ? raw as MsFormContext : null;
        var first = form is not null && form.Sections++ == 0;

        var children = await output.GetChildContentAsync();

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("id", id);
        MsHtml.AddClass(output, MsHtml.Classes("mat-form__section", first ? "mat-border-0 mat-pt-0" : null, CssClass));

        var head = new TagBuilder("div");
        head.AddCssClass("mat-form__section-head");

        if (!string.IsNullOrWhiteSpace(Title))
        {
            var level = Level is >= 2 and <= 6 ? Level : 2;
            var heading = new TagBuilder("h" + level.ToString(CultureInfo.InvariantCulture));
            heading.Attributes["id"] = id + "-title";
            heading.InnerHtml.Append(Title!);
            head.InnerHtml.AppendHtml(heading);
            output.Attributes.SetAttribute("role", "group");
            output.Attributes.SetAttribute("aria-labelledby", id + "-title");
        }

        if (!string.IsNullOrWhiteSpace(Text))
        {
            var text = new TagBuilder("p");
            text.InnerHtml.Append(Text!);
            head.InnerHtml.AppendHtml(text);
        }

        // The section is a grid of two columns (the head, the fields): the fields go into one block of their own.
        var fields = new TagBuilder("div");
        fields.AddCssClass(Columns >= 2
            ? MsHtml.Classes("mat-form__grid", Columns is 3 or 4 ? "mat-form__grid--" + Columns.ToString(CultureInfo.InvariantCulture) : null)
            : "mat-stack");
        fields.InnerHtml.AppendHtml(children);

        output.Content.Clear();
        output.Content.AppendHtml(head);
        output.Content.AppendHtml(fields);
    }
}

/// <summary>
/// What a ms-form and the controls inside it tell each other: how many sections were already drawn, and which control
/// stands for a name of the model (the summary of the form links its messages there; the fields are drawn before it).
/// </summary>
public sealed class MsFormContext
{
    public int Sections { get; set; }

    /// <summary>The fields of the form by the name the model state knows them by (Input.DisplayName), the first one wins.</summary>
    public Dictionary<string, MsFormField> Fields { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>A field of a form: the id of the control that takes the focus and the label that names it.</summary>
public sealed record MsFormField(string ControlId, string? Label);
