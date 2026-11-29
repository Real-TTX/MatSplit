using System.Net;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The fixes of the review on the group pages: a page number past the last page, one wording of the key figures on the hub,
/// the Kontostand and the read-only view, the group tile in the expense chooser, the group card that never cuts its count,
/// the stacks of avatars and the focus ring of cards and segments.
/// </summary>
public sealed partial class GroupsFixTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [Fact]
    public async Task A_page_past_the_last_one_lists_the_last_page()
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transactions = scope.ServiceProvider.GetRequiredService<TransactionService>();
        var demo = (await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName)).Id;

        var first = await transactions.ListTransactionsAsync(demo, page: 1, pageSize: 2);
        var last = await transactions.ListTransactionsAsync(demo, page: first.TotalPages, pageSize: 2);
        var past = await transactions.ListTransactionsAsync(demo, page: 99, pageSize: 2);

        Assert.True(first.TotalPages > 1);
        Assert.Equal(first.TotalPages, past.Page);
        Assert.False(past.IsEmpty);
        Assert.False(past.HasNextPage);
        Assert.Equal(last.Items.Select(r => r.EditUrl), past.Items.Select(r => r.EditUrl));
    }

    [Fact]
    public async Task A_group_without_transactions_is_on_its_first_page_whatever_page_is_asked_for()
    {
        long empty;
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var adminId = (await db.Users.SingleAsync(u => u.DisplayName == DbInitializer.DefaultAdminLogin)).Id;
            var created = await scope.ServiceProvider.GetRequiredService<GroupService>().CreateGroupAsync("Leere Kasse", null, "EUR", adminId);
            Assert.True(created.IsSuccess, created.Error);
            empty = created.Value!.Id;
        }

        using var check = site.Services.CreateScope();
        var result = await check.ServiceProvider.GetRequiredService<TransactionService>().ListTransactionsAsync(empty, page: 5);

        Assert.Equal(1, result.Page);
        Assert.True(result.IsEmpty);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task The_hub_shows_the_last_page_for_a_page_number_past_it()
    {
        var (browser, demo) = await SignInAsync();

        var html = WebUtility.HtmlDecode(await browser.GetStringAsync($"/Groups/Details?groupId={demo}&tab=transaktionen&type=zahlungen&page=9"));

        // the rows of the last (here the only) page, not an empty list without an empty state
        Assert.Contains("id=\"group-transaction-rows\"", html);
        Assert.Contains("Anzahlung für den Einkauf", html);
        Assert.DoesNotContain("id=\"group-transactions-none\"", html);
    }

    [Fact]
    public async Task Hub_Kontostand_and_read_only_view_say_the_key_figures_the_same_way()
    {
        var (browser, demo) = await SignInAsync();
        string token;
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var group = await db.Groups.SingleAsync(g => g.Id == demo);
            group.ReadOnlyEnabled = true;
            await db.SaveChangesAsync();
            token = group.ReadOnlyToken;
        }

        var hub = WebUtility.HtmlDecode(await browser.GetStringAsync($"/Groups/Details?groupId={demo}"));
        var balance = WebUtility.HtmlDecode(await browser.GetStringAsync($"/Groups/Balance?groupId={demo}"));
        var view = WebUtility.HtmlDecode(await site.Browser().GetStringAsync("/View?token=" + token));

        var open = new[] { Stat(hub, "group-stat-open"), Stat(balance, "bal-open"), Stat(view, "ro-open") };
        var expenses = new[] { Stat(hub, "group-stat-total"), Stat(balance, "bal-expenses"), Stat(view, "ro-expenses") };

        // one definition: the label, the open amount as the value, the open transfers (or "Alles ausgeglichen") below it
        Assert.All(open, s => Assert.Equal("Offener Ausgleich", s.Label));
        Assert.All(open, s => Assert.Equal(open[0].Value, s.Value));
        Assert.All(open, s => Assert.Matches("^[0-9]+ Überweisung(en)? offen$|^Alles ausgeglichen$", s.Delta));
        Assert.Contains("€", open[0].Value, StringComparison.Ordinal);
        Assert.All(expenses, s => Assert.Equal("Ausgaben", s.Label));
        Assert.All(expenses, s => Assert.Equal(expenses[0].Value, s.Value));
        Assert.Equal(Stat(balance, "bal-payments"), Stat(view, "ro-payments"));
        Assert.DoesNotContain("Ausgaben gesamt", hub, StringComparison.Ordinal);
        Assert.DoesNotContain("zu überweisen", hub, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_group_card_lets_its_count_wrap_under_the_avatars()
    {
        var (browser, demo) = await SignInAsync();

        var html = await browser.GetStringAsync("/Groups");
        var card = Regex.Match(html, $"<a class=\"mat-card ms-grouplist__item\" id=\"group-card-{demo}\".*?</a>", RegexOptions.Singleline).Value;

        Assert.NotEmpty(card);
        Assert.Contains("class=\"mat-avatars\"", card);
        Assert.DoesNotContain("mat-row--nowrap", card);
        Assert.DoesNotContain("mat-text-truncate", card);
        Assert.DoesNotContain("ms-people", html);
    }

    [Fact]
    public async Task The_expense_chooser_shows_a_group_as_the_tile_of_its_card()
    {
        var (browser, _) = await SignInAsync();
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var adminId = (await db.Users.SingleAsync(u => u.DisplayName == DbInitializer.DefaultAdminLogin)).Id;
            var created = await scope.ServiceProvider.GetRequiredService<GroupService>().CreateGroupAsync("WG Lindenstraße", null, "EUR", adminId);
            Assert.True(created.IsSuccess, created.Error);
        }

        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/Groups/Expenses/New"));
        var list = Regex.Match(html, "<ul [^>]*id=\"new-expense-groups\".*?</ul>", RegexOptions.Singleline).Value;

        Assert.NotEmpty(list);
        Assert.Contains("<span class=\"mat-item__tile mat-item__tile--accent ms-grouplist__tile\" aria-hidden=\"true\">DM</span>", list);
        Assert.Contains("<span class=\"mat-item__tile mat-item__tile--accent ms-grouplist__tile\" aria-hidden=\"true\">WL</span>", list);
        Assert.DoesNotContain("mat-avatar", list);
    }

    [Fact]
    public async Task The_expense_chooser_without_a_group_frames_its_empty_state()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, await LocalUsers.CreateUserAsync(site, "Ohnegruppe"), LocalUsers.Password);

        var html = await browser.GetStringAsync("/Groups/Expenses/New");
        var empty = Regex.Match(html, "<div [^>]*id=\"new-expense-empty\"[^>]*>").Value;

        Assert.Contains("mat-empty--framed", empty);
    }

    [Fact]
    public async Task Avatar_stacks_stay_readable_and_cards_and_segments_draw_the_focus_ring()
    {
        var css = await site.Browser().GetStringAsync("/css/app.css");

        Assert.Contains(".mat-avatars > .mat-avatar + .mat-avatar { margin-left: calc(-1 * var(--mat-space-1)); }", css);
        Assert.DoesNotContain("ms-people", css);
        Assert.Contains("a.mat-card:focus-visible", css);
        Assert.Contains(".mat-seg__btn.is-active:focus-visible", css);
        Assert.Contains(".mat-seg__btn[aria-pressed=\"true\"]:focus-visible", css);
        Assert.Matches(@"is-active:focus-visible \{[^}]*box-shadow: var\(--mat-focus-ring\);", css);
    }

    /// <summary>The label, the value and the line below it of the key figure <paramref name="id"/>.</summary>
    private static (string Label, string Value, string Delta) Stat(string html, string id)
    {
        var tile = Regex.Match(html, $"<(a|div) [^>]*id=\"{id}\"[^>]*>.*?</\\1>", RegexOptions.Singleline).Value;
        Assert.NotEmpty(tile);

        string Part(string name) => TagRegex().Replace(
            Regex.Match(tile, $"<span class=\"{name}\">(.*?)</span>\\s*(<span class=\"mat-stat__|</(a|div)>)", RegexOptions.Singleline).Groups[1].Value,
            string.Empty).Trim();

        return (Part("mat-stat__label"), Part("mat-stat__value"), Part("mat-stat__delta"));
    }

    private async Task<(HttpClient Browser, long Demo)> SignInAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);

        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (browser, (await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName)).Id);
    }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex TagRegex();
}
