using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The back office (/Admin): the dashboard as a strip of key figures, the lists as tables whose name opens the record, the merge with
/// accounts searched on the server (FORM-25) and the settings in sections.
/// </summary>
public sealed partial class AdminPageTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [Fact]
    public async Task The_dashboard_shows_the_key_figures_as_a_linked_strip_and_one_system_card()
    {
        var html = await GetAsync(await AdminAsync(), "/Admin");

        Assert.Contains("class=\"mat-stats\"", html);
        Assert.Matches("<a[^>]*class=\"mat-stat\"[^>]*href=\"/Admin/Users\"", html);
        Assert.Matches("<a[^>]*class=\"mat-stat\"[^>]*href=\"/Admin/Groups\"", html);
        Assert.Matches(@"\d+ Admins? · \d+ G(ast|äste)", html);
        Assert.Contains("System & Konfiguration", html);
        Assert.Contains("mat-pill mat-pill--ok", html);
        Assert.Contains("Erlaubt", html);
        Assert.DoesNotContain("ms-kv--tile", html);

        // The menu has the lists and the settings; the page keeps only what the menu does not offer.
        Assert.Contains("href=\"/Admin/Users/Merge\"", html);
        Assert.DoesNotContain("admin-go-users", html);
        Assert.DoesNotContain("admin-go-settings", html);
    }

    [Fact]
    public async Task A_user_row_opens_the_account_and_a_search_without_hits_offers_the_reset()
    {
        var browser = await AdminAsync();
        var html = await GetAsync(browser, "/Admin/Users");

        Assert.Contains("class=\"mat-table__primary\"", html);
        Assert.Contains("href=\"/Admin/Users/Edit?id=", html);
        Assert.Contains("mat-table__cell-actions", html);
        Assert.DoesNotMatch(@"id=""admin-user-\d+-edit""", html);
        Assert.Matches("class=\"mat-toolbar__info\"[^>]*>\\d+ Benutzer<", html);

        var none = await GetAsync(browser, "/Admin/Users?search=zzzz-niemand");
        Assert.DoesNotContain("<table", none);
        Assert.Contains("Kein Benutzer gefunden", none);
        Assert.Contains("Filter zurücksetzen", none);
        Assert.Contains("0 von ", none);
    }

    [Fact]
    public async Task A_group_row_shows_its_members_as_avatars_and_opens_the_group()
    {
        var html = await GetAsync(await AdminAsync(), "/Admin/Groups");

        Assert.Contains("class=\"mat-avatars\"", html);
        Assert.Contains("aria-label=\"Mitglieder: ", html);
        Assert.Matches("<td class=\"mat-table__primary\"[^>]*>\\s*<div class=\"mat-table__name\">\\s*<span class=\"mat-min-w-0\">\\s*<a href=\"/Groups/Details\\?groupId=1\"", html);
        Assert.DoesNotMatch(@"id=""admin-group-\d+-details""", html);
    }

    [Fact]
    public async Task The_merge_search_answers_active_accounts_by_name_and_e_mail()
    {
        var dora = await CreateUserAsync("Dora Doppel", "dora.doppel@example.com");
        var doraTwin = await CreateUserAsync("Dora D.", "zweitkonto@example.com");
        var gone = await CreateUserAsync("Dora Gelöscht", "dora.weg@example.com");
        var merged = await CreateUserAsync("Dora Alt", "dora.alt@example.com");

        using (var scope = site.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserService>();
            Assert.True((await users.SoftDeleteUserAsync(gone)).IsSuccess);
            Assert.True((await users.MergeUsersAsync(merged, dora)).IsSuccess);
        }

        var browser = await AdminAsync();

        var byName = await SearchAsync(browser, "pick=source&q=dora");
        Assert.Equal(["Dora D.", "Dora Doppel"], byName.Names);
        Assert.Equal(2, byName.Total);
        Assert.False(byName.More);
        Assert.Contains("dora.doppel@example.com", byName.Descriptions[1]);

        var byMail = await SearchAsync(browser, "pick=target&q=zweitkonto");
        Assert.Equal(["Dora D."], byMail.Names);
        Assert.Equal(doraTwin.ToString(System.Globalization.CultureInfo.InvariantCulture), byMail.Values[0]);

        // The own account is never a source; as the target it may be chosen. The chosen other side is left out.
        Assert.DoesNotContain(DbInitializer.DefaultAdminLogin, (await SearchAsync(browser, "pick=source&q=admin")).Names);
        Assert.Contains(DbInitializer.DefaultAdminLogin, (await SearchAsync(browser, "pick=target&q=admin")).Names);
        Assert.Equal(["Dora D."], (await SearchAsync(browser, $"pick=source&q=dora&targetId={dora}")).Names);
    }

    [Fact]
    public async Task The_merge_search_is_for_administrators_only()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, await LocalUsers.CreateUserAsync(site, "Mira"), LocalUsers.Password);

        var response = await browser.GetAsync("/Admin/Users/Merge?handler=Users&pick=source&q=a");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/AccessDenied", response.Headers.Location?.OriginalString ?? string.Empty);
    }

    [Fact]
    public async Task The_merge_page_carries_only_the_chosen_accounts_and_shows_the_step()
    {
        var source = await CreateUserAsync("Quelle Quentin", "quentin@example.com");
        var target = await CreateUserAsync("Ziel Zora", "zora@example.com");

        var html = await GetAsync(await AdminAsync(), $"/Admin/Users/Merge?sourceId={source}&targetId={target}");

        Assert.Contains("data-source-url=\"/Admin/Users/Merge?handler=Users&pick=source\"", html);
        Assert.Contains("data-source-url=\"/Admin/Users/Merge?handler=Users&pick=target\"", html);
        Assert.Equal(2, PickerOption().Matches(html).Count);
        Assert.Contains($"data-value=\"{source}\"", html);
        Assert.Contains($"data-value=\"{target}\"", html);
        Assert.Contains("Schritt 2 von 3: Vorschau prüfen", html);
        Assert.Contains("Wird gelöscht", html);
        Assert.Contains("Bleibt", html);
        Assert.Contains("Nicht umkehrbar", html);
        Assert.Contains("id=\"merge-run\"", html);

        var empty = await GetAsync(await AdminAsync(), "/Admin/Users/Merge");
        Assert.Empty(PickerOption().Matches(empty));
        Assert.Contains("Schritt 1 von 3: Konten wählen", empty);
        Assert.DoesNotContain("id=\"merge-run\"", empty);
    }

    [Fact]
    public async Task The_merge_checks_the_posted_accounts_again()
    {
        var gone = await CreateUserAsync("Weg Walter", "walter@example.com");
        var target = await CreateUserAsync("Bleib Berta", "bleib.berta@example.com");

        using (var scope = site.Services.CreateScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<UserService>().SoftDeleteUserAsync(gone)).IsSuccess);
        }

        var browser = await AdminAsync();
        var page = await browser.GetStringAsync("/Admin/Users/Merge");
        var response = await browser.PostAsync("/Admin/Users/Merge", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(page),
            ["sourceId"] = gone.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["targetId"] = target.ToString(System.Globalization.CultureInfo.InvariantCulture),
        }));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Der Quell-Benutzer wurde nicht gefunden.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));

        using var check = site.Services.CreateScope();
        var db = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Null((await db.Users.SingleAsync(x => x.Id == gone)).MergedIntoUserId);
    }

    [Fact]
    public async Task The_settings_are_sections_and_keep_the_target_size_while_compression_is_off()
    {
        var browser = await AdminAsync();
        var html = await GetAsync(browser, "/Admin/Settings");

        Assert.Equal(4, Regex.Matches(html, "class=\"mat-form__section[\" ]").Count);
        foreach (var title in new[] { "Allgemein", "Sitzungen", "Belege", "Einladungen" })
        {
            Assert.Contains($">{title}</h2>", html);
        }

        Assert.Matches("id=\"asf-targetkb-field\"[^>]*data-show-if=\"Input.CompressReceipts\"|data-show-if=\"Input.CompressReceipts\"[^>]*id=\"asf-targetkb-field\"", html);
        Assert.DoesNotContain("admin-settings-card-title", html);

        try
        {
            Assert.Equal(HttpStatusCode.Redirect, (await PostSettingsAsync(browser, compress: true, targetKb: 800)).StatusCode);
            Assert.Equal(800, (await ConfigAsync()).ReceiptTargetKb);

            // Switched off, the target field is hidden and therefore not sent: the stored size stays.
            Assert.Equal(HttpStatusCode.Redirect, (await PostSettingsAsync(browser, compress: false, targetKb: null)).StatusCode);
            var config = await ConfigAsync();
            Assert.False(config.CompressReceipts);
            Assert.Equal(800, config.ReceiptTargetKb);
        }
        finally
        {
            await PostSettingsAsync(browser, compress: true, targetKb: 500);
        }
    }

    [Fact]
    public async Task The_user_editor_offers_the_roles_as_cards_and_creates_a_guest_from_the_card()
    {
        var browser = await AdminAsync();
        var page = await GetAsync(browser, "/Admin/Users/Edit");

        Assert.Contains("class=\"mat-choices\"", page);
        Assert.Contains("id=\"auf-role-admin\"", page);
        Assert.Contains("id=\"auf-role-anonymous\"", page);
        Assert.DoesNotContain("name=\"Input.IsAnonymous\"", page);

        var response = await browser.PostAsync("/Admin/Users/Edit", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(page),
            ["Input.Id"] = "0",
            ["Input.DisplayName"] = "Gast Gustav",
            ["Input.Role"] = "Anonymous",
            ["Input.SetPassword"] = "false",
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = site.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(x => x.DisplayName == "Gast Gustav");
        Assert.Equal(UserRole.Anonymous, user.Role);
        Assert.True(user.IsAnonymous);
    }

    private async Task<HttpClient> AdminAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        return browser;
    }

    private static async Task<string> GetAsync(HttpClient browser, string url)
    {
        var response = await browser.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private async Task<long> CreateUserAsync(string name, string email)
    {
        using var scope = site.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<UserService>()
            .CreateLocalUserAsync(name, email, LocalUsers.Password, UserRole.User);
        Assert.True(result.IsSuccess, result.Error);
        return result.Value.Id;
    }

    private static async Task<SearchAnswer> SearchAsync(HttpClient browser, string query)
    {
        var response = await browser.GetAsync("/Admin/Users/Merge?handler=Users&" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = json.RootElement.GetProperty("items").EnumerateArray().ToList();
        return new SearchAnswer(
            items.Select(x => x.GetProperty("value").GetString()!).ToList(),
            items.Select(x => x.GetProperty("name").GetString()!).ToList(),
            items.Select(x => x.GetProperty("description").GetString()!).ToList(),
            json.RootElement.GetProperty("more").GetBoolean(),
            json.RootElement.GetProperty("total").GetInt32());
    }

    private async Task<HttpResponseMessage> PostSettingsAsync(HttpClient browser, bool compress, int? targetKb)
    {
        var page = await browser.GetStringAsync("/Admin/Settings");
        var config = await ConfigAsync();
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(page),
            ["Input.AppName"] = config.AppName,
            ["Input.DefaultCurrency"] = config.DefaultCurrency,
            ["Input.SessionLifetimeDays"] = config.SessionLifetimeDays.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Input.MaxReceiptSizeMb"] = config.MaxReceiptSizeMb.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Input.CompressReceipts"] = compress ? "true" : "false",
            ["Input.AllowAnonymousJoin"] = config.AllowAnonymousJoin ? "true" : "false",
        };

        if (targetKb.HasValue)
        {
            form["Input.ReceiptTargetKb"] = targetKb.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return await browser.PostAsync("/Admin/Settings", new FormUrlEncodedContent(form));
    }

    private async Task<MatSplit.Web.Services.Models.AppConfig> ConfigAsync()
    {
        using var scope = site.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppConfigService>().GetAsync();
    }

    private static string Token(string html) => TokenPattern().Match(html).Groups[1].Value;

    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""")]
    private static partial Regex TokenPattern();

    [GeneratedRegex(@"class=""mat-picker__option""")]
    private static partial Regex PickerOption();

    private sealed record SearchAnswer(List<string> Values, List<string> Names, List<string> Descriptions, bool More, int Total);
}
