using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MatSplit.Tests;

/// <summary>
/// The pages that enter money and people, against the whole app: the expense editor (three cards, the split as choice cards
/// and rows, the receipts in the form of the expense), the payment editor and the member editor with its picker of users
/// that is searched on the server (FORM-25).
/// </summary>
public sealed partial class FormsPageTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    // ------------------------------------------------------------------------------------------------ expense

    [Fact]
    public async Task The_expense_editor_has_three_cards_the_split_as_cards_and_rows_and_no_script_of_its_own()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();

        var html = await browser.GetStringAsync($"/Groups/Expenses/Edit?groupId={demo.GroupId}");

        Assert.Contains("id=\"ef-card\"", html);
        Assert.Contains("id=\"ef-split-card\"", html);
        Assert.Contains("id=\"ef-receipt-card\"", html);
        Assert.Contains("mat-btn-row--sticky", html);
        Assert.Contains("mat-input-group--lg", html);

        // the split: cards to choose with the ids and the name the offline capture reads, one row per member
        Assert.Contains("class=\"mat-choices\"", html);
        foreach (var mode in new[] { "equal", "factors", "amounts" })
        {
            Assert.Matches($"<input[^>]*id=\"ef-mode-{mode}\"[^>]*name=\"Input.ShareMode\"", html);
        }

        Assert.Equal(demo.Members.Count, Regex.Matches(html, "data-ef-share ").Count);
        for (var index = 0; index < demo.Members.Count; index++)
        {
            Assert.Contains($"name=\"Input.Shares[{index}].UserId\"", html);
            Assert.Contains($"name=\"Input.Shares[{index}].IsIncluded\"", html);
            Assert.Contains($"name=\"Input.Shares[{index}].ShareFactor\"", html);
            Assert.Contains($"name=\"Input.Shares[{index}].Amount\"", html);
        }

        Assert.Contains("name=\"Receipt\"", html);
        Assert.Contains("data-ms-receipt", html);
        Assert.Contains("/js/expense-split.js", html);

        // no inline script of the page: as many as a page that never had one (the layout's own)
        var payment = await browser.GetStringAsync($"/Groups/Payments/Edit?groupId={demo.GroupId}");
        Assert.Equal(InlineScripts(payment), InlineScripts(html));
    }

    [Fact]
    public async Task Individual_shares_are_saved_and_come_back_as_they_were_chosen()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();
        var horst = demo.Members.Single(x => x.Name == "Horst").UserId;
        var meyer = demo.Members.Single(x => x.Name.StartsWith("Familie", StringComparison.Ordinal)).UserId;

        var form = await FormAsync(browser, $"/Groups/Expenses/Edit?groupId={demo.GroupId}");
        form["Input.Description"] = "Test Eis am Hafen";
        form["Input.Amount"] = "20,00";
        form["Input.ExpenseDate"] = "2026-11-20";
        form["Input.PaidByUserId"] = demo.AdminId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["Input.ShareMode"] = "Factors";

        for (var index = 0; index < demo.Members.Count; index++)
        {
            var member = demo.Members[index];
            form[$"Input.Shares[{index}].UserId"] = member.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture);
            form[$"Input.Shares[{index}].IsIncluded"] = member.UserId == horst ? "false" : "true";
            form[$"Input.Shares[{index}].ShareFactor"] = member.UserId == meyer ? "2" : "1";
        }

        var saved = await browser.PostAsync($"/Groups/Expenses/Edit?groupId={demo.GroupId}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var location = saved.Headers.Location!.OriginalString;
        Assert.Matches(@"id=\d+", location);

        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var expense = await db.Expenses.Include(x => x.Shares).SingleAsync(x => x.Description == "Test Eis am Hafen");
            Assert.Equal(2000, expense.AmountCents);
            Assert.Equal(demo.Members.Count - 1, expense.Shares.Count);
            Assert.DoesNotContain(expense.Shares, x => x.UserId == horst);
            Assert.Equal(2, expense.Shares.Single(x => x.UserId == meyer).ShareFactor);
        }

        var page = await browser.GetStringAsync(location);
        Assert.Matches("<input[^>]*checked=\"checked\"[^>]*id=\"ef-mode-factors\"", page);
        var horstRow = demo.Members.FindIndex(x => x.UserId == horst);
        Assert.DoesNotMatch($"<input[^>]*checked=\"checked\"[^>]*id=\"ef-share-{horstRow}-in\"", page);
    }

    [Fact]
    public async Task A_group_split_that_comes_back_with_an_error_counts_everybody_in()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();

        // The rows of the group split are hidden and post nothing; the description is missing.
        var form = await FormAsync(browser, $"/Groups/Expenses/Edit?groupId={demo.GroupId}");
        form["Input.Amount"] = "12.00";
        form["Input.ExpenseDate"] = "2026-11-20";
        form["Input.PaidByUserId"] = demo.AdminId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["Input.ShareMode"] = "Equal";

        var response = await browser.PostAsync($"/Groups/Expenses/Edit?groupId={demo.GroupId}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Contains("Bitte eine Beschreibung angeben.", html);
        var boxes = Regex.Matches(html, "<input[^>]*name=\"Input\\.Shares\\[\\d+\\]\\.IsIncluded\"[^>]*type=\"checkbox\"[^>]*>");
        Assert.Equal(demo.Members.Count, boxes.Count);
        Assert.All(boxes, box => Assert.Contains("checked=\"checked\"", box.Value));
    }

    [Fact]
    public async Task Receipts_are_uploaded_and_deleted_through_the_form_of_the_expense()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();
        long expenseId;

        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            expenseId = (await db.Expenses.OrderBy(x => x.Id).FirstAsync(x => x.GroupId == demo.GroupId)).Id;
        }

        var self = $"/Groups/Expenses/Edit?groupId={demo.GroupId}&id={expenseId}";
        var page = await browser.GetStringAsync(self);

        // one form: the upload and every delete are buttons of the form of the expense with their own handler
        Assert.Single(Regex.Matches(page, "<form[^>]*id=\"expense-form\""));
        Assert.Contains("id=\"rc-file\"", page);
        Assert.Matches("<button[^>]*formaction=\"[^\"]*handler=UploadReceipt\"[^>]*id=\"rc-upload\"", page);

        // "Beleg hochladen" sends the whole form to the upload handler
        using (var upload = new MultipartFormDataContent())
        {
            foreach (var (key, value) in Fields(page))
            {
                upload.Add(new StringContent(value), key);
            }

            var file = new ByteArrayContent(Png);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            upload.Add(file, "Receipt", "kassenzettel.png");

            var uploaded = await browser.PostAsync($"{self}&handler=UploadReceipt", upload);
            Assert.Equal(HttpStatusCode.Redirect, uploaded.StatusCode);
        }

        page = await browser.GetStringAsync(self);
        Assert.Contains("class=\"mat-tile ef-receipt\"", page);
        Assert.Contains("kassenzettel.png", page);
        var delete = Regex.Match(page, "<button[^>]*formaction=\"([^\"]*handler=DeleteReceipt)\"[^>]*name=\"receiptId\"[^>]*value=\"(\\d+)\"");
        Assert.True(delete.Success, "the delete button of the tile");
        Assert.Contains("Beleg „kassenzettel.png“ wirklich löschen?", WebUtility.HtmlDecode(page));

        var form = Fields(page);
        form["receiptId"] = delete.Groups[2].Value;
        var deleted = await browser.PostAsync(WebUtility.HtmlDecode(delete.Groups[1].Value), new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);

        page = await browser.GetStringAsync(self);
        Assert.DoesNotContain("kassenzettel.png", page);
    }

    // ------------------------------------------------------------------------------------------------ payment

    [Fact]
    public async Task The_payment_editor_shows_the_direction_and_the_large_amount_without_a_title_of_its_own()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();

        var html = await browser.GetStringAsync($"/Groups/Payments/Edit?groupId={demo.GroupId}");

        Assert.Contains("class=\"ms-transfer\"", html);
        Assert.Matches("<select[^>]*id=\"pf-from\"[^>]*name=\"Input.FromUserId\"", html);
        Assert.Matches("<select[^>]*id=\"pf-to\"[^>]*name=\"Input.ToUserId\"", html);
        Assert.Contains("href=\"#mat-i-arrow-right\"", html);
        Assert.Contains("mat-input-group--lg", html);
        Assert.DoesNotContain("href=\"#ms-i-paypal\"", html);
        Assert.DoesNotContain("mat-card__title", html);
    }

    // ------------------------------------------------------------------------------------------------ member

    [Fact]
    public async Task The_member_picker_asks_the_server_for_users_outside_the_group()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();
        await LocalUsers.CreateUserAsync(site, "Zora");

        var page = await browser.GetStringAsync($"/Groups/MemberEdit?groupId={demo.GroupId}");
        Assert.Contains($"data-source-url=\"/Groups/MemberEdit?groupId={demo.GroupId}&amp;handler=Users\"", page);
        Assert.DoesNotContain("zora@example.com", page);

        var found = await UsersAsync(browser, demo.GroupId, "zor", 1);
        var item = Assert.Single(found.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal("Zora", item.GetProperty("name").GetString());
        Assert.Equal("zora@example.com", item.GetProperty("description").GetString());
        Assert.False(found.RootElement.GetProperty("more").GetBoolean());
        Assert.Equal(1, found.RootElement.GetProperty("total").GetInt32());

        // members are not offered
        var anna = await UsersAsync(browser, demo.GroupId, "Anna", 1);
        Assert.Empty(anna.RootElement.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task The_member_picker_answers_page_by_page()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();

        for (var number = 1; number <= 23; number++)
        {
            await LocalUsers.CreateUserAsync(site, $"Seite{number:00}");
        }

        var first = await UsersAsync(browser, demo.GroupId, "seite", 1);
        Assert.Equal(20, first.RootElement.GetProperty("items").GetArrayLength());
        Assert.True(first.RootElement.GetProperty("more").GetBoolean());
        Assert.Equal(23, first.RootElement.GetProperty("total").GetInt32());

        var second = await UsersAsync(browser, demo.GroupId, "seite", 2);
        Assert.Equal(3, second.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(second.RootElement.GetProperty("more").GetBoolean());
        Assert.Equal("Seite21", second.RootElement.GetProperty("items")[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task Only_who_may_add_members_gets_the_list_of_users()
    {
        var demo = await DemoAsync();
        var outsider = site.Browser();
        await LocalUsers.SignInAsync(outsider, await LocalUsers.CreateUserAsync(site, "Neugier"), LocalUsers.Password);

        var response = await outsider.GetAsync($"/Groups/MemberEdit?groupId={demo.GroupId}&handler=Users&q=&page=1");
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);

        var signedOut = await site.Browser().GetAsync($"/Groups/MemberEdit?groupId={demo.GroupId}&handler=Users&q=&page=1");
        Assert.NotEqual(HttpStatusCode.OK, signedOut.StatusCode);
    }

    [Fact]
    public async Task A_chosen_user_is_checked_again_on_save()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();
        var anna = demo.Members.Single(x => x.Name == "Anna").UserId;
        await LocalUsers.CreateUserAsync(site, "Kandidat");

        // a member cannot be taken in a second time, whatever the browser sends
        var form = await FormAsync(browser, $"/Groups/MemberEdit?groupId={demo.GroupId}");
        form["addMode"] = "existing";
        form["Input.UserId"] = anna.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["Input.ShareFactor"] = "1";
        form["Input.IsGroupAdmin"] = "false";

        var response = await browser.PostAsync($"/Groups/MemberEdit?groupId={demo.GroupId}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("„Anna“ kann nicht aufgenommen werden", html);

        // "existing" without a choice: the message stands at the picker, the form stays on that choice
        form.Remove("Input.UserId");
        form["Input.UserId"] = string.Empty;
        response = await browser.PostAsync($"/Groups/MemberEdit?groupId={demo.GroupId}", new FormUrlEncodedContent(form));
        html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Matches("<span[^>]*id=\"mf-user-error\"[^>]*>Bitte einen Benutzer auswählen.</span>", html);
        Assert.Matches("<input[^>]*checked=\"checked\"[^>]*id=\"mf-mode-existing\"", html);
    }

    [Fact]
    public async Task A_user_chosen_in_the_picker_becomes_a_member()
    {
        var browser = await SignedInAsync();
        var demo = await DemoAsync();
        await LocalUsers.CreateUserAsync(site, "Wilma");
        long wilma;

        using (var scope = site.Services.CreateScope())
        {
            wilma = (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(x => x.DisplayName == "Wilma")).Id;
        }

        var form = await FormAsync(browser, $"/Groups/MemberEdit?groupId={demo.GroupId}");
        form["addMode"] = "existing";
        form["Input.UserId"] = wilma.ToString(System.Globalization.CultureInfo.InvariantCulture);
        form["Input.ShareFactor"] = "2";
        form["Input.IsGroupAdmin"] = "false";

        var response = await browser.PostAsync($"/Groups/MemberEdit?groupId={demo.GroupId}", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var check = site.Services.CreateScope();
        var member = await check.ServiceProvider.GetRequiredService<AppDbContext>().GroupMembers
            .SingleAsync(x => x.GroupId == demo.GroupId && x.UserId == wilma);
        Assert.Equal(2, member.ShareFactor);
    }

    // ------------------------------------------------------------------------------------------------ helpers

    /// <summary>A PNG of one pixel.</summary>
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed record DemoMember(long UserId, string Name);

    private sealed record Demo(long GroupId, long AdminId, List<DemoMember> Members);

    private async Task<HttpClient> SignedInAsync()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        return browser;
    }

    /// <summary>The demo group and its active members in the order of the editor (by name).</summary>
    private async Task<Demo> DemoAsync()
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var group = await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName);
        var admin = await db.Users.SingleAsync(u => u.DisplayName == DbInitializer.DefaultAdminLogin);
        var members = await db.GroupMembers
            .Include(x => x.User)
            .Where(x => x.GroupId == group.Id && x.UpdateState != UpdateState.Deleted)
            .OrderBy(x => x.User!.DisplayName)
            .Select(x => new DemoMember(x.UserId, x.User!.DisplayName))
            .ToListAsync();

        return new Demo(group.Id, admin.Id, members);
    }

    /// <summary>The token of a form page, as the start of the fields that are posted.</summary>
    private static async Task<Dictionary<string, string>> FormAsync(HttpClient browser, string url)
        => new() { ["__RequestVerificationToken"] = TokenRegex().Match(await browser.GetStringAsync(url)).Groups[1].Value };

    /// <summary>What the expense form posts as it is shown: the token, the text fields and the checked radio.</summary>
    private static Dictionary<string, string> Fields(string html)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["__RequestVerificationToken"] = TokenRegex().Match(html).Groups[1].Value
        };

        foreach (Match input in Regex.Matches(html, "<input[^>]*>"))
        {
            var tag = input.Value;
            var name = Regex.Match(tag, "name=\"([^\"]+)\"").Groups[1].Value;
            var type = Regex.Match(tag, "type=\"([^\"]+)\"").Groups[1].Value;

            if (name.Length == 0 || name.StartsWith("Input.Shares", StringComparison.Ordinal) || type is "file" or "checkbox"
                || (type == "radio" && !tag.Contains("checked=\"checked\"", StringComparison.Ordinal)))
            {
                continue;
            }

            fields.TryAdd(name, WebUtility.HtmlDecode(Regex.Match(tag, "value=\"([^\"]*)\"").Groups[1].Value));
        }

        return fields;
    }

    private static async Task<JsonDocument> UsersAsync(HttpClient browser, long groupId, string query, int page)
    {
        var response = await browser.GetAsync($"/Groups/MemberEdit?groupId={groupId}&handler=Users&q={Uri.EscapeDataString(query)}&page={page}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static int InlineScripts(string html) => Regex.Matches(html, "<script(?![^>]*\\bsrc=)[^>]*>").Count;

    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""")]
    private static partial Regex TokenRegex();
}
