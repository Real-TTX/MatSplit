using System.Net;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The fixes of the shell: X-Frame-Options on every answer (MAT_FRAME_ANCESTORS still wins), the two menus of an administrator
/// with the switcher at the end of the menu, the type of the history as a radio of the Filter dialog, the links of the share page
/// in full, the one e-mail field of a guest's account page, the words for the kinds of account and the German quotes of a toast.
/// </summary>
public sealed partial class ShellFixTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    private async Task<HttpClient> AdminAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        return browser;
    }

    private static async Task<string> HtmlAsync(HttpClient browser, string url)
    {
        var response = await browser.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private async Task<long> DemoGroupAsync()
    {
        using var scope = site.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName)).Id;
    }

    // ------------------------------------------------------------------------------------------------ sec-4: framing

    [Theory]
    [InlineData("/health")]
    [InlineData("/View?token=kein-gueltiger-link")]
    public async Task An_answer_without_a_form_may_not_be_framed_by_another_site(string url)
    {
        // Neither has an anti-forgery token, which would bring its own X-Frame-Options.
        var response = await site.Browser().GetAsync(url);

        Assert.Equal("SAMEORIGIN", string.Join(",", response.Headers.GetValues("X-Frame-Options")));
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task A_page_with_a_form_keeps_one_X_Frame_Options()
    {
        var response = await site.Browser().GetAsync("/Account/Login?local=1");

        Assert.Equal(["SAMEORIGIN"], response.Headers.GetValues("X-Frame-Options"));
    }

    // ------------------------------------------------------------------------------------------------ a11y-9: two menus

    [Fact]
    public async Task An_administrator_has_two_menus_and_the_switcher_at_the_end_of_the_menu()
    {
        var browser = await AdminAsync();
        var html = await HtmlAsync(browser, "/Groups");

        // The work is shown, the administration is the hidden second panel; no heading "Administration" in the menu.
        Assert.Contains("<nav class=\"mat-nav__scroll\" aria-label=\"Gruppen\" data-nav-panel=\"work\">", html);
        Assert.Contains("<nav class=\"mat-nav__scroll\" aria-label=\"Administration\" data-nav-panel=\"admin\" hidden=\"hidden\">", html);
        Assert.DoesNotContain("role=\"presentation\">Administration<", html);

        // The switcher comes after the panels and before the foot, opens upwards and names the work.
        var admin = html.IndexOf("data-nav-panel=\"admin\"", StringComparison.Ordinal);
        var switcher = html.IndexOf("<div class=\"mat-nav__switch mat-nav__switch--end\">", StringComparison.Ordinal);
        var foot = html.IndexOf("<div class=\"mat-nav__foot\">", StringComparison.Ordinal);
        Assert.True(admin > 0 && switcher > admin && foot > switcher, "the switcher sits between the panels and the foot");
        Assert.Matches("class=\"mat-switcher\" data-menu-toggle=\"nav-switch-menu\" data-menu-place=\"top\"", html);
        Assert.Contains("<span class=\"mat-switcher__name\">Gruppen</span>", html);

        // Its popup is at the end of the page, outside the menu, and names the menu as its scope.
        var popup = PopupRegex().Match(html);
        Assert.True(popup.Success);
        Assert.True(popup.Index > html.IndexOf("</aside>", StringComparison.Ordinal));
        Assert.Matches("aria-checked=\"true\"\\s+data-nav-set=\"work\"", popup.Value);
        Assert.Matches("aria-checked=\"false\"\\s+data-nav-set=\"admin\"", popup.Value);

        // The main action stays the first item of the work.
        Assert.Matches("data-nav-panel=\"work\">\\s*<ul class=\"mat-nav__list\">\\s*<li>\\s*<a class=\"mat-nav__item mat-nav__item--primary", html);
    }

    [Fact]
    public async Task A_page_of_the_administration_shows_its_menu_on_load()
    {
        var browser = await AdminAsync();
        var html = await HtmlAsync(browser, "/Admin/Users");

        Assert.Contains("data-nav-panel=\"work\" hidden=\"hidden\">", html);
        Assert.Contains("<nav class=\"mat-nav__scroll\" aria-label=\"Administration\" data-nav-panel=\"admin\">", html);
        Assert.Contains("<span class=\"mat-switcher__name\">Administration</span>", html);
        Assert.Matches("aria-checked=\"true\"\\s+data-nav-set=\"admin\"", PopupRegex().Match(html).Value);
        Assert.Matches("<a class=\"mat-nav__item is-active\" href=\"/Admin/Users\" aria-current=\"page\">", html);
    }

    [Fact]
    public async Task A_user_has_one_menu_without_a_switcher_and_is_called_Benutzer()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, await LocalUsers.CreateUserAsync(site, "Menno"), LocalUsers.Password);
        var html = await HtmlAsync(browser, "/Groups");

        Assert.Contains("<nav class=\"mat-nav__scroll\" aria-label=\"Hauptnavigation\">", html);
        Assert.DoesNotContain("data-nav-panel", html);
        Assert.DoesNotContain("mat-switcher", html);
        Assert.DoesNotContain("nav-switch-menu", html);
        Assert.DoesNotContain("href=\"/Admin/Users\"", html);

        // The menu and the head of the user menu use the words of the account kinds.
        Assert.Contains("<span class=\"mat-user__role\">Benutzer</span>", html);
        Assert.Contains("<small>Benutzer</small>", html);
        Assert.DoesNotContain(">Mitglied<", html);
    }

    // ------------------------------------------------------------------------------------------------ a11y-5: the type of the history

    [Fact]
    public async Task The_type_of_the_history_is_a_radio_of_the_Filter_dialog()
    {
        var browser = await AdminAsync();
        var url = $"/Groups/History?groupId={await DemoGroupAsync()}";
        var html = await HtmlAsync(browser, url);

        // Between the toolbar and the list there is no second control; the type is a group of radios in the Filter dialog.
        Assert.DoesNotContain("mat-seg", html);
        Assert.DoesNotContain("ms-history__seg", html);
        var dialog = Regex.Match(html, "<dialog[^>]*id=\"history-filter-filter\".*?</dialog>", RegexOptions.Singleline);
        Assert.True(dialog.Success);
        Assert.Contains("<fieldset class=\"mat-field mat-fieldset\" id=\"history-type-field\">", dialog.Value);
        foreach (var value in new[] { "all", "expenses", "payments", "members" })
        {
            Assert.Matches($"<input(?=[^>]*form=\"history-filter-form\")(?=[^>]*name=\"filter\")(?=[^>]*value=\"{value}\")[^>]*>", dialog.Value);
        }

        // Without a type "Alle" is checked and no filter is in effect.
        Assert.Matches("<input(?=[^>]*id=\"history-type-all\")(?=[^>]*checked=\"checked\")[^>]*>", html);
        Assert.DoesNotMatch("data-dialog-open=\"history-filter-filter\"[^>]*>(?:(?!</button>).)*mat-badge", html);

        // A type is a filter in effect: the button counts it, a chip names it, its radio is checked.
        var payments = await HtmlAsync(browser, url + "&filter=payments");
        Assert.Contains("mat-toolbar__btn is-active\" data-dialog-open=\"history-filter-filter\"", payments);
        Assert.Contains("Typ: Zahlungen", payments);
        Assert.Matches("<input(?=[^>]*id=\"history-type-payments\")(?=[^>]*checked=\"checked\")[^>]*>", payments);
        Assert.DoesNotMatch("<input(?=[^>]*id=\"history-type-all\")(?=[^>]*checked=\"checked\")[^>]*>", payments);

        // "Alle" sends filter=all: the page answers with the address without a filter (the other tools stay).
        var all = await browser.GetAsync(url + "&search=Pizza&filter=all");
        Assert.Equal(HttpStatusCode.Redirect, all.StatusCode);
        Assert.Equal(url + "&search=Pizza", all.Headers.Location!.OriginalString);
    }

    // ------------------------------------------------------------------------------------------------ vis-9: the share page

    [Fact]
    public async Task The_links_of_the_share_page_are_shown_in_full_with_their_copy_button()
    {
        var browser = await AdminAsync();
        var groupId = await DemoGroupAsync();
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Groups.SingleAsync(g => g.Id == groupId)).ReadOnlyEnabled = true;
            await db.SaveChangesAsync();
        }

        var html = await HtmlAsync(browser, $"/Groups/Share?groupId={groupId}");

        Assert.Matches("<code class=\"ms-share__url\" id=\"share-url\">http://localhost/Join\\?token=[0-9a-f-]+</code>", html);
        Assert.Matches("<code class=\"ms-share__url\" id=\"ro-url\">http://localhost/View\\?token=[0-9a-f-]+</code>", html);
        Assert.Matches("<button(?=[^>]*data-copy=\"#share-url\")(?=[^>]*type=\"button\")[^>]*>", html);
        Assert.Matches("<button(?=[^>]*data-copy=\"#ro-url\")[^>]*>", html);
        Assert.Contains("role=\"group\" aria-labelledby=\"share-url-label\"", html);
        Assert.DoesNotMatch("<input[^>]*id=\"share-url\"", html);

        // The two cards of the management are stretched by the grid (no align-items: start any more).
        Assert.DoesNotContain("ms-share__manage", html);
        var css = await site.CreateClient().GetStringAsync("/css/app.css");
        Assert.DoesNotContain(".ms-share__manage", css);
        Assert.DoesNotContain(".ms-history__seg", css);
    }

    // ------------------------------------------------------------------------------------------------ vis-6, vis-7: a guest's account

    [Fact]
    public async Task A_guest_has_one_e_mail_field_and_a_save_keeps_the_address()
    {
        var groupId = await DemoGroupAsync();
        string token;
        using (var scope = site.Services.CreateScope())
        {
            token = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Groups.SingleAsync(g => g.Id == groupId)).InviteToken;
        }

        var guest = site.Browser();
        var join = await guest.GetStringAsync("/Join?token=" + token);
        var joined = await guest.PostAsync("/Join?token=" + token, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Browser.Token(join),
            ["Token"] = token,
            ["Input.DisplayName"] = "Gerda Gast",
        }));
        Assert.Equal(HttpStatusCode.Redirect, joined.StatusCode);

        // A guest without a password who has an address (it came from somewhere else, as from MatIdentity).
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.DisplayName == "Gerda Gast");
            Assert.Null(user.PasswordHash);
            user.Email = "gerda@example.com";
            await db.SaveChangesAsync();
        }

        var page = await HtmlAsync(guest, "/Account/Profile");
        Assert.Single(Regex.Matches(page, "<input[^>]*type=\"email\""));
        Assert.DoesNotContain("name=\"Input.Email\"", page);
        Assert.Matches("<input(?=[^>]*id=\"uf-email\")(?=[^>]*value=\"gerda@example.com\")[^>]*>", page);
        Assert.Contains("<dd>Gast</dd>", page);
        Assert.DoesNotContain("Gast (Einladungslink)", page);
        Assert.Contains("<small>Gast</small>", page);

        // Saving the profile (the form has no e-mail field for a guest) keeps the stored address.
        var saved = await guest.PostAsync("/Account/Profile", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Browser.Token(page),
            ["Input.DisplayName"] = "Gerda G.",
            ["Input.PayPalAddress"] = string.Empty,
            ["Input.ChangePassword"] = "false",
        }));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        using (var scope = site.Services.CreateScope())
        {
            var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u => u.DisplayName == "Gerda G.");
            Assert.Equal("gerda@example.com", user.Email);
        }
    }

    [Fact]
    public async Task A_user_keeps_the_e_mail_field_of_the_profile()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, await LocalUsers.CreateUserAsync(site, "Erika"), LocalUsers.Password);
        var page = await HtmlAsync(browser, "/Account/Profile");

        Assert.Contains("name=\"Input.Email\"", page);
        Assert.DoesNotContain("id=\"uf-email\"", page);
        Assert.Contains("<dd>Benutzer</dd>", page);
    }

    // ------------------------------------------------------------------------------------------------ vis-11: German quotes

    [Fact]
    public async Task The_toast_of_a_new_group_quotes_its_name_in_German()
    {
        var browser = await AdminAsync();
        var form = await browser.GetStringAsync("/Groups/Edit");
        var response = await browser.PostAsync("/Groups/Edit", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Browser.Token(form),
            ["Input.Id"] = "0",
            ["Input.Name"] = "Zitatprobe",
            ["Input.Currency"] = "EUR",
            ["Input.InviteEnabled"] = "true",
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var hub = await HtmlAsync(browser, response.Headers.Location!.OriginalString);
        Assert.Contains("data-toast=\"Gruppe „Zitatprobe“ wurde angelegt.\"", hub);
    }

    [GeneratedRegex("<div class=\"mat-menu\" id=\"nav-switch-menu\" role=\"menu\" aria-label=\"Menüs\" data-nav-scope=\"mat-nav\" hidden>.*?</div>", RegexOptions.Singleline)]
    private static partial Regex PopupRegex();
}

/// <summary>Installed by MatOS: MAT_FRAME_ANCESTORS removes the X-Frame-Options of every answer, those of the shell too.</summary>
public sealed class ShellFixFrameAncestorsTests(MatOsFactory site) : IClassFixture<MatOsFactory>
{
    [Theory]
    [InlineData("/health")]
    [InlineData("/View?token=kein-gueltiger-link")]
    public async Task MatOS_may_frame_an_answer_without_a_form(string url)
    {
        var response = await site.Browser().GetAsync(url);

        Assert.False(response.Headers.Contains("X-Frame-Options"));
        Assert.Contains("frame-ancestors 'self' " + MatOsFactory.Origin, string.Join(" ", response.Headers.GetValues("Content-Security-Policy")));
    }
}
