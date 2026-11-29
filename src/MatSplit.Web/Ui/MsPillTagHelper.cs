using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Status pill (<c>mat-pill</c>, TABLE-03): a state in words ("Aktiv", "Wird gelöscht", "Gast"), never a button. Green, amber,
/// red and blue mean the same in every app (COLOR-03), and the text always says the state too (COLOR-04). A count is a
/// <c>mat-badge</c>, a category a <c>mat-tag</c>.
/// </summary>
[HtmlTargetElement("ms-pill", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class MsPillTagHelper : MsTagHelperBase
{
    protected override string ControlName => "pill";

    /// <summary>The state in words; alternatively the child content.</summary>
    public string? Text { get; set; }

    /// <summary>
    /// ok (green), warn (amber), error (red), info (blue), accent, plain (no dot) or busy (a pulsing dot); empty is the
    /// neutral grey pill. success, warning and danger are taken as ok, warn and error. Any other word is an error.
    /// </summary>
    public string? Tone { get; set; }

    /// <summary>Optional icon in front of the text.</summary>
    public string? Icon { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var children = await output.GetChildContentAsync();
        var pill = MsHtml.Pill(Text ?? string.Empty, Tone, Icon);

        if (string.IsNullOrWhiteSpace(Text) && MsHtml.HasContent(children))
        {
            pill.InnerHtml.AppendHtml(children);
        }

        if (!string.IsNullOrWhiteSpace(Id))
        {
            pill.Attributes["id"] = Id!;
        }

        if (!string.IsNullOrWhiteSpace(CssClass))
        {
            pill.AddCssClass(CssClass);
        }

        MsHtml.CopyAttributes(output, pill);

        output.TagName = null;
        output.Content.SetHtmlContent(pill);
    }
}
