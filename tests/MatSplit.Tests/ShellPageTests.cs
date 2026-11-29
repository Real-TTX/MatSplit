using System.Net;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Pages.Account;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The frame of the app and the pages without a menu: the main action of the menu, the frame of the menu and the user menu in
/// the layout, no inline script, one MatUi card for sign-in, invitation, sign-out and errors, the wide column of the read-only
/// link, and the account page (the theme as a segmented control that a Save never overwrites).
/// </summary>
public sealed partial class ShellPageTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    private async Task<HttpClient> SignedInAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        return browser;
    }

    private static async Task<string> HtmlAsync(HttpClient browser, string url)
        => WebUtility.HtmlDecode(await (await browser.GetAsync(url)).Content.ReadAsStringAsync());

    [Fact]
    public async Task The_main_action_of_the_menu_adds_an_expense_to_the_open_group()
    {
        var browser = await SignedInAsync();

        var hub = await HtmlAsync(browser, "/Groups/Details?groupId=1");
        var first = NavItemRegex().Match(hub);
        Assert.True(first.Success);
        Assert.Contains("mat-nav__item--primary", first.Value);
        Assert.Contains("href=\"/Groups/Expenses/Edit?groupId=1\"", first.Value);
        Assert.Contains("Ausgabe erfassen", hub);

        // Without an open group it asks for the group first.
        var overview = await HtmlAsync(browser, "/Groups");
        Assert.Contains("href=\"/Groups/Expenses/New\"", NavItemRegex().Match(overview).Value);

        // On the page of a new expense it is the current page, the group item is not.
        var editor = await HtmlAsync(browser, "/Groups/Expenses/Edit?groupId=1");
        Assert.Matches("class=\"mat-nav__item mat-nav__item--primary is-active\" href=\"/Groups/Expenses/Edit\\?groupId=1\"\\s+aria-current=\"page\"", editor);
        var groupItem = Regex.Match(editor, "<a class=\"mat-nav__item is-active\" href=\"/Groups/Details\\?groupId=1\"[^>]*>");
        Assert.True(groupItem.Success);
        Assert.DoesNotContain("aria-current", groupItem.Value);
    }

    [Fact]
    public async Task The_layout_holds_the_frame_of_the_menu_and_the_user_menu_and_no_inline_script()
    {
        var browser = await SignedInAsync();

        foreach (var url in new[] { "/Groups", "/Account/Profile" })
        {
            var html = await HtmlAsync(browser, url);
            Assert.Contains("<aside class=\"mat-nav\" id=\"mat-nav\">", html);
            Assert.Contains("id=\"user-menu\" role=\"menu\"", html);
            Assert.Contains("href=\"/Account/Logout\"", html);
            Assert.DoesNotMatch(InlineScriptRegex(), html);
        }

        // The service worker is registered by site.js now.
        var siteJs = await site.CreateClient().GetStringAsync("/js/site.js");
        Assert.Contains("navigator.serviceWorker.register('/sw.js')", siteJs);
    }

    [Fact]
    public async Task Pages_without_a_menu_are_one_card_with_the_brand_inside()
    {
        var login = await HtmlAsync(site.Browser(), "/Account/Login?local=1");
        Assert.Contains("<div class=\"mat-auth__card\">", login);
        Assert.Matches("<div class=\"mat-auth__card\">\\s*<div class=\"mat-auth__brand\">", login);
        Assert.DoesNotContain("ms-auth__column", login);
        Assert.DoesNotContain("mat-app", login);
        Assert.Contains("id=\"login-form\"", login);
        Assert.Matches("class=\"mat-btn mat-btn--primary mat-btn--block\"[^>]*id=\"lf-submit\"", login);

        var missing = await site.Browser().GetAsync("/gibt-es-nicht");
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var error = WebUtility.HtmlDecode(await missing.Content.ReadAsStringAsync());
        Assert.Contains("<div class=\"mat-auth__card\">", error);
        Assert.Contains("Seite nicht gefunden", error);
        Assert.Contains("mat-empty", error);
        Assert.Contains("id=\"error-login\"", error);
        Assert.DoesNotContain("id=\"error-request\"", error);

        // Signed in, an error is a page without a menu as well (the menu would have no groups), without the way to the sign-in.
        var browser = await SignedInAsync();
        var signedIn = await HtmlAsync(browser, "/gibt-es-nicht");
        Assert.Contains("<div class=\"mat-auth__card\">", signedIn);
        Assert.DoesNotContain("<aside class=\"mat-nav\"", signedIn);
        Assert.DoesNotContain("id=\"error-login\"", signedIn);

        var denied = await browser.GetAsync("/AccessDenied?returnUrl=%2FGroups");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var deniedHtml = WebUtility.HtmlDecode(await denied.Content.ReadAsStringAsync());
        Assert.Contains("<div class=\"mat-auth__card\">", deniedHtml);
        Assert.Contains("Kein Zugriff", deniedHtml);
        Assert.Contains("href=\"/Groups\"", deniedHtml);
    }

    [Fact]
    public async Task The_sign_out_page_is_the_confirmation_with_one_primary_button()
    {
        var browser = await SignedInAsync();
        var html = await HtmlAsync(browser, "/Account/Logout");

        Assert.Contains("<div class=\"mat-auth__card\">", html);
        var submit = Regex.Match(html, "<button[^>]*id=\"logout-submit\"[^>]*>");
        Assert.True(submit.Success);
        Assert.Contains("mat-btn--primary", submit.Value);
        Assert.DoesNotContain("data-confirm", submit.Value);
        Assert.DoesNotContain("mat-btn--danger", submit.Value);

        var token = Browser.Token(html);
        var signedOut = await browser.PostAsync("/Account/Logout", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
        }));
        Assert.Equal(HttpStatusCode.Redirect, signedOut.StatusCode);
        Assert.Contains("/Account/Login", signedOut.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task The_invitation_names_the_group_and_shows_who_is_in_it()
    {
        string token;
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            token = (await db.Groups.SingleAsync(g => g.Id == 1)).InviteToken;
        }

        var html = await HtmlAsync(site.Browser(), "/Join?token=" + token);
        Assert.Contains("<h1>Demo: Urlaub Mallorca</h1>", html);
        Assert.Contains("class=\"mat-avatars\"", html);
        Assert.Contains("4 Mitglieder", html);
        Assert.Contains("id=\"jf-submit\"", html);
        Assert.Contains("Beitreten", html);

        var bad = await HtmlAsync(site.Browser(), "/Join?token=gibt-es-nicht");
        Assert.Contains("Beitritt nicht möglich", bad);
        Assert.Contains("id=\"join-error-login\"", bad);
    }

    [Fact]
    public async Task The_read_only_link_is_a_wide_column_without_a_card()
    {
        string token;
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var group = await db.Groups.SingleAsync(g => g.Id == 1);
            group.ReadOnlyEnabled = true;
            await db.SaveChangesAsync();
            token = group.ReadOnlyToken;
        }

        var html = await HtmlAsync(site.Browser(), "/View?token=" + token);
        Assert.Contains("<div class=\"ms-auth__public\">", html);
        Assert.DoesNotContain("<div class=\"mat-auth__card\">", html);
    }

    [Fact]
    public async Task The_theme_applies_at_once_and_saving_the_profile_keeps_it()
    {
        var browser = await SignedInAsync();
        var page = await HtmlAsync(browser, "/Account/Profile");

        Assert.Contains("data-theme-set=\"dark\"", page);
        Assert.Contains("data-theme-save-url=\"" + ProfileModel.ThemeSaveUrl + "\"", page);
        Assert.DoesNotContain("Input.Theme", page);
        Assert.DoesNotMatch(InlineScriptRegex(), page);
        Assert.Contains("/js/profile.js", page);
        Assert.Contains("Diese Sitzung", page);

        var token = Browser.Token(page);
        var theme = await browser.PostAsync(ProfileModel.ThemeSaveUrl, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["theme"] = "dark",
        }));
        Assert.Equal(HttpStatusCode.NoContent, theme.StatusCode);

        // The segmented control marks the stored theme.
        Assert.Matches("aria-pressed=\"true\"[^>]*data-theme-set=\"dark\"|data-theme-set=\"dark\"[^>]*aria-pressed=\"true\"", await HtmlAsync(browser, "/Account/Profile"));

        var saved = await browser.PostAsync("/Account/Profile", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Input.DisplayName"] = DbInitializer.DefaultAdminLogin,
            ["Input.Email"] = DbInitializer.DefaultAdminEmail,
            ["Input.PayPalAddress"] = "adminpaypal",
            ["Input.ChangePassword"] = "false",
        }));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);

        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var admin = await db.Users.AsNoTracking().SingleAsync(u => u.DisplayName == DbInitializer.DefaultAdminLogin);
        Assert.Equal(ThemeMode.Dark, admin.ThemePreference);
        Assert.Equal("adminpaypal", admin.PayPalAddress);
    }

    [Theory]
    [InlineData("2026-11-29 14:05", "heute, 14:05")]
    [InlineData("2026-11-28 09:12", "gestern, 09:12")]
    [InlineData("2026-11-20 18:30", "20.11.2026, 18:30")]
    public void A_moment_is_said_the_way_a_phone_says_it(string moment, string expected)
    {
        var now = new DateTime(2026, 11, 29, 16, 0, 0);
        Assert.Equal(expected, ProfileModel.DescribeMoment(DateTime.Parse(moment, System.Globalization.CultureInfo.InvariantCulture), now));
    }

    [Fact]
    public void A_session_of_a_phone_shows_a_phone()
    {
        var at = new DateTime(2026, 11, 29);
        Assert.True(new ProfileModel.SessionRow(1, "iPhone · Safari", at, at, at, false).IsPhone);
        Assert.True(new ProfileModel.SessionRow(2, "Android · Chrome", at, at, at, false).IsPhone);
        Assert.False(new ProfileModel.SessionRow(3, "Windows · Edge", at, at, at, true).IsPhone);
    }

    /// <summary>The first item of the main menu.</summary>
    [GeneratedRegex("<ul class=\"mat-nav__list\">\\s*<li>\\s*<a [^>]*>")]
    private static partial Regex NavItemRegex();

    /// <summary>A script element without a src: behaviour written into the page (CODE-02).</summary>
    [GeneratedRegex("<script(?![^>]*\\ssrc=)[^>]*>")]
    private static partial Regex InlineScriptRegex();
}

/// <summary>With MatIdentity the sign-in page offers it first, as the one primary button, and the local form after "oder".</summary>
public sealed class ShellIdentityLoginTests(IdentityFactory site) : IClassFixture<IdentityFactory>
{
    [Fact]
    public async Task MatIdentity_is_the_primary_way_in_and_the_local_form_follows()
    {
        var html = WebUtility.HtmlDecode(await site.Browser().GetStringAsync("/Account/Login?local=1"));

        var sso = html.IndexOf("id=\"lf-sso\"", StringComparison.Ordinal);
        var or = html.IndexOf("class=\"ms-auth__or\"", StringComparison.Ordinal);
        var form = html.IndexOf("id=\"login-form\"", StringComparison.Ordinal);
        Assert.True(sso > 0 && or > sso && form > or);

        Assert.Matches("class=\"mat-btn mat-btn--primary mat-btn--lg mat-btn--block\"[^>]*id=\"lf-sso\"", html);
        Assert.Matches("class=\"mat-btn mat-btn--secondary mat-btn--block\"[^>]*id=\"lf-submit\"", html);
        // The icon of the button is the one of the toolkit sprite (it was a name the app did not know).
        Assert.Contains("<use href=\"#mat-i-login\"></use></svg><span>Mit MatIdentity anmelden</span>", html);
    }
}
