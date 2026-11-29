using System.Globalization;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace MatSplit.Web.Ui;

/// <summary>
/// Label, input, hint and validation message as one MatUi field (<c>mat-field</c>). Bind it either with
/// for="Input.Name" (model binding, display name and the messages of the validation attributes come from
/// the model) or with name/value for filter fields. Supports progressive disclosure through
/// depends-on / depends-value (<c>data-show-if</c> of MatUi).
/// </summary>
[HtmlTargetElement("ms-field")]
public sealed class MsFieldTagHelper : MsTagHelperBase
{
    private readonly IHtmlGenerator _generator;
    private string? _toolbarFormId;

    /// <summary>The control stands in an input group (addon, currency, copy button): the group carries the size then.</summary>
    private bool _grouped;

    /// <summary>The element a bare field puts its class and attributes on when it is not the outermost one (the box of a checkbox).</summary>
    private TagBuilder? _bareRoot;

    /// <summary>The server refused the value of the field: the control is aria-invalid, as MatUi marks a field it refuses.</summary>
    private bool _invalid;

    /// <summary>The control has the focus when the page loads (autofocus): the first field with an error, else the one that asks for it.</summary>
    private bool _autofocus;

    /// <summary>The messages of the page for the rules of the control (data-msg-required ...): MatUi reads them from the control.</summary>
    private readonly Dictionary<string, string> _messages = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The key in the items of the request under which the first field with an error claimed the focus of the page.</summary>
    private static readonly object FocusClaim = new();

    public MsFieldTagHelper(IHtmlGenerator generator) => _generator = generator;

    protected override string ControlName => "field";

    /// <summary>Model expression, e.g. for="Input.Description".</summary>
    [HtmlAttributeName("for")]
    public ModelExpression? For { get; set; }

    /// <summary>Explicit form field name, required when for is not used.</summary>
    public string? Name { get; set; }

    /// <summary>
    /// text, textarea, select, checkbox, switch, radio, choices, file, money, number, date, datetime,
    /// time, email, password, tel, url, search, color, hidden or static. MatUi draws the controls:
    /// date and time are pickers, number a stepper, file an upload, password has the eye, choices are cards to choose from.
    /// </summary>
    public string Type { get; set; } = "text";

    /// <summary>Label text, falls back to the display name of the model property.</summary>
    public string? Label { get; set; }

    /// <summary>Renders the label for screen readers only.</summary>
    public bool LabelHidden { get; set; }

    /// <summary>Explicit value, overrides the model value.</summary>
    public string? Value { get; set; }

    /// <summary>Help text below the input.</summary>
    public string? Hint { get; set; }

    public string? Placeholder { get; set; }

    public bool Required { get; set; }

    /// <summary>
    /// The field is not required although its model property is (a non nullable value type is required for the model
    /// binder). For a field the server asks for only in some cases, such as the user a member is taken from.
    /// </summary>
    public bool Optional { get; set; }

    [HtmlAttributeName("readonly")]
    public bool ReadOnly { get; set; }

    public bool Disabled { get; set; }

    public bool Multiple { get; set; }

    public bool Autofocus { get; set; }

    public string? Autocomplete { get; set; }

    [HtmlAttributeName("input-mode")]
    public string? InputMode { get; set; }

    public string? Pattern { get; set; }

    public string? Min { get; set; }

    public string? Max { get; set; }

    public string? Step { get; set; }

    [HtmlAttributeName("max-length")]
    public int? MaxLength { get; set; }

    public int Rows { get; set; } = 4;

    /// <summary>Options for type="select", "radio" and "choices".</summary>
    public IEnumerable<SelectListItem>? Items { get; set; }

    /// <summary>The same as <see cref="Items"/>, under the name of the select tag helper of ASP.NET.</summary>
    [HtmlAttributeName("asp-items")]
    public IEnumerable<SelectListItem>? AspItems { get; set; }

    /// <summary>
    /// Options with a line of explanation and an icon for type="choices" and "radio", and for a picker select (the hint is
    /// the description of an option). Wins over <see cref="Items"/>.
    /// </summary>
    public IEnumerable<MsChoice>? Choices { get; set; }

    /// <summary>Placeholder option for type="select"; the placeholder of a picker select.</summary>
    [HtmlAttributeName("option-label")]
    public string? OptionLabel { get; set; }

    /// <summary>type="radio": the radios in one line (<c>mat-checks--inline</c>), for two or three short choices.</summary>
    public bool Inline { get; set; }

    /// <summary>sm or lg: a small field for a toolbar or a row, a large one for the main field of a page (the amount).</summary>
    public string? Size { get; set; }

    /// <summary>
    /// A button "Kopieren" attached to the field (<c>data-copy</c>), for a value that is shown to be copied: a link, a key.
    /// For type="static" the value is drawn as a read-only field; use it with readonly on a text field that is posted.
    /// </summary>
    public bool Copy { get; set; }

    /// <summary>Caption of the copy button.</summary>
    [HtmlAttributeName("copy-label")]
    public string CopyLabel { get; set; } = "Kopieren";

    /// <summary>The value in the mono font (a key, a link, a code).</summary>
    public bool Mono { get; set; }

    /// <summary>
    /// type="select" drawn as the picker of MatUi (FORM-15, <c>data-picker="select"</c>): options with a description and a
    /// picture (<see cref="Choices"/>), a search with <see cref="Search"/>.
    /// </summary>
    public bool Picker { get; set; }

    /// <summary>
    /// type="select": the options are searched on the server (FORM-25, <c>data-source-url</c>): the script asks
    /// GET url?q=text&amp;page=n and the answer is { items: [ { value, name, description } ], more, total }. The markup carries
    /// only the chosen option, so pass the chosen one in <see cref="Items"/> or <see cref="Choices"/>. Implies <see cref="Picker"/>.
    /// </summary>
    [HtmlAttributeName("source-url")]
    public string? SourceUrl { get; set; }

    /// <summary>With <see cref="SourceUrl"/>: names of other fields of the form that are sent along (<c>data-source-with</c>).</summary>
    [HtmlAttributeName("source-with")]
    public string? SourceWith { get; set; }

    /// <summary>A picker select with a search field in its panel (<c>data-search</c>), for more than about ten options.</summary>
    public bool Search { get; set; }

    /// <summary>A picker (select, date, time) with a button that clears it; by default when the field is not required.</summary>
    public bool? Clearable { get; set; }

    /// <summary>
    /// Only the control, without the field around it (no label above, no hint, no line for the message): for a field in a
    /// row of a list (<c>mat-item--field</c>). The label is kept for screen readers (a hidden label, or the aria-label of a
    /// checkbox); class and further attributes go onto the control.
    /// </summary>
    public bool Bare { get; set; }

    /// <summary>Accept filter for type="file", e.g. image/*.</summary>
    public string? Accept { get; set; }

    /// <summary>Capture mode for type="file", e.g. environment for the rear camera.</summary>
    public string? Capture { get; set; }

    /// <summary>Largest file for type="file" as MatUi reads it, e.g. 10MB (data-max-size of the upload).</summary>
    [HtmlAttributeName("max-size")]
    public string? MaxSize { get; set; }

    /// <summary>type="file": an image on the clipboard can be pasted into the upload (data-paste).</summary>
    public bool Paste { get; set; }

    /// <summary>Checked state for type="checkbox" without model binding.</summary>
    [HtmlAttributeName("checked")]
    public bool IsChecked { get; set; }

    /// <summary>Currency symbol used as suffix for type="money".</summary>
    public string Currency { get; set; } = "EUR";

    /// <summary>Static text or prefix shown in front of the input.</summary>
    public string? Prefix { get; set; }

    /// <summary>Unit shown behind the input.</summary>
    public string? Suffix { get; set; }

    /// <summary>Field grid: makes the field span all columns.</summary>
    [HtmlAttributeName("full-width")]
    public bool FullWidth { get; set; }

    /// <summary>Name of the field this field depends on (progressive disclosure).</summary>
    [HtmlAttributeName("depends-on")]
    public string? DependsOn { get; set; }

    /// <summary>
    /// Value (or comma separated values) the master field must have. Use "true"
    /// for checkboxes and "*" for any non empty value.
    /// </summary>
    [HtmlAttributeName("depends-value")]
    public string? DependsValue { get; set; }

    /// <summary>Suppresses the validation message element.</summary>
    [HtmlAttributeName("no-validation")]
    public bool NoValidation { get; set; }

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        var id = ResolveId();
        var type = (Type ?? "text").Trim().ToLowerInvariant();
        var name = ResolveName(id);
        var children = await output.GetChildContentAsync();

        // In a toolbar the field belongs to the GET form of the bar and is placed by the toolbar.
        var toolbar = context.Items.TryGetValue(typeof(MsToolbarContext), out var rawToolbar) ? rawToolbar as MsToolbarContext : null;
        _toolbarFormId = toolbar?.FormId;
        Items ??= AspItems;

        if (type is "select" && !string.IsNullOrWhiteSpace(SourceUrl))
        {
            Picker = true;
        }

        output.TagName = null;

        if (string.Equals(type, "hidden", StringComparison.Ordinal))
        {
            output.Content.SetHtmlContent(BuildHidden(id, name));
            return;
        }

        var fieldName = For?.Name ?? name;
        var modelError = ModelError(fieldName);
        var isGroup = type is "choices" or "radio";
        var isStatic = string.Equals(type, "static", StringComparison.Ordinal);
        TakeMessages(output);

        // FORM-24 / A11Y-04: a value the server refused is marked at the control, and the first such field has the focus.
        _invalid = modelError is not null && !isStatic;
        _autofocus = ResolveAutofocus(toolbar is null && !Disabled && !ReadOnly);

        // A group of radios is a fieldset whose legend names it (a screen reader says the legend with every choice).
        var wrapper = new TagBuilder(isGroup ? "fieldset" : "div");
        wrapper.Attributes["id"] = id + "-field";
        wrapper.AddCssClass(MsHtml.Classes(
            "mat-field",
            isGroup ? "mat-fieldset" : null,
            FullWidth ? "mat-field--full" : null,
            modelError is null ? null : "is-invalid",
            Bare ? null : CssClass));

        if (!string.IsNullOrWhiteSpace(DependsOn))
        {
            // MatUi shows the field while the master field has the value and disables it while it is hidden.
            wrapper.Attributes["data-show-if"] = DependsOn!;
            wrapper.Attributes["data-show-value"] = DependsValue ?? "*";
            wrapper.Attributes["hidden"] = "hidden";
        }

        var isCheckbox = type is "checkbox" or "switch";
        var labelText = ResolveLabel();

        // The summary of the form links a message of the server to the control it is about.
        if (!isStatic && context.Items.TryGetValue(typeof(MsFormContext), out var rawForm) && rawForm is MsFormContext form)
        {
            form.Fields.TryAdd(fieldName, new MsFormField(ControlId(id, type), labelText));
        }

        // A non nullable bool is "required" for the model binder, but a cleared
        // checkbox is a perfectly valid value - never mark it with an asterisk.
        var showRequiredMarker = Required || (!isCheckbox && !Optional && For?.Metadata.IsRequired == true);

        if (isGroup && !string.IsNullOrWhiteSpace(labelText))
        {
            wrapper.InnerHtml.AppendHtml(BuildLegend(id, labelText!, showRequiredMarker));
        }
        else if (!isCheckbox && !isGroup && !Bare && !string.IsNullOrWhiteSpace(labelText))
        {
            wrapper.InnerHtml.AppendHtml(BuildLabel(id, labelText!, showRequiredMarker));
        }

        // The stepper of a number shows its unit itself (data-unit), it is never put into an input group.
        var suffix = string.Equals(type, "number", StringComparison.Ordinal) ? null : ResolveSuffix(type);
        var copy = Copy && CanCopy(type);
        _grouped = !isGroup && !isCheckbox && (!string.IsNullOrWhiteSpace(Prefix) || !string.IsNullOrWhiteSpace(suffix) || copy);

        var input = BuildInput(id, name, type, children, labelText, showRequiredMarker);
        IHtmlContent control = input;

        if (_grouped)
        {
            var group = new TagBuilder("div");
            group.AddCssClass(MsHtml.Classes("mat-input-group", SizeName() is { } size ? "mat-input-group--" + size : null));

            if (!string.IsNullOrWhiteSpace(Prefix))
            {
                group.InnerHtml.AppendHtml(Addon(Prefix!));
            }

            group.InnerHtml.AppendHtml(input);

            if (!string.IsNullOrWhiteSpace(suffix))
            {
                group.InnerHtml.AppendHtml(Addon(suffix!));
            }

            if (copy)
            {
                group.InnerHtml.AppendHtml(CopyButton(id));
            }

            control = group;
        }

        if (Bare)
        {
            output.Content.SetHtmlContent(BuildBare(output, id, type, labelText, control));
            return;
        }

        wrapper.InnerHtml.AppendHtml(control);

        if (!string.IsNullOrWhiteSpace(Hint))
        {
            var hint = new TagBuilder("span");
            hint.AddCssClass("mat-hint");
            hint.Attributes["id"] = id + "-hint";
            hint.InnerHtml.Append(Hint!);
            wrapper.InnerHtml.AppendHtml(hint);
        }

        if (!NoValidation && !isStatic)
        {
            // The reserved line under the field: the server writes the model error here, MatUi the client side one.
            var error = new TagBuilder("span");
            error.AddCssClass("mat-error");
            error.Attributes["id"] = id + "-error";
            error.Attributes["aria-live"] = "polite";

            if (modelError is not null)
            {
                error.InnerHtml.Append(modelError);
            }

            wrapper.InnerHtml.AppendHtml(error);
        }

        MsHtml.CopyAttributes(output, wrapper);

        if (toolbar is not null)
        {
            toolbar.Fields.Add(new MsToolbarField(id, name, labelText ?? name, type, Placeholder, wrapper, Items?.ToList()));
            output.SuppressOutput();
            return;
        }

        output.Content.SetHtmlContent(wrapper);
    }

    /// <summary>sm or lg, null for the default size.</summary>
    private string? SizeName() => Size?.Trim().ToLowerInvariant() switch
    {
        null or "" or "md" => null,
        "sm" => "sm",
        "lg" => "lg",
        var other => throw new InvalidOperationException($"ms-field: size=\"{other}\" is not a MatUi field size (sm, lg).")
    };

    /// <summary>A value that is a line of text can get a copy button; a choice, a picker or a file cannot.</summary>
    private static bool CanCopy(string type) => type is "text" or "static" or "url" or "email" or "tel" or "search" or "money";

    /// <summary>The button of an input group that copies the field (<c>data-copy="#id"</c>); MatUi says "Kopiert" in its tip.</summary>
    private TagBuilder CopyButton(string id)
    {
        var button = new TagBuilder("button");
        button.AddCssClass("mat-btn mat-btn--secondary");
        button.Attributes["type"] = "button";
        button.Attributes["id"] = id + "-copy";
        button.Attributes["data-copy"] = "#" + id;
        button.InnerHtml.AppendHtml(MsHtml.Icon("copy"));

        var caption = new TagBuilder("span");
        caption.InnerHtml.Append(CopyLabel);
        button.InnerHtml.AppendHtml(caption);
        return button;
    }

    /// <summary>
    /// The control without its field (bare): a hidden label for screen readers and the summary of the form, then the control.
    /// A checkbox takes its name as aria-label (it usually sits in a row that is its label). Class, depends-on and the
    /// further attributes go onto the control.
    /// </summary>
    private IHtmlContent BuildBare(TagHelperOutput output, string id, string type, string? labelText, IHtmlContent control)
    {
        var content = new HtmlContentBuilder();
        var root = _bareRoot ?? control as TagBuilder;

        if (root is not null)
        {
            if (!string.IsNullOrWhiteSpace(CssClass))
            {
                root.AddCssClass(CssClass);
            }

            if (!string.IsNullOrWhiteSpace(DependsOn))
            {
                root.Attributes["data-show-if"] = DependsOn!;
                root.Attributes["data-show-value"] = DependsValue ?? "*";
            }

            MsHtml.CopyAttributes(output, root);
        }

        if (type is not ("checkbox" or "switch" or "choices" or "radio") && !string.IsNullOrWhiteSpace(labelText))
        {
            var label = new TagBuilder("label");
            label.AddCssClass("mat-sr-only");
            label.Attributes["for"] = id;
            label.InnerHtml.Append(labelText!);
            content.AppendHtml(label);
        }

        content.AppendHtml(control);
        return content;
    }

    /// <summary>The legend of a group of radios or choice cards (<c>legend.mat-legend</c>).</summary>
    private static TagBuilder BuildLegend(string id, string text, bool required)
    {
        var legend = new TagBuilder("legend");
        legend.AddCssClass("mat-legend");
        legend.Attributes["id"] = id + "-legend";
        legend.InnerHtml.Append(text);

        if (required)
        {
            // The toolkit colours the star of a mat-label only; the legend takes the same colour from the utility.
            var marker = RequiredMarker();
            marker.AddCssClass("mat-text-danger");
            legend.InnerHtml.Append(" ");
            legend.InnerHtml.AppendHtml(marker);
        }

        return legend;
    }

    private static TagBuilder Addon(string text)
    {
        var addon = new TagBuilder("span");
        addon.AddCssClass("mat-input-addon");
        addon.InnerHtml.Append(text);
        return addon;
    }

    private static TagBuilder RequiredMarker()
    {
        var marker = new TagBuilder("span");
        marker.AddCssClass("mat-req");
        marker.Attributes["aria-hidden"] = "true";
        marker.InnerHtml.Append("*");
        return marker;
    }

    /// <summary>The first message the model binder or the model validation left for the field, null when there is none.</summary>
    private string? ModelError(string fieldName)
    {
        if (!ViewContext.ViewData.ModelState.TryGetValue(fieldName, out var entry))
        {
            return null;
        }

        return entry.Errors
            .Select(error => error.ErrorMessage)
            .FirstOrDefault(message => !string.IsNullOrWhiteSpace(message));
    }

    /// <summary>
    /// The messages a page gives for the rules of the control (<c>data-msg-required="Bitte das Ziel wählen."</c> on the
    /// ms-field) belong to the control, where MatUi reads them; they win over the messages of the model.
    /// </summary>
    private void TakeMessages(TagHelperOutput output)
    {
        foreach (var attribute in output.Attributes.Where(static a => a.Name.StartsWith("data-msg-", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            _messages[attribute.Name] = attribute.Value switch
            {
                null => string.Empty,
                string text => text,
                IHtmlContent html => System.Net.WebUtility.HtmlDecode(MsHtml.Render(html)),
                var other => other.ToString() ?? string.Empty
            };
            output.Attributes.Remove(attribute);
        }
    }

    /// <summary>
    /// After a refused post the first field with an error has the focus (FORM-24: the browser gives autofocus once per page,
    /// before any script). A field that asks for the focus itself (<see cref="Autofocus"/>) gives it up while the page shows
    /// errors of fields, so the focus is not taken from the first wrong field.
    /// </summary>
    private bool ResolveAutofocus(bool canFocus)
    {
        if (!canFocus)
        {
            return false;
        }

        var items = ViewContext.HttpContext.Items;

        if (_invalid)
        {
            if (items.ContainsKey(FocusClaim))
            {
                return false;
            }

            items[FocusClaim] = true;
            return true;
        }

        return Autofocus && !ViewContext.ViewData.ModelState.Any(static entry => !string.IsNullOrEmpty(entry.Key) && entry.Value is { Errors.Count: > 0 });
    }

    /// <summary>The control a link of the summary leads to: the field itself, or the first radio of a group.</summary>
    private string ControlId(string id, string type)
    {
        if (type is not ("choices" or "radio"))
        {
            return id;
        }

        var first = Options().FirstOrDefault();
        return first is null ? id : id + "-" + MsControlIds.Slug(first.Value, "0");
    }

    private string ResolveName(string id)
    {
        if (!string.IsNullOrWhiteSpace(Name))
        {
            return Name!;
        }

        return For is not null ? For.Name : id;
    }

    private string? ResolveLabel()
    {
        if (Label is not null)
        {
            return Label;
        }

        return For is null ? null : For.Metadata.DisplayName ?? For.Metadata.PropertyName ?? For.Name;
    }

    private string? ResolveSuffix(string type)
    {
        if (!string.IsNullOrWhiteSpace(Suffix))
        {
            return Suffix;
        }

        return string.Equals(type, "money", StringComparison.Ordinal)
            ? MsHtml.CurrencySymbol(Currency)
            : null;
    }

    private IHtmlContent BuildLabel(string id, string text, bool required)
    {
        var label = new TagBuilder("label");
        label.AddCssClass(LabelHidden ? "mat-label mat-sr-only" : "mat-label");
        label.Attributes["for"] = id;
        label.InnerHtml.Append(text);

        if (required)
        {
            label.InnerHtml.Append(" ");
            label.InnerHtml.AppendHtml(RequiredMarker());
        }

        return label;
    }

    private IHtmlContent BuildHidden(string id, string name)
    {
        if (For is not null)
        {
            var bound = _generator.GenerateHidden(
                ViewContext,
                For.ModelExplorer,
                For.Name,
                Value,
                useViewData: Value is null,
                htmlAttributes: new { id });

            // A hidden field carries its value from the server; client side
            // validation attributes on it are pure noise.
            DropRequiredValidation(bound);
            return bound;
        }

        var hidden = new TagBuilder("input")
        {
            TagRenderMode = TagRenderMode.SelfClosing
        };
        hidden.Attributes["type"] = "hidden";
        hidden.Attributes["id"] = id;
        hidden.Attributes["name"] = name;
        hidden.Attributes["value"] = Value ?? string.Empty;
        return hidden;
    }

    private IHtmlContent BuildInput(string id, string name, string type, TagHelperContent children, string? labelText, bool required)
    {
        if (string.Equals(type, "static", StringComparison.Ordinal) && _grouped)
        {
            // A value to copy is a read-only field: it can be selected, and the copy button reads it. It is not posted.
            var shown = new TagBuilder("input")
            {
                TagRenderMode = TagRenderMode.SelfClosing
            };
            shown.AddCssClass(MsHtml.Classes("mat-input", Mono ? "mat-mono" : null));
            shown.Attributes["id"] = id;
            shown.Attributes["type"] = "text";
            shown.Attributes["readonly"] = "readonly";
            shown.Attributes["value"] = Value ?? ModelText() ?? System.Net.WebUtility.HtmlDecode(children.GetContent().Trim());

            if (!string.IsNullOrWhiteSpace(Hint))
            {
                shown.Attributes["aria-describedby"] = id + "-hint";
            }

            return shown;
        }

        if (string.Equals(type, "static", StringComparison.Ordinal))
        {
            var stat = new TagBuilder("p");
            stat.AddCssClass("ms-static");
            stat.Attributes["id"] = id;

            if (MsHtml.HasContent(children))
            {
                stat.InnerHtml.AppendHtml(children);
            }
            else
            {
                stat.InnerHtml.Append(Value ?? ModelText() ?? "–");
            }

            return stat;
        }

        var attributes = BuildAttributes(id, type);

        if (string.Equals(type, "checkbox", StringComparison.Ordinal))
        {
            return BuildCheckbox(id, name, labelText, required, attributes);
        }

        if (string.Equals(type, "switch", StringComparison.Ordinal))
        {
            return BuildSwitch(id, name, labelText, attributes);
        }

        if (type is "choices" or "radio")
        {
            return BuildChoiceGroup(id, name, type, attributes);
        }

        if (string.Equals(type, "textarea", StringComparison.Ordinal))
        {
            return NativeValidation(BuildTextArea(name, attributes), Optional);
        }

        if (string.Equals(type, "select", StringComparison.Ordinal) && Picker)
        {
            return BuildPickerSelect(name, required, attributes);
        }

        if (string.Equals(type, "select", StringComparison.Ordinal))
        {
            return NativeValidation(BuildSelect(name, children, attributes), Optional);
        }

        if (string.Equals(type, "file", StringComparison.Ordinal))
        {
            return BuildUpload(BuildFile(name, attributes));
        }

        var textBox = NativeValidation(BuildTextBox(name, type, attributes), Optional);

        return type switch
        {
            "date" or "time" => BuildPicker(type, textBox, required),
            "number" => BuildStepper(textBox),
            "password" => BuildPassword(id, textBox),
            "search" => BuildSearch(textBox),
            _ => textBox
        };
    }

    /// <summary>
    /// A date or a time is chosen in the picker of MatUi (FORM-15): the wrapper around the real input, which keeps
    /// posting the invariant value (2026-10-21, 09:30) the model binder reads. Without the script it is a text field.
    /// </summary>
    private TagBuilder BuildPicker(string type, IHtmlContent input, bool required)
    {
        var picker = new TagBuilder("div");
        picker.AddCssClass(MsHtml.Classes("mat-picker", SizeName() is { } size ? "mat-picker--" + size : null));
        picker.Attributes["data-picker"] = type;

        if (!string.IsNullOrWhiteSpace(Placeholder))
        {
            picker.Attributes["data-placeholder"] = Placeholder!;
        }

        if (Clearable ?? (!required && !ReadOnly && !Disabled))
        {
            picker.Attributes["data-clearable"] = "data-clearable";
        }

        if (!string.IsNullOrWhiteSpace(Min))
        {
            picker.Attributes["data-min"] = Min!;
        }

        if (!string.IsNullOrWhiteSpace(Max))
        {
            picker.Attributes["data-max"] = Max!;
        }

        if (string.Equals(type, "time", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(Step))
        {
            picker.Attributes["data-step"] = Step!;
        }

        picker.InnerHtml.AppendHtml(input);
        return picker;
    }

    /// <summary>A number with a button for less and one for more (FORM-20); the unit is the suffix of the field.</summary>
    private TagBuilder BuildStepper(IHtmlContent input)
    {
        var stepper = new TagBuilder("div");
        stepper.AddCssClass("mat-stepper");
        stepper.Attributes["data-stepper"] = "data-stepper";

        if (!string.IsNullOrWhiteSpace(Suffix))
        {
            stepper.Attributes["data-unit"] = Suffix!;
        }

        stepper.InnerHtml.AppendHtml(input);
        return stepper;
    }

    /// <summary>A password with the eye of MatUi that shows and hides it (data-password-toggle).</summary>
    private static TagBuilder BuildPassword(string id, IHtmlContent input)
    {
        var wrap = new TagBuilder("div");
        wrap.AddCssClass("mat-input-icon mat-input-icon--end");
        wrap.InnerHtml.AppendHtml(input);

        var toggle = new TagBuilder("button");
        toggle.AddCssClass("mat-btn mat-btn--ghost mat-btn--icon mat-btn--sm mat-input-icon__btn");
        toggle.Attributes["type"] = "button";
        toggle.Attributes["data-password-toggle"] = id;
        toggle.Attributes["aria-pressed"] = "false";
        toggle.Attributes["aria-label"] = "Passwort anzeigen";
        toggle.Attributes["data-tip"] = "Anzeigen oder verbergen";
        toggle.InnerHtml.AppendHtml(MsHtml.Icon("eye", "mat-toggle-on"));
        toggle.InnerHtml.AppendHtml(MsHtml.Icon("eye-off", "mat-toggle-off"));
        wrap.InnerHtml.AppendHtml(toggle);
        return wrap;
    }

    /// <summary>A search field outside a toolbar: the magnifier in front of the text.</summary>
    private static TagBuilder BuildSearch(IHtmlContent input)
    {
        var wrap = new TagBuilder("div");
        wrap.AddCssClass("mat-input-icon");
        wrap.InnerHtml.AppendHtml(MsHtml.Icon("search"));
        wrap.InnerHtml.AppendHtml(input);
        return wrap;
    }

    /// <summary>
    /// The file upload of MatUi (FORM-21) around the real file input: a drop zone, the chosen file with a
    /// thumbnail and a remove button, refusals in words. The input stays what the form posts.
    /// </summary>
    private TagBuilder BuildUpload(IHtmlContent input)
    {
        var upload = new TagBuilder("div");
        upload.AddCssClass("mat-upload");
        upload.Attributes["data-upload"] = "data-upload";

        if (!string.IsNullOrWhiteSpace(MaxSize))
        {
            upload.Attributes["data-max-size"] = MaxSize!;
        }

        if (Paste)
        {
            upload.Attributes["data-paste"] = "data-paste";
        }

        upload.InnerHtml.AppendHtml(input);
        return upload;
    }

    private Dictionary<string, object> BuildAttributes(string id, string type)
    {
        // A size class goes on the input itself unless an input group or a picker wrapper carries it.
        var size = _grouped ? null : SizeName();
        var cssClass = type switch
        {
            "checkbox" or "switch" or "choices" or "radio" => string.Empty,
            "select" when Picker => "mat-picker__input",
            "select" => MsHtml.Classes("mat-select", size is null ? null : "mat-select--" + size),
            "textarea" => "mat-textarea",
            "date" or "time" => "mat-picker__input",
            "file" => "mat-upload__input",
            _ => MsHtml.Classes("mat-input", size is null ? null : "mat-input--" + size, Mono ? "mat-mono" : null)
        };

        var attributes = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
        {
            ["id"] = id
        };

        if (!string.IsNullOrEmpty(cssClass))
        {
            attributes["class"] = cssClass;
        }

        if (!string.IsNullOrEmpty(_toolbarFormId))
        {
            attributes["form"] = _toolbarFormId;
        }

        if (!string.IsNullOrWhiteSpace(Placeholder))
        {
            attributes["placeholder"] = Placeholder!;
        }

        if (Required)
        {
            attributes["required"] = "required";
        }

        if (ReadOnly)
        {
            attributes["readonly"] = "readonly";
        }

        if (Disabled)
        {
            attributes["disabled"] = "disabled";
        }

        if (_autofocus)
        {
            attributes["autofocus"] = "autofocus";
        }

        if (_invalid)
        {
            attributes["aria-invalid"] = "true";
        }

        foreach (var (key, message) in _messages)
        {
            attributes[key] = message;
        }

        if (!string.IsNullOrWhiteSpace(Autocomplete))
        {
            attributes["autocomplete"] = Autocomplete!;
        }

        if (!string.IsNullOrWhiteSpace(Pattern))
        {
            attributes["pattern"] = Pattern!;
        }

        // A picker reads its limits from the wrapper (data-min / data-max), its input is a text field.
        var isPicker = type is "date" or "time" || (Picker && string.Equals(type, "select", StringComparison.Ordinal));

        if (isPicker)
        {
            attributes["autocomplete"] = "off";
        }

        if (!isPicker && !string.IsNullOrWhiteSpace(Min))
        {
            attributes["min"] = Min!;
        }

        if (!isPicker && !string.IsNullOrWhiteSpace(Max))
        {
            attributes["max"] = Max!;
        }

        if (MaxLength.HasValue)
        {
            attributes["maxlength"] = MaxLength.Value.ToString(CultureInfo.InvariantCulture);
        }

        var describedBy = new List<string>();

        // A bare control has neither the hint nor the line for the message.
        if (!Bare && !string.IsNullOrWhiteSpace(Hint))
        {
            describedBy.Add(id + "-hint");
        }

        if (!Bare && !NoValidation)
        {
            describedBy.Add(id + "-error");
        }

        if (describedBy.Count > 0)
        {
            attributes["aria-describedby"] = string.Join(' ', describedBy);
        }

        if (string.Equals(type, "money", StringComparison.Ordinal))
        {
            // Text input with a decimal keypad; the value is kept invariant
            // (dot) by site.js so model binding and validation stay correct.
            attributes["inputmode"] = "decimal";
            attributes["autocomplete"] = "off";
            attributes["data-ms-money"] = "true";
        }
        else if (!isPicker && !string.IsNullOrWhiteSpace(Step))
        {
            attributes["step"] = Step!;
        }

        if (!string.IsNullOrWhiteSpace(InputMode))
        {
            attributes["inputmode"] = InputMode!;
        }

        if (Multiple)
        {
            attributes["multiple"] = "multiple";
        }

        return attributes;
    }

    private IHtmlContent BuildTextBox(string name, string type, Dictionary<string, object> attributes)
    {
        var htmlType = HtmlInputType(type);
        attributes["type"] = htmlType;

        if (For is not null)
        {
            if (string.Equals(htmlType, "password", StringComparison.Ordinal))
            {
                return _generator.GeneratePassword(ViewContext, For.ModelExplorer, For.Name, null, attributes);
            }

            // Explicit value wins, then the invariant formatted model value for
            // dates and decimals, finally the raw model value. The generator
            // still prefers a rejected ModelState value on a re-post.
            var modelValue = Value ?? ModelValueForInput(type) ?? For.Model;

            return _generator.GenerateTextBox(
                ViewContext,
                For.ModelExplorer,
                For.Name,
                modelValue,
                format: null,
                htmlAttributes: attributes);
        }

        var input = new TagBuilder("input")
        {
            TagRenderMode = TagRenderMode.SelfClosing
        };
        Apply(input, attributes);
        input.Attributes["name"] = name;

        if (!string.Equals(htmlType, "password", StringComparison.Ordinal))
        {
            input.Attributes["value"] = Value ?? string.Empty;
        }

        return input;
    }

    private IHtmlContent BuildTextArea(string name, Dictionary<string, object> attributes)
    {
        if (For is not null)
        {
            return _generator.GenerateTextArea(ViewContext, For.ModelExplorer, For.Name, Rows, 0, attributes);
        }

        var textarea = new TagBuilder("textarea");
        Apply(textarea, attributes);
        textarea.Attributes["name"] = name;
        textarea.Attributes["rows"] = Rows.ToString(CultureInfo.InvariantCulture);
        textarea.InnerHtml.Append(Value ?? string.Empty);
        return textarea;
    }

    private IHtmlContent BuildSelect(string name, TagHelperContent children, Dictionary<string, object> attributes)
    {
        if (For is not null)
        {
            var select = _generator.GenerateSelect(
                ViewContext,
                For.ModelExplorer,
                OptionLabel,
                For.Name,
                Items ?? [],
                Multiple,
                attributes);

            if (Items is null && MsHtml.HasContent(children))
            {
                select.InnerHtml.AppendHtml(children);
            }

            return select;
        }

        var manual = new TagBuilder("select");
        Apply(manual, attributes);
        manual.Attributes["name"] = name;

        if (!string.IsNullOrWhiteSpace(OptionLabel))
        {
            var empty = new TagBuilder("option");
            empty.Attributes["value"] = string.Empty;
            empty.InnerHtml.Append(OptionLabel!);
            manual.InnerHtml.AppendHtml(empty);
        }

        if (Items is not null)
        {
            foreach (var item in Items)
            {
                manual.InnerHtml.AppendHtml(BuildOption(item));
            }

            return manual;
        }

        if (MsHtml.HasContent(children))
        {
            manual.InnerHtml.AppendHtml(children);
        }

        return manual;
    }

    private TagBuilder BuildOption(SelectListItem item)
    {
        var option = new TagBuilder("option");
        option.Attributes["value"] = item.Value ?? item.Text ?? string.Empty;

        if (item.Selected || (Value is not null && string.Equals(Value, item.Value, StringComparison.Ordinal)))
        {
            option.Attributes["selected"] = "selected";
        }

        if (item.Disabled)
        {
            option.Attributes["disabled"] = "disabled";
        }

        option.InnerHtml.Append(item.Text ?? string.Empty);
        return option;
    }

    private IHtmlContent BuildFile(string name, Dictionary<string, object> attributes)
    {
        attributes["type"] = "file";

        if (!string.IsNullOrWhiteSpace(Accept))
        {
            attributes["accept"] = Accept!;
        }

        if (!string.IsNullOrWhiteSpace(Capture))
        {
            attributes["capture"] = Capture!;
        }

        var input = new TagBuilder("input")
        {
            TagRenderMode = TagRenderMode.SelfClosing
        };
        Apply(input, attributes);
        input.Attributes["name"] = For?.Name ?? name;
        return input;
    }

    /// <summary>The checkbox and the hidden "false" that is posted when it is cleared.</summary>
    private (IHtmlContent Box, IHtmlContent Fallback) CheckboxInputs(string name, Dictionary<string, object> attributes)
    {
        if (For is not null)
        {
            var box = _generator.GenerateCheckBox(ViewContext, For.ModelExplorer, For.Name, null, attributes);
            var hidden = _generator.GenerateHiddenForCheckbox(ViewContext, For.ModelExplorer, For.Name);

            DropRequiredValidation(box);
            DropRequiredValidation(hidden);
            return (box, hidden);
        }

        var input = new TagBuilder("input")
        {
            TagRenderMode = TagRenderMode.SelfClosing
        };
        Apply(input, attributes);
        input.Attributes["type"] = "checkbox";
        input.Attributes["name"] = name;
        input.Attributes["value"] = "true";

        if (IsChecked || string.Equals(Value, "true", StringComparison.OrdinalIgnoreCase))
        {
            input.Attributes["checked"] = "checked";
        }

        var fallback = new TagBuilder("input")
        {
            TagRenderMode = TagRenderMode.SelfClosing
        };
        fallback.Attributes["type"] = "hidden";
        fallback.Attributes["name"] = name;
        fallback.Attributes["value"] = "false";
        return (input, fallback);
    }

    /// <summary>
    /// A switch (<c>label.mat-switch</c>): on or off, with the track right after the box (the toolkit draws the knob from
    /// <c>input:checked + .mat-switch__track</c>) and the hidden "false" at the end.
    /// </summary>
    private IHtmlContent BuildSwitch(string id, string name, string? labelText, Dictionary<string, object> attributes)
    {
        var (box, fallback) = CheckboxInputs(name, attributes);

        var wrapper = new TagBuilder("label");
        wrapper.AddCssClass("mat-switch");
        wrapper.Attributes["for"] = id;
        wrapper.InnerHtml.AppendHtml(box);

        var track = new TagBuilder("span");
        track.AddCssClass("mat-switch__track");
        wrapper.InnerHtml.AppendHtml(track);

        var caption = new TagBuilder("span");
        caption.InnerHtml.Append(labelText ?? string.Empty);
        wrapper.InnerHtml.AppendHtml(caption);
        wrapper.InnerHtml.AppendHtml(fallback);
        return wrapper;
    }

    /// <summary>The options of a group of radios, of choice cards or of a picker: <see cref="Choices"/>, else <see cref="Items"/>.</summary>
    private List<MsChoice> Options()
    {
        if (Choices is not null)
        {
            return Choices.ToList();
        }

        return (Items ?? [])
            .Select(static item => new MsChoice(item.Value ?? item.Text ?? string.Empty, item.Text ?? string.Empty, Disabled: item.Disabled))
            .ToList();
    }

    /// <summary>
    /// What the field holds now, in order: what was posted when the form comes back, else <see cref="Value"/>, else the
    /// model, else the selected items. Several values (a multiple picker) are separated by commas.
    /// </summary>
    private List<string> CurrentValues(string fieldName)
    {
        string? raw = null;

        if (ViewContext.ViewData.ModelState.TryGetValue(fieldName, out var entry) && entry.AttemptedValue is not null)
        {
            raw = entry.AttemptedValue;
        }
        else if (Value is not null)
        {
            raw = Value;
        }
        else if (For?.Model is { } model)
        {
            raw = model switch
            {
                bool flag => flag ? "true" : "false",
                string text => text,
                System.Collections.IEnumerable many => string.Join(",", many.Cast<object?>().Select(static item => Convert.ToString(item, CultureInfo.InvariantCulture))),
                _ => Convert.ToString(model, CultureInfo.InvariantCulture)
            };
        }
        else if (Items is not null)
        {
            raw = string.Join(",", Items.Where(static item => item.Selected).Select(static item => item.Value ?? item.Text));
        }

        return (raw ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }

    /// <summary>
    /// A group of radios (<c>mat-checks</c>, type radio) or of cards to choose from (<c>mat-choices</c>, type choices): one
    /// radio per option, all with the name of the field, each with its own id (<c>{id}-{value}</c>). The first radio carries
    /// the rule of the model (required and its message): the toolkit checks a group once.
    /// </summary>
    private IHtmlContent BuildChoiceGroup(string id, string name, string type, Dictionary<string, object> attributes)
    {
        var cards = string.Equals(type, "choices", StringComparison.Ordinal);
        var current = CurrentValues(For?.Name ?? name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var options = Options();

        var list = new TagBuilder("div");
        list.AddCssClass(cards ? "mat-choices" : MsHtml.Classes("mat-checks", Inline ? "mat-checks--inline" : null));

        for (var index = 0; index < options.Count; index++)
        {
            var option = options[index];
            var optionId = id + "-" + MsControlIds.Slug(option.Value, index.ToString(CultureInfo.InvariantCulture));
            var isChecked = current.Contains(option.Value);
            var optionAttributes = new Dictionary<string, object>(attributes, StringComparer.OrdinalIgnoreCase)
            {
                ["id"] = optionId
            };
            optionAttributes.Remove("class");

            if (index > 0)
            {
                // The toolkit checks and marks a group once, at its first radio; the focus goes there too.
                optionAttributes.Remove("required");
                optionAttributes.Remove("aria-invalid");
                optionAttributes.Remove("autofocus");

                foreach (var key in _messages.Keys)
                {
                    optionAttributes.Remove(key);
                }
            }

            if (option.Disabled)
            {
                optionAttributes["disabled"] = "disabled";
            }

            IHtmlContent radio;

            if (For is not null)
            {
                var generated = _generator.GenerateRadioButton(ViewContext, For.ModelExplorer, For.Name, option.Value, isChecked, optionAttributes);
                radio = index == 0 ? NativeValidation(generated, Optional) : generated;
            }
            else
            {
                var manual = new TagBuilder("input")
                {
                    TagRenderMode = TagRenderMode.SelfClosing
                };
                Apply(manual, optionAttributes);
                manual.Attributes["type"] = "radio";
                manual.Attributes["name"] = name;
                manual.Attributes["value"] = option.Value;

                if (isChecked)
                {
                    manual.Attributes["checked"] = "checked";
                }

                if (index == 0 && Required && !_messages.ContainsKey("data-msg-required"))
                {
                    manual.Attributes["data-msg-required"] = "Bitte wähle eine der Möglichkeiten.";
                }

                radio = manual;
            }

            // No for on the label: the input is inside it, and the summary of the form names a radio by the legend.
            var label = new TagBuilder("label");
            label.AddCssClass(cards ? "mat-choice" : "mat-check");
            label.InnerHtml.AppendHtml(radio);

            if (cards && !string.IsNullOrWhiteSpace(option.Icon))
            {
                label.InnerHtml.AppendHtml(MsHtml.Icon(option.Icon));
            }

            var text = new TagBuilder("span");
            text.AddCssClass(cards ? "mat-choice__text" : "mat-check__text");

            if (cards || !string.IsNullOrWhiteSpace(option.Hint))
            {
                var strong = new TagBuilder("strong");
                strong.InnerHtml.Append(option.Label);
                text.InnerHtml.AppendHtml(strong);

                if (!string.IsNullOrWhiteSpace(option.Hint))
                {
                    var small = new TagBuilder("small");

                    if (!cards)
                    {
                        small.AddCssClass("mat-muted");
                    }

                    small.InnerHtml.Append(option.Hint!);
                    text.InnerHtml.AppendHtml(small);
                }
            }
            else
            {
                text.InnerHtml.Append(option.Label);
            }

            label.InnerHtml.AppendHtml(text);
            list.InnerHtml.AppendHtml(label);
        }

        return list;
    }

    /// <summary>
    /// A select drawn as the picker of MatUi (FORM-15): the real input (<c>mat-picker__input</c>) holds the key that is
    /// posted, the options are buttons with a name, a description and a picture. With <see cref="SourceUrl"/> (FORM-25) only
    /// the chosen options are in the markup; the script asks the server for the others.
    /// </summary>
    private IHtmlContent BuildPickerSelect(string name, bool required, Dictionary<string, object> attributes)
    {
        var current = CurrentValues(For?.Name ?? name);
        var value = string.Join(", ", current);
        attributes.Remove("multiple");

        var picker = new TagBuilder("div");
        picker.AddCssClass(MsHtml.Classes("mat-picker", SizeName() is { } size ? "mat-picker--" + size : null));
        picker.Attributes["data-picker"] = "select";

        var placeholder = OptionLabel ?? Placeholder;

        if (!string.IsNullOrWhiteSpace(placeholder))
        {
            picker.Attributes["data-placeholder"] = placeholder!;
        }

        if (Multiple)
        {
            picker.Attributes["data-multiple"] = "true";
        }

        if (Search)
        {
            picker.Attributes["data-search"] = "true";
        }

        if (Clearable ?? (!required && !ReadOnly && !Disabled))
        {
            picker.Attributes["data-clearable"] = "true";
        }

        if (!string.IsNullOrWhiteSpace(SourceUrl))
        {
            picker.Attributes["data-source-url"] = SourceUrl!;

            if (!string.IsNullOrWhiteSpace(SourceWith))
            {
                picker.Attributes["data-source-with"] = SourceWith!;
            }
        }

        IHtmlContent input;

        if (For is not null)
        {
            input = NativeValidation(_generator.GenerateTextBox(ViewContext, For.ModelExplorer, For.Name, value, format: null, htmlAttributes: attributes), Optional);
        }
        else
        {
            var manual = new TagBuilder("input")
            {
                TagRenderMode = TagRenderMode.SelfClosing
            };
            Apply(manual, attributes);
            manual.Attributes["name"] = name;
            manual.Attributes["value"] = value;
            input = manual;
        }

        picker.InnerHtml.AppendHtml(input);

        var chosen = current.ToHashSet(StringComparer.Ordinal);
        var options = new TagBuilder("div");
        options.AddCssClass("mat-picker__options");
        options.Attributes["hidden"] = "hidden";

        foreach (var option in Options())
        {
            // A list from the server carries only what is chosen, so the closed field can name it.
            if (!string.IsNullOrWhiteSpace(SourceUrl) && !chosen.Contains(option.Value))
            {
                continue;
            }

            var button = new TagBuilder("button");
            button.AddCssClass("mat-picker__option");
            button.Attributes["type"] = "button";
            button.Attributes["data-value"] = option.Value;

            if (option.Disabled)
            {
                button.Attributes["disabled"] = "disabled";
            }

            if (!string.IsNullOrWhiteSpace(option.Icon))
            {
                var image = new TagBuilder("span");
                image.AddCssClass("mat-picker__img");
                image.Attributes["aria-hidden"] = "true";
                image.InnerHtml.AppendHtml(MsHtml.Icon(option.Icon));
                button.InnerHtml.AppendHtml(image);
            }

            var text = new TagBuilder("span");
            text.AddCssClass("mat-picker__text");

            var optionName = new TagBuilder("span");
            optionName.AddCssClass("mat-picker__name");
            optionName.InnerHtml.Append(option.Label);
            text.InnerHtml.AppendHtml(optionName);

            if (!string.IsNullOrWhiteSpace(option.Hint))
            {
                var description = new TagBuilder("span");
                description.AddCssClass("mat-picker__desc");
                description.InnerHtml.Append(option.Hint!);
                text.InnerHtml.AppendHtml(description);
            }

            button.InnerHtml.AppendHtml(text);
            options.InnerHtml.AppendHtml(button);
        }

        picker.InnerHtml.AppendHtml(options);
        return picker;
    }

    private IHtmlContent BuildCheckbox(string id, string name, string? labelText, bool required, Dictionary<string, object> attributes)
    {
        if (Bare)
        {
            // In a row the box stands alone (mat-item__check): its name is the aria-label, the class is the page's.
            if (!string.IsNullOrWhiteSpace(labelText))
            {
                attributes["aria-label"] = labelText!;
            }

            var (bareBox, bareFallback) = CheckboxInputs(name, attributes);
            _bareRoot = bareBox as TagBuilder;

            var both = new HtmlContentBuilder();
            both.AppendHtml(bareBox);
            both.AppendHtml(bareFallback);
            return both;
        }

        var wrapper = new TagBuilder("label");
        wrapper.AddCssClass("mat-check");
        wrapper.Attributes["for"] = id;

        var (checkbox, hidden) = CheckboxInputs(name, attributes);
        wrapper.InnerHtml.AppendHtml(checkbox);
        wrapper.InnerHtml.AppendHtml(hidden);

        var caption = new TagBuilder("span");
        caption.AddCssClass("mat-check__text");
        caption.InnerHtml.Append(labelText ?? string.Empty);

        if (required)
        {
            caption.InnerHtml.Append(" ");
            caption.InnerHtml.AppendHtml(RequiredMarker());
        }

        wrapper.InnerHtml.AppendHtml(caption);
        return wrapper;
    }

    /// <summary>
    /// MatUi checks the native constraints of a field (<c>required</c>, <c>maxlength</c>, <c>pattern</c> ...) and
    /// writes the message from <c>data-msg-*</c>. The model validation attributes of ASP.NET carry the same rules
    /// as <c>data-val-*</c> with the German message, so they are turned into the native form here: a rule the model
    /// has is checked in the browser, with the words of the model. A message the page gives on the ms-field wins.
    /// </summary>
    private IHtmlContent NativeValidation(IHtmlContent content, bool optional)
    {
        if (content is not TagBuilder tag)
        {
            return content;
        }

        string? Rule(string key) => tag.Attributes.TryGetValue("data-val-" + key, out var value) ? value : null;

        var required = optional ? null : Rule("required");

        if (required is not null)
        {
            tag.Attributes["required"] = "required";
            tag.Attributes["data-msg-required"] = required;
        }

        var length = Rule("length");

        if (length is not null)
        {
            if (tag.Attributes.TryGetValue("data-val-length-max", out var max))
            {
                tag.Attributes["maxlength"] = max;
            }

            if (tag.Attributes.TryGetValue("data-val-length-min", out var min))
            {
                tag.Attributes["minlength"] = min;
            }

            tag.Attributes["data-msg-range"] = length;
        }

        var maxLength = Rule("maxlength");

        if (maxLength is not null && tag.Attributes.TryGetValue("data-val-maxlength-max", out var maxLengthValue))
        {
            tag.Attributes["maxlength"] = maxLengthValue;
            tag.Attributes["data-msg-range"] = maxLength;
        }

        var range = Rule("range");

        if (range is not null)
        {
            if (tag.Attributes.TryGetValue("data-val-range-min", out var min) && !tag.Attributes.ContainsKey("min"))
            {
                tag.Attributes["min"] = min;
            }

            if (tag.Attributes.TryGetValue("data-val-range-max", out var max) && !tag.Attributes.ContainsKey("max"))
            {
                tag.Attributes["max"] = max;
            }

            tag.Attributes["data-msg-range"] = range;
        }

        var regex = Rule("regex");

        if (regex is not null)
        {
            if (tag.Attributes.TryGetValue("data-val-regex-pattern", out var pattern) && !tag.Attributes.ContainsKey("pattern"))
            {
                tag.Attributes["pattern"] = pattern;
            }

            tag.Attributes["data-msg-pattern"] = regex;
        }

        var typeMessage = Rule("email") ?? Rule("url") ?? Rule("phone");

        if (typeMessage is not null)
        {
            tag.Attributes["data-msg-type"] = typeMessage;
        }

        foreach (var (key, message) in _messages)
        {
            tag.Attributes[key] = message;
        }

        return tag;
    }

    /// <summary>
    /// Removes the framework's <c>data-val-required</c> from controls that can
    /// never be empty on the client: a checkbox posts "false" when unchecked and
    /// a hidden field always carries a server side value.
    /// </summary>
    private static void DropRequiredValidation(IHtmlContent content)
    {
        if (content is not TagBuilder tag)
        {
            return;
        }

        tag.Attributes.Remove("data-val-required");

        var hasRule = tag.Attributes.Keys.Any(
            key => key.StartsWith("data-val-", StringComparison.Ordinal));

        if (!hasRule)
        {
            tag.Attributes.Remove("data-val");
        }
    }

    private string? ModelText()
    {
        return For?.Model switch
        {
            null => null,
            DateTime date => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            DateOnly date => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
            bool flag => flag ? "Ja" : "Nein",
            var model => model.ToString()
        };
    }

    private string? ModelValueForInput(string type)
    {
        var model = For?.Model;

        if (model is null)
        {
            return null;
        }

        var isTime = string.Equals(type, "time", StringComparison.Ordinal);
        var isDateTime = type is "datetime" or "datetime-local";

        // Money always keeps two decimals, other numbers stay as short as possible.
        // Number inputs need the invariant decimal point regardless of the culture.
        var numberFormat = string.Equals(type, "money", StringComparison.Ordinal) ? "0.00" : "0.##";

        return model switch
        {
            DateTime date when isTime => date.ToString("HH:mm", CultureInfo.InvariantCulture),
            DateTime date when isDateTime => date.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture),
            DateTime date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly time => time.ToString("HH:mm", CultureInfo.InvariantCulture),
            decimal number => number.ToString(numberFormat, CultureInfo.InvariantCulture),
            double number => number.ToString(numberFormat, CultureInfo.InvariantCulture),
            float number => number.ToString(numberFormat, CultureInfo.InvariantCulture),
            _ => null
        };
    }

    private static string HtmlInputType(string type) => type switch
    {
        // Money renders as text (not number) so a comma decimal separator can be
        // typed on any locale/keyboard; site.js normalises it to an invariant dot.
        "money" => "text",
        "number" => "number",
        // Date and time are the text input inside a MatUi picker; it holds the invariant value.
        "datetime" or "datetime-local" => "datetime-local",
        "date" or "time" => "text",
        "email" => "email",
        "password" => "password",
        "tel" => "tel",
        "url" => "url",
        "search" => "search",
        "color" => "color",
        "month" => "month",
        _ => "text"
    };

    private static void Apply(TagBuilder tag, Dictionary<string, object> attributes)
    {
        foreach (var pair in attributes)
        {
            tag.Attributes[pair.Key] = pair.Value?.ToString() ?? string.Empty;
        }
    }
}
