using MatSplit.Web.Services;
using MatSplit.Web.Ui;

namespace MatSplit.Web.Pages.Groups;

/// <summary>
/// Builds the group entries of the left menu. Every group page uses this so the
/// menu is identical everywhere: it lists the groups the user is a member of
/// (administrators included – they do not automatically see foreign groups).
/// </summary>
public static class GroupMenu
{
    /// <summary>
    /// Loads the groups the user belongs to, in one query. The menu shows a group by its name only; whether the user
    /// administers it is not shown there, so it is not asked for each group on every page.
    /// </summary>
    public static async Task<IReadOnlyList<MenuGroupEntry>> BuildAsync(
        GroupService groups,
        CurrentUserService currentUser,
        long userId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(currentUser);

        var all = await groups.ListGroupsForUserAsync(userId, includeAll: false, cancellationToken);
        return all.Select(group => new MenuGroupEntry(group.Id, group.Name)).ToList();
    }
}
