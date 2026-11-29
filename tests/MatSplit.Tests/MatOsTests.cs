using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using MatPlatform;
using MatSplit.Web.Data;
using MatSplit.Web.Platform;
using MatSplit.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace MatSplit.Tests;

/// <summary>
/// MatSplit as a contract-2 app of MatOS (MatDesign docs/APP-MODEL.md, step 6): it uses only the sign-in through MatIdentity and adds one launcher with
/// the views of its menu as quick actions and three widgets for administrators made of its tiles. No database: the definition alone.
/// </summary>
public sealed class PlatformDefinitionTests
{
    /// <summary>
    /// The icons of MatOS's own sprite (MatOS <c>src/MatOS.Web/wwwroot/matui/matui-icons.svg</c>): MatOS draws a quick action or a widget only with an icon it knows,
    /// else the icon of an app. An icon of MatSplit's contributions has to be in both sprites.
    /// </summary>
    private static readonly IReadOnlySet<string> MatOsIcons = new HashSet<string>(StringComparer.Ordinal)
    {
        "accessibility", "activity", "alert", "apps", "archive", "arrow-down", "arrow-right", "arrow-up", "back", "bar-chart", "bell", "book", "box",
        "briefcase", "broom", "calendar", "check", "check-circle", "check-square", "chevron-down", "chevron-left", "chevron-right", "chevron-up", "circle",
        "clock", "cloud", "code", "compass", "copy", "dashboard", "database", "dollar", "download", "edit", "external", "eye", "eye-off", "file", "file-text",
        "filter", "folder", "folder-open", "gamepad", "git", "globe", "grid", "hard-drive", "heart", "help-circle", "home", "image", "info", "key", "layers",
        "link", "list", "lock", "login", "logout", "mail", "mail-m", "menu", "message-square", "minus", "monitor", "moon", "more-horizontal", "more-vertical",
        "network", "palette", "paperclip", "pause", "play", "plug", "plus", "progress-play", "refresh", "registry", "restore", "rocket", "route", "save",
        "search", "server", "settings", "shield", "sidebar", "sliders", "smartphone", "sort", "sparkles", "star", "stop", "store", "sun", "table", "tag",
        "template", "terminal", "toggle", "trash", "tv", "type", "upload", "user", "user-circle", "users", "volume", "whale", "wrench", "x", "x-circle",
    };

    [Theory]
    [InlineData("de")]
    [InlineData("en")]
    public void MatSplit_consumes_only_the_sign_in_and_provides_nothing(string language)
    {
        var definition = MatPlatformBuilder.Build(SplitPlatform.Describe, language);

        Assert.Equal(MatApiDefinition.ContractVersion, definition.Contract);
        Assert.Equal(2, definition.Contract);
        Assert.Empty(definition.Provides);
        var identity = Assert.Single(definition.Consumes);
        Assert.Equal(MatCapabilities.IdentityOidc, identity.Capability);
        Assert.True(identity.Optional);
        Assert.DoesNotContain(definition.Consumes, c => c.Capability == MatCapabilities.MailSmtp);
    }

    [Fact]
    public void One_launcher_named_like_the_app_with_a_picture_of_it()
    {
        var contributes = MatPlatformBuilder.Build(SplitPlatform.Describe, "en").Contributes!;

        var launcher = Assert.Single(contributes.Launchers);
        Assert.Equal(("split", "MatSplit", "/Groups", SplitPlatform.Accent), (launcher.Id, launcher.Label, launcher.Url, launcher.Accent));
        Assert.True(File.Exists(Path.Combine(Repo.WebRoot, launcher.Icon.TrimStart('/'))), launcher.Icon);
        Assert.True(Repo.IsPage(launcher.Url), launcher.Url);

        // A state value is one of the whole installation: no badge that everyone would see as their own.
        Assert.Null(launcher.Badge);
        Assert.Null(launcher.Audience);
    }

    [Fact]
    public void The_quick_actions_are_the_views_of_the_menu_and_real_pages()
    {
        var de = MatPlatformBuilder.Build(SplitPlatform.Describe, "de").Contributes!;
        var en = MatPlatformBuilder.Build(SplitPlatform.Describe, "en").Contributes!;

        Assert.Equal(["Neue Ausgabe", "Neue Gruppe", "Meine Gruppen", "Mein Konto"], de.QuickActions.Select(q => q.Label));
        Assert.Equal(["New expense", "New group", "My groups", "My account"], en.QuickActions.Select(q => q.Label));
        Assert.Equal(["/Groups/Expenses/New", "/Groups/Edit", "/Groups", "/Account/Profile"], en.QuickActions.Select(q => q.Url));
        Assert.All(en.QuickActions, q =>
        {
            Assert.Equal("split", q.Launcher);
            Assert.Null(q.Action);
            Assert.True(Repo.IsPage(q.Url!), q.Url);
            // A quick action has no audience: an address only administrators may open does not belong here.
            Assert.False(q.Url!.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase), q.Url);
        });
    }

    [Fact]
    public void The_widgets_are_made_of_the_tiles_and_only_for_administrators()
    {
        var definition = MatPlatformBuilder.Build(SplitPlatform.Describe, "en");
        var widgets = definition.Contributes!.Widgets;

        Assert.Equal(["overview", "lastActivity", SplitPlatform.RecentExpensesWidget], widgets.Select(w => w.Id));
        Assert.Equal([MatWidgetKinds.Tiles, MatWidgetKinds.Stat, MatWidgetKinds.List], widgets.Select(w => w.Kind));
        Assert.Equal(["groups", "people", "expenses30d", "openSettlements"], widgets[0].Items);
        Assert.Equal("medium", widgets[0].Size);
        Assert.Equal("/Admin", widgets[0].Url);
        Assert.Equal("medium", widgets[2].Size);
        Assert.Empty(widgets[2].Items);

        Assert.All(widgets, w =>
        {
            Assert.Equal(MatAudience.Admin, w.Audience);
            Assert.Equal(["admin"], w.Roles!);
            Assert.True(Repo.IsPage(w.Url!), w.Url);
            Assert.All(w.Items, key => Assert.Contains(definition.State, s => s.Key == key));
        });

        // "admin" is the first role of the app: the one MatOS treats as the administrators of MatSplit.
        Assert.Equal("admin", definition.Roles![0].Key);
    }

    [Fact]
    public void The_icons_of_the_contributions_are_in_the_MatUi_sprite_and_in_the_one_of_MatOS()
    {
        var contributes = MatPlatformBuilder.Build(SplitPlatform.Describe, "en").Contributes!;
        var sprite = MatPlatformValidator.ReadSprite(Path.Combine(Repo.WebRoot, "matui", "matui-icons.svg"));
        var icons = contributes.QuickActions.Select(q => q.Icon).Concat(contributes.Widgets.Select(w => w.Icon!)).Append("dollar").ToList();

        Assert.All(icons, icon =>
        {
            Assert.Contains(icon, sprite);
            Assert.Contains(icon, MatOsIcons);
        });
    }

    [Fact]
    public void The_overview_has_the_link_to_the_connections()
    {
        var definition = MatPlatformBuilder.Build(SplitPlatform.Describe, "de");

        var connections = definition.Actions.Single(a => a.Id == "openConnections");
        Assert.Equal(("link", "/Admin/Connections", "plug", "Verbindungen"), (connections.Kind, connections.Url, connections.Icon, connections.Label));
        Assert.True(Repo.IsPage(connections.Url!));
        var actions = definition.Pages.Single(p => p.Id == "overview").Sections.Single(s => s.Kind == "actions");
        Assert.Contains("openConnections", actions.Items);
    }
}

/// <summary>What MatOS reads with the key: the Connections, the rows of the list widget, the state of the widgets, and the texts in English.</summary>
public sealed class ContributionApiTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [Fact]
    public async Task The_connections_need_the_key_and_name_the_sign_in_and_the_launcher()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await site.CreateClient().GetAsync("/api/connections")).StatusCode);

        var response = await site.Api().GetAsync("/api/connections");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        var uses = Assert.Single(root.GetProperty("uses").EnumerateArray());
        Assert.Equal("identity.oidc", uses.GetProperty("capability").GetString());
        Assert.Equal("none", uses.GetProperty("source").GetString());
        Assert.True(uses.GetProperty("optional").GetBoolean());
        Assert.False(uses.GetProperty("byHand").GetBoolean());
        Assert.Empty(root.GetProperty("offers").EnumerateArray());

        var contributes = root.GetProperty("contributes");
        Assert.Equal("split", contributes.GetProperty("launchers")[0].GetProperty("id").GetString());
        Assert.Equal(3, contributes.GetProperty("widgets").GetArrayLength());
        Assert.Equal(4, contributes.GetProperty("quickActions").GetArrayLength());
    }

    [Fact]
    public async Task The_list_widget_has_the_newest_expenses_with_the_key()
    {
        var response = await site.Api().GetAsync("/api/widgets/" + SplitPlatform.RecentExpensesWidget);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var items = doc.RootElement.GetProperty("items").EnumerateArray().ToList();

        // The seed: three expenses in the demo group.
        Assert.Equal(3, items.Count);
        Assert.Contains(items, i => i.GetProperty("title").GetString()!.StartsWith("Mietwagen 3 Tage · 219,00", StringComparison.Ordinal));
        Assert.All(items, item =>
        {
            Assert.Contains("€", item.GetProperty("title").GetString());
            Assert.Equal(DbInitializer.DemoGroupName, item.GetProperty("subtitle").GetString());
            Assert.Matches("^/Groups/Details\\?groupId=[0-9]+$", item.GetProperty("url").GetString()!);
            Assert.Equal(JsonValueKind.String, item.GetProperty("time").ValueKind);
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await site.CreateClient().GetAsync("/api/widgets/" + SplitPlatform.RecentExpensesWidget)).StatusCode);
        // Only a list widget has rows; a tiles widget and an unknown one are 404.
        Assert.Equal(HttpStatusCode.NotFound, (await site.Api().GetAsync("/api/widgets/overview")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await site.Api().GetAsync("/api/widgets/nothing")).StatusCode);
    }

    [Fact]
    public async Task A_deleted_expense_is_not_in_the_list_widget()
    {
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dinner = await db.Expenses.SingleAsync(e => e.Description == "Abendessen Strandbar");
            dinner.UpdateState = UpdateState.Deleted;
            await db.SaveChangesAsync();
        }

        try
        {
            var body = await site.Api().GetStringAsync("/api/widgets/" + SplitPlatform.RecentExpensesWidget);
            Assert.DoesNotContain("Abendessen Strandbar", body);
            Assert.Contains("Mietwagen 3 Tage", body);
        }
        finally
        {
            using var scope = site.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var dinner = await db.Expenses.SingleAsync(e => e.Description == "Abendessen Strandbar");
            dinner.UpdateState = UpdateState.Updated;
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Every_item_of_a_widget_is_a_value_of_the_state()
    {
        var api = site.Api();
        using var definition = JsonDocument.Parse(await api.GetStringAsync("/api"));
        using var state = JsonDocument.Parse(await api.GetStringAsync("/api/state"));
        var values = state.RootElement.GetProperty("values");

        foreach (var widget in definition.RootElement.GetProperty("contributes").GetProperty("widgets").EnumerateArray())
        {
            foreach (var key in widget.GetProperty("items").EnumerateArray().Select(i => i.GetString()!))
            {
                Assert.True(values.TryGetProperty(key, out _), $"{widget.GetProperty("id").GetString()} shows {key}, which /api/state does not answer");
            }
        }
    }

    [Fact]
    public async Task No_answer_to_MatOS_carries_an_invite_or_read_only_link()
    {
        string[] secrets;
        using (var scope = site.Services.CreateScope())
        {
            var group = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Groups.AsNoTracking().SingleAsync();
            secrets = [group.InviteToken, group.ReadOnlyToken, group.Token];
        }

        var api = site.Api();
        foreach (var path in new[] { "/api", "/api/state", "/api/connections", "/api/widgets/" + SplitPlatform.RecentExpensesWidget })
        {
            var body = await api.GetStringAsync(path);
            Assert.DoesNotContain("/Join", body);
            Assert.DoesNotContain("/View", body);
            Assert.DoesNotContain("token=", body, StringComparison.OrdinalIgnoreCase);
            Assert.All(secrets.Where(s => !string.IsNullOrEmpty(s)), secret => Assert.DoesNotContain(secret, body));
        }
    }

    [Fact]
    public async Task The_picture_of_the_launcher_is_served_without_a_sign_in()
    {
        var response = await site.CreateClient().GetAsync("/img/favicon.svg");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/svg+xml", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task MatOS_gets_the_messages_of_settings_and_actions_in_English()
    {
        var api = site.Api();
        api.DefaultRequestHeaders.Add("Accept-Language", "en");

        var bad = await api.PutAsJsonAsync("/api/configure", new { values = new { sessionLifetimeDays = 0, appName = 5, nothing = 1 } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        using (var doc = JsonDocument.Parse(await bad.Content.ReadAsStringAsync()))
        {
            var errors = doc.RootElement.GetProperty("errors");
            Assert.Equal("Please enter a value between 1 and 365 days.", errors.GetProperty("sessionLifetimeDays").GetString());
            Assert.Equal("Please enter a text.", errors.GetProperty("appName").GetString());
            Assert.Equal("There is no such setting.", errors.GetProperty("nothing").GetString());
        }

        var action = await api.PostAsync("/api/actions/cleanupSessions", null);
        Assert.Equal(HttpStatusCode.OK, action.StatusCode);
        using (var doc = JsonDocument.Parse(await action.Content.ReadAsStringAsync()))
        {
            Assert.Matches("^[0-9]+ expired sessions? removed\\.$", doc.RootElement.GetProperty("message").GetString()!);
        }
    }
}

/// <summary>A person's own token of MatIdentity sees no rows of other people's groups; the token of a machine (MatOS) does.</summary>
public sealed class ContributionTokenTests(IdentityFactory site) : IClassFixture<IdentityFactory>
{
    [Fact]
    public async Task The_list_widget_has_rows_for_a_machine_and_none_for_a_person()
    {
        var person = site.CreateClient();
        person.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AccessToken("person-1", "matos"));
        var asPerson = await person.GetAsync("/api/widgets/" + SplitPlatform.RecentExpensesWidget);
        Assert.Equal(HttpStatusCode.OK, asPerson.StatusCode);
        using (var doc = JsonDocument.Parse(await asPerson.Content.ReadAsStringAsync()))
        {
            Assert.Empty(doc.RootElement.GetProperty("items").EnumerateArray());
        }

        var machine = site.CreateClient();
        machine.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", AccessToken("matos", "matos"));
        var asMachine = await machine.GetAsync("/api/widgets/" + SplitPlatform.RecentExpensesWidget);
        Assert.Equal(HttpStatusCode.OK, asMachine.StatusCode);
        using (var doc = JsonDocument.Parse(await asMachine.Content.ReadAsStringAsync()))
        {
            Assert.Equal(3, doc.RootElement.GetProperty("items").GetArrayLength());
        }
    }

    /// <summary>An access token of "MatIdentity" for MatSplit (the audience is its client id); a machine's token names its own client as the subject.</summary>
    private static string AccessToken(string subject, string client) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
    {
        Issuer = IdentityFactory.Authority,
        Audience = SplitPlatform.AppId,
        Claims = new Dictionary<string, object> { ["sub"] = subject, ["client_id"] = client },
        Expires = DateTime.UtcNow.AddMinutes(5),
        SigningCredentials = SplitFactory.IdentitySigning,
    });
}

/// <summary>The Connections area (<c>/Admin/Connections</c>) and the chooser of "Neue Ausgabe" (<c>/Groups/Expenses/New</c>).</summary>
public sealed class MatOsPageTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [Fact]
    public async Task An_administrator_sees_the_connections_in_German_whatever_the_browser_asks_for()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/Admin/Connections");
        request.Headers.TryAddWithoutValidation("Accept-Language", "en-US,en;q=0.9");
        var response = await browser.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Contains("data-connections", html);
        Assert.Contains("<h1>Verbindungen</h1>", html);
        Assert.Contains("Nutzt", html);
        Assert.Contains("Auf dem Home-Screen", html);
        Assert.Contains("identity.oidc", html);
        Assert.DoesNotContain(">Uses<", html);
        Assert.Contains("href=\"/Admin/Connections\"", html);
    }

    [Fact]
    public async Task A_normal_user_gets_neither_the_connections_nor_the_link()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, await LocalUsers.CreateUserAsync(site, "Berta"), LocalUsers.Password);

        var response = await browser.GetAsync("/Admin/Connections");
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/AccessDenied", response.Headers.Location?.OriginalString ?? string.Empty);

        var groups = await browser.GetAsync("/Groups");
        Assert.Equal(HttpStatusCode.OK, groups.StatusCode);
        Assert.DoesNotContain("/Admin/Connections", await groups.Content.ReadAsStringAsync());

        // The forms of the area are refused as well, signed in or not.
        Assert.Equal(HttpStatusCode.Forbidden, (await browser.PostAsync("/api/connections/form", new FormUrlEncodedContent([]))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await site.CreateClient().PostAsync("/api/connections/form", new FormUrlEncodedContent([]))).StatusCode);
    }

    [Fact]
    public async Task New_expense_goes_straight_to_the_only_group_and_lists_several()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);

        long demo;
        long adminId;
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            demo = (await db.Groups.SingleAsync(g => g.Name == DbInitializer.DemoGroupName)).Id;
            adminId = (await db.Users.SingleAsync(u => u.DisplayName == DbInitializer.DefaultAdminLogin)).Id;
        }

        var one = await browser.GetAsync("/Groups/Expenses/New");
        Assert.Equal(HttpStatusCode.Redirect, one.StatusCode);
        Assert.Equal($"/Groups/Expenses/Edit?groupId={demo}", one.Headers.Location!.OriginalString);

        long second;
        using (var scope = site.Services.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<GroupService>().CreateGroupAsync("WG Küche", null, "EUR", adminId);
            second = created.Value!.Id;
        }

        var several = await browser.GetAsync("/Groups/Expenses/New");
        Assert.Equal(HttpStatusCode.OK, several.StatusCode);
        var html = WebUtility.HtmlDecode(await several.Content.ReadAsStringAsync());
        Assert.Contains("Für welche Gruppe?", html);
        Assert.Contains("mat-itemlist", html);
        Assert.Contains($"href=\"/Groups/Expenses/Edit?groupId={demo}\"", html);
        Assert.Contains($"href=\"/Groups/Expenses/Edit?groupId={second}\"", html);
        Assert.Contains("WG Küche", html);
        Assert.Contains("4 Mitglieder", html);
        Assert.Matches(@"\b1 Mitglied\s", html);
    }

    [Fact]
    public async Task New_expense_without_a_group_offers_a_new_group()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, await LocalUsers.CreateUserAsync(site, "Carla"), LocalUsers.Password);

        var response = await browser.GetAsync("/Groups/Expenses/New");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Noch keine Gruppe", html);
        Assert.Contains("href=\"/Groups/Edit\"", html);
        Assert.DoesNotContain("/Groups/Expenses/Edit", html);

        var signedOut = await site.Browser().GetAsync("/Groups/Expenses/New");
        Assert.Equal(HttpStatusCode.Redirect, signedOut.StatusCode);
        Assert.Contains("/Account/Login", signedOut.Headers.Location!.OriginalString);
    }
}

/// <summary>Installed by MatOS: <c>MAT_FRAME_ANCESTORS</c> lets MatOS show MatSplit in its window, <c>MAT_PUBLIC_URL</c> is the address of the links.</summary>
public sealed class MatOsInstallTests(MatOsFactory site) : IClassFixture<MatOsFactory>
{
    [Fact]
    public async Task MatOS_may_show_the_sign_in_in_its_window()
    {
        var response = await site.Browser().GetAsync("/Account/Login?local=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("X-Frame-Options"));
        var policy = string.Join(" ", response.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("frame-ancestors 'self' " + MatOsFactory.Origin, policy);
    }

    [Fact]
    public async Task The_invite_and_read_only_links_start_with_the_public_address()
    {
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Groups.SingleAsync()).ReadOnlyEnabled = true;
            await db.SaveChangesAsync();
        }

        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/Groups/Share?groupId=1"));

        Assert.Contains(MatOsFactory.PublicUrl + "/Join?token=", html);
        Assert.Contains(MatOsFactory.PublicUrl + "/View?token=", html);
        Assert.DoesNotContain("http://localhost/Join", html);
    }
}

/// <summary>Without <c>MAT_FRAME_ANCESTORS</c> and <c>MAT_PUBLIC_URL</c> nothing changes.</summary>
public sealed class WithoutMatOsTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [Fact]
    public async Task The_frame_headers_stay_as_they_were()
    {
        var response = await site.Browser().GetAsync("/Account/Login?local=1");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("SAMEORIGIN", string.Join(",", response.Headers.GetValues("X-Frame-Options")));
        Assert.False(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task The_invite_link_starts_with_the_address_of_the_request()
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        var html = WebUtility.HtmlDecode(await browser.GetStringAsync("/Groups/Share?groupId=1"));

        Assert.Contains("http://localhost/Join?token=", html);
    }
}

/// <summary>Helpers of the page tests: sign-in with the local form, a user with a password.</summary>
internal static partial class LocalUsers
{
    public const string Password = "Passwort-0123456789";

    public static async Task SignInAsync(HttpClient browser, string login, string password)
    {
        var page = await browser.GetStringAsync("/Account/Login?local=1");
        var response = await browser.PostAsync("/Account/Login?local=1", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = TokenRegex().Match(page).Groups[1].Value,
            ["Input.EmailOrName"] = login,
            ["Input.Password"] = password,
            ["Input.RememberMe"] = "false",
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    /// <summary>A user with the role User and <see cref="Password"/>, in no group; returns the name to sign in with.</summary>
    public static async Task<string> CreateUserAsync(SplitFactory site, string name)
    {
        using var scope = site.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<UserService>()
            .CreateLocalUserAsync(name, $"{name.ToLowerInvariant()}@example.com", Password, UserRole.User);
        Assert.True(result.IsSuccess, result.Error);
        return name;
    }

    [GeneratedRegex(@"name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""")]
    private static partial Regex TokenRegex();
}

/// <summary>Paths of the repository.</summary>
internal static class Repo
{
    public static string Root
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MatSplit.sln")))
            {
                dir = dir.Parent;
            }

            return dir!.FullName;
        }
    }

    public static string WebRoot => Path.Combine(Root, "src", "MatSplit.Web", "wwwroot");

    /// <summary>True when a relative address of the app is a Razor page (<c>/Groups</c> is <c>Pages/Groups/Index.cshtml</c>).</summary>
    public static bool IsPage(string url)
    {
        var path = url.Split('?', 2)[0].Trim('/');
        var pages = Path.Combine(Root, "src", "MatSplit.Web", "Pages");
        return File.Exists(Path.Combine(pages, path + ".cshtml")) || File.Exists(Path.Combine(pages, path, "Index.cshtml"));
    }
}
