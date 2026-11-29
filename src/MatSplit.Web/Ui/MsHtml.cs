using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Small html helpers shared by all ms-* controls. Money formatting uses a hand
/// built NumberFormatInfo so the output stays German even when the process runs
/// with invariant globalization.
/// </summary>
internal static partial class MsHtml
{
    private static readonly NumberFormatInfo MoneyFormat = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberGroupSizes = [3],
        NumberDecimalDigits = 2,
        NegativeSign = "-"
    };

    /// <summary>Formats cents as 1.234,56 EUR using the currency symbol.</summary>
    public static string FormatMoney(long cents, string? currency = "EUR")
    {
        var text = (cents / 100m).ToString("N2", MoneyFormat);
        var symbol = CurrencySymbol(currency);
        return symbol is null ? text : text + "\u00a0" + symbol;
    }

    /// <summary>Formats cents as an invariant decimal, used for input values.</summary>
    public static string FormatDecimalInvariant(long cents)
        => (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    public static string? CurrencySymbol(string? currency) => currency?.ToUpperInvariant() switch
    {
        null or "" => null,
        "EUR" => "\u20ac",
        "USD" => "$",
        "GBP" => "\u00a3",
        "CHF" => "CHF",
        _ => currency
    };

    /// <summary>Joins css class names, skipping empty entries.</summary>
    public static string Classes(params string?[] parts)
        => string.Join(' ', parts.Where(static part => !string.IsNullOrWhiteSpace(part)));

    /// <summary>Adds a css class without losing the classes written by the page.</summary>
    public static void AddClass(TagHelperOutput output, string? cssClass)
    {
        if (string.IsNullOrWhiteSpace(cssClass))
        {
            return;
        }

        if (output.Attributes.TryGetAttribute("class", out var existing))
        {
            var current = existing.Value?.ToString();
            output.Attributes.SetAttribute("class", Classes(cssClass, current));
            return;
        }

        output.Attributes.SetAttribute("class", cssClass);
    }

    /// <summary>Renders html content into a string.</summary>
    public static string Render(IHtmlContent content)
    {
        using var writer = new StringWriter();
        content.WriteTo(writer, HtmlEncoder.Default);
        return writer.ToString();
    }

    /// <summary>True when the child content contains more than whitespace.</summary>
    public static bool HasContent(TagHelperContent? content)
        => content is not null && !content.IsEmptyOrWhiteSpace;

    /// <summary>
    /// Icons of the old MatSplit sprite that the toolkit sprite (matui-icons.svg) knows under another name.
    /// A name that is in neither place is looked up in the app sprite (<c>_AppIcons.cshtml</c>).
    /// </summary>
    private static readonly Dictionary<string, string> ToolkitIcons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["group"] = "users",
        ["receipt"] = "file-text",
        ["history"] = "clock",
        ["admin"] = "shield",
        ["forward"] = "arrow-right",
        ["close"] = "x",
        ["warning"] = "alert",
        ["empty"] = "box",
        ["arrow-left"] = "back",
        ["chart"] = "bar-chart",
        ["profile"] = "user-circle",
        ["cog"] = "settings",
        ["dots"] = "more-horizontal"
    };

    /// <summary>Name of the embedded copy of <c>wwwroot/matui/matui-icons.svg</c> (see MatSplit.Web.csproj).</summary>
    internal const string SpriteResource = "MatSplit.Web.Ui.matui-icons.svg";

    private static readonly Lazy<IReadOnlySet<string>> Toolkit = new(ReadToolkitNames);

    /// <summary>
    /// The icons of the toolkit sprite under their own name: every <c>&lt;symbol id="mat-i-name"&gt;</c> of
    /// <c>matui-icons.svg</c>, read once. The sprite is the one list of what exists, so an icon that comes with a new
    /// MatUi version works without a change here.
    /// </summary>
    public static IReadOnlySet<string> ToolkitNames => Toolkit.Value;

    /// <summary>The id of the symbol an icon name refers to: the toolkit sprite first, the app sprite for what only MatSplit needs.</summary>
    public static string IconId(string name)
    {
        var key = name.Trim();

        if (ToolkitIcons.TryGetValue(key, out var mapped))
        {
            return "mat-i-" + mapped;
        }

        return ToolkitNames.Contains(key) ? "mat-i-" + key : "ms-i-" + key;
    }

    private static IReadOnlySet<string> ReadToolkitNames()
    {
        using var stream = typeof(MsHtml).Assembly.GetManifestResourceStream(SpriteResource)
            ?? throw new InvalidOperationException($"The toolkit sprite is not embedded as {SpriteResource} (MatSplit.Web.csproj).");
        using var reader = new StreamReader(stream);

        return SymbolRegex().Matches(reader.ReadToEnd())
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"<symbol\s+id=""mat-i-([a-z0-9-]+)""")]
    private static partial Regex SymbolRegex();

    /// <summary>
    /// The tones of a status pill (<c>mat-pill--*</c>, TABLE-03). The words of the alert and the stat tones are taken
    /// too (success, warning, danger). An empty tone is the neutral pill; any other word is a mistake of the page.
    /// </summary>
    public static string? PillTone(string? tone, string control) => tone?.Trim().ToLowerInvariant() switch
    {
        null or "" or "default" or "neutral" => null,
        "ok" or "success" => "ok",
        "warn" or "warning" => "warn",
        "error" or "danger" => "error",
        "info" => "info",
        "accent" => "accent",
        "plain" => "plain",
        "busy" => "busy",
        var other => throw new InvalidOperationException(
            $"{control}: tone=\"{other}\" is not a tone of a MatUi pill (ok, warn, error, info, accent, plain, busy).")
    };

    /// <summary>A status pill (<c>span.mat-pill.mat-pill--tone</c>): a state in words, never a button (TABLE-03, COLOR-04).</summary>
    public static TagBuilder Pill(string text, string? tone, string? icon = null, string control = "ms-pill")
    {
        var pill = new TagBuilder("span");
        var resolved = PillTone(tone, control);
        var hasIcon = !string.IsNullOrWhiteSpace(icon);

        // An icon takes the place of the dot: mat-pill--plain drops the dot and keeps the colours of the tone.
        pill.AddCssClass(Classes(
            "mat-pill",
            resolved is null ? null : "mat-pill--" + resolved,
            hasIcon && resolved is not "plain" ? "mat-pill--plain" : null));

        if (hasIcon)
        {
            pill.InnerHtml.AppendHtml(Icon(icon));
        }

        pill.InnerHtml.Append(text);
        return pill;
    }

    /// <summary>Formats cents like <see cref="FormatMoney"/>; with <paramref name="showSign"/> a credit gets a plus (a balance).</summary>
    public static string FormatMoney(long cents, string? currency, bool showSign)
    {
        var text = FormatMoney(cents, currency);
        return showSign && cents > 0 ? "+" + text : text;
    }

    /// <summary>A whole number in German (1.234), used for counts that are shown.</summary>
    public static string FormatCount(long value) => value.ToString("N0", MoneyFormat);

    /// <summary>A count after a caption (<c>mat-badge mat-badge--soft</c>), as in a tab "Mitglieder 5".</summary>
    public static TagBuilder SoftBadge(long count)
    {
        var badge = new TagBuilder("span");
        badge.AddCssClass("mat-badge mat-badge--soft");
        badge.InnerHtml.Append(FormatCount(count));
        return badge;
    }

    /// <summary>
    /// The caption of a tab or a segment: the label (or the child content) as plain text, or in a <c>span</c> when an icon
    /// or a badge stands beside it (the toolkit's own markup).
    /// </summary>
    public static IHtmlContent Caption(string? label, TagHelperContent children, bool wrap)
    {
        IHtmlContent text = !string.IsNullOrWhiteSpace(label) ? new HtmlContentBuilder().Append(label!) : children;

        if (!wrap)
        {
            return text;
        }

        var span = new TagBuilder("span");
        span.InnerHtml.AppendHtml(text);
        return span;
    }

    /// <summary>Builds an inline svg icon that references the sprite symbol; the toolkit sizes it (<c>mat-icon</c>).</summary>
    public static IHtmlContent Icon(string? name, string? extraClass = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return HtmlString.Empty;
        }

        var svg = new TagBuilder("svg");
        svg.AddCssClass(Classes("mat-icon", extraClass));
        svg.Attributes["aria-hidden"] = "true";
        svg.Attributes["focusable"] = "false";

        var use = new TagBuilder("use")
        {
            TagRenderMode = TagRenderMode.Normal
        };
        use.Attributes["href"] = "#" + IconId(name);
        svg.InnerHtml.AppendHtml(use);

        return svg;
    }

    /// <summary>Adds the current query values of the given keys as hidden inputs.</summary>
    public static void AppendPreservedQuery(TagBuilder target, ViewContext viewContext, string? keys)
    {
        if (string.IsNullOrWhiteSpace(keys))
        {
            return;
        }

        var query = viewContext.HttpContext.Request.Query;

        foreach (var key in keys.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!query.TryGetValue(key, out var values))
            {
                continue;
            }

            foreach (var value in values)
            {
                if (value is null)
                {
                    continue;
                }

                var hidden = new TagBuilder("input")
                {
                    TagRenderMode = TagRenderMode.SelfClosing
                };
                hidden.Attributes["type"] = "hidden";
                hidden.Attributes["name"] = key;
                hidden.Attributes["value"] = value;
                target.InnerHtml.AppendHtml(hidden);
            }
        }
    }

    /// <summary>
    /// Copies the attributes the page wrote on a ms-* element (data-*, aria-*,
    /// title, ...) onto the element the control renders. Needed for every control
    /// that replaces its host element with a TagBuilder, otherwise those
    /// attributes would be dropped silently.
    /// </summary>
    public static void CopyAttributes(TagHelperOutput output, TagBuilder target)
    {
        foreach (var attribute in output.Attributes)
        {
            var name = attribute.Name;

            if (string.IsNullOrEmpty(name))
            {
                continue;
            }

            var value = AttributeText(attribute.Value);

            if (string.Equals(name, "class", StringComparison.OrdinalIgnoreCase))
            {
                target.AddCssClass(value);
                continue;
            }

            target.Attributes[name] = value;
        }

        output.Attributes.Clear();
    }

    /// <summary>
    /// Turns a tag helper attribute value into the raw text a TagBuilder expects.
    /// Values that razor already html encoded are decoded once so the TagBuilder
    /// does not encode them twice.
    /// </summary>
    private static string AttributeText(object? value) => value switch
    {
        null => string.Empty,
        string text => text,
        HtmlString html => System.Net.WebUtility.HtmlDecode(html.Value ?? string.Empty),
        IHtmlContent content => System.Net.WebUtility.HtmlDecode(Render(content)),
        _ => value.ToString() ?? string.Empty
    };
}
