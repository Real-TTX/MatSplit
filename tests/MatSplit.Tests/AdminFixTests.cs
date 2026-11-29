using System.Net;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Services;
using MatSplit.Web.Ui;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The back office after the review: the status filter of the lists binds an empty choice, a refused form marks its fields,
/// links its summary to them and puts the focus on the first one, the merge checks its pickers in the browser, and the admin
/// pages use one wording for the kinds of account.
/// </summary>
public sealed partial class AdminFixTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    // ---------------------------------------------------------------------------------------------- func-1: the status filter

    [Theory]
    [InlineData("/Admin/Users?search=a&role=&kind=&sort=&includeDeleted=")]
    [InlineData("/Admin/Groups?search=a&sort=&includeDeleted=")]
    public async Task The_empty_status_filter_is_no_error_of_the_field(string url)
    {
        var html = await GetAsync(await AdminAsync(), url);

        Assert.DoesNotContain("Dieses Feld darf nicht leer sein.", html);
        Assert.DoesNotContain("is-invalid", html);
        Assert.DoesNotContain("aria-invalid", html);
        Assert.Matches("<option value=\"true\">Auch gelöschte (Konten|Gruppen)</option>", html);
    }

    [Fact]
    public async Task The_status_filter_still_lists_the_deleted_accounts_and_keeps_its_choice()
    {
        var gone = await CreateUserAsync("Filter Fritz", "filter.fritz@example.com");
        using (var scope = site.Services.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<UserService>().SoftDeleteUserAsync(gone)).IsSuccess);
        }

        var browser = await AdminAsync();
        var hidden = await GetAsync(browser, "/Admin/Users?search=Filter+Fritz&includeDeleted=");
        Assert.Contains("Kein Benutzer gefunden", hidden);
        Assert.DoesNotContain("<span>Filter Fritz</span>", hidden);

        var shown = await GetAsync(browser, "/Admin/Users?search=Filter+Fritz&includeDeleted=true");
        Assert.Contains("<span>Filter Fritz</span>", shown);
        Assert.Contains("<option selected=\"selected\" value=\"true\">Auch gelöschte Konten</option>", shown);
        Assert.Contains("includeDeleted=true", shown);
    }

    // ---------------------------------------------------------------------------------------------- a11y-2: refused fields

    [Fact]
    public async Task A_refused_field_is_aria_invalid_and_the_first_one_has_the_focus()
    {
        var view = UiTagHelperTests.View();
        view.ViewData.ModelState.AddModelError("Input.Name", "Bitte einen Namen angeben.");
        view.ViewData.ModelState.AddModelError("Input.Note", "Höchstens 10 Zeichen.");

        var first = await UiTagHelperTests.Render(Field("n", "text", f => { f.Name = "Input.Name"; f.Label = "Name"; }), "ms-field", view: view);
        var second = await UiTagHelperTests.Render(Field("o", "text", f => { f.Name = "Input.Note"; f.Label = "Notiz"; }), "ms-field", view: view);
        var asking = await UiTagHelperTests.Render(Field("p", "text", f => { f.Name = "Input.Other"; f.Label = "Anderes"; f.Autofocus = true; }), "ms-field", view: view);

        Assert.Contains("class=\"mat-field is-invalid\"", first);
        Assert.Matches("<input aria-describedby=\"n-error\" aria-invalid=\"true\" autofocus=\"autofocus\" class=\"mat-input\" id=\"n\"", first);
        Assert.Contains("<span aria-live=\"polite\" class=\"mat-error\" id=\"n-error\">Bitte einen Namen angeben.</span>", first);

        // One focus per page: the second wrong field is marked, but does not take it; a field that asked for it gives it up.
        Assert.Contains("aria-invalid=\"true\"", second);
        Assert.DoesNotContain("autofocus", second);
        Assert.DoesNotContain("autofocus", asking);
        Assert.DoesNotContain("aria-invalid", asking);

        // Without errors a field keeps the focus it asks for.
        var calm = await UiTagHelperTests.Render(Field("q", "text", f => { f.Name = "Input.Name"; f.Label = "Name"; f.Autofocus = true; }), "ms-field");
        Assert.Contains("autofocus=\"autofocus\"", calm);
        Assert.DoesNotContain("aria-invalid", calm);
    }

    [Fact]
    public async Task A_refused_group_of_radios_and_a_refused_picker_are_marked_at_their_control()
    {
        var view = UiTagHelperTests.View();
        view.ViewData.ModelState.AddModelError("mode", "Bitte wähle, wie aufgeteilt wird.");
        view.ViewData.ModelState.AddModelError("userId", "Bitte einen Benutzer wählen.");

        var radios = await UiTagHelperTests.Render(Field("m", "radio", f =>
        {
            f.Name = "mode";
            f.Label = "Aufteilung";
            f.Items = [new SelectListItem("Gleich", "Equal"), new SelectListItem("Beträge", "Amounts")];
        }), "ms-field", view: view);

        Assert.Matches("<input aria-describedby=\"m-error\" aria-invalid=\"true\" autofocus=\"autofocus\" id=\"m-equal\"", radios);
        Assert.Matches("<input aria-describedby=\"m-error\" id=\"m-amounts\"", radios);
        Assert.Single(Regex.Matches(radios, "aria-invalid"));

        var picker = await UiTagHelperTests.Render(Field("u", "select", f =>
        {
            f.Name = "userId";
            f.Label = "Benutzer";
            f.SourceUrl = "/Admin/Users/Merge?handler=Users";
        }), "ms-field", view: view);

        Assert.Contains("<input aria-describedby=\"u-error\" aria-invalid=\"true\" autocomplete=\"off\" class=\"mat-picker__input\" id=\"u\" name=\"userId\" value=\"\" />", picker);
    }

    [Fact]
    public async Task The_message_a_page_gives_for_a_rule_goes_onto_the_control()
    {
        var attributes = new TagHelperAttributeList { new TagHelperAttribute("data-msg-required", "Bitte das Ziel wählen.") };
        var html = await UiTagHelperTests.Render(Field("t", "select", f =>
        {
            f.Name = "targetId";
            f.Label = "Ziel";
            f.Required = true;
            f.SourceUrl = "/Admin/Users/Merge?handler=Users";
        }), "ms-field", attributes: attributes);

        Assert.Contains("<div class=\"mat-field\" id=\"t-field\">", html);
        Assert.Matches("<input [^>]*data-msg-required=\"Bitte das Ziel wählen.\"[^>]*id=\"t\"[^>]*required=\"required\"", html);

        var radios = await UiTagHelperTests.Render(Field("r", "radio", f =>
        {
            f.Name = "how";
            f.Label = "Kontakt";
            f.Required = true;
            f.Items = [new SelectListItem("E-Mail", "mail"), new SelectListItem("Telefon", "phone")];
        }), "ms-field", attributes: new TagHelperAttributeList { new TagHelperAttribute("data-msg-required", "Bitte eine Art wählen.") });

        Assert.Single(Regex.Matches(radios, "data-msg-required"));
        Assert.Matches("data-msg-required=\"Bitte eine Art wählen.\" id=\"r-mail\"", radios);
    }

    [Fact]
    public async Task The_summary_of_a_refused_form_links_every_message_to_its_control()
    {
        var view = UiTagHelperTests.View();
        view.ViewData.ModelState.AddModelError("Input.Name", "Bitte einen Namen angeben.");
        view.ViewData.ModelState.AddModelError("Input.Mode", "Bitte wähle, wie aufgeteilt wird.");
        view.ViewData.ModelState.AddModelError(string.Empty, "Der Name ist schon vergeben.");
        view.ViewData.ModelState.AddModelError("Input.Hidden", "Nicht im Formular.");

        var form = new MsFormTagHelper(null!) { Id = "f", Antiforgery = false };
        var html = await UiTagHelperTests.Render(form, "ms-form", view: view, children: async items =>
            await UiTagHelperTests.Render(Field("f-name", "text", f => { f.Name = "Input.Name"; f.Label = "Name"; }), "ms-field", items: items, view: view) +
            await UiTagHelperTests.Render(Field("f-mode", "choices", f =>
            {
                f.Name = "Input.Mode";
                f.Label = "Aufteilung";
                f.Choices = [new("Equal", "Gleichmäßig"), new("Amounts", "Feste Beträge")];
            }), "ms-field", items: items, view: view));

        Assert.Contains("<div class=\"mat-alert mat-alert--danger\" data-validation-summary=\"true\" id=\"f-summary\" role=\"alert\">", html);
        Assert.Contains("<li><a href=\"#f-name\">Name: Bitte einen Namen angeben.</a></li>", html);
        Assert.Contains("<li><a href=\"#f-mode-equal\">Aufteilung: Bitte wähle, wie aufgeteilt wird.</a></li>", html);
        Assert.Contains("<li>Der Name ist schon vergeben.</li>", html);
        Assert.Contains("<li>Nicht im Formular.</li>", html);
        Assert.True(html.IndexOf("data-validation-summary", StringComparison.Ordinal) < html.IndexOf("id=\"f-name\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_refused_user_form_marks_its_fields_links_them_and_focuses_the_first()
    {
        var browser = await AdminAsync();
        var page = await GetAsync(browser, "/Admin/Users/Edit");
        var response = await browser.PostAsync("/Admin/Users/Edit", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(page),
            ["Input.Id"] = "0",
            ["Input.DisplayName"] = string.Empty,
            ["Input.Role"] = "User",
            ["Input.SetPassword"] = "true",
            ["Input.NewPassword"] = string.Empty,
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Contains("<a href=\"#auf-name\">Anzeigename: Bitte einen Anzeigenamen angeben.</a>", html);
        Assert.Contains("<a href=\"#auf-password\">Neues Passwort: Bitte ein Passwort angeben.</a>", html);
        Assert.Matches("<input [^>]*aria-invalid=\"true\"[^>]*autofocus=\"autofocus\"[^>]*id=\"auf-name\"", html);
        Assert.Matches("<input [^>]*aria-invalid=\"true\"[^>]*id=\"auf-password\"", html);
        Assert.Single(Regex.Matches(html, "autofocus=\"autofocus\""));
    }

    // ---------------------------------------------------------------------------------------------- a11y-8 / a11y-12

    [Fact]
    public async Task A_form_section_is_an_h2_and_an_h3_when_a_titled_card_holds_it()
    {
        var plain = await UiTagHelperTests.Render(new MsFormSectionTagHelper { Id = "s", Title = "Profil" }, "ms-form-section", childHtml: "F");
        Assert.Contains("<h2 id=\"s-title\">Profil</h2>", plain);

        var nested = await UiTagHelperTests.Render(new MsFormSectionTagHelper { Id = "t", Title = "Profil", Level = 3 }, "ms-form-section", childHtml: "F");
        Assert.Contains("<h3 id=\"t-title\">Profil</h3>", nested);

        var css = await File.ReadAllTextAsync(Path.Combine(WebRoot(), "wwwroot", "css", "app.css"));
        Assert.Contains(".mat-form__section-head > h2 { font-size: var(--mat-fs-lg); }", css);
    }

    [Fact]
    public void Nothing_uses_the_old_separator_and_its_rule_is_gone()
    {
        var web = WebRoot();
        var files = Directory.EnumerateFiles(web, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cshtml", StringComparison.Ordinal) || path.EndsWith(".cs", StringComparison.Ordinal)
                           || path.EndsWith(Path.Combine("css", "app.css"), StringComparison.Ordinal) || path.EndsWith(Path.Combine("js", "site.js"), StringComparison.Ordinal))
            .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                           && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal));

        Assert.DoesNotContain(files, path => File.ReadAllText(path).Contains("ms-sep", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------------------------------------- the merge

    [Fact]
    public async Task The_merge_pickers_are_required_with_their_own_words_and_cancel_looks_the_same_in_both_steps()
    {
        var browser = await AdminAsync();
        var first = await GetAsync(browser, "/Admin/Users/Merge");

        Assert.Matches("<input [^>]*data-msg-required=\"Bitte die Quelle wählen.\"[^>]*id=\"merge-source\"[^>]*required=\"required\"", first);
        Assert.Matches("<input [^>]*data-msg-required=\"Bitte das Ziel wählen.\"[^>]*id=\"merge-target\"[^>]*required=\"required\"", first);
        Assert.Contains("<a class=\"mat-btn mat-btn--ghost mat-btn--end\" href=\"/Admin/Users\" id=\"merge-back\"", first);

        var source = await CreateUserAsync("Abbruch Anton", "abbruch.anton@example.com");
        var target = await CreateUserAsync("Abbruch Berta", "abbruch.berta@example.com");
        var second = await GetAsync(browser, $"/Admin/Users/Merge?sourceId={source}&targetId={target}");

        Assert.Contains("<a class=\"mat-btn mat-btn--ghost mat-btn--end\" href=\"/Admin/Users\" id=\"merge-abort\"><svg aria-hidden=\"true\" class=\"mat-icon\" focusable=\"false\"><use href=\"#mat-i-x\"></use></svg><span>Abbrechen</span></a>", second);
    }

    // ---------------------------------------------------------------------------------------------- the user editor

    [Fact]
    public async Task Another_account_has_merge_in_the_header_and_back_only_from_600_px()
    {
        var other = await CreateUserAsync("Kopf Konrad", "kopf.konrad@example.com");
        var browser = await AdminAsync();
        var html = await GetAsync(browser, $"/Admin/Users/Edit?id={other}");

        Assert.Contains($"href=\"/Admin/Users/Merge?sourceId={other}\"", html);
        Assert.Matches($"<a class=\"mat-btn mat-btn--ghost mat-btn--icon[^\"]*\" href=\"/Admin/Users/Merge\\?sourceId={other}\"\\s+aria-label=\"Zusammenführen\"", html);
        Assert.DoesNotContain("id=\"auf-merge\"", html);
        Assert.Matches("class=\"mat-btn mat-btn--secondary mat-d-none mat-d-sm-inline-flex\" href=\"/Admin/Users\" id=\"auf-back\"", html);
        Assert.Contains("id=\"auf-delete\"", html);

        // The own account can be neither deleted nor merged here: the way back stays on every width.
        var own = await GetAsync(browser, $"/Admin/Users/Edit?id={await AdminIdAsync()}");
        Assert.DoesNotContain("/Admin/Users/Merge?sourceId=", own);
        Assert.Contains("class=\"mat-btn mat-btn--secondary\" href=\"/Admin/Users\" id=\"auf-back\"", own);
        Assert.DoesNotContain("id=\"auf-delete\"", own);
    }

    [Fact]
    public async Task The_password_hint_says_what_happens_to_the_account()
    {
        long guest;
        using (var scope = site.Services.CreateScope())
        {
            guest = (await scope.ServiceProvider.GetRequiredService<UserService>().CreateAnonymousUserAsync("Hinweis Hanna")).Id;
        }

        var withPassword = await CreateUserAsync("Hinweis Hugo", "hinweis.hugo@example.com");
        var browser = await AdminAsync();

        var none = await GetAsync(browser, $"/Admin/Users/Edit?id={guest}");
        Assert.Contains("Ohne Passwort kann sich das Konto nicht selbst anmelden.", none);
        Assert.DoesNotContain("Ersetzt das bisherige Passwort.", none);

        var some = await GetAsync(browser, $"/Admin/Users/Edit?id={withPassword}");
        Assert.Contains("Ersetzt das bisherige Passwort.", some);
        Assert.DoesNotContain("Ohne Passwort kann sich das Konto nicht selbst anmelden.", some);
    }

    // ---------------------------------------------------------------------------------------------- wording and layout

    [Fact]
    public async Task The_admin_pages_call_a_link_guest_a_guest()
    {
        long guest;
        using (var scope = site.Services.CreateScope())
        {
            guest = (await scope.ServiceProvider.GetRequiredService<UserService>().CreateAnonymousUserAsync("Wort Willi")).Id;
        }

        var browser = await AdminAsync();
        var list = await GetAsync(browser, "/Admin/Users?search=Wort+Willi");
        Assert.Contains("<td data-label=\"Rolle\">Gast</td>", list);
        Assert.Contains("<option value=\"Anonymous\">Gast</option>", list);
        Assert.Contains("<option value=\"anonymous\">Gast ohne Anmeldung</option>", list);
        Assert.DoesNotContain(">Anonym", list);

        var target = await CreateUserAsync("Wort Wanda", "wort.wanda@example.com");
        var merge = await GetAsync(browser, $"/Admin/Users/Merge?sourceId={guest}&targetId={target}");
        Assert.Matches("<dt>Rolle</dt>\\s*<dd>Gast</dd>", merge);
        Assert.Matches("<dt>Rolle</dt>\\s*<dd>Benutzer</dd>", merge);
        Assert.DoesNotContain(">Anonym<", merge);

        var editor = await GetAsync(browser, "/Admin/Users/Edit");
        Assert.Matches("id=\"auf-role-anonymous\"[^>]*/><svg[^>]*><use href=\"#mat-i-link\"></use></svg><span class=\"mat-choice__text\"><strong>Gast</strong>", editor);
    }

    [Fact]
    public async Task A_group_without_invitation_shows_its_state_under_the_name()
    {
        long id;
        using (var scope = site.Services.CreateScope())
        {
            var groups = scope.ServiceProvider.GetRequiredService<GroupService>();
            var created = await groups.CreateGroupAsync("Ohne Link Gruppe", "Nur auf Einladung", "EUR", await AdminIdAsync());
            Assert.True(created.IsSuccess, created.Error);
            id = created.Value.Id;
            Assert.True((await groups.SetInviteEnabledAsync(id, false)).IsSuccess);
        }

        var html = await GetAsync(await AdminAsync(), "/Admin/Groups?search=Ohne+Link");

        Assert.Matches(
            $"<span class=\"mat-min-w-0\">\\s*<a href=\"/Groups/Details\\?groupId={id}\">Ohne Link Gruppe</a>\\s*<small>Nur auf Einladung</small>\\s*" +
            "<span class=\"mat-d-block mat-mt-1\"><span class=\"mat-pill[^\"]*\">[^<]*(<[^>]+>[^<]*)*Einladung aus",
            html);
    }

    [Fact]
    public async Task The_connections_say_what_they_are_without_a_product_name()
    {
        var html = await GetAsync(await AdminAsync(), "/Admin/Connections");
        Assert.Contains("Was MatSplit von anderen Apps nutzt und dem Home-Screen beiträgt", html);
        Assert.DoesNotContain("von MatOS und MatIdentity nutzt", html);
    }

    // ---------------------------------------------------------------------------------------------- harness

    private static MsFieldTagHelper Field(string id, string type, Action<MsFieldTagHelper> setup)
    {
        var field = new MsFieldTagHelper(null!) { Id = id, Type = type };
        setup(field);
        return field;
    }

    private async Task<HttpClient> AdminAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        return browser;
    }

    private async Task<long> AdminIdAsync()
    {
        using var scope = site.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users
            .Where(x => x.DisplayName == DbInitializer.DefaultAdminLogin)
            .Select(x => x.Id)
            .FirstAsync();
    }

    private async Task<long> CreateUserAsync(string name, string email)
    {
        using var scope = site.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<UserService>()
            .CreateLocalUserAsync(name, email, LocalUsers.Password, UserRole.User);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value.Id;
    }

    private static async Task<string> GetAsync(HttpClient browser, string url)
    {
        var response = await browser.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private static string WebRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MatSplit.sln")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir!.FullName, "src", "MatSplit.Web");
    }

    private static string Token(string html) => TokenPattern().Match(html).Groups[1].Value;

    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""")]
    private static partial Regex TokenPattern();
}
