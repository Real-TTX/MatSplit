using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using MatSplit.Web.Data;
using MatSplit.Web.Pages.Account;
using MatSplit.Web.Ui;

namespace MatSplit.Tests;

/// <summary>
/// The menus of MatSplit in a shell's bar (MatDesign docs/PLATFORM.md "The menus of the window in front"): the page carries them in <c>&lt;template data-app-menu&gt;</c>,
/// with the menu Gruppe while a group is open and the same "Ausgabe erfassen" as the menu of the page; a name can never close the template.
/// </summary>
public sealed partial class AppMenuTests(SplitFactory site) : IClassFixture<SplitFactory>
{
    [GeneratedRegex("<template data-app-menu[^>]*>(.*?)</template>", RegexOptions.Singleline)]
    private static partial Regex TemplateRegex();

    private async Task<JsonElement> MenusAsync(string url)
    {
        var browser = site.Browser();
        await LocalUsers.SignInAsync(browser, DbInitializer.DefaultAdminLogin, DbInitializer.DefaultAdminPassword);
        var html = await (await browser.GetAsync(url)).Content.ReadAsStringAsync();
        var template = TemplateRegex().Match(html);
        Assert.True(template.Success, "the page has no <template data-app-menu>: " + url);
        return JsonDocument.Parse(WebUtility.HtmlDecode(template.Groups[1].Value)).RootElement.GetProperty("menus").Clone();
    }

    private static string[] Labels(JsonElement items) => items.EnumerateArray().Select(i => i.TryGetProperty("label", out var l) ? l.GetString()! : "-").ToArray();

    [Fact]
    public async Task A_group_page_has_the_menus_of_the_app_and_of_the_group()
    {
        var menus = await MenusAsync("/Groups/Details?groupId=1");
        Assert.Equal(["Datei", "Gruppe", "Gehe zu"], menus.EnumerateArray().Skip(1).Select(m => m.GetProperty("label").GetString()));
        var file = menus[1].GetProperty("items");
        Assert.Equal("/Groups/Expenses/Edit?groupId=1", file[0].GetProperty("href").GetString());
        var group = menus[2].GetProperty("items");
        Assert.Equal(["Übersicht", "Ausgaben", "Zahlungen", "Saldo", "Verlauf", "-", "Teilen", "Einstellungen"], Labels(group));
        Assert.All(group.EnumerateArray().Where(i => i.TryGetProperty("href", out _)), i => Assert.StartsWith("/Groups/", i.GetProperty("href").GetString(), StringComparison.Ordinal));
        Assert.Contains("Administration", Labels(menus[0].GetProperty("items")));
    }

    [Fact]
    public async Task Without_an_open_group_there_is_no_menu_Gruppe_and_an_expense_asks_for_the_group()
    {
        var menus = await MenusAsync("/Groups");
        Assert.DoesNotContain("Gruppe", menus.EnumerateArray().Select(m => m.GetProperty("label").GetString()));
        Assert.Equal("/Groups/Expenses/New", menus[1].GetProperty("items")[0].GetProperty("href").GetString());
        Assert.Equal("Meine Gruppen", menus[menus.GetArrayLength() - 1].GetProperty("items")[0].GetProperty("label").GetString());
    }

    [Fact]
    public void A_name_can_never_close_the_template()
    {
        var json = AppMenus.ToJson(AppMenus.For("MatSplit", [new MenuGroupEntry(7, "</template><script>alert(1)</script> & co")], 7, false, true, "/Groups/Expenses/Edit?groupId=7"));
        Assert.DoesNotContain("<", json, StringComparison.Ordinal);
        Assert.DoesNotContain("&", json, StringComparison.Ordinal);
        using var doc = JsonDocument.Parse(json);
        var go = doc.RootElement.GetProperty("menus")[doc.RootElement.GetProperty("menus").GetArrayLength() - 1].GetProperty("items");
        Assert.Equal("</template><script>alert(1)</script> & co", go[2].GetProperty("label").GetString());
        // a person who does not administer the group does not get its settings
        Assert.DoesNotContain("Einstellungen", Labels(doc.RootElement.GetProperty("menus")[2].GetProperty("items")));
    }
}
