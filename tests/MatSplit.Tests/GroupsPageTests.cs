using System.Net;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Pages.Groups;
using MatSplit.Web.Services;
using MatSplit.Web.Services.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>The words and figures the group pages share (<see cref="GroupText"/>), without the app.</summary>
public sealed class GroupTextTests
{
    private static readonly DateTime Today = new(2026, 11, 29);

    [Fact]
    public void A_day_is_today_yesterday_its_weekday_or_its_date_with_the_year()
    {
        Assert.Equal("Heute", GroupText.DayLabel(Today.AddHours(15), Today));
        Assert.Equal("Gestern", GroupText.DayLabel(Today.AddDays(-1), Today));
        Assert.Equal("Montag, 23. November", GroupText.DayLabel(new DateTime(2026, 11, 23), Today));
        Assert.Equal("23. November 2025", GroupText.DayLabel(new DateTime(2025, 11, 23), Today));
    }

    [Fact]
    public void Rows_are_grouped_by_their_day_in_the_order_of_the_list()
    {
        var rows = new[] { Row("A", Today), Row("B", Today), Row("C", Today.AddDays(-2)), Row("D", Today.AddDays(-9)) };

        var days = GroupText.ByDay(rows, Today);

        Assert.Equal(["Heute", "Freitag, 27. November", "Freitag, 20. November"], days.Select(d => d.Label));
        Assert.Equal(["A", "B"], days[0].Rows.Select(r => r.Title));
        Assert.Equal(["C"], days[1].Rows.Select(r => r.Title));
    }

    [Fact]
    public void The_last_activity_is_said_the_way_a_person_says_it()
    {
        var now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal("gerade eben", GroupText.Activity(now.AddSeconds(-20), now));
        Assert.Equal("vor 5 Minuten", GroupText.Activity(now.AddMinutes(-5), now));
        Assert.Equal("vor 3 Tagen", GroupText.Activity(now.AddDays(-3), now));
        Assert.Equal("vor 2 Wochen", GroupText.Activity(now.AddDays(-20), now));
        Assert.StartsWith("am ", GroupText.Activity(now.AddDays(-100), now), StringComparison.Ordinal);
        Assert.Equal("noch nie", GroupText.Activity(default, now));
    }

    [Theory]
    [InlineData("Vereinsfest Sommer 2027", "VS")]
    [InlineData("WG Lindenstraße", "WL")]
    [InlineData("Demo: Urlaub Mallorca", "DM")]
    [InlineData("2027", "20")]
    public void The_tile_of_a_group_takes_the_initials_of_its_words(string name, string initials)
        => Assert.Equal(initials, GroupText.Initials(name));

    [Fact]
    public void The_own_saldo_is_said_in_words_with_its_tone()
    {
        Assert.Equal(("Du bekommst", "ok", "success"), (GroupText.BalancePill(1), GroupText.BalancePillTone(1), GroupText.BalanceStatTone(1)));
        Assert.Equal(("Du schuldest", "error", "danger"), (GroupText.BalancePill(-1), GroupText.BalancePillTone(-1), GroupText.BalanceStatTone(-1)));
        Assert.Equal(("Ausgeglichen", "plain", (string?)null), (GroupText.BalancePill(0), GroupText.BalancePillTone(0), GroupText.BalanceStatTone(0)));
    }

    [Fact]
    public void A_settlement_knows_how_the_user_takes_part_and_whether_they_can_add_paypal()
    {
        var balance = new BalanceResult
        {
            Settlements =
            [
                new Settlement { FromUserId = 1, FromDisplayName = "Anna", ToUserId = 2, ToDisplayName = "Ben", AmountCents = 500 },
                new Settlement { FromUserId = 3, FromDisplayName = "Carla", ToUserId = 1, ToDisplayName = "Anna", AmountCents = 700, PayPalUrl = "https://paypal.me/anna/7.00EUR" },
                new Settlement { FromUserId = 2, FromDisplayName = "Ben", ToUserId = 3, ToDisplayName = "Carla", AmountCents = 900 }
            ]
        };

        var asAnna = GroupText.Settlements(balance, currentUserId: 1, hint: s => s.ToDisplayName + " hat keine PayPal-Adresse hinterlegt.");
        Assert.Equal([SettlementRole.Pays, SettlementRole.Receives, SettlementRole.None], asAnna.Select(s => s.Role));
        Assert.Equal("Ben hat keine PayPal-Adresse hinterlegt.", asAnna[0].Hint);
        Assert.Null(asAnna[1].Hint);
        Assert.False(asAnna[1].CanAddPayPal);

        var asCarla = GroupText.Settlements(balance, currentUserId: 3);
        Assert.True(asCarla[2].CanAddPayPal);

        var readOnly = GroupText.Settlements(balance, currentUserId: null);
        Assert.All(readOnly, s => Assert.Equal(SettlementRole.None, s.Role));
    }

    private static TransactionRow Row(string title, DateTime date) => new()
    {
        Kind = TransactionKind.Expense,
        Title = title,
        Subtitle = "bezahlt von Anna",
        AmountCents = 100,
        Date = date,
        EditUrl = "/Groups/Expenses/Edit?groupId=1&id=1",
        Icon = "expense",
        TypeLabel = "Ausgabe"
    };
}

/// <summary>The group pages in the app: Meine Gruppen, the hub, the Kontostand and the read-only view.</summary>
public sealed partial class GroupPageTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [Fact]
    public async Task Meine_Gruppen_shows_the_key_figures_and_a_card_per_group()
    {
        var (browser, demo, _) = await SignInAsync();

        var html = await browser.GetStringAsync("/Groups");

        Assert.Contains("id=\"groups-stats\"", html);
        Assert.Contains("Du bekommst", html);
        Assert.Contains("Offene Ausgleiche", html);
        Assert.Contains($"id=\"group-card-{demo}\"", html);
        Assert.Contains("class=\"mat-avatars\"", html);
        Assert.Contains("1 Gruppe</span>", html);
        Assert.DoesNotContain("mat-meter", html);
    }

    [Fact]
    public async Task A_search_without_a_match_offers_to_reset_it()
    {
        var (browser, _, _) = await SignInAsync();

        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/Groups?search=Zebra"));

        Assert.Contains("id=\"groups-none\"", html);
        Assert.Contains("Suche zurücksetzen", html);
        Assert.Contains("0 von 1 Gruppe", html);
        Assert.DoesNotContain("mat-empty--first", html);
    }

    [Fact]
    public async Task The_hub_leads_with_the_own_saldo_and_groups_the_transactions_by_day()
    {
        var (browser, demo, _) = await SignInAsync();

        var html = await browser.GetStringAsync($"/Groups/Details?groupId={demo}");

        Assert.Contains("class=\"mat-stats ms-balance-hero\"", html);
        Assert.Matches($"<a class=\"mat-stat[^\"]*\" href=\"/Groups/Balance\\?groupId={demo}\" id=\"group-stat-balance\"", html);
        Assert.Contains("class=\"mat-itemlist__divider\"", html);
        Assert.Contains("class=\"mat-seg mat-self-start ms-typefilter\"", html);
        Assert.Contains("id=\"group-tab-mitglieder\"", html);
        Assert.DoesNotContain("mat-tabs--pills", html);
        Assert.DoesNotContain("viewBox=\"0 0 108 46\"", html);
    }

    [Fact]
    public async Task The_hub_pages_through_its_transactions()
    {
        var (browser, demo, adminId) = await SignInAsync();

        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var payments = scope.ServiceProvider.GetRequiredService<PaymentService>();
            var other = await db.GroupMembers.Where(m => m.GroupId == demo && m.UserId != adminId).Select(m => m.UserId).FirstAsync();

            for (var i = 0; i < 8; i++)
            {
                var saved = await payments.SavePaymentAsync(new PaymentEditModel
                {
                    GroupId = demo, FromUserId = other, ToUserId = adminId, AmountCents = 100 + i, Note = $"Teilzahlung {i + 1}"
                });
                Assert.True(saved.IsSuccess, saved.Error);
            }
        }

        var first = await browser.GetStringAsync($"/Groups/Details?groupId={demo}&tab=transaktionen&type=alle");
        var second = await browser.GetStringAsync($"/Groups/Details?groupId={demo}&tab=transaktionen&type=alle&page=2");

        // the oldest expense of the demo is on the second page only: the page number is read from the query
        Assert.DoesNotContain("Grosseinkauf Supermarkt", first);
        Assert.Contains("Grosseinkauf Supermarkt", second);
        Assert.Matches("aria-current=\"page\"[^>]*>2<", second);
    }

    [Fact]
    public async Task A_manager_opens_a_member_from_the_whole_row()
    {
        var (browser, demo, _) = await SignInAsync();

        var html = await browser.GetStringAsync($"/Groups/Details?groupId={demo}&tab=mitglieder");

        Assert.Matches($"<a class=\"mat-item__main\" href=\"/Groups/MemberEdit\\?groupId={demo}&amp;userId=[0-9]+\">", html);
        Assert.Contains("mat-item__chevron", html);
        Assert.Contains("ms-avatar--you", html);
        Assert.DoesNotContain("Mitglied bearbeiten", html);
    }

    [Fact]
    public async Task The_balance_books_a_settlement_with_the_same_fields_after_a_question()
    {
        var (browser, demo, _) = await SignInAsync();

        var html = await browser.GetStringAsync($"/Groups/Balance?groupId={demo}");
        Assert.Contains("id=\"bal-stats\"", html);
        Assert.Contains("action=\"/Groups/Balance?handler=Settle\"", html);
        Assert.Contains("data-confirm=\"Ausgleichszahlung von ", html);

        var form = Regex.Match(html, "<form id=\"settle-0-form\".*?</form>", RegexOptions.Singleline).Value;
        string Field(string name) => Regex.Match(form, $"name=\"{name}\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var amount = long.Parse(Field("amountCents"), System.Globalization.CultureInfo.InvariantCulture);

        var response = await browser.PostAsync("/Groups/Balance?handler=Settle", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["groupId"] = Field("groupId"),
            ["fromUserId"] = Field("fromUserId"),
            ["toUserId"] = Field("toUserId"),
            ["amountCents"] = Field("amountCents"),
            ["__RequestVerificationToken"] = Field("__RequestVerificationToken"),
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Groups/Balance", response.Headers.Location?.OriginalString ?? string.Empty);

        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.Payments.AnyAsync(p => p.GroupId == demo && p.Note == "Ausgleichszahlung" && p.AmountCents == amount));
    }

    [Fact]
    public async Task The_read_only_view_shows_the_same_rows_without_links()
    {
        string token;
        long demo;
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var group = await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName);
            group.ReadOnlyEnabled = true;
            await db.SaveChangesAsync();
            token = group.ReadOnlyToken;
            demo = group.Id;
        }

        var guest = site.Browser();
        var transactions = await guest.GetStringAsync("/View?token=" + token);
        var members = await guest.GetStringAsync("/View?token=" + token + "&tab=mitglieder");

        Assert.Contains("id=\"ro-stats\"", transactions);
        Assert.Contains("class=\"mat-itemlist__divider\"", transactions);
        Assert.DoesNotContain($"/Groups/Expenses/Edit?groupId={demo}", transactions);
        Assert.DoesNotContain("mat-item__chevron", transactions);
        Assert.Contains("id=\"ro-settlement-rows\"", members);
        Assert.DoesNotContain("handler=Settle", members);
    }

    [Fact]
    public async Task The_transactions_of_a_group_are_counted_by_kind()
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var demo = (await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName)).Id;

        var (expenses, payments) = await scope.ServiceProvider.GetRequiredService<TransactionService>().CountTransactionsAsync(demo);

        Assert.Equal(await db.Expenses.CountAsync(e => e.GroupId == demo && e.UpdateState != UpdateState.Deleted), expenses);
        Assert.Equal(await db.Payments.CountAsync(p => p.GroupId == demo && p.UpdateState != UpdateState.Deleted), payments);
        Assert.True(expenses >= 3);
    }

    private async Task<(HttpClient Browser, long Demo, long AdminId)> SignInAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);

        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var demo = (await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName)).Id;
        var adminId = (await db.Users.SingleAsync(u => u.DisplayName == DbInitializer.DefaultAdminLogin)).Id;
        return (browser, demo, adminId);
    }
}
