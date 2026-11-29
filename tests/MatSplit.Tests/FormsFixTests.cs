using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Data.Entities;
using MatSplit.Web.Pages.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The fixes of the review on the forms that enter money and people: delete questions that name the stored entry, the large
/// amount on a row of its own without a German placeholder, "Zurück" only beside a delete button that fits, the member editor
/// that checks name and user in the browser, shows the e-mails of other accounts only to administrators and quotes in German.
/// </summary>
public sealed partial class FormsFixTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    // ------------------------------------------------------------------------------------------------ func-3

    [Fact]
    public async Task The_delete_question_of_a_payment_names_the_stored_payment_after_a_failed_save()
    {
        var browser = await AdminAsync();
        var demo = await DemoAsync();
        var payment = await StoredPaymentAsync(demo.GroupId);
        var url = $"/Groups/Payments/Edit?groupId={demo.GroupId}&id={payment.Id}";
        var stored = $"Zahlung von {payment.From} an {payment.To} über {Euro(payment.AmountCents)} wirklich löschen?";

        Assert.Equal(stored, Confirm(await browser.GetStringAsync(url), "pf-delete"));

        // payer and recipient the same and another amount: the service refuses it, the form comes back with the posted values
        var form = await FormAsync(browser, url);
        form["Input.Id"] = payment.Id.ToString(CultureInfo.InvariantCulture);
        form["Input.FromUserId"] = payment.FromUserId.ToString(CultureInfo.InvariantCulture);
        form["Input.ToUserId"] = payment.FromUserId.ToString(CultureInfo.InvariantCulture);
        form["Input.Amount"] = "99.00";
        form["Input.PaymentDate"] = "2026-11-20";

        var response = await browser.PostAsync($"/Groups/Payments/Edit?groupId={demo.GroupId}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Zahler und Empfänger dürfen nicht identisch sein.", WebUtility.HtmlDecode(html));
        Assert.Equal(stored, Confirm(html, "pf-delete"));
    }

    [Fact]
    public async Task The_delete_question_of_an_expense_names_the_stored_description_after_a_failed_save()
    {
        var browser = await AdminAsync();
        var demo = await DemoAsync();
        long expenseId;
        string description;

        using (var scope = site.Services.CreateScope())
        {
            var expense = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Expenses
                .OrderBy(x => x.Id).FirstAsync(x => x.GroupId == demo.GroupId && x.UpdateState != UpdateState.Deleted);
            expenseId = expense.Id;
            description = expense.Description;
        }

        var url = $"/Groups/Expenses/Edit?groupId={demo.GroupId}&id={expenseId}";
        Assert.Equal($"Ausgabe „{description}“ wirklich löschen?", Confirm(await browser.GetStringAsync(url), "ef-delete"));

        // a new description and a payer who is not a member: the server refuses it
        var form = await FormAsync(browser, url);
        form["Input.Id"] = expenseId.ToString(CultureInfo.InvariantCulture);
        form["Input.Description"] = "Ganz andere Beschreibung";
        form["Input.Amount"] = "12.00";
        form["Input.ExpenseDate"] = "2026-11-20";
        form["Input.PaidByUserId"] = "999999";
        form["Input.ShareMode"] = "Equal";

        var response = await browser.PostAsync(url, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Der Zahler ist kein Mitglied dieser Gruppe.", WebUtility.HtmlDecode(html));
        Assert.Contains("value=\"Ganz andere Beschreibung\"", html);
        Assert.Equal($"Ausgabe „{description}“ wirklich löschen?", Confirm(html, "ef-delete"));
    }

    // ------------------------------------------------------------------------------------------------ vis-2, vis-15, vis-5

    [Fact]
    public async Task The_large_amount_has_a_row_of_its_own_and_no_german_placeholder()
    {
        var browser = await AdminAsync();
        var demo = await DemoAsync();

        var expense = await browser.GetStringAsync($"/Groups/Expenses/Edit?groupId={demo.GroupId}");
        var payment = await browser.GetStringAsync($"/Groups/Payments/Edit?groupId={demo.GroupId}");

        foreach (var (html, id) in new[] { (expense, "ef-amount"), (payment, "pf-amount") })
        {
            Assert.Contains("mat-field--full", FieldTag(html, id));
            Assert.DoesNotContain("placeholder=", InputTag(html, id));
            Assert.DoesNotContain("0,00", InputTag(html, id));
        }

        // the date is paired with a field of the same height: the payer of an expense, the note of a payment (one line)
        Assert.DoesNotContain("mat-field--full", FieldTag(expense, "ef-date"));
        Assert.DoesNotContain("mat-field--full", FieldTag(expense, "ef-payer"));
        Assert.True(expense.IndexOf("id=\"ef-date-field\"", StringComparison.Ordinal) < expense.IndexOf("id=\"ef-payer-field\"", StringComparison.Ordinal));
        Assert.DoesNotContain("mat-field--full", FieldTag(payment, "pf-note"));
        Assert.Matches("<input[^>]*id=\"pf-note\"[^>]*name=\"Input.Note\"", payment);
        Assert.DoesNotContain("<textarea", payment);
    }

    [Fact]
    public async Task Back_is_hidden_on_a_phone_where_a_delete_or_remove_button_stands_beside_it()
    {
        var browser = await AdminAsync();
        var demo = await DemoAsync();
        var payment = await StoredPaymentAsync(demo.GroupId);
        var anna = demo.Members.Single(x => x.Name == "Anna").UserId;

        var editPayment = await browser.GetStringAsync($"/Groups/Payments/Edit?groupId={demo.GroupId}&id={payment.Id}");
        Assert.Contains("id=\"pf-delete\"", editPayment);
        Assert.Contains("mat-d-none mat-d-sm-inline-flex", ButtonTag(editPayment, "pf-back"));

        var newPayment = await browser.GetStringAsync($"/Groups/Payments/Edit?groupId={demo.GroupId}");
        Assert.DoesNotContain("id=\"pf-delete\"", newPayment);
        Assert.DoesNotContain("mat-d-none", ButtonTag(newPayment, "pf-back"));

        var editMember = await browser.GetStringAsync($"/Groups/MemberEdit?groupId={demo.GroupId}&userId={anna}");
        Assert.Contains("id=\"mf-delete\"", editMember);
        Assert.Contains("mat-d-none mat-d-sm-inline-flex", ButtonTag(editMember, "mf-back"));

        var newMember = await browser.GetStringAsync($"/Groups/MemberEdit?groupId={demo.GroupId}");
        Assert.DoesNotContain("id=\"mf-delete\"", newMember);
        Assert.DoesNotContain("mat-d-none", ButtonTag(newMember, "mf-back"));
    }

    // ------------------------------------------------------------------------------------------------ a11y-4, vis-11

    [Fact]
    public async Task Name_and_user_of_a_new_member_are_required_in_the_browser_with_german_messages()
    {
        var browser = await AdminAsync();
        var demo = await DemoAsync();
        await LocalUsers.CreateUserAsync(site, "Kandidatin");

        var html = WebUtility.HtmlDecode(await browser.GetStringAsync($"/Groups/MemberEdit?groupId={demo.GroupId}"));

        var name = InputTag(html, "mf-newname");
        Assert.Contains("required=\"required\"", name);
        Assert.Contains("data-msg-required=\"Bitte einen Namen eingeben.\"", name);
        Assert.Contains("class=\"mat-req\"", LabelTag(html, "mf-newname"));

        var user = InputTag(html, "mf-user");
        Assert.Contains("required=\"required\"", user);
        Assert.Contains("data-msg-required=\"Bitte einen Benutzer auswählen.\"", user);
        Assert.Contains("class=\"mat-req\"", LabelTag(html, "mf-user"));

        // only one of them is shown at a time: both depend on the choice of the way to add
        Assert.Matches("<div[^>]*data-show-if=\"addMode\"[^>]*data-show-value=\"new\"[^>]*id=\"mf-newname-field\"|<div[^>]*id=\"mf-newname-field\"[^>]*data-show-if=\"addMode\"", html);
        Assert.Matches("<div[^>]*data-show-if=\"addMode\"[^>]*data-show-value=\"existing\"[^>]*id=\"mf-user-field\"|<div[^>]*id=\"mf-user-field\"[^>]*data-show-if=\"addMode\"", html);
    }

    [Fact]
    public async Task The_server_still_checks_name_and_user_and_quotes_names_in_german()
    {
        var browser = await AdminAsync();
        var demo = await DemoAsync();
        await LocalUsers.CreateUserAsync(site, "Kandidat");
        var url = $"/Groups/MemberEdit?groupId={demo.GroupId}";

        // nothing entered: the message of the server, one only
        var form = await FormAsync(browser, url);
        form["addMode"] = "new";
        form["Input.NewName"] = string.Empty;
        form["Input.ShareFactor"] = "1";
        form["Input.IsGroupAdmin"] = "false";
        var response = await browser.PostAsync(url, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Matches("<span[^>]*id=\"mf-newname-error\"[^>]*>Bitte einen Namen eingeben oder einen bestehenden Benutzer auswählen.</span>", html);

        // a name is enough although the user picker posts nothing; the flash quotes the name in German
        form = await FormAsync(browser, url);
        form["addMode"] = "new";
        form["Input.NewName"] = "Neuling Fix";
        form["Input.ShareFactor"] = "1";
        form["Input.IsGroupAdmin"] = "false";
        response = await browser.PostAsync(url, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var list = WebUtility.HtmlDecode(await browser.GetStringAsync(response.Headers.Location!.OriginalString));
        Assert.Contains("„Neuling Fix“ wurde als verwaltetes Mitglied hinzugefügt.", list);

        // an existing member is saved without the name and the user picker (neither is rendered there)
        var anna = demo.Members.Single(x => x.Name == "Anna").UserId;
        var memberUrl = $"/Groups/MemberEdit?groupId={demo.GroupId}&userId={anna}";
        form = await FormAsync(browser, memberUrl);
        form["Input.ShareFactor"] = "2";
        form["Input.IsGroupAdmin"] = "false";
        response = await browser.PostAsync(memberUrl, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        list = WebUtility.HtmlDecode(await browser.GetStringAsync(response.Headers.Location!.OriginalString));
        Assert.Contains("Die Mitgliedschaft von „Anna“ wurde gespeichert.", list);

        using var scope = site.Services.CreateScope();
        var member = await scope.ServiceProvider.GetRequiredService<AppDbContext>().GroupMembers
            .SingleAsync(x => x.GroupId == demo.GroupId && x.UserId == anna);
        Assert.Equal(2, member.ShareFactor);
    }

    // ------------------------------------------------------------------------------------------------ sec-1, vis-7

    [Fact]
    public async Task A_group_admin_who_is_no_administrator_sees_only_a_hint_of_the_e_mails()
    {
        var demo = await DemoAsync();
        await LocalUsers.CreateUserAsync(site, "Gerda");
        await LocalUsers.CreateUserAsync(site, "Zelda");
        await LocalUsers.CreateUserAsync(site, "Wanda");
        var gerdaId = await UserIdAsync("Gerda");
        var zeldaId = await UserIdAsync("Zelda");
        var wandaId = await UserIdAsync("Wanda");
        await AddMemberAsync(demo.GroupId, gerdaId, isGroupAdmin: true);
        await AddMemberAsync(demo.GroupId, wandaId, isGroupAdmin: false);

        var gerda = site.Browser();
        await LocalUsers.SignInAsync(gerda, "Gerda", LocalUsers.Password);

        // the picker: found by the full address on the server, shown as a hint
        var (found, raw) = await UsersAsync(gerda, demo.GroupId, "zelda@example.com");
        var item = Assert.Single(found.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Zelda", item.GetProperty("name").GetString());
        Assert.Equal("z***@example.com", item.GetProperty("description").GetString());
        Assert.DoesNotContain("zelda@example.com", raw);

        // a part of the address still finds it
        var (byDomain, _) = await UsersAsync(gerda, demo.GroupId, "@example.com");
        Assert.Contains(byDomain.RootElement.GetProperty("items").EnumerateArray(), x => x.GetProperty("name").GetString() == "Zelda");
        Assert.All(byDomain.RootElement.GetProperty("items").EnumerateArray(), x => Assert.Contains("***@", x.GetProperty("description").GetString()));

        // the chosen user of a form that comes back with an error
        var url = $"/Groups/MemberEdit?groupId={demo.GroupId}";
        var form = await FormAsync(gerda, url);
        form["addMode"] = "existing";
        form["Input.UserId"] = zeldaId.ToString(CultureInfo.InvariantCulture);
        form["Input.ShareFactor"] = "0";
        form["Input.IsGroupAdmin"] = "false";
        var response = await gerda.PostAsync(url, new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("z***@example.com", html);
        Assert.DoesNotContain("zelda@example.com", html);

        // the head of the card of a member
        var card = WebUtility.HtmlDecode(await gerda.GetStringAsync($"/Groups/MemberEdit?groupId={demo.GroupId}&userId={wandaId}"));
        Assert.Contains("<p class=\"mat-card__sub\">w***@example.com</p>", card);
        Assert.DoesNotContain("wanda@example.com", card);
    }

    [Fact]
    public async Task An_administrator_keeps_the_full_e_mail_in_the_picker_and_the_card()
    {
        var browser = await AdminAsync();
        var demo = await DemoAsync();
        await LocalUsers.CreateUserAsync(site, "Ottilie");
        await LocalUsers.CreateUserAsync(site, "Paula");
        var paulaId = await UserIdAsync("Paula");
        await AddMemberAsync(demo.GroupId, paulaId, isGroupAdmin: false);

        var (found, _) = await UsersAsync(browser, demo.GroupId, "ottilie");
        var item = Assert.Single(found.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("ottilie@example.com", item.GetProperty("description").GetString());

        var card = WebUtility.HtmlDecode(await browser.GetStringAsync($"/Groups/MemberEdit?groupId={demo.GroupId}&userId={paulaId}"));
        Assert.Contains("<p class=\"mat-card__sub\">paula@example.com</p>", card);
    }

    [Fact]
    public void The_line_under_a_user_uses_the_words_of_the_app()
    {
        var user = new User { DisplayName = "Anna", Email = " anna@example.com ", Role = UserRole.User };
        var admin = new User { DisplayName = "Chef", Email = "chef@example.org", Role = UserRole.Admin };
        var noMail = new User { DisplayName = "Ohne", Role = UserRole.User };
        var guest = new User { DisplayName = "Gast 1", Role = UserRole.Anonymous, IsAnonymous = true };

        Assert.Equal("anna@example.com", MemberEditModel.DescribeUser(user, fullEmail: true));
        Assert.Equal("a***@example.com", MemberEditModel.DescribeUser(user, fullEmail: false));
        Assert.Equal("c***@example.org", MemberEditModel.DescribeUser(admin, fullEmail: false));
        Assert.Equal("Keine E-Mail-Adresse", MemberEditModel.DescribeUser(noMail, fullEmail: true));
        Assert.Equal("Mit Konto", MemberEditModel.DescribeUser(noMail, fullEmail: false));
        Assert.Equal("Gast ohne Anmeldung", MemberEditModel.DescribeUser(guest, fullEmail: true));
        Assert.Equal("Gast ohne Anmeldung", MemberEditModel.DescribeUser(guest, fullEmail: false));

        Assert.Equal("Mit Konto", MemberEditModel.MaskEmail("kaputt"));
        Assert.Equal("Mit Konto", MemberEditModel.MaskEmail("@example.com"));
        Assert.Equal("Mit Konto", MemberEditModel.MaskEmail("anna@"));
        Assert.Equal("Mit Konto", MemberEditModel.MaskEmail(null));
    }

    // ------------------------------------------------------------------------------------------------ helpers

    private sealed record DemoMember(long UserId, string Name);

    private sealed record Demo(long GroupId, List<DemoMember> Members);

    private sealed record StoredPayment(long Id, long FromUserId, string From, string To, long AmountCents);

    private async Task<HttpClient> AdminAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        return browser;
    }

    private async Task<Demo> DemoAsync()
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var group = await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName);
        var members = await db.GroupMembers
            .Include(x => x.User)
            .Where(x => x.GroupId == group.Id && x.UpdateState != UpdateState.Deleted)
            .OrderBy(x => x.User!.DisplayName)
            .Select(x => new DemoMember(x.UserId, x.User!.DisplayName))
            .ToListAsync();

        return new Demo(group.Id, members);
    }

    /// <summary>The payment of the demo group (Familie Meyer to Anna) as it is stored.</summary>
    private async Task<StoredPayment> StoredPaymentAsync(long groupId)
    {
        using var scope = site.Services.CreateScope();
        var payment = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments
            .Include(x => x.FromUser)
            .Include(x => x.ToUser)
            .OrderBy(x => x.Id)
            .FirstAsync(x => x.GroupId == groupId && x.UpdateState != UpdateState.Deleted);

        return new StoredPayment(payment.Id, payment.FromUserId, payment.FromUser!.DisplayName, payment.ToUser!.DisplayName, payment.AmountCents);
    }

    private async Task<long> UserIdAsync(string name)
    {
        using var scope = site.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(x => x.DisplayName == name)).Id;
    }

    private async Task AddMemberAsync(long groupId, long userId, bool isGroupAdmin)
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.GroupMembers.Add(new GroupMember
        {
            GroupId = groupId,
            UserId = userId,
            ShareFactor = 1,
            IsGroupAdmin = isGroupAdmin,
            UpdateState = UpdateState.Created
        });
        await db.SaveChangesAsync();
    }

    private static async Task<Dictionary<string, string>> FormAsync(HttpClient browser, string url)
        => new() { ["__RequestVerificationToken"] = TokenRegex().Match(await browser.GetStringAsync(url)).Groups[1].Value };

    private static async Task<(JsonDocument Json, string Raw)> UsersAsync(HttpClient browser, long groupId, string query)
    {
        var response = await browser.GetAsync($"/Groups/MemberEdit?groupId={groupId}&handler=Users&q={Uri.EscapeDataString(query)}&page=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var raw = await response.Content.ReadAsStringAsync();
        return (JsonDocument.Parse(raw), raw);
    }

    /// <summary>An amount in euros as the app shows it: "50,00 €" with a no-break space.</summary>
    private static string Euro(long cents)
        => (cents / 100m).ToString("N2", CultureInfo.GetCultureInfo("de-DE")) + " €";

    /// <summary>The question of the dialog of a button (<c>data-confirm</c>), decoded.</summary>
    private static string Confirm(string html, string id)
    {
        var tag = ButtonTag(html, id);
        var match = Regex.Match(tag, "data-confirm=\"([^\"]*)\"");
        Assert.True(match.Success, $"#{id} has a confirm question");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static string ButtonTag(string html, string id) => Tag(html, "(?:a|button)", id);

    private static string InputTag(string html, string id) => Tag(html, "input", id);

    private static string FieldTag(string html, string id) => Tag(html, "div", id + "-field");

    private static string LabelTag(string html, string id)
    {
        var match = Regex.Match(html, $"<label[^>]*\\bfor=\"{Regex.Escape(id)}\"[^>]*>.*?</label>", RegexOptions.Singleline);
        Assert.True(match.Success, $"label for #{id}");
        return match.Value;
    }

    private static string Tag(string html, string name, string id)
    {
        var match = Regex.Match(html, $"<{name}\\b[^>]*\\bid=\"{Regex.Escape(id)}\"[^>]*>");
        Assert.True(match.Success, $"<{name} id=\"{id}\">");
        return match.Value;
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""")]
    private static partial Regex TokenRegex();
}
