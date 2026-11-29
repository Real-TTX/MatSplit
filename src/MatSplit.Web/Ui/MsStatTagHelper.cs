using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// One key figure of a <c>ms-stats</c> strip (<c>mat-stat</c>): the label, the value and a line under it. A tile that leads
/// somewhere is a link (<c>href</c>). A tone tints the tile and draws a bar at its start; the label and the line under the
/// value must still say the state in words (COLOR-04).
/// </summary>
[HtmlTargetElement("ms-stat", TagStructure = TagStructure.NormalOrSelfClosing)]
public sealed class MsStatTagHelper : MsTagHelperBase
{
    protected override string ControlName => "stat";

    /// <summary>What the figure is, for example "Dein Saldo".</summary>
    public string? Label { get; set; }

    /// <summary>The figure as text ("3", "12 von 40"); for money use <see cref="Cents"/> instead.</summary>
    public string? Value { get; set; }

    /// <summary>An amount in cents, formatted like ms-money (1.234,56 €). Wins over <see cref="Value"/>.</summary>
    public long? Cents { get; set; }

    /// <summary>Currency of <see cref="Cents"/>, EUR by default.</summary>
    public string Currency { get; set; } = "EUR";

    /// <summary>With <see cref="Cents"/>: a plus in front of a positive amount (a balance).</summary>
    [HtmlAttributeName("show-sign")]
    public bool ShowSign { get; set; }

    /// <summary>The line under the value ("aus 3 Gruppen", "Details ansehen").</summary>
    public string? Delta { get; set; }

    /// <summary>up or down: the delta gets an arrow and the colour of a rise or a fall (the words still say it).</summary>
    public string? Trend { get; set; }

    /// <summary>Icon at the top right of the tile.</summary>
    public string? Icon { get; set; }

    /// <summary>danger, warning, success, info or accent; empty is the plain tile. Any other word is an error.</summary>
    public string? Tone { get; set; }

    /// <summary>Makes the tile a link.</summary>
    public string? Href { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var children = await output.GetChildContentAsync();
        var isLink = !string.IsNullOrWhiteSpace(Href);
        var tone = ResolveTone(Tone);

        var tile = new TagBuilder(isLink ? "a" : "div");

        if (!string.IsNullOrWhiteSpace(Id))
        {
            tile.Attributes["id"] = Id!;
        }

        tile.AddCssClass(MsHtml.Classes("mat-stat", tone is null ? null : "mat-stat--" + tone, CssClass));

        if (isLink)
        {
            tile.Attributes["href"] = Href!;
        }

        if (!string.IsNullOrWhiteSpace(Icon))
        {
            tile.InnerHtml.AppendHtml(MsHtml.Icon(Icon, "mat-stat__icon"));
        }

        tile.InnerHtml.AppendHtml(Span("mat-stat__label", Label ?? string.Empty));

        var value = Cents.HasValue ? MsHtml.FormatMoney(Cents.Value, Currency, ShowSign) : Value ?? string.Empty;
        tile.InnerHtml.AppendHtml(Span("mat-stat__value", value));

        var trend = Trend?.Trim().ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(Delta))
        {
            if (trend is "up" or "down")
            {
                var delta = new TagBuilder("span");
                delta.AddCssClass("mat-stat__delta mat-stat__delta--" + trend);
                delta.InnerHtml.AppendHtml(MsHtml.Icon(trend == "up" ? "arrow-up" : "arrow-down"));
                delta.InnerHtml.AppendHtml(Span(null, Delta!));
                tile.InnerHtml.AppendHtml(delta);
            }
            else
            {
                tile.InnerHtml.AppendHtml(Span("mat-stat__delta", Delta!));
            }
        }

        if (MsHtml.HasContent(children))
        {
            tile.InnerHtml.AppendHtml(children);
        }

        MsHtml.CopyAttributes(output, tile);
        output.TagName = null;
        output.Content.SetHtmlContent(tile);
    }

    private static TagBuilder Span(string? cssClass, string text)
    {
        var span = new TagBuilder("span");

        if (!string.IsNullOrEmpty(cssClass))
        {
            span.AddCssClass(cssClass);
        }

        span.InnerHtml.Append(text);
        return span;
    }

    private static string? ResolveTone(string? tone) => tone?.Trim().ToLowerInvariant() switch
    {
        null or "" or "default" => null,
        "danger" or "error" => "danger",
        "warning" or "warn" => "warning",
        "success" or "ok" => "success",
        "info" => "info",
        "accent" => "accent",
        var other => throw new InvalidOperationException(
            $"ms-stat: tone=\"{other}\" is not a tone of a MatUi stat (danger, warning, success, info, accent).")
    };
}
