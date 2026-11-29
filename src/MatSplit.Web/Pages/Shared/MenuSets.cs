namespace MatSplit.Web.Pages.Shared;

/// <summary>
/// The two menus of an administrator (SHELL-15): the everyday work (the main action, the overview, the groups) and the
/// administration. _Menu draws a panel of items for each (data-nav-panel) and the switcher at the end of the menu,
/// _MenuSwitchPopup the popup of the switcher with one entry per menu (data-nav-set). Everybody else has one menu and no switcher.
/// </summary>
public static class MenuSets
{
    /// <summary>The id of the popup of the switcher (data-menu-toggle of the switcher).</summary>
    public const string PopupId = "nav-switch-menu";

    /// <summary>The small line above the name of the current menu in the switcher.</summary>
    public const string Label = "Menü";

    public const string Work = "work";

    public const string WorkTitle = "Gruppen";

    public const string WorkIcon = "users";

    public const string Admin = "admin";

    public const string AdminTitle = "Administration";

    public const string AdminIcon = "admin";

    /// <summary>The administration is the menu of the pages under /Admin; it is shown when such a page loads.</summary>
    public static bool IsAdminArea(string? path)
    {
        var value = path ?? "/";
        return value.Equals("/Admin", StringComparison.OrdinalIgnoreCase)
            || value.StartsWith("/Admin/", StringComparison.OrdinalIgnoreCase);
    }
}
