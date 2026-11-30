using System.Net;
using MatSplit.Web.Data;
using MatSplit.Web.Data.Entities;
using MatSplit.Web.Pages.Groups;
using MatSplit.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// Setting a group up and sharing it: the wizard of a new group (FORM-26), the plain edit form, the share page with its
/// three cards and the history feed. The posted names and handlers stay what they were.
/// </summary>
public sealed class ManagePageTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [Fact]
    public async Task A_new_group_is_set_up_in_a_wizard()
    {
        var browser = await AdminAsync();
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/Groups/Edit"));

        Assert.Contains("data-wizard=\"true\"", html);
        Assert.Contains("class=\"mat-steps\"", html);
        Assert.Equal(4, CountOf(html, "class=\"mat-wizard__step\""));
        Assert.Contains("data-label=\"Gruppe\"", html);
        Assert.Contains("data-label=\"Währung\"", html);
        Assert.Contains("data-label=\"Mitglieder\" data-optional=\"true\"", html);
        Assert.Contains("data-label=\"Einladung\"", html);
        Assert.Contains("data-picker=\"tags\"", html);
        Assert.Contains("name=\"Input.MemberNames\"", html);
        Assert.Contains("name=\"Input.Name\"", html);
        Assert.Contains("name=\"Input.Currency\"", html);
        Assert.Contains("name=\"Input.InviteEnabled\"", html);
        Assert.Contains("EUR – Euro", html);
        Assert.Contains("Gruppe anlegen", html);
        Assert.Contains("href=\"/Groups\"", html);
        Assert.DoesNotContain("Protokoll öffnen", html);
    }

    [Fact]
    public async Task The_wizard_creates_the_group_with_its_members_without_an_account()
    {
        var browser = await AdminAsync();
        var response = await PostAsync(browser, "/Groups/Edit", "/Groups/Edit", new()
        {
            ["Input.Id"] = "0",
            ["Input.Name"] = "Hüttenwochenende",
            ["Input.Description"] = "Drei Tage Hütte",
            ["Input.Currency"] = "CHF",
            ["Input.InviteEnabled"] = "false",
            ["Input.MemberNames"] = "Lena, Tom; lena\nJule, , admin",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Groups/Details?groupId=", response.Headers.Location!.OriginalString);

        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var group = await db.Groups.SingleAsync(g => g.Name == "Hüttenwochenende");
        Assert.Equal("CHF", group.Currency);
        Assert.False(group.InviteEnabled);

        var members = await db.GroupMembers.Include(m => m.User)
            .Where(m => m.GroupId == group.Id && m.UpdateState != UpdateState.Deleted)
            .ToListAsync();
        Assert.Equal(["admin", "Jule", "Lena", "Tom"], members.Select(m => m.User!.DisplayName).Order(StringComparer.OrdinalIgnoreCase));
        Assert.True(members.Single(m => m.User!.DisplayName == "admin").IsGroupAdmin);
        Assert.All(members.Where(m => m.User!.DisplayName != "admin"), m =>
        {
            Assert.True(m.User!.IsAnonymous);
            Assert.False(m.IsGroupAdmin);
            Assert.Equal(1, m.ShareFactor);
        });
    }

    [Fact]
    public async Task The_wizard_without_members_creates_the_group_as_before()
    {
        var browser = await AdminAsync();
        var response = await PostAsync(browser, "/Groups/Edit", "/Groups/Edit", new()
        {
            ["Input.Id"] = "0",
            ["Input.Name"] = "Nur ich",
            ["Input.Currency"] = "EUR",
            ["Input.InviteEnabled"] = "true",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var group = await db.Groups.SingleAsync(g => g.Name == "Nur ich");
        Assert.True(group.InviteEnabled);
        Assert.Equal(1, await db.GroupMembers.CountAsync(m => m.GroupId == group.Id));
    }

    [Fact]
    public async Task The_wizard_refuses_too_many_names_and_shows_the_step_again()
    {
        var browser = await AdminAsync();
        var names = string.Join(", ", Enumerable.Range(1, EditModel.MaxNewMembers + 1).Select(i => "Person " + i));
        var response = await PostAsync(browser, "/Groups/Edit", "/Groups/Edit", new()
        {
            ["Input.Id"] = "0",
            ["Input.Name"] = "Zu viele",
            ["Input.Currency"] = "EUR",
            ["Input.InviteEnabled"] = "true",
            ["Input.MemberNames"] = names,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains($"Höchstens {EditModel.MaxNewMembers} Namen auf einmal", html);
        Assert.Contains("is-invalid\" id=\"gf-members-field\"", html);
        Assert.Contains("value=\"Person 1, Person 2", html);

        using var scope = site.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<AppDbContext>().Groups.AnyAsync(g => g.Name == "Zu viele"));
    }

    [Fact]
    public async Task Editing_a_group_is_a_plain_form_with_the_invite_link_to_copy()
    {
        var browser = await AdminAsync();
        var groupId = await CreateGroupAsync("Segeltörn");
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync($"/Groups/Edit?id={groupId}"));

        Assert.DoesNotContain("data-wizard", html);
        Assert.Contains("class=\"mat-form__section", html);
        Assert.Contains("data-copy=\"#gf-invite-url\"", html);
        Assert.Contains("/Join?token=", html);
        Assert.Contains($"href=\"/Groups/Share?groupId={groupId}\"", html);
        Assert.Contains("class=\"mat-card__foot\"", html);
        Assert.Contains("<dt>Angelegt</dt>", html);
        Assert.Contains("handler=Delete", html);
        Assert.DoesNotContain("QR-Code", html); // visible text only (an asp-append-version hash may contain "QR")
        Assert.DoesNotContain("Protokoll öffnen", html);
        Assert.DoesNotContain("<h2 class=\"mat-card__title\">Gruppe bearbeiten", html);

        // Saving keeps its contract; names of the wizard are ignored when a group is edited.
        var response = await PostAsync(browser, $"/Groups/Edit?id={groupId}", $"/Groups/Edit?id={groupId}", new()
        {
            ["Input.Id"] = groupId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["Input.Name"] = "Segeltörn Kroatien",
            ["Input.Currency"] = "EUR",
            ["Input.InviteEnabled"] = "true",
            ["Input.RegenerateInvite"] = "false",
            ["Input.MemberNames"] = "Zoe",
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Groups/Details?groupId={groupId}", response.Headers.Location!.OriginalString);
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal("Segeltörn Kroatien", (await db.Groups.SingleAsync(g => g.Id == groupId)).Name);
        Assert.Equal(1, await db.GroupMembers.CountAsync(m => m.GroupId == groupId));
    }

    [Fact]
    public async Task The_share_page_has_three_cards_and_keeps_its_handlers()
    {
        var browser = await AdminAsync();
        var groupId = await CreateGroupAsync("Radtour");
        var url = $"/Groups/Share?groupId={groupId}";
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync(url));

        Assert.Contains("id=\"share-card\"", html);
        Assert.Contains("id=\"share-manage-card\"", html);
        Assert.Contains("id=\"share-ro-card\"", html);
        Assert.Contains("data-copy=\"#share-url\"", html);
        Assert.Contains("data-ms-share=\"true\"", html);
        Assert.Contains("https://wa.me/?text=", html);
        Assert.Contains("https://t.me/share/url?url=", html);
        Assert.Contains("handler=ToggleInvite", html);
        Assert.Contains("handler=RegenerateInvite", html);
        Assert.Contains("handler=ToggleReadOnly", html);
        Assert.Contains("mat-pill mat-pill--ok", html);
        Assert.DoesNotContain("ms-hero-icon", html);

        // Switch the invite off: the link and its share buttons go, a warning says why.
        var off = await PostAsync(browser, url, url + "&handler=ToggleInvite", new()
        {
            ["groupId"] = groupId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["enabled"] = "false",
        });
        Assert.Equal(HttpStatusCode.Redirect, off.StatusCode);
        Assert.Equal(url, off.Headers.Location!.OriginalString);
        html = WebUtility.HtmlDecode(await browser.GetStringAsync(url));
        Assert.Contains("id=\"share-disabled\"", html);
        Assert.DoesNotContain("id=\"share-url\"", html);
        Assert.Contains("Einschalten", html);

        // The read-only link on: it can be copied and regenerated.
        var readOnly = await PostAsync(browser, url, url + "&handler=ToggleReadOnly", new()
        {
            ["groupId"] = groupId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["enabled"] = "true",
        });
        Assert.Equal(HttpStatusCode.Redirect, readOnly.StatusCode);
        html = WebUtility.HtmlDecode(await browser.GetStringAsync(url));
        Assert.Contains("/View?token=", html);
        Assert.Contains("data-copy=\"#ro-url\"", html);
        Assert.Contains("handler=RegenerateReadOnly", html);

        using var scope = site.Services.CreateScope();
        var group = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Groups.SingleAsync(g => g.Id == groupId);
        Assert.False(group.InviteEnabled);
        Assert.True(group.ReadOnlyEnabled);
    }

    [Fact]
    public async Task The_history_is_a_feed_grouped_by_day_with_the_type_in_the_filter()
    {
        var browser = await AdminAsync();
        var groupId = await CreateGroupAsync("Kanutour");

        using (var scope = site.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var anna = await services.GetRequiredService<UserService>().CreateAnonymousUserAsync("Anna Kanu");
            await services.GetRequiredService<GroupService>().AddMemberAsync(groupId, anna.Id);
            await services.GetRequiredService<HistoryService>().LogAsync(
                groupId, anna.Id, HistoryService.EntityTypes.Expense, 1, HistoryService.Actions.Created,
                "Ausgabe \"Pizza am Fluss\" über 12,50 EUR wurde erfasst.");
        }

        var url = $"/Groups/History?groupId={groupId}";
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync(url));
        Assert.Contains("id=\"history-type-field\"", html);
        Assert.DoesNotContain("class=\"mat-seg ", html);
        Assert.Contains("class=\"mat-itemlist__group\"", html);
        Assert.Contains(">Heute</time>", html);
        Assert.Contains("hat eine Ausgabe hinzugefügt", html);
        Assert.Contains("„Pizza am Fluss“", html);
        Assert.Contains("12,50", html);
        Assert.Contains("ist der Gruppe beigetreten", html);
        Assert.Contains("3 Einträge", html);
        Assert.DoesNotContain("<table", html);
        Assert.DoesNotContain(">Beitritte<", html);

        var members = WebUtility.HtmlDecode(await browser.GetStringAsync(url + "&filter=members"));
        Assert.Contains("ist der Gruppe beigetreten", members);
        Assert.DoesNotContain("Pizza am Fluss", members);
        Assert.Matches("<input(?=[^>]*id=\"history-type-members\")(?=[^>]*checked=\"checked\")[^>]*>", members);

        // An old link of the "Beitritte" pill leads to the type Mitglieder.
        var joins = await browser.GetAsync(url + "&filter=joins");
        Assert.Equal(HttpStatusCode.Redirect, joins.StatusCode);
        Assert.Equal(url + "&filter=members", joins.Headers.Location!.OriginalString);

        var none = WebUtility.HtmlDecode(await browser.GetStringAsync(url + "&search=zzzz"));
        Assert.Contains("Nichts gefunden", none);
        Assert.Contains($"href=\"{url}\"", none);

        // Sorted by person the feed is one list without days.
        var byPerson = WebUtility.HtmlDecode(await browser.GetStringAsync(url + "&sort=user"));
        Assert.DoesNotContain("mat-itemlist__group", byPerson);
        Assert.Contains("„Pizza am Fluss“", byPerson);
    }

    [Fact]
    public async Task An_empty_history_leads_back_to_the_group()
    {
        var browser = await AdminAsync();
        var groupId = await CreateGroupAsync("Leer");

        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            foreach (var entry in await db.HistoryEntries.Where(h => h.GroupId == groupId).ToListAsync())
            {
                entry.UpdateState = UpdateState.Deleted;
            }

            await db.SaveChangesAsync();
        }

        var html = WebUtility.HtmlDecode(await browser.GetStringAsync($"/Groups/History?groupId={groupId}"));
        Assert.Contains("Noch keine Einträge", html);
        Assert.Contains($"href=\"/Groups/Details?groupId={groupId}\"", html);
        // (the menus for a shell's bar, <template data-app-menu>, name every part of the group: the page itself leads back to the group only)
        Assert.DoesNotContain("/Groups/Expenses?groupId=", System.Text.RegularExpressions.Regex.Replace(html, "<template data-app-menu.*?</template>", string.Empty, System.Text.RegularExpressions.RegexOptions.Singleline));
    }

    [Fact]
    public void The_member_names_of_the_wizard_are_split_trimmed_and_unique()
    {
        Assert.Empty(EditModel.ParseMemberNames(null));
        Assert.Empty(EditModel.ParseMemberNames(" , ;\n"));
        // The first spelling of a name wins.
        Assert.Equal(["Anna", "Ben", "Familie Meyer"], EditModel.ParseMemberNames(" Anna, Ben;\r\nFamilie Meyer\nfamilie meyer, anna"));
    }

    [Fact]
    public void The_days_of_the_feed_are_named_in_german()
    {
        var today = new DateTime(2026, 11, 29);
        Assert.Equal("Heute", HistoryModel.DayLabel(today, today));
        Assert.Equal("Gestern", HistoryModel.DayLabel(today.AddDays(-1), today));
        Assert.Equal("Montag, 23. November", HistoryModel.DayLabel(new DateTime(2026, 11, 23), today));
        Assert.Equal("Mittwoch, 31. Dezember 2025", HistoryModel.DayLabel(new DateTime(2025, 12, 31), today));
    }

    [Fact]
    public void The_second_line_of_a_feed_entry_says_what_the_sentence_does_not()
    {
        var anna = new User { DisplayName = "Anna" };
        Assert.Equal("„Pizza“", HistoryModel.FeedDetail(Entry("Ausgabe \"Pizza\" über 12,50 EUR wurde erfasst.", anna)));
        Assert.Null(HistoryModel.FeedDetail(Entry("\"Anna\" wurde zur Gruppe hinzugefügt.", anna)));
        Assert.Null(HistoryModel.FeedDetail(Entry("Zahlung über 50,00 EUR wurde erfasst.", anna)));
        Assert.Equal("Ausgleichszahlung von Anna an Ben", HistoryModel.FeedDetail(Entry("Ausgleichszahlung von Anna an Ben über 12.50 EUR verbucht.", anna)));
        Assert.Equal("Einladung per Link wurde aktiviert.", HistoryModel.FeedDetail(Entry("Einladung per Link wurde aktiviert.", anna)));

        static HistoryEntry Entry(string summary, User user) => new() { Summary = summary, User = user };
    }

    [Fact]
    public void The_feed_groups_entries_under_their_day_in_page_order()
    {
        var today = DateTime.Now.Date;
        var entries = new[]
        {
            new HistoryEntry { CreateDate = today.AddHours(15).ToUniversalTime(), Summary = "a" },
            new HistoryEntry { CreateDate = today.AddHours(9).ToUniversalTime(), Summary = "b" },
            new HistoryEntry { CreateDate = today.AddDays(-1).AddHours(12).ToUniversalTime(), Summary = "c" },
        };

        var days = HistoryModel.GroupDays(entries, today);
        Assert.Equal(["Heute", "Gestern"], days.Select(d => d.Label));
        Assert.Equal(["a", "b"], days[0].Entries.Select(e => e.Summary));
        Assert.Equal(["c"], days[1].Entries.Select(e => e.Summary));
    }

    private async Task<HttpClient> AdminAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        return browser;
    }

    private async Task<long> CreateGroupAsync(string name)
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var adminId = (await db.Users.SingleAsync(u => u.DisplayName == DbInitializer.DefaultAdminLogin)).Id;
        var created = await scope.ServiceProvider.GetRequiredService<GroupService>().CreateGroupAsync(name, null, "EUR", adminId);
        Assert.True(created.IsSuccess, created.Error);
        return created.Value!.Id;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient browser, string pageUrl, string postUrl, Dictionary<string, string> fields)
    {
        var page = await browser.GetStringAsync(pageUrl);
        fields["__RequestVerificationToken"] = Browser.Token(page);
        return await browser.PostAsync(postUrl, new FormUrlEncodedContent(fields));
    }

    private static int CountOf(string text, string part)
    {
        var count = 0;
        for (var index = text.IndexOf(part, StringComparison.Ordinal); index >= 0; index = text.IndexOf(part, index + part.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }
}
