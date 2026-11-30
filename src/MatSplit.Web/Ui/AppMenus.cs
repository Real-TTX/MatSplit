using System.Text.Json;
using System.Text.Json.Serialization;

namespace MatSplit.Web.Ui;

/// <summary>One menu of the menus a shell shows for the page (MatDesign docs/PLATFORM.md "The menus of the window in front").</summary>
public sealed record AppMenu(string Label, IReadOnlyList<AppMenuItem> Items);

/// <summary>An entry: a link (<see cref="Href"/>, a path of MatSplit), a submenu (<see cref="Items"/>) or a line.</summary>
public sealed record AppMenuItem(string? Label = null, string? Href = null, bool Separator = false, IReadOnlyList<AppMenuItem>? Items = null)
{
    public static AppMenuItem Line { get; } = new(Separator: true);
}

/// <summary>
/// The menus of MatSplit in a shell's bar (MatOS shows them in its status bar while MatSplit's window is in front, like the menu bar of a Mac): MatSplit (the profile,
/// the administration), Datei (an expense, a new group), Gruppe while a group is open (overview, expenses, payments, balance, history, share, settings) and Gehe zu
/// (my groups and each group). _Layout writes them into <c>&lt;template data-app-menu&gt;</c>; matui.js gives them to the shell, and MatPlatform's
/// <c>MatAppMenuTagHelper</c> names the shells (<c>data-app-shell</c> from <c>MAT_FRAME_ANCESTORS</c>). The words are German, like the rest of MatSplit.
/// </summary>
public static class AppMenus
{
    /// <summary>The most groups Gehe zu lists (a submenu of the shell holds 20).</summary>
    public const int MaxGroups = 20;

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault,
    };

    /// <param name="appName">The name of the instance (the first menu, the app's own).</param>
    /// <param name="groups">The groups of the person (the menu of the page has the same).</param>
    /// <param name="activeGroupId">The group the page shows, if it is one of <paramref name="groups"/>.</param>
    /// <param name="addExpenseUrl">Where "Ausgabe erfassen" of the menu of the page leads (the group's editor, or the page that asks for the group).</param>
    public static IReadOnlyList<AppMenu> For(string appName, IReadOnlyList<MenuGroupEntry> groups, long? activeGroupId, bool isAdmin, bool canCreateGroup, string addExpenseUrl)
    {
        ArgumentNullException.ThrowIfNull(groups);
        var app = new List<AppMenuItem> { new("Profil", "/Account/Profile") };
        if (isAdmin)
        {
            app.Add(AppMenuItem.Line);
            app.Add(new AppMenuItem("Administration", "/Admin"));
        }

        var file = new List<AppMenuItem> { new("Ausgabe erfassen", addExpenseUrl) };
        if (canCreateGroup)
        {
            file.Add(new AppMenuItem("Neue Gruppe", "/Groups/Edit"));
        }

        var menus = new List<AppMenu>
        {
            new(string.IsNullOrWhiteSpace(appName) ? "MatSplit" : appName, app),
            new("Datei", file),
        };

        if (activeGroupId is { } id && groups.FirstOrDefault(g => g.Id == id) is { } group)
        {
            var q = "?groupId=" + id;
            var items = new List<AppMenuItem>
            {
                new("Übersicht", "/Groups/Details" + q),
                new("Ausgaben", "/Groups/Expenses" + q),
                new("Zahlungen", "/Groups/Payments" + q),
                new("Saldo", "/Groups/Balance" + q),
                new("Verlauf", "/Groups/History" + q),
                AppMenuItem.Line,
                new("Teilen", "/Groups/Share" + q),
            };
            if (group.IsGroupAdmin || isAdmin)
            {
                items.Add(new AppMenuItem("Einstellungen", "/Groups/Edit?id=" + id));
            }

            menus.Add(new AppMenu("Gruppe", items));
        }

        var go = new List<AppMenuItem> { new("Meine Gruppen", "/Groups") };
        if (groups.Count > 0)
        {
            go.Add(AppMenuItem.Line);
            go.AddRange(groups.Take(MaxGroups).Select(g => new AppMenuItem(g.Name, "/Groups/Details?groupId=" + g.Id)));
        }

        menus.Add(new AppMenu("Gehe zu", go));
        return menus;
    }

    /// <summary>
    /// The JSON of the template: <c>{"menus": [...]}</c>. The default encoder writes <c>&lt;</c>, <c>&gt;</c> and <c>&amp;</c> as <c><</c> and so on, so a name
    /// (of a group) can never close the template.
    /// </summary>
    public static string ToJson(IReadOnlyList<AppMenu> menus) => JsonSerializer.Serialize(new { menus }, Json);
}
