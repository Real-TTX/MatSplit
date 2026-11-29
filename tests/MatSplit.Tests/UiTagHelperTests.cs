using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using System.Text.Unicode;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The markup of the ms-* controls against the canonical markup of MatUi 0.12 (the component catalogue of MatDesign):
/// the controls are rendered through the tag helper API, without a page.
/// </summary>
public sealed partial class UiTagHelperTests
{
    // ---------------------------------------------------------------------------------------------- icons

    [Theory]
    [InlineData("login", "mat-i-login")]
    [InlineData("external", "mat-i-external")]
    [InlineData("paperclip", "mat-i-paperclip")]
    [InlineData("history", "mat-i-clock")]
    [InlineData("camera", "ms-i-camera")]
    [InlineData("balance", "ms-i-balance")]
    public async Task An_icon_is_found_in_the_toolkit_sprite_first_and_in_the_app_sprite_otherwise(string name, string symbol)
    {
        var html = await Render(new MsIconTagHelper { Name = name }, "ms-icon");
        Assert.Contains($"<use href=\"#{symbol}\"></use>", html);
    }

    [Fact]
    public async Task Every_icon_a_page_names_exists_in_one_of_the_sprites()
    {
        var root = RepoRoot();
        var web = Path.Combine(root, "src", "MatSplit.Web");
        var symbols = SymbolRegex().Matches(File.ReadAllText(Path.Combine(web, "wwwroot", "matui", "matui-icons.svg")))
            .Select(m => "mat-i-" + m.Groups[1].Value)
            .Concat(AppSymbolRegex().Matches(File.ReadAllText(Path.Combine(web, "Pages", "Shared", "_AppIcons.cshtml"))).Select(m => m.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);

        var names = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var file in Directory.EnumerateFiles(Path.Combine(web, "Pages"), "*.cshtml", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (Match match in IconAttributeRegex().Matches(text))
            {
                names.Add(match.Groups[1].Value);
            }

            foreach (var line in text.Split('\n').Where(l => l.Contains("HeaderAction", StringComparison.Ordinal)))
            {
                foreach (Match match in HeaderActionIconRegex().Matches(line))
                {
                    names.Add(match.Groups[1].Value);
                }
            }
        }

        Assert.NotEmpty(names);
        var missing = new List<string>();

        foreach (var name in names)
        {
            var html = await Render(new MsIconTagHelper { Name = name }, "ms-icon");
            var id = Regex.Match(html, "href=\"#([^\"]+)\"").Groups[1].Value;

            if (!symbols.Contains(id))
            {
                missing.Add(name + " -> " + id);
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void No_app_icon_hides_behind_a_toolkit_icon_of_the_same_name()
    {
        var web = Path.Combine(RepoRoot(), "src", "MatSplit.Web");
        var toolkit = SymbolRegex().Matches(File.ReadAllText(Path.Combine(web, "wwwroot", "matui", "matui-icons.svg"))).Select(m => m.Groups[1].Value).ToHashSet();
        var app = AppSymbolRegex().Matches(File.ReadAllText(Path.Combine(web, "Pages", "Shared", "_AppIcons.cshtml"))).Select(m => m.Groups[1].Value["ms-i-".Length..]);

        Assert.DoesNotContain(app, toolkit.Contains);
    }

    [Theory]
    [InlineData("WZ_TEXT")]
    [InlineData("UP_TEXT")]
    [InlineData("PK_TEXT")]
    [InlineData("STEP_TEXT")]
    [InlineData("IL_TEXT")]
    public void The_toolkit_script_has_german_texts_of_its_own(string table)
    {
        // MsUi.ToolkitTexts leaves these families out because matui.js brings German for lang="de".
        var script = File.ReadAllText(Path.Combine(RepoRoot(), "src", "MatSplit.Web", "wwwroot", "matui", "matui.js"));
        var start = script.IndexOf("var " + table + " = {", StringComparison.Ordinal);
        Assert.True(start >= 0, table + " is not in matui.js any more");
        var end = script.IndexOf("\n  };", start, StringComparison.Ordinal);
        Assert.Matches(new Regex(@"\n\s*'?de'?\s*:\s*\{"), script[start..end]);
    }

    // ---------------------------------------------------------------------------------------------- stats, pills, avatars

    [Fact]
    public async Task A_stat_is_a_tile_of_the_strip_with_label_value_and_delta()
    {
        var html = await Render(new MsStatTagHelper
        {
            Label = "Dein Saldo", Cents = 4250, ShowSign = true, Tone = "success", Icon = "check",
            Delta = "Details ansehen", Href = "/Groups/Balance?groupId=1"
        }, "ms-stat");

        Assert.Equal(
            "<a class=\"mat-stat mat-stat--success\" href=\"/Groups/Balance?groupId=1\">" +
            "<svg aria-hidden=\"true\" class=\"mat-icon mat-stat__icon\" focusable=\"false\"><use href=\"#mat-i-check\"></use></svg>" +
            "<span class=\"mat-stat__label\">Dein Saldo</span><span class=\"mat-stat__value\">+42,50 €</span>" +
            "<span class=\"mat-stat__delta\">Details ansehen</span></a>",
            html);

        var strip = await Render(new MsStatsTagHelper(), "ms-stats", childHtml: "x");
        Assert.Equal("<div class=\"mat-stats\">x</div>", strip);
    }

    [Fact]
    public async Task A_stat_with_a_trend_has_the_arrow_and_an_unknown_tone_is_refused()
    {
        var html = await Render(new MsStatTagHelper { Label = "Ausgaben", Value = "14", Delta = "3 mehr", Trend = "up" }, "ms-stat");
        Assert.Contains("<div class=\"mat-stat\">", html);
        Assert.Contains("<span class=\"mat-stat__delta mat-stat__delta--up\"><svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-arrow-up\"></use></svg><span>3 mehr</span></span>", html);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Render(new MsStatTagHelper { Label = "x", Tone = "green" }, "ms-stat"));
    }

    [Theory]
    [InlineData("ok", "mat-pill mat-pill--ok")]
    [InlineData("success", "mat-pill mat-pill--ok")]
    [InlineData("warning", "mat-pill mat-pill--warn")]
    [InlineData("danger", "mat-pill mat-pill--error")]
    [InlineData("plain", "mat-pill mat-pill--plain")]
    [InlineData(null, "mat-pill")]
    public async Task A_pill_says_a_state_in_one_of_the_tones_of_matui(string? tone, string classes)
    {
        var html = await Render(new MsPillTagHelper { Text = "Aktiv", Tone = tone }, "ms-pill");
        Assert.Equal($"<span class=\"{classes}\">Aktiv</span>", html);
    }

    [Fact]
    public async Task A_pill_with_a_tone_that_matui_does_not_have_is_refused()
        => await Assert.ThrowsAsync<InvalidOperationException>(() => Render(new MsPillTagHelper { Text = "x", Tone = "green" }, "ms-pill"));

    [Fact]
    public async Task A_stack_of_avatars_shows_the_first_four_and_counts_the_rest()
    {
        var html = await Render(new MsAvatarsTagHelper { Names = ["Anna", "Ben", "Carla Schmidt", "Dora", "Emil", "Fritz"] }, "ms-avatars");

        Assert.Equal(
            "<span class=\"mat-avatars\" role=\"group\" aria-label=\"Mitglieder: Anna, Ben, Carla Schmidt, Dora und 2 weitere\">" +
            "<span aria-hidden=\"true\" class=\"mat-avatar\">AN</span><span aria-hidden=\"true\" class=\"mat-avatar\">BE</span>" +
            "<span aria-hidden=\"true\" class=\"mat-avatar\">CS</span><span aria-hidden=\"true\" class=\"mat-avatar\">DO</span>" +
            "<span aria-hidden=\"true\" class=\"mat-avatar\">+2</span></span>",
            html);

        Assert.Equal(string.Empty, await Render(new MsAvatarsTagHelper { Names = [] }, "ms-avatars"));
    }

    [Fact]
    public async Task An_avatar_can_be_extra_large_and_say_its_state()
    {
        var html = await Render(new MsAvatarTagHelper { Name = "Anna", Size = "xl", Status = "ok", StatusLabel = "online" }, "ms-avatar");
        Assert.Equal(
            "<span class=\"mat-avatar mat-avatar--xl\" role=\"img\" aria-label=\"Anna, online\" title=\"Anna\">AN<span class=\"mat-avatar__status mat-avatar__status--ok\"></span></span>",
            html);
    }

    // ---------------------------------------------------------------------------------------------- seg, tabs

    [Fact]
    public async Task A_segmented_control_of_links_is_a_nav_whose_current_item_is_marked()
    {
        var html = await Render(new MsSegTagHelper { AriaLabel = "Nach Typ filtern" }, "ms-seg", children: async items =>
            await Render(new MsSegItemTagHelper { Href = "?type=all", Active = true, Label = "Alle" }, "ms-seg-item", items: items) +
            await Render(new MsSegItemTagHelper { Href = "?type=expense", Label = "Ausgaben", Count = 14 }, "ms-seg-item", items: items));

        Assert.Equal(
            "<nav class=\"mat-seg mat-self-start\" aria-label=\"Nach Typ filtern\">" +
            "<a aria-current=\"page\" class=\"mat-seg__btn is-active\" href=\"?type=all\">Alle</a>" +
            "<a class=\"mat-seg__btn\" href=\"?type=expense\"><span>Ausgaben</span><span class=\"mat-badge mat-badge--soft\">14</span></a></nav>",
            html);
    }

    [Fact]
    public async Task A_segmented_control_of_buttons_is_a_group_with_pressed_state()
    {
        var html = await Render(new MsSegTagHelper { AriaLabel = "Design" }, "ms-seg", children: async items =>
            await Render(new MsSegItemTagHelper { Active = true, Label = "Hell" }, "ms-seg-item",
                new TagHelperAttributeList { { "data-theme-set", "light" } }, items: items));

        Assert.Equal(
            "<div class=\"mat-seg mat-self-start\" role=\"group\" aria-label=\"Design\">" +
            "<button aria-pressed=\"true\" class=\"mat-seg__btn\" data-theme-set=\"light\" type=\"button\">Hell</button></div>",
            html);
    }

    [Fact]
    public async Task Tabs_are_links_with_an_optional_count()
    {
        var bar = await Render(new MsTabsTagHelper { AriaLabel = "Bereiche", Variant = "pills" }, "ms-tabs", childHtml: "x");
        Assert.Equal("<nav class=\"mat-tabs mat-tabs--pills\" aria-label=\"Bereiche\">x</nav>", bar);

        var tab = await Render(new MsTabTagHelper { Href = "?tab=mitglieder", Active = true, Label = "Mitglieder", Count = 5 }, "ms-tab");
        Assert.Equal(
            "<a aria-current=\"page\" class=\"mat-tab is-active\" href=\"?tab=mitglieder\"><span>Mitglieder</span><span class=\"mat-badge mat-badge--soft\">5</span></a>",
            tab);
    }

    // ---------------------------------------------------------------------------------------------- card, empty state, list

    [Fact]
    public async Task A_card_shows_a_state_as_a_pill_in_its_head_and_has_a_foot()
    {
        var html = await Render(new MsCardTagHelper { Id = "c", Title = "Anna", Badge = "Wird gelöscht", BadgeTone = "error", Foot = "Angelegt am 12.03.2026" }, "ms-card",
            children: async items => "Inhalt" + await Render(new MsCardFootTagHelper(), "ms-card-foot", childHtml: "<b>Knopf</b>", items: items));

        Assert.Contains("<div class=\"mat-card__head\"><div class=\"mat-flex-fill mat-min-w-0\"><h2 class=\"mat-card__title\" id=\"c-title\">Anna</h2></div>" +
                        "<span class=\"mat-pill mat-pill--error mat-flex-shrink-0\">Wird gelöscht</span></div>", html);
        Assert.Contains("<div class=\"mat-card__body\">Inhalt</div>", html);
        Assert.EndsWith("<div class=\"mat-card__foot\"><span class=\"mat-muted\">Angelegt am 12.03.2026</span><b>Knopf</b></div></section>", html);
        Assert.DoesNotContain("ms-card-", html);
    }

    [Theory]
    [InlineData("danger")]
    [InlineData("success")]
    [InlineData("warning")]
    public async Task A_card_tone_that_matui_does_not_draw_is_refused(string tone)
        => await Assert.ThrowsAsync<InvalidOperationException>(() => Render(new MsCardTagHelper { Title = "x", Tone = tone }, "ms-card"));

    [Fact]
    public async Task The_accent_card_stays()
    {
        var html = await Render(new MsCardTagHelper { Id = "a", Title = "Willkommen", Tone = "accent" }, "ms-card");
        Assert.StartsWith("<section id=\"a\" class=\"mat-card mat-card--accent\"", html);
    }

    [Fact]
    public async Task An_empty_state_is_the_first_item_or_the_reset_of_the_tools()
    {
        var first = await Render(new MsEmptyStateTagHelper { Id = "e", First = true, Title = "Noch keine Gruppen", ActionUrl = "/Groups/Edit", ActionLabel = "Neue Gruppe" }, "ms-empty-state");
        Assert.StartsWith("<div class=\"mat-empty mat-empty--first\" id=\"e\">", first);
        Assert.Contains("<a class=\"mat-btn mat-btn--primary\" href=\"/Groups/Edit\" id=\"e-action\">", first);

        var none = await Render(new MsEmptyStateTagHelper { Id = "n", Title = "Nichts gefunden", ResetUrl = "/Groups", Framed = true }, "ms-empty-state");
        Assert.StartsWith("<div class=\"mat-empty mat-empty--framed\" id=\"n\"><span class=\"mat-empty__icon\"><svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-search\"></use></svg></span>", none);
        Assert.Contains("<a class=\"mat-btn mat-btn--secondary\" href=\"/Groups\" id=\"n-reset\"><svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-refresh\"></use></svg><span>Filter zurücksetzen</span></a>", none);
    }

    [Fact]
    public async Task The_title_of_a_list_is_a_section_head_without_a_class_of_its_own()
    {
        var html = await Render(new MsListTagHelper { Id = "l", Title = "Benutzer" }, "ms-list");
        Assert.Contains("<div class=\"mat-section__head\"><h2 id=\"l-title\">Benutzer</h2></div>", html);
    }

    [Fact]
    public async Task The_toolbar_counts_what_the_list_shows()
    {
        var html = await Render(new MsToolbarTagHelper { Id = "t", Count = 3, Total = 12, CountLabel = "Gruppen", CountLabelOne = "Gruppe" }, "ms-toolbar");
        Assert.Contains("<span class=\"mat-toolbar__spacer\"></span><span aria-live=\"polite\" class=\"mat-toolbar__info\" id=\"t-info\">3 von 12 Gruppen</span><div class=\"mat-toolbar__end\">", html);

        var one = await Render(new MsToolbarTagHelper { Id = "o", Count = 1, CountLabel = "Gruppen", CountLabelOne = "Gruppe" }, "ms-toolbar");
        Assert.Contains(">1 Gruppe</span>", one);
    }

    [Fact]
    public async Task A_table_that_cannot_become_cards_scrolls()
    {
        var html = await Render(new MsTableTagHelper { Id = "t", Scroll = true }, "ms-table", childHtml: "<tbody></tbody>");
        Assert.StartsWith("<div class=\"mat-table-wrap\" data-table-scroll=\"true\" id=\"t-wrap\">", html);
    }

    // ---------------------------------------------------------------------------------------------- buttons, form, wizard

    [Fact]
    public async Task The_way_out_stands_after_the_spacer_of_a_button_row()
    {
        var html = await Render(new MsButtonRowTagHelper { Id = "r" }, "ms-button-row", children: async items =>
            await Render(new MsButtonTagHelper { Id = "x", Kind = "ghost", End = true, Label = "Abbrechen", Href = "/" }, "ms-button", items: items) +
            await Render(new MsButtonTagHelper { Id = "s", Kind = "primary", Label = "Speichern", IconEnd = "arrow-right" }, "ms-button", items: items));

        Assert.Equal(
            "<div id=\"r\" class=\"mat-btn-row\">" +
            "<button class=\"mat-btn mat-btn--primary\" id=\"s\" type=\"submit\"><span>Speichern</span><svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-arrow-right\"></use></svg></button>" +
            "<span class=\"mat-btn-row__spacer\"></span><a class=\"mat-btn mat-btn--ghost mat-btn--end\" href=\"/\" id=\"x\"><span>Abbrechen</span></a></div>",
            html);
    }

    [Fact]
    public async Task A_wizard_button_is_written_hidden_with_the_words_of_the_toolkit()
    {
        var next = await Render(new MsButtonTagHelper { Id = "n", Wizard = "next" }, "ms-button");
        Assert.Equal(
            "<button class=\"mat-btn mat-btn--primary\" data-wizard-next=\"true\" hidden=\"hidden\" id=\"n\" type=\"button\"><span>Weiter</span>" +
            "<svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-arrow-right\"></use></svg></button>",
            next);

        var submit = await Render(new MsButtonTagHelper { Id = "s", Wizard = "submit", Label = "Gruppe anlegen" }, "ms-button");
        Assert.Contains("data-wizard-submit=\"true\" id=\"s\" type=\"submit\"><svg", submit);
        Assert.DoesNotContain("hidden=\"hidden\"", submit);
    }

    [Fact]
    public async Task A_wizard_form_draws_the_status_the_bar_the_steps_and_the_buttons()
    {
        var form = new MsFormTagHelper(null!) { Id = "w", Wizard = true, Antiforgery = false, SubmitLabel = "Gruppe anlegen", CancelUrl = "/Groups" };
        var html = await Render(form, "ms-form", children: async items =>
            await Render(new MsWizardStepTagHelper { Label = "Gruppe", Icon = "users", Text = "Wie heißt die Gruppe?" }, "ms-wizard-step", childHtml: "F1", items: items) +
            await Render(new MsWizardStepTagHelper { Label = "Einladung", Optional = true }, "ms-wizard-step", childHtml: "F2", items: items));

        Assert.StartsWith("<form id=\"w\" method=\"post\" class=\"mat-form mat-wizard\" data-wizard=\"true\" novalidate=\"novalidate\">", html);
        Assert.Contains("<div class=\"mat-wizard__head\"><p class=\"mat-muted\" data-wizard-status=\"true\" id=\"w-status\">Schritt 1 von 2: Gruppe</p></div>", html);
        Assert.Contains("<ol aria-label=\"Fortschritt\" class=\"mat-steps\"><li aria-current=\"step\" class=\"is-active\"><span class=\"mat-sr-only\">Schritt 1, Gruppe, aktuell</span></li><li><span class=\"mat-sr-only\">Schritt 2, Einladung</span></li></ol>", html);
        Assert.Contains("<section aria-labelledby=\"w-step1-title\" class=\"mat-wizard__step\" data-label=\"Gruppe\" id=\"w-step1\"><h2 class=\"mat-wizard__title\" id=\"w-step1-title\"><svg", html);
        Assert.Contains("<p class=\"mat-wizard__text\">Wie heißt die Gruppe?</p>F1</section>", html);
        Assert.Contains("data-label=\"Einladung\" data-optional=\"true\" id=\"w-step2\"", html);
        Assert.Contains("<div class=\"mat-btn-row mat-wizard__actions\" id=\"w-actions\">", html);

        var order = new[] { "data-wizard-next", "data-wizard-submit", "data-wizard-skip", "data-wizard-back", "mat-btn-row__spacer", "mat-btn--end" }
            .Select(marker => html.IndexOf(marker, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, order);
        Assert.Equal(order.OrderBy(i => i), order);
        Assert.Contains("<span>Gruppe anlegen</span>", html);
    }

    [Fact]
    public async Task A_form_section_has_its_head_beside_the_fields()
    {
        var html = await Render(new MsFormSectionTagHelper { Id = "s", Title = "Sitzungen", Text = "Wie lange eine Anmeldung gilt.", Columns = 2 }, "ms-form-section", childHtml: "F");
        Assert.Equal(
            "<div id=\"s\" class=\"mat-form__section\" role=\"group\" aria-labelledby=\"s-title\"><div class=\"mat-form__section-head\"><h2 id=\"s-title\">Sitzungen</h2>" +
            "<p>Wie lange eine Anmeldung gilt.</p></div><div class=\"mat-form__grid\">F</div></div>",
            html);
    }

    // ---------------------------------------------------------------------------------------------- fields

    [Fact]
    public async Task Choices_are_cards_in_a_fieldset_named_by_its_legend()
    {
        var html = await Render(Field("ef-mode", "choices", f =>
        {
            f.Name = "Input.ShareMode";
            f.Label = "Aufteilung";
            f.Value = "Factors";
            f.Choices = [new("Equal", "Gleichmäßig", "Alle zahlen gleich viel."), new("Factors", "Nach Anteilen", null, "users")];
        }), "ms-field");

        Assert.StartsWith("<fieldset class=\"mat-field mat-fieldset\" id=\"ef-mode-field\"><legend class=\"mat-legend\" id=\"ef-mode-legend\">Aufteilung</legend><div class=\"mat-choices\">", html);
        Assert.Contains("<label class=\"mat-choice\"><input aria-describedby=\"ef-mode-error\" id=\"ef-mode-equal\" name=\"Input.ShareMode\" type=\"radio\" value=\"Equal\" />" +
                        "<span class=\"mat-choice__text\"><strong>Gleichmäßig</strong><small>Alle zahlen gleich viel.</small></span></label>", html);
        Assert.Contains("<input aria-describedby=\"ef-mode-error\" checked=\"checked\" id=\"ef-mode-factors\" name=\"Input.ShareMode\" type=\"radio\" value=\"Factors\" />" +
                        "<svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-users\"></use></svg><span class=\"mat-choice__text\"><strong>Nach Anteilen</strong></span>", html);
        Assert.EndsWith("<span aria-live=\"polite\" class=\"mat-error\" id=\"ef-mode-error\"></span></fieldset>", html);
    }

    [Fact]
    public async Task Radios_can_stand_in_one_line()
    {
        var html = await Render(Field("cur", "radio", f =>
        {
            f.Name = "currency";
            f.Label = "Währung";
            f.Inline = true;
            f.Items = [new SelectListItem("Euro", "EUR", true), new SelectListItem("Franken", "CHF")];
        }), "ms-field");

        Assert.Contains("<div class=\"mat-checks mat-checks--inline\"><label class=\"mat-check\"><input aria-describedby=\"cur-error\" checked=\"checked\" id=\"cur-eur\" name=\"currency\" type=\"radio\" value=\"EUR\" /><span class=\"mat-check__text\">Euro</span></label>", html);
    }

    [Fact]
    public async Task A_switch_has_its_track_right_after_the_box()
    {
        var html = await Render(Field("inv", "switch", f => { f.Name = "invite"; f.Label = "Einladung per Link"; f.IsChecked = true; }), "ms-field");
        Assert.Contains(
            "<label class=\"mat-switch\" for=\"inv\"><input aria-describedby=\"inv-error\" checked=\"checked\" id=\"inv\" name=\"invite\" type=\"checkbox\" value=\"true\" />" +
            "<span class=\"mat-switch__track\"></span><span>Einladung per Link</span><input name=\"invite\" type=\"hidden\" value=\"false\" /></label>",
            html);
    }

    [Fact]
    public async Task A_value_to_copy_is_a_read_only_field_with_a_copy_button()
    {
        var html = await Render(Field("url", "static", f => { f.Label = "Einladungslink"; f.Value = "https://split.example.org/Join?token=a"; f.Copy = true; f.Mono = true; }), "ms-field");
        Assert.Contains(
            "<div class=\"mat-input-group\"><input class=\"mat-input mat-mono\" id=\"url\" readonly=\"readonly\" type=\"text\" value=\"https://split.example.org/Join?token=a\" />" +
            "<button class=\"mat-btn mat-btn--secondary\" data-copy=\"#url\" id=\"url-copy\" type=\"button\"><svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-copy\"></use></svg><span>Kopieren</span></button></div>",
            html);
    }

    [Fact]
    public async Task A_large_amount_is_a_large_input_group()
    {
        var html = await Render(Field("amt", "money", f => { f.Name = "amount"; f.Label = "Betrag"; f.Size = "lg"; }), "ms-field");
        Assert.Contains("<div class=\"mat-input-group mat-input-group--lg\"><input aria-describedby=\"amt-error\" autocomplete=\"off\" class=\"mat-input\"", html);

        var small = await Render(Field("q", "text", f => { f.Name = "q"; f.Label = "Suche"; f.Size = "sm"; }), "ms-field");
        Assert.Contains("class=\"mat-input mat-input--sm\"", small);
    }

    [Fact]
    public async Task A_select_searched_on_the_server_carries_only_the_chosen_option()
    {
        var html = await Render(Field("usr", "select", f =>
        {
            f.Name = "userId";
            f.Label = "Benutzer";
            f.SourceUrl = "/Admin/Users?handler=Search";
            f.OptionLabel = "Benutzer suchen";
            f.Items = [new SelectListItem("Horst", "7", true), new SelectListItem("Anna", "2")];
        }), "ms-field");

        Assert.Contains("<div class=\"mat-picker\" data-clearable=\"true\" data-picker=\"select\" data-placeholder=\"Benutzer suchen\" data-source-url=\"/Admin/Users?handler=Search\">", html);
        Assert.Contains("<input aria-describedby=\"usr-error\" autocomplete=\"off\" class=\"mat-picker__input\" id=\"usr\" name=\"userId\" value=\"7\" />", html);
        Assert.Contains("<button class=\"mat-picker__option\" data-value=\"7\" type=\"button\"><span class=\"mat-picker__text\"><span class=\"mat-picker__name\">Horst</span></span></button>", html);
        Assert.DoesNotContain("data-value=\"2\"", html);
    }

    [Fact]
    public async Task A_bare_field_is_only_the_control_with_a_hidden_label()
    {
        var html = await Render(Field("f1", "number", f => { f.Name = "Input.Shares[0].ShareFactor"; f.Label = "Anteil von Anna"; f.Bare = true; f.CssClass = "mat-w-auto"; }), "ms-field");
        Assert.StartsWith("<label class=\"mat-sr-only\" for=\"f1\">Anteil von Anna</label><div class=\"mat-stepper mat-w-auto\" data-stepper=\"data-stepper\">", html);
        Assert.DoesNotContain("mat-field", html);
        Assert.DoesNotContain("aria-describedby", html);

        var box = await Render(Field("f2", "checkbox", f => { f.Name = "Input.Shares[0].IsIncluded"; f.Label = "Anna beteiligen"; f.Bare = true; f.CssClass = "mat-item__check"; }), "ms-field");
        Assert.Equal("<input aria-label=\"Anna beteiligen\" class=\"mat-item__check\" id=\"f2\" name=\"Input.Shares[0].IsIncluded\" type=\"checkbox\" value=\"true\" />" +
                     "<input name=\"Input.Shares[0].IsIncluded\" type=\"hidden\" value=\"false\" />", box);
    }

    [Fact]
    public async Task An_existing_field_keeps_its_markup()
    {
        // The names and ids that js/offline-sync.js reads stay as they were.
        var html = await Render(Field("ef-desc", "text", f => { f.Name = "Input.Description"; f.Label = "Beschreibung"; f.FullWidth = true; }), "ms-field");
        Assert.Equal(
            "<div class=\"mat-field mat-field--full\" id=\"ef-desc-field\"><label class=\"mat-label\" for=\"ef-desc\">Beschreibung</label>" +
            "<input aria-describedby=\"ef-desc-error\" class=\"mat-input\" id=\"ef-desc\" name=\"Input.Description\" type=\"text\" value=\"\" />" +
            "<span aria-live=\"polite\" class=\"mat-error\" id=\"ef-desc-error\"></span></div>",
            html);
    }

    // ---------------------------------------------------------------------------------------------- harness

    private static MsFieldTagHelper Field(string id, string type, Action<MsFieldTagHelper> setup)
    {
        var field = new MsFieldTagHelper(null!) { Id = id, Type = type };
        setup(field);
        return field;
    }

    private static readonly HtmlEncoder Encoder = HtmlEncoder.Create(UnicodeRanges.All);

    /// <summary>Renders a tag helper as Razor would, with the child content given or rendered by child tag helpers sharing its items.</summary>
    internal static async Task<string> Render(
        TagHelper helper,
        string tag,
        TagHelperAttributeList? attributes = null,
        string? childHtml = null,
        Func<Dictionary<object, object>, Task<string>>? children = null,
        Dictionary<object, object>? items = null,
        ViewContext? view = null)
    {
        items ??= [];
        view ??= View();

        if (helper is MsTagHelperBase control)
        {
            control.ViewContext = view;
        }

        var context = new TagHelperContext(tag, attributes ?? [], items, Guid.NewGuid().ToString("N"));
        var output = new TagHelperOutput(tag, attributes ?? [], async (_, _) =>
        {
            var content = new DefaultTagHelperContent();

            if (children is not null)
            {
                // Razor hands a child the items of its parent as a copy: what the parent put there is shared.
                content.SetHtmlContent(await children(new Dictionary<object, object>(items)));
            }
            else if (childHtml is not null)
            {
                content.SetHtmlContent(childHtml);
            }

            return content;
        });

        helper.Init(context);
        await helper.ProcessAsync(context, output);

        // Razor writes the child content itself when the tag helper left it alone.
        if (!output.IsContentModified)
        {
            output.Content.SetHtmlContent(await output.GetChildContentAsync());
        }

        await using var writer = new StringWriter();
        output.WriteTo(writer, Encoder);
        return WebUtility.HtmlDecode(writer.ToString());
    }

    internal static ViewContext View(IServiceProvider? services = null)
    {
        var http = new DefaultHttpContext();

        if (services is not null)
        {
            http.RequestServices = services;
        }

        // As in a page: the html generator writes the rules of the model (data-val-*) only with client validation on.
        var provider = services?.GetService<IModelMetadataProvider>() ?? new EmptyModelMetadataProvider();
        return new ViewContext
        {
            HttpContext = http,
            ViewData = new ViewDataDictionary(provider, new ModelStateDictionary()),
            ClientValidationEnabled = true,
            FormContext = new FormContext()
        };
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MatSplit.sln")))
        {
            dir = dir.Parent;
        }

        return dir!.FullName;
    }

    [GeneratedRegex(@"<symbol\s+id=""mat-i-([a-z0-9-]+)""")]
    private static partial Regex SymbolRegex();

    [GeneratedRegex(@"id=""(ms-i-[a-z0-9-]+)""")]
    private static partial Regex AppSymbolRegex();

    [GeneratedRegex(@"(?<![\w-])(?:icon|action-icon|header-action-icon|icon-end|submit-icon)=""([a-z][a-z0-9-]*)""")]
    private static partial Regex IconAttributeRegex();

    [GeneratedRegex(@",\s*""([a-z][a-z0-9-]*)"",\s*""")]
    private static partial Regex HeaderActionIconRegex();
}

/// <summary>A field bound with for="…" renders through the html generator of the app: the rule of the model goes to the first radio.</summary>
public sealed class UiBoundFieldTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    public sealed class Kit
    {
        [Required(ErrorMessage = "Bitte wähle, wie aufgeteilt wird.")]
        [Display(Name = "Aufteilung")]
        public string? ShareMode { get; set; } = "Amounts";

        [Display(Name = "Einladung erlauben")]
        public bool Invite { get; set; } = true;
    }

    [Fact]
    public async Task Bound_choices_check_the_model_value_and_carry_the_required_rule_once()
    {
        var services = site.Services.CreateScope().ServiceProvider;
        var metadata = services.GetRequiredService<IModelMetadataProvider>();
        var explorer = metadata.GetModelExplorerForType(typeof(Kit), new Kit());

        var field = new MsFieldTagHelper(services.GetRequiredService<IHtmlGenerator>())
        {
            Id = "mode",
            Type = "choices",
            For = new ModelExpression("ShareMode", explorer.GetExplorerForProperty(nameof(Kit.ShareMode))),
            Choices = [new("Equal", "Gleichmäßig"), new("Amounts", "Feste Beträge")]
        };

        var html = await UiTagHelperTests.Render(field, "ms-field", view: UiTagHelperTests.View(services));

        Assert.Contains("<legend class=\"mat-legend\" id=\"mode-legend\">Aufteilung <span aria-hidden=\"true\" class=\"mat-req mat-text-danger\">*</span></legend>", html);
        Assert.Matches("id=\"mode-equal\"[^>]*required=\"required\"", html);
        Assert.Contains("data-msg-required=\"Bitte wähle, wie aufgeteilt wird.\"", html);
        Assert.Single(Regex.Matches(html, "required=\"required\""));
        Assert.Matches("checked=\"checked\"[^>]*id=\"mode-amounts\"", html);

        var toggle = new MsFieldTagHelper(services.GetRequiredService<IHtmlGenerator>())
        {
            Id = "inv",
            Type = "switch",
            For = new ModelExpression("Invite", explorer.GetExplorerForProperty(nameof(Kit.Invite)))
        };

        var switchHtml = await UiTagHelperTests.Render(toggle, "ms-field", view: UiTagHelperTests.View(services));
        Assert.Matches("<label class=\"mat-switch\" for=\"inv\"><input [^>]*checked=\"checked\"[^>]*type=\"checkbox\"[^>]*/><span class=\"mat-switch__track\"></span><span>Einladung erlauben</span><input name=\"Invite\" type=\"hidden\" value=\"false\" /></label>", switchHtml);
    }
}
